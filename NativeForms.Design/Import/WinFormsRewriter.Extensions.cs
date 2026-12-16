using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class WinFormsRewriter {
  public override SyntaxNode? VisitSimpleBaseType(SimpleBaseTypeSyntax node) {
    if (_metroForm && node.Type.ToString() is "MetroForm" or "MetroFramework.Forms.MetroForm") {
      this.Record(node, "MetroForm", "Use Form. The third-party Metro theme needs a NativeForms equivalent.", MigrationOutcome.Fallback);
      return node.WithType(ParseTypeName("global::" + Toolkit + ".Form").WithTriviaFrom(node.Type));
    }
    return base.VisitSimpleBaseType(node);
  }

  public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
    if (model.GetDeclaredSymbol(node) is { } type && (CustomKind(type) is not null
        || type.BaseType?.ToDisplayString() is Forms + ".DataGridViewTextBoxCell" or Forms + ".DataGridViewCell"
        || type.AllInterfaces.Any(i => i.ToDisplayString() == Forms + ".IDataGridViewEditingControl")))
      return this.KeepOriginal(node, type.Name, "NativeForms uses column kinds and typed selectors. Port custom cell behaviour to the column.");
    return base.VisitClassDeclaration(node);
  }

  private T KeepOriginal<T>(T node, string item, string reason) where T : MemberDeclarationSyntax {
    this.Record(node, item, $"{reason} Original declaration kept under #if {WinFormsFallbacks.OriginalSymbol}.", MigrationOutcome.NeedsAttention);
    return node.WithLeadingTrivia(node.GetLeadingTrivia().AddRange(ParseLeadingTrivia($"\n#if {WinFormsFallbacks.OriginalSymbol}\n")))
      .WithTrailingTrivia(node.GetTrailingTrivia().AddRange(ParseLeadingTrivia("\n#endif\n")));
  }

  private string? GridKind(TypeSyntax type)
    => this.SourceType(type) is { } source && source.StartsWith(Forms + ".", StringComparison.Ordinal)
      ? ColumnKind(Simple(source)) : this.CustomColumn(type);

  private string? CustomColumn(TypeSyntax node)
    => model.GetSymbolInfo(node).Symbol is INamedTypeSymbol { TypeKind: TypeKind.Class } symbol && symbol.Locations.Any(l => l.IsInSource)
      ? CustomKind(symbol) : null;

  private static string? CustomKind(INamedTypeSymbol type) {
    if (type.BaseType is not { } parent || parent.ContainingNamespace.ToDisplayString() != Forms || ColumnKind(parent.Name) is not { } kind)
      return null;
    return type.GetMembers("Mask").OfType<IPropertySymbol>().Any(p => p.Type.SpecialType == SpecialType.System_String) ? "MaskedText" : kind;
  }
}
