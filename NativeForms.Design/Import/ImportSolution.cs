using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The C# sources of every project of one import, read before any of them is converted. A project is
/// converted against the original sources of the projects it references, so a type one of them declares
/// keeps its binding even when a toolkit type has its name, and its converted code is checked against
/// their converted sources.
/// </summary>
internal sealed partial class ImportSolution {
  private readonly Dictionary<string, string[]> _files = new(ProjectImporter.Paths);
  private readonly Dictionary<string, string[]> _references = new(ProjectImporter.Paths);
  // The sources and resources each project builds from its own folder.
  private readonly Dictionary<string, string[]> _built = new(ProjectImporter.Paths);
  private readonly Dictionary<string, string> _original = new(ProjectImporter.Paths);
  private readonly Dictionary<string, string> _converted = new(ProjectImporter.Paths);
  // What each project is compiled with, as #define lines before its sources: the referencing project has other constants.
  private readonly Dictionary<string, string> _defines = new(ProjectImporter.Paths);

  internal ImportSolution(string root, IEnumerable<string> projects, CancellationToken token) {
    foreach (var project in projects) {
      token.ThrowIfCancellationRequested();
      var path = Path.Combine(root, project);
      var folder = Path.GetDirectoryName(path)!;
      XElement xml;
      try {
        xml = VisualStudioProject.AsMsBuild(XElement.Load(path), root, path);
      } catch (System.Xml.XmlException) {
        continue;
      }
      _defines[project] = string.Concat(ProjectConversion.Symbols(xml).Select(s => $"#define {s}\n"));
      _references[project] = [.. Includes(xml, "ProjectReference").Select(p => Path.GetRelativePath(root, ProjectImporter.Resolve(folder, p)))];
      _files[project] = [.. Sources(root, folder, xml, token, out var built)];
      _built[project] = built;
      // What the project file imports into every source counts for the projects that reference it too.
      if (ProjectConversion.ImportsForms(xml)) {
        var usings = project + ".GlobalUsings.g.cs";
        _files[project] = [.. _files[project], usings];
        _original[usings] = "global using global::System.Windows.Forms;";
      }
      // The text only feeds name binding: an undecodable byte in a comment must not end the import.
      foreach (var file in _files[project])
        if (!_original.ContainsKey(file))
          _original[file] = File.ReadAllText(file);
    }
    this.ReadShared(root, _built.Values.SelectMany(f => f));
  }

  private static IEnumerable<string> Includes(XElement xml, string item)
    => xml.Descendants().Where(e => e.Name.LocalName == item).Select(e => (string?)e.Attribute("Include")).OfType<string>()
      .Where(p => !p.Contains("$(", StringComparison.Ordinal));

  // Several projects can share a folder (DockPanelSuite's themes): the item lists say which files are whose.
  private static IEnumerable<string> Sources(string root, string folder, XElement xml, CancellationToken token, out string[] built) {
    var files = ProjectConversion.Files(folder, token).ToList();
    var items = new ProjectItems(folder, xml, files);
    built = [.. files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".cs" or ".resx" or ".settings" && items.Takes(f))];
    return files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && items.Takes(f))
      .Concat(items.Sources.Where(f => ProjectImporter.Within(root, f) && File.Exists(f))).Distinct(ProjectImporter.Paths);
  }

  /// <summary>
  /// The projects in conversion order: a project after the projects it references, so the check of its
  /// converted code sees theirs. Otherwise, and within a cycle, the given order stays.
  /// </summary>
  internal List<string> Order(IEnumerable<string> projects) {
    var done = new HashSet<string>(ProjectImporter.Paths);
    var visiting = new HashSet<string>(ProjectImporter.Paths);
    var order = new List<string>();
    foreach (var project in projects)
      Visit(project);
    return order;

    void Visit(string project) {
      if (done.Contains(project) || !visiting.Add(project))
        return;
      foreach (var reference in _references.GetValueOrDefault(project, []))
        if (_files.ContainsKey(reference))
          Visit(reference);
      done.Add(project);
      order.Add(project);
    }
  }

  /// <summary>Records the converted C# sources of <paramref name="project"/> for the projects that reference it.</summary>
  internal void Converted(string project) {
    foreach (var file in _files.GetValueOrDefault(project, []))
      if (File.Exists(file))
        _converted[file] = File.ReadAllText(file);
  }

  /// <summary>
  /// The original sources of every project <paramref name="project"/> references, directly or not, except
  /// the files the conversion compiles itself (<paramref name="own"/>).
  /// </summary>
  internal IReadOnlyCollection<string> Referenced(string project, IEnumerable<string> own) => this.Collect(project, own, _original);

  /// <summary>The converted sources of the referenced projects that are converted already.</summary>
  internal IReadOnlyCollection<string> ReferencedConverted(string project, IEnumerable<string> own) => this.Collect(project, own, _converted);

  // A file shared by two referenced projects is compiled once, and none the conversion compiles itself.
  private List<string> Collect(string project, IEnumerable<string> compiled, Dictionary<string, string> texts) {
    var own = new HashSet<string>(compiled, ProjectImporter.Paths);
    var files = new HashSet<string>(ProjectImporter.Paths);
    var seen = new HashSet<string>(ProjectImporter.Paths) { project };
    var pending = new Stack<string>(_references.GetValueOrDefault(project, []));
    var sources = new List<string>();
    while (pending.TryPop(out var next)) {
      if (!seen.Add(next))
        continue;
      foreach (var file in _files.GetValueOrDefault(next, []))
        if (!own.Contains(file) && files.Add(file) && texts.TryGetValue(file, out var text))
          sources.Add(text.Contains("#if", StringComparison.Ordinal) ? _defines[next] + text : text);
      foreach (var reference in _references.GetValueOrDefault(next, []))
        pending.Push(reference);
    }
    return sources;
  }
}
