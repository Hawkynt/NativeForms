using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// #1200: a member of an enclosing namespace wins over every using directive, so in the namespace Store.Point the name Point
// is that namespace, and a class Size of the project is meant by new Size(...). The designer code writes such names in full.
internal sealed partial class ViewCode {
  /// <summary>For each view and the class of their constants, once looked for: the names its namespace has another meaning for, with what to write instead.</summary>
  private Dictionary<object, Dictionary<string, string>>? _shadows;

  /// <summary>Looks for shadowed names, once; returns whether there are any.</summary>
  private bool FindShadows(List<MarkupView> views, CSharpCompilation compilation) {
    if (_shadows is not null)
      return false;

    _shadows = [];
    foreach (var (file, space) in views.Select(static v => ((object)v, v.Namespace)).Append((constants, constants.Namespace))) {
      var shadows = new Dictionary<string, string>(StringComparer.Ordinal);
      INamespaceSymbol? scope = compilation.Assembly.GlobalNamespace;
      Collect(scope);
      foreach (var part in space.Split('.'))
        if (scope is not null && (scope = scope.GetNamespaceMembers().FirstOrDefault(n => n.Name == part.TrimStart('@'))) is not null)
          Collect(scope);
      if (shadows.Count > 0)
        _shadows[file] = shadows;

      void Collect(INamespaceSymbol ns) {
        foreach (var member in ns.GetMembers())
          if (member.Name is "System" or "Hawkynt") {
            if (!ns.IsGlobalNamespace)
              shadows[member.Name] = "global::" + member.Name;
          } else if ((compilation.GetTypeByMetadataName("System.Drawing." + member.Name) ?? compilation.GetTypeByMetadataName("Hawkynt.NativeForms." + member.Name)
              ?? compilation.GetTypeByMetadataName("Hawkynt.NativeForms.ComponentModel." + member.Name)) is { } type)
            shadows[member.Name] = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
      }
    }

    return _shadows.Count > 0;
  }

  /// <summary>A name as the view's namespace needs it.</summary>
  private string InFull(MarkupView view, string name) => _shadows?.GetValueOrDefault(view)?.GetValueOrDefault(name) ?? name;

  /// <summary>The designer code of a view, or the class of their constants, with the shadowed names in full.</summary>
  private string Unshadowed(object file, string code) {
    if (_shadows is null || !_shadows.TryGetValue(file, out var shadows))
      return code;

    var unit = CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot();
    foreach (var name in unit.DescendantNodes().OfType<TypeDeclarationSyntax>().First().DescendantNodes().OfType<IdentifierNameSyntax>().Reverse())
      if (IsLookedUp(name) && shadows.TryGetValue(name.Identifier.ValueText, out var full))
        code = code[..name.SpanStart] + full + code[name.Span.End..];

    return code;
  }

  /// <summary>Whether the name is looked up from the namespace, and not in what stands before its dot.</summary>
  private static bool IsLookedUp(IdentifierNameSyntax name) => name.Parent switch {
    QualifiedNameSyntax qualified => qualified.Left == name,
    MemberAccessExpressionSyntax access => access.Expression == name,
    AliasQualifiedNameSyntax => false,
    _ => true,
  };
}
