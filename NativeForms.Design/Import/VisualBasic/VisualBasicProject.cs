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
    "MyType", "OptionStrict", "OptionExplicit", "OptionCompare", "OptionInfer", "DefineDebug", "DefineTrace", "RemoveIntegerChecks", "LangVersion",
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

  private VisualBasicProject(string root, string project, MigrationReport report, Dictionary<string, VbLineMap> maps) {
    _maps = maps;
    _root = root;
    _project = project;
    _path = Path.Combine(root, project);
    _folder = Path.GetDirectoryName(_path)!;
    _report = report;
    _xml = XElement.Load(_path, LoadOptions.PreserveWhitespace);
    _ns = _xml.Name.Namespace;
    _sdk = _xml.Attribute("Sdk") is not null;
  }

  /// <summary>
  /// Converts every <c>.vbproj</c> of <paramref name="projects"/> in the staged folder and returns the list with their
  /// <c>.csproj</c> paths; solutions and project references in the stage follow the new names.
  /// </summary>
  /// <param name="maps">Receives, by full <c>.cs</c> path, which Visual Basic line each converted line came from.</param>
  internal static List<string> ConvertAll(string root, IReadOnlyList<string> projects, MigrationReport report, CancellationToken token, Dictionary<string, VbLineMap>? maps = null) {
    maps ??= new(ProjectImporter.Paths);
    var vb = projects.Where(IsVisualBasic).ToList();
    if (vb.Count == 0)
      return [.. projects];
    var sources = projects.Where(p => !IsVisualBasic(p)).ToList();
    foreach (var project in vb) {
      token.ThrowIfCancellationRequested();
      new VisualBasicProject(root, project, report, maps).Convert(sources, token);
    }
    var renamed = projects.Select(p => IsVisualBasic(p) ? Path.ChangeExtension(p, ".csproj") : p).ToList();
    foreach (var project in renamed)
      RenameReferences(Path.Combine(root, project));
    foreach (var solution in Directory.EnumerateFiles(root, "*.sln*", SearchOption.TopDirectoryOnly))
      RenameInSolution(solution);
    return renamed;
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
    var framework = this.ApplicationFramework(myApp, rootNamespace);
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

    var repaired = VbSemanticRepair.Repair(output, this.References(otherProjects), _report, _root, token);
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
    foreach (var reference in this.Items("ProjectReference").Select(Include).Where(i => i.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))) {
      var path = ProjectImporter.Resolve(_folder, reference);
      var relative = Path.GetRelativePath(_root, path);
      if (!otherProjects.Contains(relative, ProjectImporter.Paths) || !File.Exists(path))
        continue;
      try {
        var xml = XElement.Load(path);
        var folder = Path.GetDirectoryName(path)!;
        var compile = xml.Descendants().Where(e => e.Name.LocalName == "Compile").Select(Include).Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList();
        var files = xml.Attribute("Sdk") is null && compile.Count > 0 ? compile.Select(p => ProjectImporter.Resolve(folder, p)) : Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
          .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        sources.AddRange(files.Where(File.Exists).Select(File.ReadAllText));
      } catch (System.Xml.XmlException) {
      }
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

  private sealed record Framework(string? MainForm, string? SplashScreen, bool SingleInstance, int ShutdownMode, bool VisualStyles, bool SaveSettings);

  /// <summary>The VB application framework settings, when the project uses it (<c>Sub Main</c> or <c>My.MyApplication</c> starts it).</summary>
  private Framework? ApplicationFramework(string myApp, string rootNamespace) {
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
    string? Strip(string? type) => type is not null && rootNamespace.Length > 0 && type.StartsWith(rootNamespace + ".", StringComparison.OrdinalIgnoreCase) ? type[(rootNamespace.Length + 1)..] : type;
    return new(Strip(Text("MainForm")), Strip(Text("SplashScreen")), Text("SingleInstance")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true,
      int.TryParse(Text("ShutdownMode"), out var mode) ? mode : 0, Text("EnableVisualStyles")?.Equals("false", StringComparison.OrdinalIgnoreCase) != true,
      Text("SaveMySettingsOnExit")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true);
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
      var relative = rootNamespace.Length > 0 && startup.StartsWith(rootNamespace + ".", StringComparison.OrdinalIgnoreCase) ? startup[(rootNamespace.Length + 1)..] : startup;
      var type = model.ResolveDotted(relative.Split('.'), null, null, rootNamespace);
      if (type is null || !type.IsForm)
        return null;
      formName = relative;
    } else
      return null;
    if (formName is null) {
      this.Report(_path, 0, "Startup form", MigrationOutcome.NeedsAttention, "The application framework names no startup form. Write the Main method of Program.cs.");
      return null;
    }

    var form = model.ResolveDotted(formName.Split('.'), null, null, rootNamespace);
    if (form is null) {
      this.Report(_path, 0, "Startup form", MigrationOutcome.NeedsAttention, $"The startup form '{formName}' is not part of the project.");
      return null;
    }
    var formType = "global::" + form.FullName;
    var instance = form.UsesDefaultInstance ? formType + ".Default" : "new " + formType + "()";
    var w = new CSharpWriter();
    w.Line("using System;");
    if (framework?.SingleInstance == true)
      w.Line("using System.Threading;");
    w.Line("using System.Windows.Forms;");
    w.BlankLine();
    if (rootNamespace.Length > 0)
      w.Open("namespace " + rootNamespace);
    w.Line("/// <summary>The entry point that the Visual Basic application framework provided.</summary>");
    w.Open("internal static class Program");
    w.Line("[STAThread]");
    w.Open("private static void Main()");
    if (framework?.SingleInstance == true) {
      w.Line("using var instance = new Mutex(true, " + CSharpWriter.String(rootNamespace.Length > 0 ? rootNamespace : form.Name) + " + \".SingleInstance\", out var first);");
      w.Open("if (!first)");
      w.Line("return;");
      w.Close();
    }
    if (framework?.VisualStyles != false)
      w.Line("Application.EnableVisualStyles();");
    w.Line("Application.SetCompatibleTextRenderingDefault(false);");
    if (framework?.SplashScreen is { } splashName && model.ResolveDotted(splashName.Split('.'), null, null, rootNamespace) is { } splash) {
      w.Line("var splash = new global::" + splash.FullName + "();");
      w.Line("splash.Show();");
      w.Line("Application.DoEvents();");
      w.Line("var main = " + instance + ";");
      w.Line("main.Shown += delegate { splash.Close(); };");
      w.Line("Application.Run(main);");
      this.Report(_path, 0, "Splash screen", MigrationOutcome.Adjusted, $"Program.cs shows {splash.Name} until the main form is shown; the minimum display time of the application framework is not kept.");
    } else
      w.Line("Application.Run(" + instance + ");");
    if (framework?.SaveSettings == true && File.Exists(Path.Combine(_folder, "My Project", "Settings.settings")))
      w.Line(model.SettingsClass + ".Default.Save();");
    w.Close();
    w.Close();
    if (rootNamespace.Length > 0)
      w.Close();

    if (framework is not null) {
      this.Report(_path, 0, "Application framework", MigrationOutcome.Adjusted, "Program.cs starts " + form.Name + " as the Visual Basic application framework did.");
      if (framework.ShutdownMode != 0)
        this.Report(_path, 0, "ShutdownMode", MigrationOutcome.NeedsAttention, "The application now ends when the main form closes, not when the last form closes.");
      if (framework.SingleInstance)
        this.Report(_path, 0, "SingleInstance", MigrationOutcome.Adjusted, "A second start of the application ends at once; StartupNextInstance is not raised.");
      foreach (var type in model.Types.Values.Where(t => t.Name.Equals("MyApplication", StringComparison.OrdinalIgnoreCase)))
        foreach (var (file, declaration) in type.Parts)
          if (declaration is VbTypeBlock { Members.Count: > 0 })
            _report.Add(new(file.Path, file.Tree.LineOf(declaration), "MyApplication", MigrationOutcome.NeedsAttention,
              "Application framework events (Startup, Shutdown, UnhandledException) are not raised. Call the handlers from Program.cs."));
    } else
      this.Report(_path, 0, "StartupObject", MigrationOutcome.Adjusted, "Program.cs starts " + form.Name + "; Visual Basic generated this entry point.");
    return w.ToString();
  }

  /// <summary>The settings class declaration the settings import replaces with its own; VB generates it in <c>My</c>.</summary>
  private static string SettingsDeclaration(string rootNamespace)
    => "namespace " + (rootNamespace.Length > 0 ? rootNamespace + "." : "") + "My\r\n{\r\n    internal sealed partial class MySettings : global::System.Configuration.ApplicationSettingsBase\r\n    {\r\n    }\r\n}\r\n";

  // ---- The project file -----------------------------------------------------------------------------------

  private void WriteProject(string? program, IReadOnlyList<string> generated, bool framework, bool unsafeCode) {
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
        if (program is not null || framework)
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
