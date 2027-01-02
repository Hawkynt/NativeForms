using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Turns a staged <c>.vbproj</c> into a C# project the WinForms importer converts next: every <c>.vb</c> file becomes a
/// <c>.cs</c> file, the project file a <c>.csproj</c>, and the VB application framework a generated <c>Program.cs</c>.
/// </summary>
/// <remarks>
/// The files the VB tooling generates in <c>My Project</c> are not converted: the importer generates the resource
/// accessor itself, a minimal settings declaration lets it generate the settings class, and <c>Program.cs</c> replaces
/// <c>Application.Designer.vb</c>.
/// </remarks>
internal sealed class VisualBasicProject {
  private const string VbProjectType = "F184B08F-C81C-45F6-A57F-5ABD9991F28F";
  private const string CsProjectType = "FAE04EC0-301F-11D3-BF4B-00C04F79EFBC";

  /// <summary>The namespaces the .NET SDK imports into every VB project.</summary>
  private static readonly string[] SdkImports = [
    "Microsoft.VisualBasic", "System", "System.Collections", "System.Collections.Generic", "System.Diagnostics", "System.Linq", "System.Xml.Linq",
    "System.Threading.Tasks",
  ];

  /// <summary>Project properties that only the VB compiler reads.</summary>
  private static readonly HashSet<string> VbProperties = new(StringComparer.OrdinalIgnoreCase) {
    "MyType", "OptionStrict", "OptionExplicit", "OptionCompare", "OptionInfer", "DefineDebug", "DefineTrace", "LangVersion",
    "NoWarn", "WarningsAsErrors", "VBRuntime", "ImportedNamespaces", "DisableImplicitNamespaceImports",
  };

  private readonly string _root;
  private readonly string _project;
  private readonly string _path;
  private readonly string _folder;
  private readonly MigrationReport _report;
  private readonly XElement _xml;
  private readonly XNamespace _ns;
  private readonly bool _sdk;

  /// <summary>The line maps of the converted files, by full <c>.cs</c> path.</summary>
  private readonly Dictionary<string, VbLineMap> _maps;

  /// <summary>The members the project calls on an <c>Object</c> that can come from a project referencing it.</summary>
  private readonly List<VbSemanticRepair.OpenCall> _openCalls = [];

  private VisualBasicProject(string root, string project, MigrationReport report, Dictionary<string, VbLineMap> maps) {
    _maps = maps;
    _root = root;
    _project = project;
    _path = Path.Combine(root, project);
    _folder = Path.GetDirectoryName(_path)!;
    _report = report;
    _xml = XElement.Load(_path, LoadOptions.PreserveWhitespace);
    if (VisualStudioProject.Is(_xml))
      _xml = VisualStudioProject.ToMsBuild(_xml, root, _folder, project, report);
    _ns = _xml.Name.Namespace;
    _sdk = _xml.Attribute("Sdk") is not null;
  }

  /// <summary>
  /// Converts every <c>.vbproj</c> of <paramref name="projects"/> in the staged folder and returns the list with their
  /// <c>.csproj</c> paths; solutions and project references in the stage follow the new names.
  /// </summary>
  /// <param name="maps">Receives, by full <c>.cs</c> path, which Visual Basic line each converted line came from.</param>
  /// <param name="root">The staged folder.</param>
  /// <param name="projects">The project files found in it.</param>
  /// <param name="report">Receives what each conversion adjusted or kept.</param>
  /// <param name="token">Cancels the conversion.</param>
  internal static List<string> ConvertAll(string root, IReadOnlyList<string> projects, MigrationReport report, CancellationToken token, Dictionary<string, VbLineMap>? maps = null) {
    maps ??= new(ProjectImporter.Paths);
    var vb = projects.Where(IsVisualBasic).ToList();
    if (vb.Count == 0)
      return [.. projects];
    var sources = projects.Where(p => !IsVisualBasic(p)).ToList();
    // A referenced project comes first: its converted sources tell the others which members it has and how they are spelled.
    var waiting = vb.Select(p => new VisualBasicProject(root, p, report, maps)).ToList();
    var libraries = waiting.ToList();
    while (waiting.Count > 0) {
      token.ThrowIfCancellationRequested();
      var next = waiting.Find(p => !waiting.Exists(o => o != p && p.IsReferencing(o))) ?? waiting[0];
      waiting.Remove(next);
      next.Convert(sources, token);
      sources.Add(Path.ChangeExtension(next.Relative(next._path), ".csproj"));
    }
    var renamed = projects.Select(p => IsVisualBasic(p) ? Path.ChangeExtension(p, ".csproj") : p).ToList();
    foreach (var project in renamed)
      RenameReferences(Path.Combine(root, project));
    ReportUnknownTypes(root, renamed, libraries.Where(l => l._openCalls.Count > 0).ToList(), token);
    foreach (var solution in Directory.EnumerateFiles(root, "*.sln*", SearchOption.TopDirectoryOnly))
      RenameInSolution(solution);
    return renamed;
  }

  /// <summary>
  /// Reports the late-bound calls of a library that fail for a type of a project referencing it: the library's code can
  /// only name the types it sees.
  /// </summary>
  private static void ReportUnknownTypes(string root, IReadOnlyList<string> projects, IReadOnlyList<VisualBasicProject> libraries, CancellationToken token) {
    if (libraries.Count == 0)
      return;
    var references = projects.Select(p => Path.Combine(root, p)).Where(File.Exists).ToDictionary(p => p, p => ReferencedPaths(root, p), ProjectImporter.Paths);
    foreach (var project in references.Keys) {
      var reached = new HashSet<string>(ProjectImporter.Paths);
      var pending = new Stack<string>(references[project]);
      while (pending.TryPop(out var next))
        if (reached.Add(next))
          foreach (var further in references.GetValueOrDefault(next, []))
            pending.Push(further);
      var called = libraries.Where(l => reached.Contains(Path.ChangeExtension(l._path, ".csproj"))).ToList();
      if (called.Count == 0)
        continue;
      token.ThrowIfCancellationRequested();
      var sources = SourcesOf(root, project);
      foreach (var library in called)
        foreach (var (call, types) in VbSemanticRepair.Unknown(library._openCalls, sources, reached.SelectMany(r => SourcesOf(root, r)), token))
          library._report.Add(Locate(new(library.Relative(call.Path), call.Line, call.Item, MigrationOutcome.NeedsAttention,
            $"'{call.Name}' is also a member of {string.Join(", ", types)} in {Path.GetFileNameWithoutExtension(project)}, which references this project and uses {(types.Count == 1 ? "it" : "them")} as an Object. "
            + "The converted code cannot name a type of a project that references it and throws for one. Declare an interface with the member in this project, implement it there and cast the object to it."), library._maps.Values));
    }
  }

  private static List<string> ReferencedPaths(string root, string project) {
    try {
      return VisualStudioProject.AsMsBuild(XElement.Load(project), root, project).Descendants().Where(e => e.Name.LocalName == "ProjectReference").Select(Include)
        .Select(i => ProjectImporter.Resolve(Path.GetDirectoryName(project)!, i)).Select(p => IsVisualBasic(p) ? Path.ChangeExtension(p, ".csproj") : p).ToList();
    } catch (System.Xml.XmlException) {
      return [];
    }
  }

  /// <summary>The C# sources a project compiles.</summary>
  private static List<string> SourcesOf(string root, string path) {
    try {
      var xml = VisualStudioProject.AsMsBuild(XElement.Load(path), root, path);
      var folder = Path.GetDirectoryName(path)!;
      var compile = xml.Descendants().Where(e => e.Name.LocalName == "Compile").Select(Include).Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList();
      var files = xml.Attribute("Sdk") is null && compile.Count > 0 ? compile.Select(p => ProjectImporter.Resolve(folder, p)) : Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
        .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
          && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
      return files.Where(File.Exists).Select(File.ReadAllText).ToList();
    } catch (System.Xml.XmlException) {
      return [];
    }
  }

  internal static bool IsVisualBasic(string project) => project.EndsWith(".vbproj", StringComparison.OrdinalIgnoreCase);

  // ---- The project ----------------------------------------------------------------------------------------

  private XElement? Property(string name) => _xml.Descendants(_ns + "PropertyGroup").Where(g => g.Attribute("Condition") is null)
    .Concat(_xml.Descendants(_ns + "PropertyGroup").Where(g => g.Attribute("Condition") is { } c && c.Value.Contains("Release", StringComparison.OrdinalIgnoreCase)))
    .Concat(_xml.Descendants(_ns + "PropertyGroup"))
    .SelectMany(g => g.Elements(_ns + name)).FirstOrDefault();

  private string? Value(string name) => this.Property(name)?.Value.Trim() is { Length: > 0 } value ? value : null;

  private bool Switch(string name, bool fallback) => this.Value(name) is { } value ? value.Equals("On", StringComparison.OrdinalIgnoreCase) || value.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;

  private string Relative(string path) => Path.GetRelativePath(_root, path);

  private void Report(string file, int line, string item, MigrationOutcome outcome, string detail) => _report.Add(new(this.Relative(file), line, item, outcome, detail));

  private IEnumerable<XElement> Items(string name) => _xml.Descendants(_ns + name);

  private bool IsReferencing(VisualBasicProject other) => this.Items("ProjectReference").Any(r => ProjectImporter.Paths.Equals(ProjectImporter.Resolve(_folder, Include(r)), other._path));

  private static string Include(XElement item) => (string?)item.Attribute("Include") ?? "";

  private List<string> SourceFiles(CancellationToken token) {
    var explicitItems = !_sdk || this.Value("EnableDefaultCompileItems") is { } enabled && enabled.Equals("false", StringComparison.OrdinalIgnoreCase);
    var files = new List<string>();
    if (explicitItems)
      files.AddRange(this.Items("Compile").Select(Include).Where(p => p.EndsWith(".vb", StringComparison.OrdinalIgnoreCase) && !p.Contains("$(", StringComparison.Ordinal))
        .Select(p => ProjectImporter.Resolve(_folder, p)));
    else {
      var removed = this.Items("Compile").Select(e => (string?)e.Attribute("Remove")).OfType<string>().Select(p => ProjectImporter.Resolve(_folder, p)).ToHashSet(ProjectImporter.Paths);
      files.AddRange(ProjectConversion.Files(_folder, token).Where(f => f.EndsWith(".vb", StringComparison.OrdinalIgnoreCase) && !removed.Contains(f)));
    }
    return files.Where(f => ProjectImporter.Within(_root, f) && File.Exists(f)).Distinct(ProjectImporter.Paths).ToList();
  }

  private void Convert(IReadOnlyList<string> otherProjects, CancellationToken token) {
    var name = Path.GetFileNameWithoutExtension(_path);
    var rootNamespace = this.Value("RootNamespace") ?? Identifier(name);
    var myProject = Path.Combine(_folder, "My Project");
    var myApp = Path.Combine(myProject, "Application.myapp");
    var imports = this.Items("Import").Where(e => e.Parent?.Name.LocalName == "ItemGroup").Select(Include).Where(i => i.Length > 0).ToList();
    if (_sdk && !this.Switch("DisableImplicitNamespaceImports", false))
      imports.InsertRange(0, SdkImports.Where(i => !imports.Contains(i, StringComparer.OrdinalIgnoreCase)));

    var options = new VbOptions {
      Strict = this.Switch("OptionStrict", false),
      Explicit = this.Switch("OptionExplicit", true),
      Infer = this.Switch("OptionInfer", true),
      CompareText = this.Value("OptionCompare")?.Equals("Text", StringComparison.OrdinalIgnoreCase) == true,
    };
    var resources = Path.Combine(myProject, "Resources.resx");
    var model = new VbProjectModel {
      RootNamespace = rootNamespace,
      Options = options,
      ProjectImports = imports,
      SettingsClass = "global::" + (rootNamespace.Length > 0 ? rootNamespace + "." : "") + "My.MySettings",
      ResourcesClass = "global::" + (rootNamespace.Length > 0 ? rootNamespace + "." : "") + (File.Exists(resources) ? Identifier("My Project") + ".Resources" : "My.Resources.Resources"),
    };

    // Files of the VB tooling that the conversion replaces.
    var all = this.SourceFiles(token);
    var generated = all.Where(f => ProjectImporter.Paths.Equals(Path.GetDirectoryName(f), myProject)
      && Path.GetFileName(f).ToLowerInvariant() is "application.designer.vb" or "settings.designer.vb" or "resources.designer.vb").ToList();
    var files = all.Except(generated, ProjectImporter.Paths).ToList();
    var framework = this.ApplicationFramework(myApp, generated.FirstOrDefault(f => Path.GetFileName(f).Equals("Application.Designer.vb", StringComparison.OrdinalIgnoreCase)));
    model.ApplicationFramework = framework is not null;
    // The lexer and the converter evaluate #If with the same constants, so both keep the same branches.
    var constants = this.Constants(model.ApplicationFramework);
    var lexing = new VbLexerOptions { Constants = constants };
    foreach (var file in files) {
      token.ThrowIfCancellationRequested();
      model.Files.Add(new(this.Relative(file), VbSyntaxTree.Parse(File.ReadAllText(file), lexing)));
    }
    model.Bind();

    // Pass one records what other files need (default instances); pass two writes and reports.
    foreach (var file in model.Files)
      VbConverter.Convert(model, file, null, constants);
    var output = new Dictionary<string, string>(ProjectImporter.Paths);
    var maps = new Dictionary<string, VbLineMap>(ProjectImporter.Paths);
    var first = _report.Items.Count;
    foreach (var file in model.Files) {
      token.ThrowIfCancellationRequested();
      var path = Path.ChangeExtension(Path.Combine(_root, file.Path), ".cs");
      var lines = new List<int>();
      output[path] = VbConverter.Convert(model, file, _report, constants, lines);
      maps[path] = new(file.Path, this.Relative(path), output[path], lines);
    }

    string? program = null;
    if (this.Startup(framework, model, rootNamespace) is { } startup) {
      program = Path.Combine(_folder, File.Exists(Path.Combine(_folder, "Program.vb")) || output.ContainsKey(Path.Combine(_folder, "Program.cs")) ? "Program.NativeForms.cs" : "Program.cs");
      output[program] = startup;
    }
    var settings = Path.Combine(myProject, "Settings.settings");
    if (File.Exists(settings))
      output[Path.Combine(myProject, "Settings.Designer.cs")] = SettingsDeclaration(rootNamespace);

    var references = this.References(otherProjects);
    // A control the toolkit ports binds against the original's public API, as in the C# import that follows (#755).
    var declared = WinFormsThirdParty.Declared(output.Values.Concat(references.Sources), token);
    var ports = WinFormsPort.All.Where(p => p.IsUsed(declared, output.Values.Concat(references.Sources))).Select(p => p.Api).ToList();
    if (FrameworkControls.AreUsed(declared, output.Values.Concat(references.Sources)))
      ports.Add(FrameworkControls.Api);
    if (ports.Count > 0)
      references = (references.Metadata, [.. references.Sources, .. ports]);
    var repaired = VbSemanticRepair.Repair(output, references, _report, _root, token,
      model.Files.ToDictionary(f => Path.ChangeExtension(Path.Combine(_root, f.Path), ".cs"), f => (IReadOnlyList<string>)f.Imports, ProjectImporter.Paths), library: constants["TARGET"] is "library", checks: this.ChecksIntegers(), wraps: this.RemovesIntegerChecks(), open: _openCalls);
    foreach (var (path, map) in maps)
      _maps[path] = repaired.TryGetValue(path, out var text) && text != map.Text ? map.Through(text, out _) : map;
    _report.Revise(first, item => Locate(item, _maps.Values));
    foreach (var (path, text) in repaired)
      File.WriteAllText(path, text, new UTF8Encoding(true));
    // The marshalling the LibraryImport generator writes for a Declare is unsafe code.
    var unsafeCode = repaired.Values.Any(t => t.Contains("[LibraryImport(", StringComparison.Ordinal));

    foreach (var file in all)
      File.Delete(file);
    if (File.Exists(myApp))
      File.Delete(myApp);
    this.WriteProject(program, generated, framework is not null, unsafeCode);
  }

  // ---- Integer checks -------------------------------------------------------------------------------------

  private const string RemoveIntegerChecks = "RemoveIntegerChecks";
  private const string CheckForOverflow = "CheckForOverflowUnderflow";

  private List<XElement> IntegerCheckSettings => [.. _xml.Descendants().Where(e => e.Parent?.Name.LocalName == "PropertyGroup"
    && e.Name.LocalName.Equals(RemoveIntegerChecks, StringComparison.OrdinalIgnoreCase))];

  /// <summary>Whether a setting counts for every build: neither it nor what it stands in has a condition.</summary>
  private static bool IsUnconditional(XElement setting) => !setting.AncestorsAndSelf().Any(e => e.Attribute("Condition") is not null || e.Name.LocalName is "When" or "Otherwise");

  /// <summary>Whether <c>RemoveIntegerChecks</c> comes from a <c>Directory.Build.props</c> above the project, which MSBuild reads before it.</summary>
  private bool InheritsIntegerChecks() {
    for (var folder = _folder; ProjectImporter.Within(_root, folder); folder = Path.GetDirectoryName(folder)!) {
      var file = Path.Combine(folder, "Directory.Build.props");
      if (File.Exists(file))
        return File.ReadAllText(file).Contains(RemoveIntegerChecks, StringComparison.OrdinalIgnoreCase);
      if (ProjectImporter.Paths.Equals(folder, _root))
        break;
    }
    return false;
  }

  /// <summary>Whether some build of the project checks integer arithmetic, which Visual Basic does unless told otherwise.</summary>
  private bool ChecksIntegers() => this.IntegerCheckSettings is var settings && (settings.Count == 0 || this.InheritsIntegerChecks()
    || !settings.All(IsTrue) || !settings.Any(IsUnconditional));

  /// <summary>Whether some build of the project removes them.</summary>
  private bool RemovesIntegerChecks() => this.InheritsIntegerChecks() || this.IntegerCheckSettings.Exists(e => !IsFalse(e));

  private static bool IsFalse(XElement setting) => setting.Value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);

  private static bool IsTrue(XElement setting) => setting.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// <c>RemoveIntegerChecks</c> as C#'s <c>CheckForOverflowUnderflow</c>, which means the opposite and is off by default:
  /// each configuration keeps what it had.
  /// </summary>
  private void ConvertIntegerChecks() {
    var settings = this.IntegerCheckSettings;
    var checks = this.ChecksIntegers();
    var inherits = this.InheritsIntegerChecks();
    if (!inherits && settings.Any(IsUnconditional) && settings.All(IsTrue)) {
      settings.ForEach(e => e.Remove());
      this.Report(_path, 0, RemoveIntegerChecks, MigrationOutcome.Mapped, "Integer arithmetic and conversions wrap without a check, as C# does by default.");
      return;
    }
    var everywhere = !this.RemovesIntegerChecks();
    if (everywhere)
      settings.ForEach(e => e.Remove());
    else
      foreach (var setting in settings) {
        setting.Name = _ns + CheckForOverflow;
        if (bool.TryParse(setting.Value.Trim(), out var removed))
          setting.Value = removed ? "false" : "true";
        else {
          // A value that names another property is only known to the build.
          setting.AddAfterSelf(new XElement(_ns + CheckForOverflow, new XAttribute("Condition", "'" + setting.Value.Trim() + "' == 'true'"), "false"));
          setting.Value = "true";
        }
      }
    if (everywhere || !settings.Any(IsUnconditional)) {
      // Before every other setting, so a configuration's own wins.
      var first = _xml.Elements().FirstOrDefault(e => e.Name.LocalName is "PropertyGroup" or "Choose");
      if (first is not { Name.LocalName: "PropertyGroup" } || first.Attribute("Condition") is not null)
        _xml.AddFirst(first = new XElement(_ns + "PropertyGroup"));
      first.AddFirst(new XElement(_ns + CheckForOverflow, inherits ? new XAttribute("Condition", "'$(" + RemoveIntegerChecks + ")' != 'true'") : null, "true"));
    }
    if (checks)
      this.Report(_path, 0, CheckForOverflow, MigrationOutcome.Adjusted, everywhere
        ? "Turned on: Visual Basic checks integer arithmetic and conversions, and a result that does not fit throws an OverflowException. It counts for every file of the project; C# code added to it that relies on wrapping, such as a hash, needs unchecked."
        : "Written for the builds in which Visual Basic checks integer arithmetic and conversions, from " + RemoveIntegerChecks + ". It counts for every file of the project; C# code added to it that relies on wrapping, such as a hash, needs unchecked.");
  }

  /// <summary>
  /// An entry of a converted <c>.vb</c> file with the <c>.cs</c> line its code went to, and an entry of a converted
  /// <c>.cs</c> file with the <c>.vb</c> line it came from (#620).
  /// </summary>
  internal static MigrationItem Locate(MigrationItem item, IEnumerable<VbLineMap> maps) {
    foreach (var map in maps) {
      if (ProjectImporter.Paths.Equals(item.File, map.VbFile))
        return item with { ConvertedTo = VbLineMap.Place(map.CsFile, map.CSharpLineOf(item.Line)) };
      if (ProjectImporter.Paths.Equals(item.File, map.CsFile) && item.Line > 0 && map.VbLineOf(item.Line) is > 0 and var line)
        return item with { ConvertedFrom = VbLineMap.Place(map.VbFile, line) };
    }
    return item;
  }

  /// <summary>
  /// After the C# import rewrote the converted files: carries the lines of the Visual Basic conversion's entries
  /// (before <paramref name="converted"/>) over to the final files, and locates the C# import's entries of converted
  /// files in the <c>.vb</c> files (#620).
  /// </summary>
  /// <returns>The maps of the final files.</returns>
  internal static List<VbLineMap> Follow(MigrationReport report, int converted, IReadOnlyDictionary<string, VbLineMap> maps) {
    var final = new List<(VbLineMap Map, int[]? Lines)>();
    foreach (var (path, map) in maps)
      if (!File.Exists(path))
        final.Add((map, null));
      else if (File.ReadAllText(path) is var text && text != map.Text)
        final.Add((map.Through(text, out var lines), lines));
      else
        final.Add((map, null));
    var index = 0;
    report.Revise(0, item => {
      if (index++ >= converted)
        return Locate(item, final.Select(f => f.Map));
      foreach (var (map, lines) in final) {
        if (item.ConvertedTo is not null && ProjectImporter.Paths.Equals(item.File, map.VbFile))
          return item with { ConvertedTo = VbLineMap.Place(map.CsFile, map.CSharpLineOf(item.Line)) };
        if (lines is not null && ProjectImporter.Paths.Equals(item.File, map.CsFile) && item.Line > 0 && item.Line <= lines.Length)
          return item with { Line = lines[item.Line - 1] + 1 };
      }
      return item;
    });
    return [.. final.Select(f => f.Map)];
  }

  /// <summary>The assemblies and referenced C# sources the converted code is checked against.</summary>
  private (IReadOnlyList<MetadataReference> Metadata, IReadOnlyList<string> Sources) References(IReadOnlyList<string> otherProjects) {
    var metadata = new List<MetadataReference>();
    foreach (var reference in this.Items("Reference")) {
      if (reference.Element(_ns + "HintPath")?.Value.Trim() is not { Length: > 0 } hint)
        continue;
      // A build output named as hint is often missing from the sources; a copy beside the project is what MSBuild would find next.
      var dll = ProjectImporter.Resolve(_folder, hint);
      if (!File.Exists(dll))
        dll = Path.Combine(_folder, Include(reference).Split(',')[0].Trim() + ".dll");
      if (File.Exists(dll) && ProjectImporter.Within(_root, dll))
        metadata.Add(ProjectCatalog.Reference(dll));
    }
    var sources = new List<string>();
    foreach (var reference in this.Items("ProjectReference").Select(Include).Where(i => i.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || IsVisualBasic(i))) {
      var path = ProjectImporter.Resolve(_folder, reference);
      if (IsVisualBasic(path))
        path = Path.ChangeExtension(path, ".csproj");
      var relative = Path.GetRelativePath(_root, path);
      if (!otherProjects.Contains(relative, ProjectImporter.Paths) || !File.Exists(path))
        continue;
      sources.AddRange(SourcesOf(_root, path));
    }
    return (metadata, sources);
  }

  /// <summary>The <c>#If</c> constants of a Release build: the project's own, <c>TRACE</c>, <c>CONFIG</c>, <c>TARGET</c> and <c>_MyType</c>.</summary>
  private Dictionary<string, object?> Constants(bool applicationFramework) {
    var constants = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) {
      ["CONFIG"] = "Release",
      ["TARGET"] = (this.Value("OutputType") ?? "Library").ToLowerInvariant() switch { "winexe" => "winexe", "exe" => "exe", _ => "library" },
      ["VBC_VER"] = 16.9,
      ["_MyType"] = this.Value("MyType") ?? (applicationFramework ? "WindowsForms" : "Empty"),
      ["PLATFORM"] = "AnyCPU",
    };
    if (this.Switch("DefineTrace", true))
      constants["TRACE"] = true;
    if (this.Value("DefineConstants") is { } defined)
      foreach (var entry in defined.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
        var pair = entry.Split('=', 2);
        constants[pair[0].Trim()] = pair.Length == 1 ? true : VbDirective.Value(pair[1].Trim(), constants);
      }
    return constants;
  }

  // ---- Startup --------------------------------------------------------------------------------------------

  /// <param name="MainForm">The start form as the project names it; <c>Global.</c> before a full name.</param>
  /// <param name="SplashScreen">The splash screen, named in the same way.</param>
  private sealed record Framework(string? MainForm, string? SplashScreen, bool SingleInstance, int ShutdownMode, bool VisualStyles, bool SaveSettings);

  /// <summary>The VB application framework settings, when the project uses it (<c>Sub Main</c> or <c>My.MyApplication</c> starts it).</summary>
  private Framework? ApplicationFramework(string myApp, string? designer) {
    var startup = this.Value("StartupObject");
    var uses = startup is null ? File.Exists(myApp) : startup.Equals("Sub Main", StringComparison.OrdinalIgnoreCase) && this.Value("MyType") is "WindowsForms" or null
      || startup.EndsWith(".My.MyApplication", StringComparison.OrdinalIgnoreCase) || startup.Equals("My.MyApplication", StringComparison.OrdinalIgnoreCase);
    if (!uses || !File.Exists(myApp))
      return null;
    XElement data;
    try {
      data = XElement.Load(myApp);
    } catch (System.Xml.XmlException) {
      return null;
    }
    string? Text(string element) => data.Elements().FirstOrDefault(e => e.Name.LocalName == element)?.Value.Trim() is { Length: > 0 } text ? text : null;
    if (Text("MySubMain")?.Equals("true", StringComparison.OrdinalIgnoreCase) != true)
      return null;
    // The compiler sees only the class Visual Studio generates from the settings, and that is sometimes newer than they are.
    var compiled = designer is null ? [] : DesignerForms(designer);
    return new(compiled.GetValueOrDefault("MainForm") ?? Text("MainForm"), compiled.GetValueOrDefault("SplashScreen") ?? Text("SplashScreen"), Text("SingleInstance")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true,
      int.TryParse(Text("ShutdownMode"), out var mode) ? mode : 0, Text("EnableVisualStyles")?.Equals("false", StringComparison.OrdinalIgnoreCase) != true,
      Text("SaveMySettingsOnExit")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true);
  }

  /// <summary>The forms <c>Application.Designer.vb</c> assigns: <c>Me.MainForm = Global.Root.Form1</c>, <c>My.Forms.Form1</c> or <c>New Form1()</c>.</summary>
  private static Dictionary<string, string> DesignerForms(string designer) {
    var forms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var assignment in Types(VbSyntaxTree.Parse(File.ReadAllText(designer), new()).Root.Members).SelectMany(t => t.Members).OfType<VbMethod>().SelectMany(m => VbWalker.DescendantsOf(m.Body ?? [])).OfType<VbAssignment>())
      if (VbProjectModel.FieldName(assignment.Target) is { } property && (property.Equals("MainForm", StringComparison.OrdinalIgnoreCase) || property.Equals("SplashScreen", StringComparison.OrdinalIgnoreCase))
          && Named(assignment.Value) is { } form)
        forms[property] = form.StartsWith("My.Forms.", StringComparison.OrdinalIgnoreCase) ? form["My.Forms.".Length..] : form;
    return forms;

    static IEnumerable<VbTypeBlock> Types(IEnumerable<VbDeclaration> declarations)
      => declarations.SelectMany(d => d switch { VbNamespace ns => Types(ns.Members), VbTypeBlock block => [block], _ => (IEnumerable<VbTypeBlock>)[] });
    static string? Named(VbExpression value) => value switch {
      VbParenthesized inner => Named(inner.Inner),
      VbNew { Type: VbNamedType type } => (type.Global ? "Global." : "") + type.Dotted,
      VbKeywordExpression { Keyword: "Global" } => "Global",
      VbName name => name.Identifier,
      VbMemberAccess { Operator: ".", Target: { } target } access => Named(target) is { } outer ? outer + "." + access.Identifier : null,
      _ => null,
    };
  }

  /// <summary>
  /// The type a project setting names. <c>Application.myapp</c> writes it below the root namespace, so <c>App.MainForm</c>
  /// in the project <c>App</c> is <c>App.App.MainForm</c> where that exists; <c>Global.</c> and <c>StartupObject</c> name it in full.
  /// </summary>
  private static VbTypeSymbol? StartType(VbProjectModel model, string name, string rootNamespace, bool full = false) {
    const string global = "Global.";
    if (name.StartsWith(global, StringComparison.OrdinalIgnoreCase)) {
      name = name[global.Length..];
      full = true;
    }
    if (full && model.Types.GetValueOrDefault(name) is { } exact)
      return exact;
    if (model.ResolveDotted(name.Split('.'), null, null, rootNamespace) is { } below)
      return below;
    return rootNamespace.Length > 0 && name.StartsWith(rootNamespace + ".", StringComparison.OrdinalIgnoreCase)
      ? model.ResolveDotted(name[(rootNamespace.Length + 1)..].Split('.'), null, null, rootNamespace) : null;
  }

  /// <summary>
  /// <c>Program.cs</c> for a project that starts with a form: VB generates the entry point for the application
  /// framework and for a form named as the startup object; C# needs it written.
  /// </summary>
  private string? Startup(Framework? framework, VbProjectModel model, string rootNamespace) {
    string? formName;
    if (framework is not null)
      formName = framework.MainForm;
    else if (this.Value("StartupObject") is { } startup && !startup.Equals("Sub Main", StringComparison.OrdinalIgnoreCase)) {
      var type = StartType(model, startup, rootNamespace, full: true);
      // A form with its own Shared Sub Main starts there, in C# as well.
      if (type is null || !type.IsForm || type.Members.TryGetValue("Main", out var ownMain) && ownMain is { Kind: VbMemberKind.Method, IsShared: true })
        return null;
      formName = "Global." + type.FullName;
    } else
      return null;
    if (formName is null) {
      this.Report(_path, 0, "Startup form", MigrationOutcome.NeedsAttention, "The application framework names no startup form. Write the Main method of Program.cs.");
      return null;
    }

    var form = StartType(model, formName, rootNamespace);
    if (form is null) {
      this.Report(_path, 0, "Startup form", MigrationOutcome.NeedsAttention, $"The startup form '{formName}' is not part of the project.");
      return null;
    }
    var formType = "global::" + form.FullName;
    var instance = form.UsesDefaultInstance ? formType + ".Default" : "new " + formType + "()";
    // The events ApplicationEvents.vb handles, and a single instance, need the application model the framework ran.
    var handled = framework is null ? [] : FrameworkEvents.Where(e => model.Types.Values.Any(t => t.Name.Equals("MyApplication", StringComparison.OrdinalIgnoreCase)
      && t.Parts.Any(p => p.Declaration is VbTypeBlock block && Handles(block, e)))).ToList();
    var hosted = framework is not null && (handled.Count > 0 || framework.SingleInstance);
    var w = new CSharpWriter();
    w.Line("using System;");
    if (framework?.SingleInstance == true && !hosted)
      w.Line("using System.Threading;");
    w.Line("using System.Windows.Forms;");
    w.BlankLine();
    if (rootNamespace.Length > 0)
      w.Open("namespace " + rootNamespace);
    w.Line("/// <summary>The entry point that the Visual Basic application framework provided.</summary>");
    w.Open("internal static class Program");
    w.Line("[STAThread]");
    w.Open(hosted ? "private static void Main(string[] args)" : "private static void Main()");
    if (framework?.VisualStyles != false)
      w.Line("Application.EnableVisualStyles();");
    w.Line("Application.SetCompatibleTextRenderingDefault(false);");
    if (hosted) {
      w.Line("var application = new global::" + (rootNamespace.Length > 0 ? rootNamespace + "." : "") + "My.MyApplication();");
      w.Open("if (!application.OnStartup(args))");
      w.Line("return;");
      w.Close();
      w.Open("try");
    }
    var main = instance;
    if (framework?.SplashScreen is { } splashName && StartType(model, splashName, rootNamespace) is { } splash) {
      w.Line("var splash = new global::" + splash.FullName + "();");
      w.Line("splash.Show();");
      w.Line("Application.DoEvents();");
      w.Line("var main = " + instance + ";");
      w.Line("main.Shown += delegate { splash.Close(); };");
      main = "main";
      this.Report(_path, 0, "Splash screen", MigrationOutcome.Adjusted, $"Program.cs shows {splash.Name} until the main form is shown; the minimum display time of the application framework is not kept.");
    } else if (hosted) {
      w.Line("var main = " + instance + ";");
      main = "main";
    }
    if (hosted) {
      w.Line("application.Watch(main);");
      w.Line("Application.Run(" + RunTarget(framework, "main") + ");");
      w.Line("application.OnShutdown();");
      w.Close();
      w.Open("catch (Exception exception)");
      w.Open("if (!application.OnUnhandledException(exception))");
      w.Line("throw;");
      w.Close();
      w.Close();
    } else {
      if (framework?.SingleInstance == true) {
        w.Line("using var instance = new Mutex(true, " + CSharpWriter.String(rootNamespace.Length > 0 ? rootNamespace : form.Name) + " + \".SingleInstance\", out var first);");
        w.Open("if (!first)");
        w.Line("return;");
        w.Close();
      }
      w.Line("Application.Run(" + RunTarget(framework, main) + ");");
    }
    if (framework?.SaveSettings == true && File.Exists(Path.Combine(_folder, "My Project", "Settings.settings")))
      w.Line(model.SettingsClass + ".Default.Save();");
    w.Close();
    if (framework?.ShutdownMode == AfterAllFormsClose)
      AllFormsContext(w);
    w.Close();
    if (hosted) {
      w.BlankLine();
      ApplicationModel(w, framework!.SingleInstance, (rootNamespace.Length > 0 ? rootNamespace : form.Name) + ".SingleInstance");
    }
    if (rootNamespace.Length > 0)
      w.Close();

    if (framework is not null) {
      this.Report(_path, 0, "Application framework", MigrationOutcome.Adjusted, "Program.cs starts " + form.Name + " as the Visual Basic application framework did.");
      if (framework.ShutdownMode == AfterAllFormsClose)
        this.Report(_path, 0, "ShutdownMode", MigrationOutcome.Adjusted,
          "Program.cs runs an ApplicationContext that, when the main form closes, makes another open form the main form, so the application ends when its last form closes, as ShutdownMode AfterAllFormsClose did.");
      else if (framework.ShutdownMode != 0)
        this.Report(_path, 0, "ShutdownMode", MigrationOutcome.NeedsAttention, "The application now ends when the main form closes.");
      if (framework.SingleInstance)
        this.Report(_path, 0, "SingleInstance", MigrationOutcome.Adjusted,
          "A second start hands its command line to the running instance through a named pipe and ends; the running instance raises StartupNextInstance and comes to the front.");
      if (handled.Count > 0)
        this.Report(_path, 0, "Application framework events", MigrationOutcome.Adjusted,
          "Program.cs raises them as the application framework did: " + string.Join("; ", handled.Select(e => FrameworkEventWhen[e])) + ".");
    } else
      this.Report(_path, 0, "StartupObject", MigrationOutcome.Adjusted, "Program.cs starts " + form.Name + "; Visual Basic generated this entry point.");
    return w.ToString();
  }

  /// <summary><c>ShutdownMode.AfterAllFormsClose</c> in <c>Application.myapp</c>.</summary>
  private const int AfterAllFormsClose = 1;

  /// <summary>What <c>Application.Run</c> gets: the main form, or under AfterAllFormsClose the context around it.</summary>
  private static string RunTarget(Framework? framework, string main)
    => framework?.ShutdownMode == AfterAllFormsClose ? "new AllFormsContext(" + main + ")" : main;

  /// <summary>
  /// The context the application framework ran under AfterAllFormsClose, ported from
  /// <c>WindowsFormsApplicationBase.WinFormsAppContext.OnMainFormClosed</c> (dotnet/winforms, MIT): when the main form
  /// closes, another open form becomes the main form, and the application ends with the last one. The closing form is
  /// skipped, as it may still be listed while it closes.
  /// </summary>
  private static void AllFormsContext(CSharpWriter w) {
    w.BlankLine();
    w.Line("/// <summary>Keeps the application running until its last form closes, as ShutdownMode AfterAllFormsClose did.</summary>");
    w.Open("private sealed class AllFormsContext : ApplicationContext");
    w.Line("internal AllFormsContext(Form main) : base(main) { }");
    w.BlankLine();
    w.Open("protected override void OnMainFormClosed(object sender, EventArgs e)");
    w.Open("foreach (Form form in Application.OpenForms)");
    w.Open("if (!ReferenceEquals(form, sender))");
    w.Line("this.MainForm = form;");
    w.Line("return;");
    w.Close();
    w.Close();
    w.Line("base.OnMainFormClosed(sender, e);");
    w.Close();
    w.Close();
  }

  /// <summary>The events of the application framework, in the order the framework documents them.</summary>
  private static readonly string[] FrameworkEvents = ["Startup", "Shutdown", "UnhandledException", "StartupNextInstance", "NetworkAvailabilityChanged"];

  /// <summary>When <c>Program.cs</c> raises each event of the application framework.</summary>
  private static readonly Dictionary<string, string> FrameworkEventWhen = new() {
    ["Startup"] = "Startup before the main form is created, ending the application when cancelled",
    ["Shutdown"] = "Shutdown after the main form closed",
    ["UnhandledException"] = "UnhandledException for an exception nothing handled, unless a debugger is attached",
    ["StartupNextInstance"] = "StartupNextInstance in the running instance when the application is started again",
    ["NetworkAvailabilityChanged"] = "NetworkAvailabilityChanged on the UI thread",
  };

  /// <summary>Whether a method of <paramref name="block"/> handles <c>Me.</c><paramref name="name"/> (or <c>MyBase.</c>).</summary>
  private static bool Handles(VbTypeBlock block, string name)
    => block.Members.OfType<VbMethod>().Any(m => m.Handles.Any(h => h.Path.Count == 2 && h.Event.Equals(name, StringComparison.OrdinalIgnoreCase)
      && h.Container.ToUpperInvariant() is "ME" or "MYBASE" or "MYCLASS"));

  /// <summary>
  /// The part of <c>My.MyApplication</c> that does what <c>WindowsFormsApplicationBase</c> did around the main form,
  /// with the event arguments of <c>Microsoft.VisualBasic.Forms</c>, which only Windows has.
  /// </summary>
  private static void ApplicationModel(CSharpWriter w, bool singleInstance, string pipe) {
    foreach (var line in ApplicationModelSource.Replace("$SINGLE$", singleInstance ? "true" : "false").Replace("$PIPE$", CSharpWriter.String(pipe)).Split('\n'))
      if (line.Length == 0)
        w.BlankLine();
      else
        w.Line(line);
  }

  private const string ApplicationModelSource = """
    namespace My
    {
        /// <summary>What the Visual Basic application framework did around the main form.</summary>
        internal partial class MyApplication
        {
            private const string PipeName = $PIPE$;
            private readonly bool _singleInstance = $SINGLE$;
            private global::System.Threading.Mutex _instance;
            private global::System.IO.Pipes.NamedPipeServerStream _pipe;
            private global::System.Threading.SynchronizationContext _context;
            private bool _handling;

            /// <summary>Raised when the application starts, before the main form is created; cancel to end it.</summary>
            public event EventHandler<StartupEventArgs> Startup;

            /// <summary>Raised after the main form closed.</summary>
            public event EventHandler Shutdown;

            /// <summary>Raised for an exception nothing handled; the application ends unless the handler clears ExitApplication.</summary>
            public event EventHandler<UnhandledExceptionEventArgs> UnhandledException;

            /// <summary>Raised in the running instance of a single-instance application when it is started again.</summary>
            public event EventHandler<StartupNextInstanceEventArgs> StartupNextInstance;

            /// <summary>Raised on the UI thread when the network became available or unavailable.</summary>
            public event EventHandler<NetworkAvailableEventArgs> NetworkAvailabilityChanged;

            /// <summary>The command line the application started with, without the program.</summary>
            public global::System.Collections.ObjectModel.ReadOnlyCollection<string> CommandLineArgs { get; private set; } = new(Array.Empty<string>());

            /// <summary>The main form, once it was created.</summary>
            public Form MainForm { get; set; }

            /// <summary>Hands the command line to a running instance, or raises Startup; <see langword="false"/> ends the application.</summary>
            internal bool OnStartup(string[] args)
            {
                this.CommandLineArgs = new(args);
                if (_singleInstance)
                {
                    _instance = new global::System.Threading.Mutex(true, PipeName, out var first);
                    if (!first)
                    {
                        Forward(args);
                        return false;
                    }
                    _pipe = new global::System.IO.Pipes.NamedPipeServerStream(PipeName, global::System.IO.Pipes.PipeDirection.In, 1,
                        global::System.IO.Pipes.PipeTransmissionMode.Byte, global::System.IO.Pipes.PipeOptions.Asynchronous | global::System.IO.Pipes.PipeOptions.CurrentUserOnly);
                }
                var e = new StartupEventArgs(this.CommandLineArgs);
                this.Startup?.Invoke(this, e);
                return !e.Cancel;
            }

            /// <summary>Follows the main form: exceptions the loop catches, a second start, the network.</summary>
            internal void Watch(Form main)
            {
                this.MainForm = main;
                if (this.UnhandledException != null && !global::System.Diagnostics.Debugger.IsAttached)
                    Application.ThreadException += (sender, e) => this.OnUnhandledException(e.Exception);
                main.Load += delegate
                {
                    _context = global::System.Threading.SynchronizationContext.Current;
                    if (this.NetworkAvailabilityChanged != null)
                        global::System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (sender, e)
                            => _context.Post(_ => this.NetworkAvailabilityChanged?.Invoke(this, new NetworkAvailableEventArgs(e.IsAvailable)), null);
                    if (_pipe != null)
                        _ = this.Listen();
                };
            }

            /// <summary>Raises Shutdown; the instance mutex is held until then.</summary>
            internal void OnShutdown()
            {
                this.Shutdown?.Invoke(this, EventArgs.Empty);
                GC.KeepAlive(_instance);
            }

            /// <summary>Raises UnhandledException; <see langword="false"/> when nothing handles it, so it goes on as it would have.</summary>
            internal bool OnUnhandledException(Exception exception)
            {
                if (this.UnhandledException == null || _handling || global::System.Diagnostics.Debugger.IsAttached)
                    return false;
                var e = new UnhandledExceptionEventArgs(true, exception);
                _handling = true;
                try
                {
                    this.UnhandledException(this, e);
                }
                finally
                {
                    _handling = false;
                }
                if (e.ExitApplication)
                    Application.Exit();
                return true;
            }

            /// <summary>Raises StartupNextInstance and brings the main form to the front unless the handler said otherwise.</summary>
            private void OnStartupNextInstance(string[] args)
            {
                var e = new StartupNextInstanceEventArgs(new(args), true);
                this.StartupNextInstance?.Invoke(this, e);
                if (!e.BringToForeground || this.MainForm == null)
                    return;
                if (this.MainForm.WindowState == FormWindowState.Minimized)
                    this.MainForm.WindowState = FormWindowState.Normal;
                this.MainForm.Activate();
            }

            /// <summary>Receives the command lines of later starts.</summary>
            private async global::System.Threading.Tasks.Task Listen()
            {
                for (;;)
                {
                    string[] args = null;
                    try
                    {
                        await _pipe.WaitForConnectionAsync().ConfigureAwait(false);
                        using (var reader = new global::System.IO.BinaryReader(_pipe, global::System.Text.Encoding.UTF8, true))
                        {
                            args = new string[reader.ReadInt32()];
                            for (var i = 0; i < args.Length; ++i)
                                args[i] = reader.ReadString();
                        }
                    }
                    catch (global::System.IO.IOException)
                    {
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                    if (_pipe.IsConnected)
                        _pipe.Disconnect();
                    if (args != null)
                        _context.Post(_ => this.OnStartupNextInstance(args), null);
                }
            }

            /// <summary>Hands the command line to the running instance.</summary>
            private static void Forward(string[] args)
            {
                try
                {
                    using (var client = new global::System.IO.Pipes.NamedPipeClientStream(".", PipeName, global::System.IO.Pipes.PipeDirection.Out, global::System.IO.Pipes.PipeOptions.CurrentUserOnly))
                    {
                        client.Connect(2500);
                        using (var writer = new global::System.IO.BinaryWriter(client, global::System.Text.Encoding.UTF8))
                        {
                            writer.Write(args.Length);
                            foreach (var arg in args)
                                writer.Write(arg);
                        }
                    }
                }
                catch (TimeoutException)
                {
                }
                catch (global::System.IO.IOException)
                {
                }
            }
        }

        /// <summary>The command line of the start; cancel to end the application.</summary>
        internal class StartupEventArgs : global::System.ComponentModel.CancelEventArgs
        {
            public StartupEventArgs(global::System.Collections.ObjectModel.ReadOnlyCollection<string> args) => this.CommandLine = args;

            public global::System.Collections.ObjectModel.ReadOnlyCollection<string> CommandLine { get; }
        }

        /// <summary>The command line of a later start, and whether the running instance comes to the front.</summary>
        internal class StartupNextInstanceEventArgs : EventArgs
        {
            public StartupNextInstanceEventArgs(global::System.Collections.ObjectModel.ReadOnlyCollection<string> args, bool bringToForeground)
            {
                this.CommandLine = args;
                this.BringToForeground = bringToForeground;
            }

            public global::System.Collections.ObjectModel.ReadOnlyCollection<string> CommandLine { get; }

            public bool BringToForeground { get; set; }
        }

        /// <summary>An exception nothing handled, and whether the application ends.</summary>
        internal class UnhandledExceptionEventArgs : global::System.Threading.ThreadExceptionEventArgs
        {
            public UnhandledExceptionEventArgs(bool exitApplication, Exception exception) : base(exception) => this.ExitApplication = exitApplication;

            public bool ExitApplication { get; set; }
        }

        /// <summary>Whether the network is available.</summary>
        internal class NetworkAvailableEventArgs : EventArgs
        {
            public NetworkAvailableEventArgs(bool networkAvailable) => this.IsNetworkAvailable = networkAvailable;

            public bool IsNetworkAvailable { get; }
        }
    }
    """;

  /// <summary>The settings class declaration the settings import replaces with its own; VB generates it in <c>My</c>.</summary>
  private static string SettingsDeclaration(string rootNamespace)
    => "namespace " + (rootNamespace.Length > 0 ? rootNamespace + "." : "") + "My\r\n{\r\n    internal sealed partial class MySettings : global::System.Configuration.ApplicationSettingsBase\r\n    {\r\n    }\r\n}\r\n";

  // ---- The project file -----------------------------------------------------------------------------------

  private void WriteProject(string? program, IReadOnlyList<string> generated, bool framework, bool unsafeCode) {
    this.ConvertIntegerChecks();
    var generatedNames = generated.Select(f => Path.GetRelativePath(_folder, f).Replace('\\', '/')).ToHashSet(StringComparer.OrdinalIgnoreCase);
    foreach (var element in _xml.Descendants().ToList()) {
      var local = element.Name.LocalName;
      if (element.Parent?.Name.LocalName == "PropertyGroup" && VbProperties.Contains(local)) {
        element.Remove();
        continue;
      }
      // Windows found these files whatever their case; the build on other systems needs the exact name.
      if (local is "ApplicationIcon" or "ApplicationManifest" && element.Parent?.Name.LocalName == "PropertyGroup") {
        element.Value = this.ExactCase(element.Value.Trim());
        continue;
      }
      if (local == "StartupObject" && element.Parent?.Name.LocalName == "PropertyGroup") {
        // C# names a type here; "Sub Main" is the one Main the compiler finds itself.
        if (program is not null || framework || element.Value.Trim().Equals("Sub Main", StringComparison.OrdinalIgnoreCase))
          element.Remove();
        continue;
      }
      if (local == "ProjectTypeGuids")
        element.Value = element.Value.Replace(VbProjectType, CsProjectType, StringComparison.OrdinalIgnoreCase);
      if (element.Parent?.Name.LocalName != "ItemGroup")
        continue;
      if (local == "Import") {
        element.Remove();
        continue;
      }
      foreach (var attribute in new[] { "Include", "Update", "Remove" }.Select(a => element.Attribute(a)).OfType<XAttribute>()) {
        var value = attribute.Value;
        if (generatedNames.Contains(value.Replace('\\', '/')) || value.EndsWith("Application.myapp", StringComparison.OrdinalIgnoreCase)) {
          element.Remove();
          break;
        }
        if (value.EndsWith(".vb", StringComparison.OrdinalIgnoreCase))
          attribute.Value = value[..^3] + ".cs";
      }
      foreach (var child in element.Elements().Where(c => c.Name.LocalName is "DependentUpon" or "LastGenOutput"))
        if (child.Value.EndsWith(".vb", StringComparison.OrdinalIgnoreCase))
          child.Value = child.Value[..^3] + ".cs";
      foreach (var child in element.Elements().Where(c => c.Name.LocalName == "Generator" && c.Value.StartsWith("VbMy", StringComparison.OrdinalIgnoreCase)).ToList())
        child.Value = child.Value[4..];
    }
    foreach (var import in _xml.Elements(_ns + "Import").ToList())
      if ((string?)import.Attribute("Project") is { } target && target.Contains("Microsoft.VisualBasic.targets", StringComparison.OrdinalIgnoreCase))
        import.SetAttributeValue("Project", target.Replace("Microsoft.VisualBasic.targets", "Microsoft.CSharp.targets", StringComparison.OrdinalIgnoreCase));
    if (!_sdk) {
      var compile = _xml.Descendants(_ns + "Compile").FirstOrDefault()?.Parent;
      if (compile is not null) {
        if (program is not null)
          compile.Add(new XElement(_ns + "Compile", new XAttribute("Include", Path.GetRelativePath(_folder, program))));
        var settings = Path.Combine("My Project", "Settings.Designer.cs");
        if (File.Exists(Path.Combine(_folder, "My Project", "Settings.settings")) && !compile.Elements(_ns + "Compile").Any(e => Include(e).Equals(settings, StringComparison.OrdinalIgnoreCase)))
          compile.Add(new XElement(_ns + "Compile", new XAttribute("Include", settings)));
      }
    }
    if (unsafeCode && !_xml.Descendants(_ns + "AllowUnsafeBlocks").Any(e => e.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))) {
      _xml.Descendants(_ns + "AllowUnsafeBlocks").Remove();
      var properties = _xml.Elements(_ns + "PropertyGroup").FirstOrDefault(g => g.Attribute("Condition") is null);
      if (properties is null)
        _xml.AddFirst(properties = new XElement(_ns + "PropertyGroup"));
      properties.Add(new XElement(_ns + "AllowUnsafeBlocks", "true"));
      this.Report(_path, 0, "AllowUnsafeBlocks", MigrationOutcome.Adjusted, "Turned on: the LibraryImport generator writes the marshalling of the Declare statements as unsafe code.");
    }
    // An empty group or property set left behind is noise.
    foreach (var group in _xml.Elements().Where(e => e.Name.LocalName is "ItemGroup" or "PropertyGroup" && !e.HasElements).ToList())
      group.Remove();

    var csproj = Path.ChangeExtension(_path, ".csproj");
    _xml.Save(csproj);
    File.Delete(_path);
    this.Report(_path, 0, "Project", MigrationOutcome.Adjusted, $"Converted from Visual Basic to C# as {Path.GetFileName(csproj)}.");
  }

  /// <summary>A project-relative path spelled as the file on disk is, when only its case differs.</summary>
  /// <remarks>
  /// The walk runs even when the file is found: on Windows and macOS any case finds it, which says nothing
  /// about the name a case-sensitive build will look for. An entry spelled exactly as asked wins over one
  /// that only matches without case.
  /// </remarks>
  private string ExactCase(string relative) {
    if (relative.Length == 0)
      return relative;
    var current = _folder;
    var parts = relative.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
    var spelled = new List<string>();
    foreach (var part in parts) {
      var entries = Directory.Exists(current) ? Directory.EnumerateFileSystemEntries(current).Select(Path.GetFileName).ToList() : [];
      var match = entries.FirstOrDefault(n => string.Equals(n, part, StringComparison.Ordinal))
        ?? entries.FirstOrDefault(n => string.Equals(n, part, StringComparison.OrdinalIgnoreCase));
      if (match is null)
        return relative;
      spelled.Add(match);
      current = Path.Combine(current, match);
    }
    return spelled.SequenceEqual(parts, StringComparer.Ordinal) ? relative : string.Join('\\', spelled);
  }

  private static void RenameReferences(string project) {
    if (!File.Exists(project))
      return;
    var text = File.ReadAllText(project);
    if (!text.Contains(".vbproj", StringComparison.OrdinalIgnoreCase))
      return;
    var xml = XElement.Load(project, LoadOptions.PreserveWhitespace);
    var changed = false;
    foreach (var reference in xml.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
      if ((string?)reference.Attribute("Include") is { } include && include.EndsWith(".vbproj", StringComparison.OrdinalIgnoreCase)) {
        reference.SetAttributeValue("Include", include[..^7] + ".csproj");
        changed = true;
      }
    if (changed)
      xml.Save(project);
  }

  private static void RenameInSolution(string solution) {
    if (!solution.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) && !solution.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
      return;
    var text = File.ReadAllText(solution);
    if (!text.Contains(".vbproj", StringComparison.OrdinalIgnoreCase))
      return;
    var converted = text.Replace(".vbproj\"", ".csproj\"", StringComparison.OrdinalIgnoreCase).Replace(VbProjectType, CsProjectType, StringComparison.OrdinalIgnoreCase);
    File.WriteAllText(solution, converted, new UTF8Encoding(text.Length > 0 && File.ReadAllBytes(solution) is [0xEF, 0xBB, 0xBF, ..]));
  }

  private static string Identifier(string name) {
    var safe = new string(name.Select(c => Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_').ToArray());
    return CodeNames.IsValid(safe) ? safe : "_" + safe;
  }
}
