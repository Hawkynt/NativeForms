using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A converted table keeps the cells of Windows Forms (#1083). The table says so where it is created, so children, styles
// and visibility that code changes later follow the same rules.
internal sealed partial class WinFormsRewriter {
  private const string TableType = Forms + ".TableLayoutPanel";
  private const string TableCellLayout = $"global::{Toolkit}.TableLayoutPanelCellLayout.WindowsForms";
  private const string TableCellsReason = "Keep the cells of Windows Forms: a child keeps its own size unless it is anchored or docked, a hidden one takes no cell, and a track without a style is auto-sized.";

  /// <summary>The assignment after a designer statement that creates a table.</summary>
  private IEnumerable<StatementSyntax> TableCells(StatementSyntax statement) {
    if (CreatedBy(statement) is not { Target: var target, Creation: var creation } || model.GetTypeInfo(creation).Type?.ToDisplayString() != TableType)
      return [];

    this.Record(statement, "TableLayoutPanel", TableCellsReason);
    var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    return [ParseStatement($"{target}.CellLayout = {TableCellLayout};\n").WithLeadingTrivia(indent)];
  }

  private static (string Target, BaseObjectCreationExpressionSyntax Creation)? CreatedBy(StatementSyntax? statement) => statement switch {
    ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var left, Right: BaseObjectCreationExpressionSyntax right } }
      => (left.ToString(), right),
    LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: BaseObjectCreationExpressionSyntax value } variable] } => (variable.Identifier.ValueText, value),
    _ => null,
  };

  /// <summary>The table created in code, with the member in its initializer.</summary>
  private BaseObjectCreationExpressionSyntax TableCells(BaseObjectCreationExpressionSyntax original, BaseObjectCreationExpressionSyntax result, string? source) {
    if (source != TableType || _initializing && CreatedBy(original.FirstAncestorOrSelf<StatementSyntax>()) is { Creation: var assigned } && assigned == original)
      return result;

    this.Record(original, "TableLayoutPanel", TableCellsReason);
    return WithMembers(result, $"CellLayout = {TableCellLayout}");
  }

  /// <summary>A class deriving from the table starts with the cells of Windows Forms wherever it is created.</summary>
  private ClassDeclarationSyntax TableCells(ClassDeclarationSyntax original, ClassDeclarationSyntax rewritten) {
    if (model.GetDeclaredSymbol(original) is not { } type || type.BaseType?.ToDisplayString() != TableType || original.BaseList is null
        || type.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<ClassDeclarationSyntax>().First(c => c.BaseList is not null) != original)
      return rewritten;

    this.Record(original, type.Name, TableCellsReason);
    var outer = original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();
    var indent = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? outer + "  ";
    var member = ParseMemberDeclaration($"protected override global::{Toolkit}.TableLayoutPanelCellLayout DefaultCellLayout => {TableCellLayout};")!
      .WithLeadingTrivia(Whitespace(indent)).WithTrailingTrivia(LineFeed);
    if (!rewritten.OpenBraceToken.TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia))
      rewritten = rewritten.WithOpenBraceToken(rewritten.OpenBraceToken.WithTrailingTrivia(LineFeed));
    if (rewritten.Members.Count == 0 && rewritten.CloseBraceToken.LeadingTrivia.Count == 0)
      rewritten = rewritten.WithCloseBraceToken(rewritten.CloseBraceToken.WithLeadingTrivia(Whitespace(outer)));
    return rewritten.WithMembers(rewritten.Members.Insert(0, member));
  }
}
