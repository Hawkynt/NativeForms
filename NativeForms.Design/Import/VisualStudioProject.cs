using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Reads a Visual Studio .NET 2002/2003 project file, the format before MSBuild
/// (<c>&lt;VisualStudioProject&gt;&lt;CSHARP&gt;</c> or <c>&lt;VisualBasic&gt;</c>, then <c>&lt;Build&gt;&lt;Settings/&gt;&lt;References/&gt;&lt;/Build&gt;&lt;Files&gt;…</c>), and
/// rewrites it as the legacy MSBuild project Visual Studio 2005 would have made of it, so the project
/// conversion carries on as for any other legacy project (#590). Settings become properties, each
/// <c>Config</c> a conditional property group, <c>File</c> entries items with their <c>SubType</c>,
/// <c>DependentUpon</c> and <c>Link</c>, references by assembly name references, and references by project
/// GUID project references to the project in the tree with that GUID. A Visual Basic project keeps its compiler
/// options and its project-wide <c>Imports</c>, for the Visual Basic conversion that runs next.
/// </summary>
/// <remarks>
/// The format is the one the Visual Studio 2005 conversion wizard reads; its element and attribute names are
/// taken from project files Visual Studio .NET 2002 (7.0) and 2003 (7.10) wrote.
/// </remarks>
internal static class VisualStudioProject {
  /// <summary>Settings attributes that carry over as properties of the same name.</summary>
  private static readonly string[] _Settings = ["AssemblyName", "OutputType", "RootNamespace", "ApplicationIcon", "StartupObject", "AssemblyOriginatorKeyFile", "RunPostBuildEvent"];

  /// <summary>Settings attributes of a Visual Basic project that the Visual Basic conversion reads.</summary>
  private static readonly string[] _VisualBasicSettings = ["OptionCompare", "OptionExplicit", "OptionStrict"];

  /// <summary>Settings attributes that carry over but need a look: build events run commands with the old IDE's macros.</summary>
  private static readonly string[] _Reviewed = ["PreBuildEvent", "PostBuildEvent"];

  /// <summary>Settings attributes the SDK replaces with its own defaults or that only the old IDE read.</summary>
  private static readonly HashSet<string> _Dropped = [
    "AssemblyKeyContainerName", "AssemblyKeyProviderName", "AssemblyOriginatorKeyMode", "DefaultClientScript", "DefaultHTMLPageLayout", "DefaultTargetSchema", "DelaySign",
  ];

  /// <summary>Config attributes that carry over as properties of the same name, per configuration.</summary>
  private static readonly string[] _ConfigSettings = [
    "DefineConstants", "AllowUnsafeBlocks", "CheckForOverflowUnderflow", "TreatWarningsAsErrors", "WarningLevel", "NoWarn", "DocumentationFile",
  ];

  /// <summary>Config attributes of a Visual Basic project that the Visual Basic conversion reads.</summary>
  private static readonly string[] _VisualBasicConfigSettings = ["DefineDebug", "DefineTrace", "RemoveIntegerChecks"];

  /// <summary>Whether the file is a Visual Studio .NET 2002/2003 project.</summary>
  internal static bool Is(XElement xml) => xml.Name.LocalName == "VisualStudioProject";

  /// <summary>The project's GUID, or <see langword="null"/>: the language element's <c>ProjectGuid</c> attribute, or an MSBuild <c>ProjectGuid</c>.</summary>
  internal static string? GuidOf(XElement xml)
    => Normalize(Is(xml) ? (string?)xml.Elements().FirstOrDefault()?.Attribute("ProjectGuid") : xml.Descendants().FirstOrDefault(e => e.Name.LocalName == "ProjectGuid")?.Value);

  /// <summary>The project as MSBuild XML, to read its items and references: a Visual Studio .NET project converted, any other as it is.</summary>
  /// <param name="xml">The project's root element.</param>
  /// <param name="root">The folder of the import, searched for projects referenced by GUID.</param>
  /// <param name="path">The project's full path.</param>
  internal static XElement AsMsBuild(XElement xml, string root, string path)
    => Is(xml) ? ToMsBuild(xml, root, Path.GetDirectoryName(path)!, Path.GetRelativePath(root, path), null) : xml;

  /// <summary>
  /// The legacy MSBuild project for a Visual Studio .NET project file.
  /// </summary>
  /// <param name="xml">The <c>VisualStudioProject</c> root.</param>
  /// <param name="root">The folder of the import, searched for projects referenced by GUID.</param>
  /// <param name="folder">The project's folder.</param>
  /// <param name="project">The project's path relative to <paramref name="root"/>, for the report.</param>
  /// <param name="report">Receives what was converted, dropped or needs attention; <see langword="null"/> to only read references.</param>
  /// <exception cref="InvalidDataException">The project is neither a C# nor a Visual Basic project.</exception>
  internal static XElement ToMsBuild(XElement xml, string root, string folder, string project, MigrationReport? report) {
    var language = xml.Elements().FirstOrDefault();
    if (language?.Name.LocalName is not ("CSHARP" or "VisualBasic"))
      throw new InvalidDataException($"'{project}' is a Visual Studio .NET {language?.Name.LocalName ?? "empty"} project; only C# and Visual Basic projects can be converted.");
    var visualBasic = language.Name.LocalName == "VisualBasic";

    var version = (string?)language.Attribute("ProductVersion") ?? "";
    Add(report, project, language, "VisualStudioProject", MigrationOutcome.Adjusted,
      $"Visual Studio .NET {(version.StartsWith("7.0", StringComparison.Ordinal) ? "2002" : "2003")} project read as an MSBuild project.");

    var result = new XElement("Project");
    var properties = new XElement("PropertyGroup");
    if (GuidOf(xml) is { } guid)
      properties.Add(new XElement("ProjectGuid", "{" + guid + "}"));

    var build = language.Element("Build");
    var settings = build?.Element("Settings");
    if (settings is not null) {
      foreach (var attribute in settings.Attributes()) {
        var name = attribute.Name.LocalName;
        if (attribute.Value.Length == 0 || _Dropped.Contains(name))
          continue;

        var kept = _Settings.Contains(name) || visualBasic && _VisualBasicSettings.Contains(name);
        if (kept || _Reviewed.Contains(name))
          properties.Add(new XElement(name, attribute.Value));
        if (_Reviewed.Contains(name))
          Add(report, project, settings, name, MigrationOutcome.NeedsAttention, "Build event kept; check its commands and macros before building.");
        else if (!kept)
          Add(report, project, settings, name, MigrationOutcome.Adjusted, $"Setting {name}=\"{attribute.Value}\" dropped; the SDK project uses its own default.");
      }

      if (properties.Element("AssemblyOriginatorKeyFile") is not null)
        properties.Add(new XElement("SignAssembly", "true"));
    }

    // Local type inference came with Visual Basic 9; before, a Dim without a type was an Object.
    if (visualBasic)
      properties.Add(new XElement("OptionInfer", "Off"));

    result.Add(properties);
    foreach (var config in settings?.Elements("Config") ?? []) {
      var group = new XElement("PropertyGroup", new XAttribute("Condition", $" '$(Configuration)' == '{(string?)config.Attribute("Name") ?? "Debug"}' "));
      foreach (var name in visualBasic ? _ConfigSettings.Concat(_VisualBasicConfigSettings) : _ConfigSettings)
        if ((string?)config.Attribute(name) is { Length: > 0 } value)
          group.Add(new XElement(name, value));
      if (group.HasElements)
        result.Add(group);
    }

    var items = new XElement("ItemGroup");
    foreach (var reference in build?.Element("References")?.Elements("Reference") ?? [])
      if (Reference(reference, root, folder, project, report) is { } converted)
        items.Add(converted);

    if (visualBasic)
      foreach (var import in build?.Element("Imports")?.Elements("Import") ?? [])
        if ((string?)import.Attribute("Namespace") is { Length: > 0 } imported)
          items.Add(new XElement("Import", new XAttribute("Include", imported)));

    foreach (var file in language.Element("Files")?.Element("Include")?.Elements("File") ?? []) {
      if ((string?)file.Attribute("RelPath") is not { Length: > 0 } path)
        continue;

      var action = (string?)file.Attribute("BuildAction") ?? (path.EndsWith(visualBasic ? ".vb" : ".cs", StringComparison.OrdinalIgnoreCase) ? "Compile" : "None");
      var link = (string?)file.Attribute("Link");
      var item = new XElement(action is "Compile" or "EmbeddedResource" or "Content" ? action : "None", new XAttribute("Include", link ?? path));
      if (link is not null)
        item.Add(new XElement("Link", path));
      if ((string?)file.Attribute("SubType") is { Length: > 0 } subType && subType != "Code")
        item.Add(new XElement("SubType", subType));
      if ((string?)file.Attribute("DependentUpon") is { Length: > 0 } parent)
        item.Add(new XElement("DependentUpon", parent));
      items.Add(item);
    }

    result.Add(items);
    return result;
  }

  /// <summary>A reference by assembly name, or by project GUID resolved against the projects in the tree.</summary>
  private static XElement? Reference(XElement reference, string root, string folder, string project, MigrationReport? report) {
    var name = (string?)reference.Attribute("Name") ?? (string?)reference.Attribute("AssemblyName") ?? "";
    if (Normalize((string?)reference.Attribute("Project")) is { } guid) {
      if (FindProject(root, guid) is { } path)
        return new XElement("ProjectReference", new XAttribute("Include", Path.GetRelativePath(folder, path)), new XElement("Name", name));

      Add(report, project, reference, name, MigrationOutcome.NeedsAttention, $"Project reference {{{guid}}} not found in the imported folder; add a ProjectReference to it.");
      return null;
    }

    if ((string?)reference.Attribute("Guid") is { Length: > 0 }) {
      Add(report, project, reference, name, MigrationOutcome.NeedsAttention, "COM reference dropped; add a COMReference or an interop assembly.");
      return null;
    }

    var assembly = (string?)reference.Attribute("AssemblyName") ?? name;
    var result = new XElement("Reference", new XAttribute("Include", assembly));
    // A hint into the old framework folder points at .NET 1.x itself; a third-party one is kept.
    if ((string?)reference.Attribute("HintPath") is { Length: > 0 } hint && !hint.Replace('/', '\\').Contains(@"\Microsoft.NET\Framework\", StringComparison.OrdinalIgnoreCase))
      result.Add(new XElement("HintPath", hint));
    return result;
  }

  /// <summary>The project in the tree with that GUID, Visual Studio .NET or MSBuild.</summary>
  private static string? FindProject(string root, string guid) {
    foreach (var path in Directory.EnumerateFiles(root, "*.*proj", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).Order(StringComparer.Ordinal)) {
      if (Path.GetExtension(path).ToLowerInvariant() is not (".csproj" or ".vbproj"))
        continue;
      try {
        if (GuidOf(XElement.Load(path)) == guid)
          return path;
      } catch (XmlException) {
        // Not a project file the conversion can read; it cannot be the reference either.
      }
    }

    return null;
  }

  private static string? Normalize(string? guid)
    => guid?.Trim().Trim('{', '}').ToUpperInvariant() is { Length: > 0 } value ? value : null;

  private static void Add(MigrationReport? report, string project, XElement element, string item, MigrationOutcome outcome, string detail)
    => report?.Add(new(project, ((IXmlLineInfo)element).LineNumber, item, outcome, detail));
}
