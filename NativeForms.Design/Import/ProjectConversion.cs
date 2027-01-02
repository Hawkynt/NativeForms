using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>What the import does with a reference to a project: report it, and remove it when the converted project could not build with it.</summary>
internal sealed record ReferenceDecision(MigrationOutcome Outcome, string Detail, bool Remove);

/// <summary>One staged project. Keep the job's relative paths in the report, never a temporary name.</summary>
internal sealed partial class ProjectConversion {
  private const string Marker = "NativeFormsImported";
  private readonly string _root;
  private readonly string _project;
  private readonly string _path;
  private readonly string _folder;
  private readonly MigrationReport _report;
  private readonly XElement _xml;
  private readonly XElement _properties = new("PropertyGroup");
  private readonly XElement _items = new("ItemGroup");
  private readonly string? _packageVersion;
  private readonly ImportSolution? _solution;
  private readonly WinFormsMappingSources _mappings;
  private bool _usesCompat;
  private bool _usesCharting;
  private readonly List<WinFormsPort> _ports = [];
  private IReadOnlyList<string>? _frameworkPackages;
  private bool _netFramework;
  private bool _formsUsing;

  internal ProjectConversion(string root, string project, MigrationReport report, string? packageVersion = null, ImportSolution? solution = null,
      WinFormsMappingSources? mappings = null) {
    _solution = solution;
    _packageVersion = packageVersion;
    _mappings = mappings ?? new();
    _root = root;
    _project = project;
    _report = report;
    _path = Path.Combine(root, project);
    _folder = Path.GetDirectoryName(_path)!;
    _xml = XElement.Load(_path, LoadOptions.SetLineInfo);
    if (VisualStudioProject.Is(_xml))
      _xml = VisualStudioProject.ToMsBuild(_xml, root, _folder, project, report);
  }

  /// <summary>The folder of the original project, to find what its references and imports point at. Defaults to the staged folder.</summary>
  internal string? Source { get; init; }

  /// <summary>What to do with a project reference, by the full original path of the referenced project.</summary>
  internal IReadOnlyDictionary<string, ReferenceDecision>? References { get; init; }

  internal static bool IsImported(string path, int codePage) => SourceEncoding.LoadXml(path, codePage).Descendants(Marker).Any(x => x.Value == "true");

  internal void Convert(List<string> forms, CancellationToken token) {
    if (_xml.Name.LocalName != "Project")
      throw new InvalidDataException($"'{_project}' is not an MSBuild project.");
    if (_xml.Descendants(Marker).Any(x => x.Value == "true"))
      return;

    var legacy = _xml.Attribute("Sdk") is null;
    // Legacy MSBuild elements live in a default XML namespace. Extension payloads may use other ones.
    var ns = _xml.Name.Namespace;
    if (ns != XNamespace.None) {
      foreach (var e in _xml.DescendantsAndSelf().Where(e => e.Name.Namespace == ns))
        e.Name = e.Name.LocalName;
      _xml.DescendantsAndSelf().Attributes().Where(a => a.IsNamespaceDeclaration && a.Value == ns.NamespaceName).Remove();
    }

    _netFramework = TargetsNetFramework(_xml, legacy);
    _formsUsing = ImportsForms(_xml);
    var winForms = _xml.Descendants("UseWindowsForms").Any(IsTrue) || _xml.Descendants("Reference").Any(e => Include(e).Split(',')[0] == "System.Windows.Forms")
      || _xml.Descendants("ProjectReference").Any(e => Path.GetFileNameWithoutExtension(Include(e).Replace('\\', '/')).Equals("System.Windows.Forms", StringComparison.OrdinalIgnoreCase));
    var executable = _xml.Descendants("OutputType").Any(e => e.Value.ToLowerInvariant() is "exe" or "winexe");
    var usesToolkit = winForms || executable || _xml.Descendants("Compile").Any(c => c.Element("SubType")?.Value is "Form" or "UserControl");
    // Files of the folder the project does not build are another project's or left over: they stay as they are.
    var present = Files(_folder, token).ToArray();
    var own = new ProjectItems(_folder, _xml, present);
    // Read before a single-file form is split: its new designer file is in no item list.
    var orphaned = present.Where(f => own.Takes(f) && this.IsOfUncompiledForm(own, f)).ToArray();
    var files = present.Where(own.Takes).Except(orphaned).ToArray();
    if (!winForms && this.UsesFormsWithoutProperty(files))
      winForms = usesToolkit = true;
    if (!winForms && (files.Any(IsView) ? this.ConvertViews(files, forms, token) : this.XamlDialectOf() == XamlDialect.Wpf && this.KeepWpf(files)))
      return;
    _xml.SetAttributeValue("Sdk", "Microsoft.NET.Sdk");
    _xml.Attribute("ToolsVersion")?.Remove();
    _xml.Attribute("DefaultTargets")?.Remove();
    this.Change(_xml, "Project", "Use Microsoft.NET.Sdk and target net10.0.");
    _properties.Add(new XElement("TargetFramework", "net10.0"), new XElement(Marker, "true"));
    var assemblyInfo = files.Where(f => Path.GetFileName(f).Equals("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase)).ToList();
    if (assemblyInfo.Count > 0) {
      _properties.Add(new XElement("GenerateAssemblyInfo", "false"));
      this.Change(_xml, "AssemblyInfo", "Keep the existing assembly attributes.");
    }
    // AssemblyVersion("1.0.*"), the default of Visual Studio .NET and 2005, builds only without deterministic output.
    if (!_xml.Descendants("Deterministic").Any() && assemblyInfo.Any(f => WildcardVersion().IsMatch(File.ReadAllText(f)))) {
      _properties.Add(new XElement("Deterministic", "false"));
      this.Change(_xml, "AssemblyVersion", "Build without deterministic output, which a wildcard AssemblyVersion needs.");
    }
    foreach (var group in _xml.Descendants("PropertyGroup").ToList()) {
      foreach (var p in group.Elements().ToList()) {
        if (p.Name.LocalName.Equals("UseWPF", StringComparison.OrdinalIgnoreCase)) {
          this.DropWpf(p, files);
          continue;
        }
        switch (p.Name.LocalName) {
          case "TargetFramework":
          case "TargetFrameworks":
          case "TargetFrameworkVersion":
          case "TargetFrameworkProfile":
          case "UseWindowsForms":
          case "ImportWindowsDesktopTargets":
          case "EnableWindowsTargeting":
          case "GenerateAssemblyInfo" when _properties.Element("GenerateAssemblyInfo") is not null:
          case "LangVersion" when legacy:
            this.Remove(p, "Replaced by the SDK project defaults or target framework.");
            break;
          case var name when IsAnalysisSetting(name):
            this.Change(p, name, AnalysisCarriedOver, MigrationOutcome.Mapped);
            break;
        }
      }
    }

    foreach (var import in _xml.Descendants("Import").ToList()) {
      var project = (string?)import.Attribute("Project") ?? "";
      var name = Path.GetFileName(project.Replace('\\', '/'));
      if (name is "Microsoft.CSharp.targets" or "Microsoft.Common.props" or "Microsoft.Common.targets")
        this.Remove(import, "Microsoft.NET.Sdk supplies the standard build imports.");
      else if (import.Attribute("Condition") is null && project.Length > 0 && !project.Contains("$(", StringComparison.Ordinal)
          && !File.Exists(ProjectImporter.Resolve(this.Source ?? _folder, project))) {
        this.Change(import, project, "The imported file does not exist. Removed so the project builds; restore it if the build needs it.", MigrationOutcome.NeedsAttention);
        import.Remove();
      } else
        this.Review(import, project, "Custom import kept. Check its location and compatibility before building.");
    }

    foreach (var target in _xml.Descendants("Target"))
      this.Review(target, (string?)target.Attribute("Name") ?? "Target", "Custom build target kept. Review its tasks before building.");
    this.ConvertBuildEvents();

    foreach (var analyzer in _xml.Descendants().Where(e => e.Name.LocalName == "Analyzer"
        || e.Name.LocalName == "PackageReference" && Include(e).Contains("Analyzer", StringComparison.OrdinalIgnoreCase)).ToList())
      this.Change(analyzer, Include(analyzer), AnalysisCarriedOver, MigrationOutcome.Mapped);

    this.ConvertPackages();
    this.ConvertUnrestorablePackages(files, winForms);
    this.MatchItemCasing();
    if (winForms)
      files = this.SplitSingleFileForms(files, token);
    this.ConvertItems(legacy, files);
    this.KeepOutOtherResources(own, present, orphaned);
    files = this.ConvertSettingsClasses(this.ConvertSettings(files));
    if (winForms) {
      files = this.ConvertResources(files, token);
      this.ConvertWinForms(files, forms, token);
    }
    _usesCompat |= files.Any(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && WinFormsConverter.ComparesLateBound(File.ReadAllText(f)));
    if (usesToolkit) {
      this.AddToolkitPackage("Hawkynt.NativeForms");
      if (executable) {
        this.AddToolkitPackage("Hawkynt.NativeForms.Backends.Windows");
        this.AddToolkitPackage("Hawkynt.NativeForms.Backends.Gtk");
        this.AddToolkitPackage("Hawkynt.NativeForms.Backends.MacOS");
        this.AddManifest();
      }
      if (_usesCharting) {
        foreach (var chart in _xml.Descendants().Concat(_items.Elements()).Where(e => e.Name.LocalName is "PackageReference" or "Reference"
                     && Include(e).Split(',')[0].Trim() is "System.Windows.Forms.DataVisualization" or "HIC.System.Windows.Forms.DataVisualization").ToList())
          this.Remove(chart, "Replaced by the NativeForms charting package.");
        this.AddToolkitPackage(WinFormsMapping.ChartingPackage);
      }
    }
    if (_frameworkPackages is not null) {
      foreach (var reference in _xml.Descendants().Concat(_items.Elements()).Where(e => e.Name.LocalName is "PackageReference" or "Reference"
                   && Include(e).Split(',')[0].Trim().Equals(FrameworkControls.SourcePackage, StringComparison.OrdinalIgnoreCase)).ToList())
        this.Swap(reference, "Replaced by the NativeForms chart and diagram packages. Its extension methods for WinForms controls have no counterpart; where the code calls one, the call is listed.");
      foreach (var package in _frameworkPackages)
        this.AddToolkitPackage(package);
    }
    foreach (var port in _ports)
      this.AddToolkitPackage(port.Package);
    // Only a project whose converted code uses a compatibility member needs the package; a class library without forms can.
    if (_usesCompat)
      this.AddToolkitPackage(WinFormsMapping.CompatPackage);

    _xml.Elements().Where(e => e.Name.LocalName is "PropertyGroup" or "ItemGroup" && !e.HasElements && !e.Nodes().Any()).Remove();
    _xml.AddFirst(_properties);
    if (_items.HasElements)
      _xml.Add(_items);
    _xml.Save(_path);
  }

  /// <summary>
  /// Whether an SDK project builds on WinForms without <c>UseWindowsForms</c> (#1097): it references the desktop
  /// framework's WinForms part, or uses the desktop SDK, that framework or neither and has sources in or using
  /// <c>System.Windows.Forms</c>, as dotnet/winforms-datavisualization does. WPF projects and views are not WinForms.
  /// </summary>
  private bool UsesFormsWithoutProperty(IReadOnlyList<string> files) {
    if (_xml.Descendants("FrameworkReference").Any(r => Include(r).Equals("Microsoft.WindowsDesktop.App.WindowsForms", StringComparison.OrdinalIgnoreCase)))
      return true;
    return !_xml.Descendants("UseWPF").Any(IsTrue) && !files.Any(IsView)
      && files.Any(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && FormsSource().IsMatch(File.ReadAllText(f)));
  }

  [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(?:(?:global\s+)?using\s+(?:static\s+|\w+\s*=\s*)?|namespace\s+)(?:global::)?System\.Windows\.Forms\b",
    System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
  private static partial System.Text.RegularExpressions.Regex FormsSource();

  [System.Text.RegularExpressions.GeneratedRegex(@"AssemblyVersion(Attribute)?\s*\(\s*""[^""]*\*")]
  private static partial System.Text.RegularExpressions.Regex WildcardVersion();

  /// <summary>
  /// Whether the project ran on .NET Framework: a project without an SDK always did; an SDK project when
  /// its first target framework, the one Visual Studio designs against, is <c>net20</c> to <c>net481</c>.
  /// </summary>
  private static bool TargetsNetFramework(XElement xml, bool legacy) {
    if (legacy)
      return true;

    var frameworks = xml.Descendants().FirstOrDefault(e => e.Name.LocalName is "TargetFramework" or "TargetFrameworks")?.Value;
    var first = frameworks?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
    return first.Length is >= 5 and <= 6 && first.StartsWith("net", StringComparison.OrdinalIgnoreCase) && first.Skip(3).All(char.IsAsciiDigit);
  }

  /// <summary>
  /// Whether a project file imports <c>System.Windows.Forms</c> into every source: a WinForms project with
  /// <c>ImplicitUsings</c>, or one with a <c>Using</c> item for it, unless a later item removes it.
  /// </summary>
  internal static bool ImportsForms(XElement xml) {
    var imports = On("UseWindowsForms") && On("ImplicitUsings");
    foreach (var item in xml.Descendants().Where(e => e.Name.LocalName == "Using"))
      if (Namespaces(item, "Remove").Contains(FormsNamespace, StringComparer.Ordinal))
        imports = false;
      else if (Namespaces(item, "Include").Contains(FormsNamespace, StringComparer.Ordinal) && item.Attribute("Alias") is null && item.Attribute("Static") is null)
        imports = true;
    return imports;

    bool On(string property) => xml.Descendants().Any(e => e.Name.LocalName == property && e.Value.Trim().ToLowerInvariant() is "enable" or "true");
  }

  /// <summary>
  /// The constants the converted project is compiled with: those its file defines in any configuration, and the SDK's
  /// for .NET 10. Without <c>DEBUG</c>, as in the Release build that is shipped.
  /// </summary>
  internal static IReadOnlyCollection<string> Symbols(XElement xml) {
    var symbols = xml.Descendants().Where(e => e.Name.LocalName == "DefineConstants")
      .SelectMany(e => e.Value.Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      .Select(s => s.EndsWith("=True", StringComparison.OrdinalIgnoreCase) || s.EndsWith("=1", StringComparison.Ordinal) ? s[..s.IndexOf('=', StringComparison.Ordinal)] : s)
      .Where(SyntaxFacts.IsValidIdentifier).ToHashSet(StringComparer.Ordinal);
    symbols.Remove("DEBUG");
    symbols.UnionWith(SdkSymbols);
    return symbols;
  }

  internal static readonly string[] SdkSymbols = [
    "TRACE", "NET", "NETCOREAPP", "NET10_0", .. Enumerable.Range(5, 6).Select(v => $"NET{v}_0_OR_GREATER"),
    "NETCOREAPP1_0_OR_GREATER", "NETCOREAPP1_1_OR_GREATER", "NETCOREAPP2_0_OR_GREATER", "NETCOREAPP2_1_OR_GREATER",
    "NETCOREAPP2_2_OR_GREATER", "NETCOREAPP3_0_OR_GREATER", "NETCOREAPP3_1_OR_GREATER",
  ];

  private const string FormsNamespace = "System.Windows.Forms";

  private static string[] Namespaces(XElement item, string attribute)
    => ((string?)item.Attribute(attribute))?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

  /// <summary>Takes the namespaces the converted sources import themselves out of the project file's <c>Using</c> items.</summary>
  private void ConvertUsings() {
    foreach (var item in _xml.Descendants("Using").Where(u => u.Attribute("Alias") is null && u.Attribute("Static") is null).ToList()) {
      var names = Namespaces(item, "Include");
      var kept = names.Where(n => n is not (FormsNamespace or "System.Drawing")).ToArray();
      if (kept.Length == names.Length)
        continue;
      if (kept.Length == 0) {
        this.Remove(item, "Each converted file imports the NativeForms namespaces it uses.");
        continue;
      }
      item.SetAttributeValue("Include", string.Join(';', kept));
      this.Change(item, "Using", "Each converted file imports the NativeForms namespaces it uses.");
    }
  }

  /// <summary>
  /// Leaves a WPF project without views as it is, which still builds on Windows, and reports it with the files that use WPF (#1253);
  /// <see langword="false"/> when none does.
  /// </summary>
  private bool KeepWpf(IReadOnlyList<string> files) {
    // A dictionary of resources and the application have their entry already.
    var reported = _report.Items.Select(static i => i.File).ToHashSet(ProjectImporter.Paths);
    var parts = this.WpfParts(files, "WPF code kept as it is: the import converts views written in XAML.", "WPF markup kept as it is.", inFull: true);
    if (parts.Count == 0)
      return false;

    var says = _xml.Descendants().FirstOrDefault(static e => e.Name.LocalName.Equals("UseWPF", StringComparison.OrdinalIgnoreCase) || e.Name.LocalName == "Reference" && Include(e).Split(',')[0] == "PresentationFramework") ?? _xml;
    this.Review(says, says.Name.LocalName, $"The project has no WPF view: no XAML file with a window, page, user control, panel or control as its root. It was left as it was; the files that use WPF are listed ({(parts.Count == 1 ? "1 file" : FormattableString.Invariant($"{parts.Count} files"))}).");
    foreach (var part in parts.Where(p => !reported.Contains(p.File)))
      _report.Add(part);
    return true;
  }

  // UseWPF needs a Windows target framework (NETSDK1136 on net10.0), so a WinForms project loses it. Its WPF
  // markup and code stay as they are, each reported: WPF import is a milestone of its own (#491).
  private void DropWpf(XElement property, IReadOnlyList<string> files) {
    var parts = this.WpfParts(files, "WPF code kept as it is. NativeForms does not convert the WPF part of a WinForms project yet (#491).",
      "WPF markup kept as it is. NativeForms does not convert the WPF part of a WinForms project yet (#491).");
    if (parts.Count == 0)
      this.Remove(property, "No WPF content. Removed: it needs a Windows target framework.");
    else {
      this.Change(property, property.Name.LocalName, FormattableString.Invariant(
        $"Removed: it needs a Windows target framework. {parts.Count} files with WPF content are kept as they are and listed; WPF import is a milestone of its own (#491)."),
        MigrationOutcome.NeedsAttention);
      property.Remove();
      foreach (var part in parts)
        _report.Add(part);
    }
  }

  /// <summary>The files with WPF markup or code, each with its first line of it.</summary>
  /// <param name="files">The files of the project.</param>
  /// <param name="code">What the report says of a source.</param>
  /// <param name="markup">What it says of a XAML file.</param>
  /// <param name="inFull">Whether a type of WPF named with its namespace counts too, and not only a using.</param>
  private List<MigrationItem> WpfParts(IReadOnlyList<string> files, string code, string markup, bool inFull = false) {
    var parts = new List<MigrationItem>();
    foreach (var file in files) {
      var relative = Path.GetRelativePath(_root, file);
      if (file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
        parts.Add(new(relative, 0, "XAML", MigrationOutcome.NeedsAttention, markup));
      else if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) {
        var line = 0;
        foreach (var text in File.ReadLines(file)) {
          ++line;
          if (WpfUsing().Match(text) is { Success: true } match || inFull && (match = WpfName().Match(text)).Success) {
            parts.Add(new(relative, line, match.Groups["ns"].Value, MigrationOutcome.NeedsAttention, code));
            break;
          }
        }
      }
    }

    return parts;
  }

  /// <summary>A type of WPF with its namespace, outside a line that is a comment.</summary>
  [System.Text.RegularExpressions.GeneratedRegex(@"^(?!\s*(?://|/?\*)).*?\b(?<ns>System\.Windows\.(?!Forms\b)\w+(?:\.\w+)*)", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
  private static partial System.Text.RegularExpressions.Regex WpfName();

  [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(?:global\s+)?using\s+(?:static\s+)?(?<ns>System\.Windows(?:\.(?:Controls|Data|Documents|Input|Interop|Markup|Media|Navigation|Shapes|Threading)[\w.]*)?)\s*;",
    System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
  private static partial System.Text.RegularExpressions.Regex WpfUsing();

  private bool ExplicitSources => _properties.Elements("EnableDefaultCompileItems").Concat(_xml.Descendants("EnableDefaultCompileItems"))
    .Any(e => e.Value.Equals("false", StringComparison.OrdinalIgnoreCase))
    || _xml.Descendants("EnableDefaultItems").Any(e => e.Value.Equals("false", StringComparison.OrdinalIgnoreCase));

  private void WriteSource(string path, string code) {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
    using (var writer = new StreamWriter(stream))
      writer.Write(code);
    if (this.ExplicitSources)
      _items.Add(new XElement("Compile", new XAttribute("Include", Path.GetRelativePath(_folder, path))));
  }

  private void ExcludeSource(string path) {
    var file = Path.GetRelativePath(_folder, path);
    _items.Add(new XElement("Compile", new XAttribute("Remove", file)));
    this.Change(_xml, file, "Kept as original source outside compilation.");
  }

  private string RootNamespace {
    get {
      var value = _xml.Descendants("RootNamespace").FirstOrDefault()?.Value;
      if (!string.IsNullOrEmpty(value) && value.Split('.').All(CodeNames.IsValid))
        return value;
      var name = Path.GetFileNameWithoutExtension(_project);
      return string.Join('.', name.Split('.').Select(Identifier));
    }
  }

  private static string Identifier(string name) {
    var safe = new string(name.Select(c => Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_').ToArray());
    return CodeNames.IsValid(safe) ? safe : "_" + safe;
  }

  internal static IEnumerable<string> Files(string folder, CancellationToken token) {
    foreach (var path in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal)) {
      token.ThrowIfCancellationRequested();
      yield return path;
    }
    foreach (var child in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
      if (!Directory.EnumerateFiles(child, "*.csproj").Any())
        foreach (var file in Files(child, token))
          yield return file;
  }

  private void ConvertPackages() {
    var config = Path.Combine(_folder, "packages.config");
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (File.Exists(config))
      foreach (var p in XElement.Load(config).Elements("package")) {
        var id = (string?)p.Attribute("id");
        var version = (string?)p.Attribute("version");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(version))
          throw new InvalidDataException($"Invalid package entry in '{Path.GetRelativePath(_root, config)}'.");
        names.Add(id);
        this.AddPackage(id, version, (bool?)p.Attribute("developmentDependency") == true);
      }

    foreach (var reference in _xml.Descendants("Reference").ToList()) {
      var name = Include(reference).Split(',')[0].Trim();
      if (names.Contains(name) || name is "mscorlib" or "System" or "System.Core" or "System.Xml" or "System.Data"
          or "System.Xml.Linq" or "System.Drawing" or "System.Windows.Forms" or "System.Deployment" or "Microsoft.CSharp"
          or "System.Net.Http" or "System.Data.DataSetExtensions" or "System.Configuration" or "System.Runtime.Serialization")
        this.Remove(reference, "Replaced by an SDK, NativeForms or package reference.");
      else
        this.Review(reference, name, "Assembly reference kept. Check the target framework and HintPath.");
    }

    this.ConvertUsings();
    foreach (var reference in _xml.Descendants("FrameworkReference").Where(r => Include(r).StartsWith("Microsoft.WindowsDesktop.App", StringComparison.Ordinal)).ToList())
      this.Remove(reference, "NativeForms supplies the user interface.");
    foreach (var reference in _xml.Descendants("ProjectReference").ToList()) {
      var include = Include(reference);
      if (include.Contains("$(", StringComparison.Ordinal) || this.References?.GetValueOrDefault(ProjectImporter.Resolve(this.Source ?? _folder, include)) is not { } decision) {
        this.Change(reference, include, "Project reference kept.", MigrationOutcome.Mapped);
        continue;
      }
      this.Change(reference, include, decision.Detail, decision.Outcome);
      if (decision.Remove)
        reference.Remove();
    }
  }

  /// <summary>The toolkit's packages and their versions; those this importer was built with.</summary>
  internal ToolkitPackages Toolkit { get; init; } = ToolkitPackages.Current;

  /// <summary>The version of a toolkit package: the requested one, else that of the set. Reports a package nuget.org does not have yet.</summary>
  private string ToolkitVersion(string name) {
    if (_packageVersion is not null)
      return _packageVersion;

    var (version, unreleased) = this.Toolkit.Find(name);
    if (unreleased)
      this.Review(_xml, name, $"The package is not on nuget.org yet: version {version} cannot be restored from there. Pack it from a NativeForms checkout into a local feed, or import with a released designer.");
    return version;
  }

  /// <summary>References a toolkit package, unless the project does already.</summary>
  private void AddToolkitPackage(string name) {
    if (!this.HasPackage(name))
      this.AddPackage(name, this.ToolkitVersion(name));
  }

  private bool HasPackage(string package)
    => _xml.Descendants("PackageReference").Concat(_items.Elements("PackageReference")).Any(e => Include(e).Equals(package, StringComparison.OrdinalIgnoreCase));

  private void AddPackage(string name, string version, bool development = false) {
    if (this.HasPackage(name))
      return;

    var package = new XElement("PackageReference", new XAttribute("Include", name), new XAttribute("Version", version));
    if (development)
      package.SetAttributeValue("PrivateAssets", "all");
    _items.Add(package);
    this.Change(_xml, name, "Added PackageReference " + version + ".");
  }

  private void ConvertItems(bool legacy, IReadOnlyList<string> files) {
    // Explicit Compile lists can exclude scratch code or have conditions, links or metadata.
    // Keep that intent, even for files which the SDK would pick up by convention.
    foreach (var kind in new[] { "Compile", "EmbeddedResource", "None" }) {
      var property = "EnableDefault" + kind + "Items";
      if (legacy && _xml.Descendants(kind).Any(e => e.Attribute("Include") is not null) && !_xml.Descendants(property).Any())
        _properties.Add(new XElement(property, "false"));
    }

    foreach (var file in files) {
      var designer = file.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase);
      if (!designer && !file.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
        continue;

      var stem = designer ? file[..^".Designer.cs".Length]
        : Path.Combine(Path.GetDirectoryName(file)!, ResxCultureSet.Split(Path.GetFileName(file)).BaseName);
      if (this.OnDisk(stem + ".cs") is not { } code)
        continue;

      var kind = designer ? "Compile" : "EmbeddedResource";
      var item = _xml.Descendants(kind).FirstOrDefault(e =>
        ((string?)e.Attribute("Include") ?? (string?)e.Attribute("Update")) is { } path && !path.Contains('*') &&
        ProjectImporter.Paths.Equals(ProjectImporter.Resolve(_folder, path), file));
      if (item is null) {
        if (_properties.Element("EnableDefault" + kind + "Items") is not null)
          continue;
        item = new XElement(kind, new XAttribute("Update", Path.GetRelativePath(_folder, file)));
        _items.Add(item);
      }
      if (item.Element("DependentUpon") is not null)
        continue;
      var parent = Path.GetFileName(code);
      item.Add(new XElement("DependentUpon", parent));
      this.Change(item, Path.GetFileName(file), "Nested under " + parent + ".");
    }
  }

  /// <summary>
  /// The SDK embeds every <c>.resx</c> of the folder by default. One a project with its own item list does not
  /// name is not embedded, and the resources of a form that is not compiled leave the build with the form: the
  /// standard resource build cannot read what the .NET Framework designer serialized into them.
  /// </summary>
  private void KeepOutOtherResources(ProjectItems own, IReadOnlyList<string> present, IReadOnlyList<string> orphaned) {
    if (own.HasExplicitSources && present.Any(f => f.EndsWith(".resx", StringComparison.OrdinalIgnoreCase) && !own.Takes(f))) {
      const string property = "EnableDefaultEmbeddedResourceItems";
      if (!_properties.Elements(property).Concat(_xml.Descendants(property)).Concat(_xml.Descendants("EnableDefaultItems")).Any())
        _properties.Add(new XElement(property, "false"));
    }

    foreach (var file in orphaned) {
      var relative = Path.GetRelativePath(_folder, file);
      _items.Add(new XElement("EmbeddedResource", new XAttribute("Remove", relative)));
      this.Change(_xml, relative, "The project does not compile the form of these resources. Kept outside the build.");
    }
  }

  /// <summary>Whether the file is the <c>.resx</c> of a form whose designer file the project leaves out.</summary>
  private bool IsOfUncompiledForm(ProjectItems own, string resx) {
    if (!resx.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
      return false;
    var stem = Path.Combine(Path.GetDirectoryName(resx)!, ResxCultureSet.Split(Path.GetFileName(resx)).BaseName);
    return this.OnDisk(stem + ".Designer.cs") is { } designer && !own.Takes(designer)
      && File.ReadAllText(designer).Contains("InitializeComponent", StringComparison.Ordinal);
  }

  private readonly Dictionary<string, string[]> _listings = new(StringComparer.Ordinal);

  /// <summary>
  /// The file as the file system spells it: each part of the path matched exactly, else by case alone when
  /// exactly one entry matches. Null when there is no such file. A project written on Windows can name a file
  /// in another case; a case-sensitive file system does not find it.
  /// </summary>
  internal string? OnDisk(string path) {
    var full = Path.GetFullPath(path);
    var current = Path.GetPathRoot(full)!;
    foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)) {
      // The conversion writes files as it goes: list a folder again before giving up on it.
      var match = Match(_listings.GetValueOrDefault(current) ?? List(current), part) ?? Match(List(current), part);
      if (match is null)
        return null;
      current = Path.Combine(current, match);
    }
    return File.Exists(current) ? current : null;

    string[] List(string folder)
      => _listings[folder] = Directory.Exists(folder) ? Directory.EnumerateFileSystemEntries(folder).Select(e => Path.GetFileName(e)).ToArray() : [];

    static string? Match(string[] names, string part) {
      if (Array.Find(names, n => n == part) is { } exact)
        return exact;
      var matches = Array.FindAll(names, n => n.Equals(part, StringComparison.OrdinalIgnoreCase));
      return matches.Length == 1 ? matches[0] : null;
    }
  }

  /// <summary>Rewrites item paths and <c>DependentUpon</c> to the casing of the files on disk, keeping the separators.</summary>
  private void MatchItemCasing() {
    foreach (var item in _xml.Descendants().Where(e => e.Parent?.Name.LocalName == "ItemGroup"
                 && e.Name.LocalName is "Compile" or "EmbeddedResource" or "None" or "Content" or "Page" or "Resource" or "ApplicationDefinition").ToList()) {
      foreach (var name in new[] { "Include", "Update", "Remove" })
        if (item.Attribute(name) is { } attribute) {
          var parts = attribute.Value.Split(';');
          for (var i = 0; i < parts.Length; ++i)
            parts[i] = this.Matched(item, _folder, parts[i]);
          attribute.Value = string.Join(';', parts);
        }

      if (item.Element("DependentUpon") is { } parent && ((string?)item.Attribute("Include") ?? (string?)item.Attribute("Update")) is { } path
          && !path.Contains(';', StringComparison.Ordinal))
        parent.Value = this.Matched(parent, Path.GetDirectoryName(ProjectImporter.Resolve(_folder, path))!, parent.Value);
    }
  }

  private string Matched(XElement element, string folder, string value) {
    var path = value.Trim();
    if (path.Length == 0 || path.Contains('*', StringComparison.Ordinal) || path.Contains('?', StringComparison.Ordinal) || path.Contains("$(", StringComparison.Ordinal)
        || path.Contains("%(", StringComparison.Ordinal) || path.Contains("@(", StringComparison.Ordinal))
      return value;
    var file = ProjectImporter.Resolve(folder, path);
    if (this.OnDisk(file) is not { } real || real == file)
      return value;
    var matched = Path.GetRelativePath(folder, real);
    matched = path.Contains('\\', StringComparison.Ordinal) ? matched.Replace('/', '\\') : matched.Replace('\\', '/');
    this.Change(element, path, "Matched to the file on disk: " + matched + ".");
    return value.Replace(path, matched, StringComparison.Ordinal);
  }

  private const string AnalysisCarriedOver = "Analysis setting carried over as it was. The import's check build runs with the default analysis and without warnings as errors, so it neither fails nor stalls on it; your own build applies it.";

  // The settings that make a build analyze more or fail on warnings (#736); AnalysisMode<Category> and AnalysisLevel<Category> included.
  private static bool IsAnalysisSetting(string name)
    => name.StartsWith("AnalysisMode", StringComparison.Ordinal) || name.StartsWith("AnalysisLevel", StringComparison.Ordinal)
      || name is "TreatWarningsAsErrors" or "CodeAnalysisTreatWarningsAsErrors" or "WarningsAsErrors" or "CodeAnalysisRuleSet"
        or "EnforceCodeStyleInBuild" or "RunAnalyzersDuringBuild";

  private static bool IsTrue(XElement element) => string.Equals(element.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase);

  private static string Include(XElement element) => (string?)element.Attribute("Include") ?? "";

  private void Remove(XElement element, string detail) {
    this.Change(element, element.Name.LocalName, detail);
    element.Remove();
  }

  private void Review(XElement element, string item, string detail) => this.Change(element, item, detail, MigrationOutcome.NeedsAttention);

  private void Change(XElement element, string item, string detail, MigrationOutcome outcome = MigrationOutcome.Adjusted)
    => _report.Add(new(_project, ((IXmlLineInfo)element).LineNumber, item, outcome, detail) {
      Original = element == _xml ? null : element.ToString(SaveOptions.DisableFormatting),
    });
}
