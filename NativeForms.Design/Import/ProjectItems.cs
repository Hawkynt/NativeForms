using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The files of a project's folder that its build takes: the SDK's default patterns or an explicit item list,
/// then every <c>Include</c>, <c>Exclude</c> and <c>Remove</c> in order, those of the files it imports among them.
/// Several projects can share a folder, and a project can remove a subfolder; the import leaves files the project
/// does not build alone (#666). MSBuild does not run, so what only a build can decide keeps a file in: an
/// <c>Include</c> with a condition counts, a <c>Remove</c> with one does not, and an <c>Include</c> through an
/// unknown property may name any file.
/// </summary>
internal sealed class ProjectItems {
  private const int MaxImportDepth = 8;
  private readonly string _folder;
  private readonly List<(XElement Element, string Folder)> _elements = [];
  private readonly bool _sdk;
  private readonly HashSet<string> _compiled;
  private readonly HashSet<string> _embedded;

  /// <param name="folder">The project's folder.</param>
  /// <param name="xml">The project.</param>
  /// <param name="files">The files of the folder, as <see cref="ProjectConversion.Files"/> lists them.</param>
  internal ProjectItems(string folder, XElement xml, IEnumerable<string> files) {
    _folder = folder;
    this.Read(xml, folder, 0);
    _sdk = xml.Attribute("Sdk") is not null || xml.Elements().Any(e => e.Name.LocalName == "Sdk" || e.Name.LocalName == "Import" && e.Attribute("Sdk") is not null);
    var all = files.ToList();
    this.HasExplicitSources = !this.TakesDefaults("Compile") && this.Items("Compile").Any(i => i.Element.Attribute("Include") is not null);
    _compiled = this.Collect("Compile", ".cs", all);
    _embedded = this.Collect("EmbeddedResource", ".resx", all);
  }

  /// <summary>Whether the project lists its sources itself, so a file it does not name is not its own.</summary>
  internal bool HasExplicitSources { get; }

  /// <summary>The C# sources the project compiles, linked ones outside its folder included.</summary>
  internal IEnumerable<string> Sources => _compiled.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

  /// <summary>
  /// Whether the project builds the file. A <c>.settings</c> or <c>.xaml</c> file is as much the project's as the
  /// C# file that belongs to it; any other file counts as taken.
  /// </summary>
  internal bool Takes(string file) => Path.GetExtension(file).ToLowerInvariant() switch {
    ".cs" => _compiled.Contains(file),
    ".resx" => _embedded.Contains(file),
    ".settings" => this.TakesPartner(Path.ChangeExtension(file, ".Designer.cs")),
    ".xaml" => this.TakesPartner(file + ".cs"),
    _ => true,
  };

  private bool TakesPartner(string source) => _compiled.Contains(source) || !File.Exists(source);

  private void Read(XElement xml, string folder, int depth) {
    foreach (var element in xml.Elements())
      switch (element.Name.LocalName) {
        case "ItemGroup" or "PropertyGroup":
          foreach (var child in element.Elements())
            _elements.Add((child, folder));
          break;
        case "Choose" or "When" or "Otherwise" or "ImportGroup":
          this.Read(element, folder, depth);
          break;
        case "Import" when depth < MaxImportDepth && (string?)element.Attribute("Project") is { Length: > 0 } project
            && element.Attribute("Sdk") is null && Expand(project, folder) is { } path && !path.Contains('*', StringComparison.Ordinal):
          var file = ProjectImporter.Resolve(folder, path);
          if (!File.Exists(file))
            break;
          try {
            this.Read(XElement.Load(file), Path.GetDirectoryName(file)!, depth + 1);
          } catch (XmlException) {
            // The build reports it; it names no file here.
          }
          break;
      }
  }

  private IEnumerable<(XElement Element, string Folder)> Items(string kind) => _elements.Where(e => e.Element.Name.LocalName == kind && e.Element.Parent!.Name.LocalName == "ItemGroup");

  private bool TakesDefaults(string kind)
    => _sdk && !_elements.Any(e => (e.Element.Name.LocalName == "EnableDefaultItems" || e.Element.Name.LocalName == "EnableDefault" + kind + "Items")
      && !IsConditional(e.Element) && e.Element.Value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase));

  private HashSet<string> Collect(string kind, string extension, List<string> all) {
    // Windows names files without regard to case, and so does a project written there.
    var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var items = this.Items(kind).ToList();
    var candidates = all.Where(f => f.EndsWith(extension, StringComparison.OrdinalIgnoreCase)).ToList();
    // Without sources of its own (all from a build step, or a project of another kind) nothing says which files are the project's.
    if (this.TakesDefaults(kind) || !this.HasExplicitSources && !this.TakesDefaults("Compile"))
      taken.UnionWith(this.Defaults(candidates));

    foreach (var (element, folder) in items) {
      if ((string?)element.Attribute("Include") is { } include) {
        var excluded = this.Patterns((string?)element.Attribute("Exclude"), folder, all, unknown: false).ToHashSet(StringComparer.OrdinalIgnoreCase);
        taken.UnionWith(this.Patterns(include, folder, candidates, unknown: true).Where(f => !excluded.Contains(f)));
      }
      if (!IsConditional(element))
        taken.ExceptWith(this.Patterns((string?)element.Attribute("Remove"), folder, all, unknown: false));
    }

    return taken;
  }

  /// <summary>The files a semicolon-separated item attribute names; with <paramref name="unknown"/>, one that needs the build to evaluate names every file.</summary>
  private IEnumerable<string> Patterns(string? value, string folder, IReadOnlyList<string> files, bool unknown) {
    foreach (var part in (value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
      IEnumerable<string> named;
      if (Expand(part, folder) is not { } pattern)
        named = unknown ? files : [];
      else if (pattern.AsSpan().ContainsAny('*', '?')) {
        var glob = Glob(ProjectImporter.Resolve(_folder, pattern));
        named = files.Where(f => glob.IsMatch(Slashes(f)));
      } else
        named = [ProjectImporter.Resolve(_folder, pattern)];
      foreach (var file in named)
        yield return file;
    }
  }

  /// <summary>What the default patterns take: nothing in a hidden folder or that <c>DefaultItemExcludes</c> names. The build's own folders are not in the import.</summary>
  private IEnumerable<string> Defaults(List<string> files) {
    if (!_sdk)
      return files;

    var excluded = _elements.Where(e => e.Element.Name.LocalName is "DefaultItemExcludes" or "DefaultExcludesInProjectFolder" && !IsConditional(e.Element))
      .SelectMany(e => this.Patterns(e.Element.Value, e.Folder, files, unknown: false)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return files.Where(f => !excluded.Contains(f) && !Path.GetRelativePath(_folder, f).Split(Path.DirectorySeparatorChar).SkipLast(1).Any(part => part.StartsWith('.')));
  }

  private static bool IsConditional(XElement element) => element.AncestorsAndSelf().Any(e => e.Attribute("Condition") is not null || e.Name.LocalName == "Otherwise");

  /// <summary>The value with the folders MSBuild always knows filled in, or <see langword="null"/> when it needs anything else.</summary>
  private string? Expand(string value, string folder) {
    var expanded = value
      .Replace("$(MSBuildThisFileDirectory)", folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
      .Replace("$(MSBuildProjectDirectory)", _folder, StringComparison.OrdinalIgnoreCase)
      .Replace("$(ProjectDir)", _folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    return expanded.Contains("$(", StringComparison.Ordinal) || expanded.Contains("@(", StringComparison.Ordinal) || expanded.Contains("%(", StringComparison.Ordinal)
      ? null : expanded;
  }

  private static string Slashes(string path) => path.Replace('\\', '/');

  // ** is any number of folders, * and ? stay inside one name.
  private static Regex Glob(string pattern) {
    var text = Slashes(pattern);
    var regex = new StringBuilder("^");
    for (var i = 0; i < text.Length; ++i)
      if (string.CompareOrdinal(text, i, "**/", 0, 3) == 0) {
        regex.Append("(?:.*/)?");
        i += 2;
      } else if (string.CompareOrdinal(text, i, "**", 0, 2) == 0) {
        regex.Append(".*");
        ++i;
      } else
        regex.Append(text[i] switch { '*' => "[^/]*", '?' => "[^/]", var c => Regex.Escape(c.ToString()) });
    return new(regex.Append('$').ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
  }
}
