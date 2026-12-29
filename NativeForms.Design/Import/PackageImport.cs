using System.Globalization;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class ProjectConversion {
  private const string ChartNamespace = "System.Windows.Forms.DataVisualization";

  /// <summary>
  /// Packages built on System.Windows.Forms, by package id or id prefix (a trailing dot), with the namespaces
  /// their types live in. They target .NET Framework or <c>net*-windows</c> only, so a net10.0 project cannot
  /// restore them (NU1202), and their controls are WinForms controls. The namespaces find the code that used them.
  /// </summary>
  private static readonly (string Package, string[] Namespaces)[] WinFormsOnlyPackages = [
    ("C1.Win", ["C1.Win"]),
    ("DevExpress.Win", ["DevExpress"]),
    ("Telerik.UI.for.WinForms", ["Telerik.WinControls"]),
    ("UI.for.WinForms.", ["Telerik.WinControls"]),
    ("Infragistics.Win", ["Infragistics.Win"]),
    ("Infragistics.WinForms", ["Infragistics.Win"]),
    ("Syncfusion.Windows.Forms", ["Syncfusion.Windows.Forms", "Syncfusion.WinForms"]),
    ("Syncfusion.WinForms", ["Syncfusion.Windows.Forms", "Syncfusion.WinForms"]),
    ("Krypton.", ["Krypton", "ComponentFactory.Krypton"]),
    ("Guna.UI2.WinForms", ["Guna.UI2.WinForms"]),
    ("ObjectListView.Official", ["BrightIdeasSoftware"]),
    ("DockPanelSuite", ["WeifenLuo.WinFormsUI"]),
    (ChartNamespace, [ChartNamespace]),
    ("HIC.System.Windows.Forms.DataVisualization", [ChartNamespace]),
    ("WinForms.DataVisualization", [ChartNamespace]),
    ("Microsoft.ReportingServices.ReportViewerControl.Winforms", ["Microsoft.Reporting.WinForms"]),
    ("CefSharp.WinForms", ["CefSharp.WinForms"]),
    ("ScottPlot.WinForms", ["ScottPlot.WinForms"]),
    ("OxyPlot.WindowsForms", ["OxyPlot.WindowsForms"]),
    ("ZedGraph", ["ZedGraph"]),
    ("jacobslusser.ScintillaNET", ["ScintillaNET"]),
  ];

  private static string[]? WinFormsOnly(string package) {
    foreach (var (id, namespaces) in WinFormsOnlyPackages)
      if (id.EndsWith('.') ? package.StartsWith(id, StringComparison.OrdinalIgnoreCase)
          : package.Equals(id, StringComparison.OrdinalIgnoreCase) || package.StartsWith(id + ".", StringComparison.OrdinalIgnoreCase))
        return namespaces;
    return null;
  }

  /// <summary>
  /// Removes every package reference the converted project cannot restore, never silently: a WinForms-only
  /// package with the code that used it, and a reference without a version whose central version
  /// (<c>Directory.Packages.props</c>) stays behind. A central version found beside the original is written in.
  /// </summary>
  private void ConvertUnrestorablePackages(IReadOnlyList<string> files, bool winForms) {
    Dictionary<string, string>? central = null;
    var centralInCopy = this.CentralVersions(_folder, _root) is not null;
    var removed = new Dictionary<string[], List<string>>(ReferenceEqualityComparer.Instance);
    foreach (var package in _xml.Descendants("PackageReference").Concat(_items.Elements("PackageReference")).ToList()) {
      var id = Include(package);
      if (id.Length == 0)
        continue;
      if (WinFormsOnly(id) is { } namespaces) {
        var uses = this.Uses(files, namespaces);
        // The code moves to the charting package, which names what it lacks itself.
        if (winForms && uses > 0 && namespaces is [ChartNamespace]) {
          this.Remove(package, "Replaced by the NativeForms charting package.");
          continue;
        }

        this.Change(package, id, FormattableString.Invariant(
          $"Built on WinForms for .NET Framework or Windows only: net10.0 cannot restore it. Removed; files that use it: {uses}."),
          MigrationOutcome.NeedsAttention);
        package.Remove();
        if (!removed.TryGetValue(namespaces, out var ids))
          removed.Add(namespaces, ids = []);
        ids.Add(id);
        continue;
      }

      if (package.Attribute("Version") is not null || package.Attribute("VersionOverride") is not null
          || package.Element("Version") is not null || package.Element("VersionOverride") is not null || centralInCopy)
        continue;
      central ??= this.CentralVersions(this.Source ?? _folder, null) ?? new(StringComparer.OrdinalIgnoreCase);
      if (central.TryGetValue(id, out var version)) {
        package.SetAttributeValue("Version", version);
        this.Change(package, id, "Version " + version + " from the central package versions (Directory.Packages.props), which stay behind.");
      } else {
        this.Change(package, id,
          "No version, and no central package version (Directory.Packages.props) comes with the import. Removed so the project restores; add it with a version.",
          MigrationOutcome.NeedsAttention);
        package.Remove();
      }
    }

    // A suite ships as several packages over the same namespaces: one entry per file and suite.
    foreach (var (namespaces, ids) in removed)
      foreach (var file in files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        this.ReportUses(file, string.Join(", ", ids), namespaces);
  }

  /// <summary>The package versions of the nearest Directory.Packages.props above <paramref name="folder"/>, up to <paramref name="top"/>.</summary>
  private Dictionary<string, string>? CentralVersions(string folder, string? top) {
    for (var directory = new DirectoryInfo(folder); directory is not null; directory = directory.Parent) {
      if (top is not null && !ProjectImporter.Within(top, directory.FullName))
        return null;
      var file = Path.Combine(directory.FullName, "Directory.Packages.props");
      if (!File.Exists(file))
        continue;
      var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      try {
        foreach (var entry in XElement.Load(file).Descendants().Where(e => e.Name.LocalName == "PackageVersion"))
          if ((string?)entry.Attribute("Include") is { Length: > 0 } include && (string?)entry.Attribute("Version") is { Length: > 0 } version)
            versions[include] = version;
      } catch (System.Xml.XmlException) {
        _report.Add(new(Path.GetRelativePath(_root, file), 0, "Directory.Packages.props", MigrationOutcome.NeedsAttention, "Not readable as XML. Its versions were not used."));
      }
      return versions;
    }
    return null;
  }

  private int Uses(IReadOnlyList<string> files, string[] namespaces)
    => files.Count(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && File.ReadLines(f).Any(l => UsesNamespace(l, namespaces) is not null));

  // One entry per file at its first use; the detail counts the lines.
  private void ReportUses(string file, string package, string[] namespaces) {
    int first = 0, count = 0, line = 0;
    string? used = null;
    foreach (var text in File.ReadLines(file)) {
      ++line;
      if (UsesNamespace(text, namespaces) is not { } ns)
        continue;
      if (count++ == 0) {
        first = line;
        used = ns;
      }
    }
    if (count > 0)
      _report.Add(new(Path.GetRelativePath(_root, file), first, used!, MigrationOutcome.NeedsAttention, string.Create(CultureInfo.InvariantCulture,
        $"Uses {package}, which was removed: {count} {(count == 1 ? "line" : "lines")}. Replace it with NativeForms controls.")));
  }

  private static string? UsesNamespace(string line, string[] namespaces) {
    foreach (var ns in namespaces)
      for (var at = line.IndexOf(ns, StringComparison.Ordinal); at >= 0; at = line.IndexOf(ns, at + 1, StringComparison.Ordinal)) {
        var before = at == 0 ? ' ' : line[at - 1];
        var after = at + ns.Length < line.Length ? line[at + ns.Length] : ' ';
        if (!char.IsLetterOrDigit(before) && before is not ('_' or '.') && !char.IsLetterOrDigit(after) && after != '_')
          return ns;
      }
    return null;
  }
}
