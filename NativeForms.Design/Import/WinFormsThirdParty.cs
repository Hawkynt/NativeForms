using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The third-party types a project's forms use that no mapping lists (#473), reported per vendor: each
/// type with its fields and how often each member is used, so a mapping file can be written for what
/// matters. A type is third-party when it is not .NET's, not the toolkit's and not declared in the project.
/// </summary>
internal static class WinFormsThirdParty {
  private sealed class Usage {
    public int Fields;
    public readonly Dictionary<string, int> Members = new(StringComparer.Ordinal);
  }

  /// <summary>The full names of the types these sources declare, and the namespaces they declare them in.</summary>
  internal static HashSet<string> Declared(IEnumerable<string> sources, CancellationToken token) {
    var names = new HashSet<string>(StringComparer.Ordinal);
    foreach (var source in sources)
      foreach (var type in CSharpSyntaxTree.ParseText(source, cancellationToken: token).GetCompilationUnitRoot(token).DescendantNodes().OfType<MemberDeclarationSyntax>()) {
        if (type is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
          continue;
        var name = FullName(type);
        names.Add(name);
        if (type.Parent is BaseNamespaceDeclarationSyntax && name.LastIndexOf('.') is var dot and > 0)
          names.Add(name[..dot]);
      }

    return names;
  }

  /// <summary>
  /// Says once per suite that the project keeps the suite's own types, because its sources or those of a project it
  /// references declare them (#1018).
  /// </summary>
  internal static void ReportOwn(string project, WinFormsMapping mapping, IReadOnlySet<string> declared, MigrationReport report) {
    foreach (var suite in mapping.Suites) {
      var own = WinFormsPort.Find(suite.Port) is { } port
        ? declared.Contains(port.Control) ? declared.Count(n => suite.Contains(n) && !suite.Namespaces.Contains(n)) : 0
        : mapping.Types.Select(t => t.Source).Concat(mapping.Enums.Select(e => e.Source)).Count(s => declared.Contains(s) && mapping.FindSuite(s) == suite);
      if (own > 0)
        report.Add(new(project, 0, suite.Name, MigrationOutcome.Adjusted, string.Create(CultureInfo.InvariantCulture,
          $"{Plural(own, "type")} {(suite.Port is null ? $"the {suite.Name} mapping lists" : $"of {suite.Name}")} {(own == 1 ? "is" : "are")} declared in this project or one it references. They are converted from source; the mapping does not apply to them.")));
    }
  }

  internal static void Report(IReadOnlyDictionary<string, string> sources, WinFormsMapping mapping, IReadOnlySet<string> declaredTypes, MigrationReport report) {
    var trees = sources.Where(s => s.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
      .Select(s => CSharpSyntaxTree.ParseText(s.Value, path: s.Key)).ToList();
    var declared = new HashSet<string>(declaredTypes, StringComparer.Ordinal);
    foreach (var tree in trees)
      foreach (var type in tree.GetCompilationUnitRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        declared.Add(type.Identifier.ValueText);

    var usages = new SortedDictionary<string, Usage>(StringComparer.Ordinal);
    var fields = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var tree in trees.Where(t => t.FilePath.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase))) {
      var root = tree.GetCompilationUnitRoot();
      var usings = root.Usings.Where(u => u.Alias is null && u.Name is not null).Select(u => u.Name!.ToString()).ToList();
      foreach (var declaration in root.DescendantNodes().OfType<FieldDeclarationSyntax>()) {
        if (ThirdPartyType(declaration.Declaration.Type, usings, declared, mapping) is not { } type)
          continue;

        var usage = usages.TryGetValue(type, out var u) ? u : usages[type] = new();
        foreach (var variable in declaration.Declaration.Variables) {
          ++usage.Fields;
          fields[variable.Identifier.ValueText] = type;
          // A type of a suite no mapping file describes has no fallback entry of its own: give it one with its line.
          if (mapping.FindSuite(type) is null)
            report.Add(new(tree.FilePath, declaration.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
              $"{variable.Identifier.ValueText} ({type})", MigrationOutcome.NeedsAttention,
              "A third-party type no mapping file lists; it is left as it is. Map it in a mapping file (docs/winforms-import-mapping-files.md) or replace it.") {
              Original = declaration.ToString(),
            });
        }
      }
    }

    if (usages.Count == 0)
      return;

    foreach (var tree in trees)
      foreach (var access in tree.GetCompilationUnitRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>()) {
        var field = access.Expression switch {
          IdentifierNameSyntax i => i.Identifier.ValueText,
          MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var n } => n.Identifier.ValueText,
          _ => null,
        };
        if (field is null || !fields.TryGetValue(field, out var type))
          continue;

        var members = usages[type].Members;
        var name = access.Name.Identifier.ValueText;
        members[name] = members.GetValueOrDefault(name) + 1;
      }

    foreach (var vendor in usages.GroupBy(u => mapping.FindSuite(u.Key)?.Name ?? u.Key[..u.Key.IndexOf('.')], StringComparer.Ordinal)) {
      var types = vendor.ToList();
      var detail = string.Join("; ", types.Select(t => {
        var uses = t.Value.Members.Values.Sum();
        var text = string.Create(CultureInfo.InvariantCulture, $"{t.Key}: {Plural(t.Value.Fields, "field")}, {Plural(uses, "member use")}");
        return uses == 0 ? text : text + " (" + string.Join(", ", t.Value.Members.OrderByDescending(m => m.Value).ThenBy(m => m.Key, StringComparer.Ordinal)
          .Select(m => string.Create(CultureInfo.InvariantCulture, $"{m.Key} ×{m.Value}"))) + ")";
      }));
      report.Add(new("", 0, $"{vendor.Key} (third-party): {Plural(types.Count, "type")} without a mapping", MigrationOutcome.NeedsAttention,
        detail + ". Map them in a mapping file (docs/winforms-import-mapping-files.md), or replace them."));
    }
  }

  /// <summary>The full name of a field's type when it is third-party and unmapped, or <see langword="null"/>.</summary>
  private static string? ThirdPartyType(TypeSyntax syntax, IReadOnlyList<string> usings, HashSet<string> declared, WinFormsMapping mapping) {
    if (syntax is not (QualifiedNameSyntax or IdentifierNameSyntax or AliasQualifiedNameSyntax))
      return null;

    var written = syntax.ToString().Replace("global::", "", StringComparison.Ordinal);
    if (declared.Contains(written))
      return null;
    if (!written.Contains('.', StringComparison.Ordinal)) {
      // A simple name: third-party only when exactly one imported namespace is neither .NET's nor the toolkit's.
      if (mapping.FindType(written) is not null || mapping.FindEnum(written) is not null || mapping.Resolve(written, usings) is not null)
        return null;
      var candidates = usings.Where(u => !WinFormsMapping.IsFramework(u + ".X") && !u.StartsWith("Hawkynt.", StringComparison.Ordinal)).ToList();
      if (candidates.Count != 1 || written is "Form" or "UserControl" || written is "IContainer" or "Container" && usings.Contains("System.ComponentModel"))
        return null;
      written = candidates[0] + "." + written;
    }

    if (WinFormsMapping.IsFramework(written) || written.StartsWith("Hawkynt.", StringComparison.Ordinal) || declared.Contains(written)
        || mapping.FindType(written) is not null)
      return null;
    return written;
  }

  private static string FullName(MemberDeclarationSyntax type) {
    var names = new List<string> { type is DelegateDeclarationSyntax d ? d.Identifier.ValueText : ((BaseTypeDeclarationSyntax)type).Identifier.ValueText };
    for (var parent = type.Parent; parent is not null; parent = parent.Parent)
      switch (parent) {
        case BaseTypeDeclarationSyntax outer:
          names.Add(outer.Identifier.ValueText);
          break;
        case BaseNamespaceDeclarationSyntax ns:
          names.Add(ns.Name.ToString());
          break;
      }

    names.Reverse();
    return string.Join('.', names);
  }

  private static string Plural(int count, string noun) => string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");
}
