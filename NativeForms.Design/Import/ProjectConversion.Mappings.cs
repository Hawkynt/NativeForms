using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// Mapping files (#473): the table a project converts with, and the suite packages it swaps.
internal sealed partial class ProjectConversion {
  /// <summary>The built-in table with the mapping files for this project laid over it; files from outside the designer are reported.</summary>
  private WinFormsMapping LoadMapping() {
    var mapping = _mappings.Load([_root, _folder], out var files);
    foreach (var (file, source) in files.Where(f => f.Source != WinFormsMappingSource.Shipped)) {
      var where = source switch {
        WinFormsMappingSource.Profile => "the user's profile",
        WinFormsMappingSource.Project => $"the project folder ({WinFormsMappingSources.ProjectFolder})",
        _ => "the import options",
      };
      _report.Add(new(_project, 0, Path.GetFileName(file.Path), MigrationOutcome.Mapped,
        $"{file.Suite.Name} mapping version {file.Suite.Version} from {where}: {file.Types.Count} type{(file.Types.Count == 1 ? "" : "s")}, {file.Enums.Count} enum{(file.Enums.Count == 1 ? "" : "s")}."));
    }

    return mapping;
  }

  /// <summary>
  /// Removes a suite's packages and assembly references once no converted file names its namespaces outside
  /// <c>#if WINFORMS_ORIGINAL</c>, and adds the packages a mapping file asks for when its types were used.
  /// </summary>
  private void SwapSuitePackages(WinFormsMapping mapping, WinFormsConversionResult result) {
    foreach (var suite in mapping.Suites) {
      if (suite.RemovePackages.Count == 0)
        continue;
      var port = result.Ports.FirstOrDefault(p => p.Package == suite.Port && mapping.FindSuite(p.Namespace) == suite);
      if (port is not null && result.Files.Values.Any(text => NamesNamespace(text, suite))) {
        _ports.Add(port);
        _report.Add(new(_project, 0, suite.Name, MigrationOutcome.Mapped, $"The code keeps its types: {port.Package} ports them onto the toolkit."));
      }

      var references = _xml.Descendants("PackageReference").Concat(_items.Elements("PackageReference")).Concat(_xml.Descendants("Reference"))
        .Where(r => suite.RemovePackages.Contains(Include(r).Split(',')[0].Trim(), StringComparer.OrdinalIgnoreCase)).ToList();
      if (references.Count == 0)
        continue;

      var file = Path.GetFileName(suite.Origin ?? "");
      var used = result.Files.Values.Any(text => NamesNamespace(text, suite));
      foreach (var reference in references)
        if (port is not null)
          this.Swap(reference, $"{Include(reference)} replaced by {port.Package}, its port with the same types.");
        else if (used)
          this.Review(reference, Include(reference), $"Kept: converted code still uses the {suite.Name} namespaces, which the {suite.Name} mapping ({file}) does not cover.");
        else
          this.Swap(reference, $"{Include(reference)} replaced through the {suite.Name} mapping ({file}).");
    }

    foreach (var suite in result.UsesSuites)
      foreach (var package in suite.AddPackages)
        this.AddPackage(package.Id, package.Version);
  }

  /// <summary>Removes a suite's reference, and the entry that said it was kept and wants a look.</summary>
  private void Swap(XElement reference, string detail) {
    var original = reference.ToString(SaveOptions.DisableFormatting);
    _report.Remove([.. _report.Items.Where(i => i.File == _project && i.Outcome == MigrationOutcome.NeedsAttention && i.Original == original)]);
    this.Remove(reference, detail);
  }

  /// <summary>Whether compiled code (not <c>#if WINFORMS_ORIGINAL</c>, comments or strings) names one of the suite's namespaces.</summary>
  private static bool NamesNamespace(string text, WinFormsSuite suite) {
    var root = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
    return root.DescendantNodes().OfType<UsingDirectiveSyntax>().Any(u => u.Name is { } n && suite.Contains(n.ToString().Replace("global::", "", StringComparison.Ordinal)))
      || root.DescendantNodes().OfType<QualifiedNameSyntax>().Any(q => q.Parent is not QualifiedNameSyntax && suite.Contains(q.ToString().Replace("global::", "", StringComparison.Ordinal)))
      || root.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(m => m.Parent is not MemberAccessExpressionSyntax
        && suite.Namespaces.Any(ns => m.ToString().StartsWith(ns + ".", StringComparison.Ordinal)));
  }
}
