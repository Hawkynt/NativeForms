using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Third-party types a mapping file lists (#473). Their assemblies are not referenced, so their names do not
// resolve: they are found by the name as written, a simple name through the namespaces the file imports.
internal sealed partial class WinFormsRewriter {
  private IReadOnlyList<string> _namespaces = [];
  private readonly HashSet<WinFormsSuite> _suites = [];
  private readonly HashSet<SyntaxNode> _mapped = [];

  /// <summary>The suites whose mapped types the file uses.</summary>
  internal IReadOnlyCollection<WinFormsSuite> UsedSuites => _suites;

  /// <summary>The namespaces a simple name in the file can come from: its usings and the namespaces it is declared in.</summary>
  private static IReadOnlyList<string> Namespaces(CompilationUnitSyntax root) {
    var names = new List<string>();
    foreach (var u in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
      if (u is { Alias: null, Name: { } name } && !u.StaticKeyword.IsKind(SyntaxKind.StaticKeyword))
        names.Add(name.ToString().Replace("global::", "", StringComparison.Ordinal));

    foreach (var ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
      for (var name = ns.Name.ToString(); name.Length > 0; name = name.LastIndexOf('.') is var i and > 0 ? name[..i] : "")
        names.Add(name);

    return names;
  }

  /// <summary>A simple name of a mapped third-party type or enum, through the file's namespaces.</summary>
  private string? ThirdPartyName(string written)
    => Mapping.Resolve(written, _namespaces) is { } full && !WinFormsMapping.IsFramework(full) ? full : null;

  /// <summary>
  /// The mapped third-party type a symbol stands for, or <see langword="null"/>: also the one a project's own class
  /// derives from (<c>Page : DockContent</c>), its base resolved through the usings of the file that names it.
  /// </summary>
  private string? ThirdParty(ITypeSymbol type) {
    for (ITypeSymbol? t = type, derived = null; t is not null; derived = t, t = t.BaseType) {
      var name = t.ToDisplayString();
      if (t.TypeKind == TypeKind.Error)
        return Mapping.Resolve(name, derived is null ? _namespaces : BaseNamespaces(derived)) is { } written
          && Mapping.FindType(written) is { IsThirdParty: true } ? written : null;
      if (Mapping.Resolve(name, []) is { } full && Mapping.FindType(full) is { IsThirdParty: true })
        return full;
      if (!t.Locations.Any(l => l.IsInSource))
        return null;
    }

    return null;
  }

  /// <summary>The namespaces of the file that names a class's base, for a base that does not resolve.</summary>
  private IReadOnlyList<string> BaseNamespaces(ITypeSymbol type) {
    foreach (var reference in type.DeclaringSyntaxReferences)
      if (reference.GetSyntax() is BaseTypeDeclarationSyntax { BaseList: not null } declaration)
        return Namespaces(declaration.SyntaxTree.GetCompilationUnitRoot());
    return _namespaces;
  }

  /// <summary>The mapped third-party type of a receiver (<c>this.grid</c>, <c>grid</c>, <c>this</c>), or <see langword="null"/>.</summary>
  private string? ThirdPartyOwner(ExpressionSyntax receiver) {
    if (receiver is ThisExpressionSyntax or BaseExpressionSyntax) {
      for (var t = model.GetEnclosingSymbol(receiver.SpanStart)?.ContainingType; t is not null; t = t.BaseType) {
        if (this.ThirdParty(t) is { } own)
          return own;
        if (t.TypeKind == TypeKind.Error)
          break;
      }

      return null;
    }

    if (model.GetTypeInfo(receiver).Type is { } type && this.ThirdParty(type) is { } found)
      return found;
    if (receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }
        && _fields.TryGetValue(DesignValue.LastIdentifier(receiver), out var field) && Mapping.FindType(field) is { IsThirdParty: true })
      return field;
    // A member of a mapped type whose entry states its type (e.Item, strip.SelectedItem).
    if (receiver is MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Expression: not ThisExpressionSyntax } member
        && this.ThirdPartyOwner(member.Expression) is { } owner && Mapping.FindProperty(owner, member.Name.Identifier.ValueText)?.SourceType is { } stated
        && Mapping.FindType(stated) is { IsThirdParty: true })
      return stated;
    return null;
  }

  /// <summary>
  /// A renamed member of a third-party type, as the toolkit member: also a nested one a file names by its path
  /// (<c>grid.Values.Text</c> → <c>grid.Text</c>). <see langword="null"/> when it is not one.
  /// </summary>
  private ExpressionSyntax? ThirdPartyRename(MemberAccessExpressionSyntax node) {
    var names = new List<string> { node.Name.Identifier.ValueText };
    for (var receiver = node.Expression; ; ) {
      if (this.ThirdPartyOwner(receiver) is { } owner) {
        names.Reverse();
        var path = string.Join('.', names);
        var map = node.Parent switch {
          InvocationExpressionSyntax call when call.Expression == node => Mapping.FindMethod(owner, path),
          AssignmentExpressionSyntax a when a.Left == node && (a.IsKind(SyntaxKind.AddAssignmentExpression) || a.IsKind(SyntaxKind.SubtractAssignmentExpression)) => Mapping.FindEvent(owner, path),
          _ => Mapping.FindProperty(owner, path),
        };
        if (map is not { Kind: WinFormsMemberKind.Rename, Target: { } target })
          return null;

        this.Record(node, path, $"Renamed to {target}. {map.Note}".TrimEnd());
        return ParseExpression($"{this.Visit(receiver)}.{target}").WithTriviaFrom(node);
      }

      if (receiver is not MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } inner || inner.Expression is ThisExpressionSyntax)
        return null;
      names.Add(inner.Name.Identifier.ValueText);
      receiver = inner.Expression;
    }
  }

  /// <summary>Records a third-party name the mapping turned into a toolkit type, once per place.</summary>
  private void MappedThirdParty(SyntaxNode node, string source, string target) {
    if (WinFormsMapping.IsFramework(source) || !_mapped.Add(node))
      return;

    var suite = Mapping.FindSuite(source);
    if (suite is not null)
      _suites.Add(suite);
    var origin = (Mapping.FindType(source)?.Origin ?? suite?.Origin) is { } o ? $" ({System.IO.Path.GetFileName(o)})" : "";
    this.Record(node, source, $"Mapped to {target} by the {suite?.Name ?? "third-party"} mapping{origin}.", MigrationOutcome.Mapped);
  }

  /// <summary>Whether a using brings in a suite's namespace whose types the mapping lists: it goes, the types become toolkit types.</summary>
  private bool SuiteUsing(UsingDirectiveSyntax node) {
    if (node is not { Alias: null, Name: { } name } || node.StaticKeyword.IsKind(SyntaxKind.StaticKeyword))
      return false;

    var ns = name.ToString().Replace("global::", "", StringComparison.Ordinal);
    if (WinFormsMapping.IsFramework(ns + ".X") || Mapping.FindSuite(ns) is not { } suite
        || !Mapping.Types.Any(t => t.IsThirdParty && t.Source.StartsWith(ns + ".", StringComparison.Ordinal)))
      return false;

    _suites.Add(suite);
    this.Record(node, ns, $"The {suite.Name} namespace goes; its types are mapped to NativeForms ({System.IO.Path.GetFileName(suite.Origin ?? "")}).");
    return true;
  }
}
