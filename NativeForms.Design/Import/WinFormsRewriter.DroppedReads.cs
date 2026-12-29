using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Reads of a property the mapping drops (#716: if (grid.ImeMode == ImeMode.Off)). Where the toolkit has one fixed
// answer (WinFormsMemberMap.ReadsAs) the read becomes that value; every other read is reported under the member's
// own name with the reason it is dropped, and its statement kept under #if WINFORMS_ORIGINAL.
internal sealed partial class WinFormsRewriter {
  private readonly HashSet<StatementSyntax> _unreadable = [];
  private readonly HashSet<(SyntaxNode Place, string Item)> _reportedReads = [];

  /// <summary>
  /// The value a read of a dropped property has, or <see langword="null"/> when the node is no such read or its
  /// value is unknown; an unknown one is reported and its statement marked for <see cref="KeepUnreadable"/>.
  /// </summary>
  /// <param name="node">The read: <c>grid.ImeMode</c>, a bare <c>ImeMode</c>, the <c>.ImeMode</c> of <c>grid?.ImeMode</c>.</param>
  /// <param name="receiver">What it is read from; <see langword="null"/> for a bare name.</param>
  /// <param name="name">The property's name.</param>
  private ExpressionSyntax? DroppedRead(ExpressionSyntax node, ExpressionSyntax? receiver, string name) {
    if (_initializing || !IsRead(node))
      return null;

    this.MarginRead(node, name);
    var symbol = model.GetSymbolInfo(node).Symbol;
    // Without the reference pack only a member of a designer field is known to be one.
    if (symbol is null ? receiver is null : !IsFormsProperty(symbol))
      return null;
    if (this.TierOwner(receiver, node, symbol) is not { } owner || Mapping.FindProperty(owner, name) is not { Kind: WinFormsMemberKind.Drop } map)
      return null;

    if (map.ReadsAs is { } value && node is not MemberBindingExpressionSyntax && (IsPlain(receiver) || symbol is { IsStatic: true })) {
      this.Record(node, $"{Simple(owner)}.{name}", $"Reads {Simple(value)}, the one value it has in NativeForms. {map.Note}".TrimEnd());
      return ParseExpression(value).WithTriviaFrom(node);
    }

    this.ReportDroppedRead(node, owner, name, map);
    return null;
  }

  private void ReportDroppedRead(SyntaxNode node, string owner, string name, WinFormsMemberMap map) {
    // The statement the compiler check would guard: the innermost one a block can do without.
    var statement = node.Ancestors().OfType<StatementSyntax>().FirstOrDefault(static s => s.Parent is BlockSyntax && s is ExpressionStatementSyntax or IfStatementSyntax);
    var item = $"{Simple(owner)}.{name}";
    if (statement is not null)
      _unreadable.Add(statement);
    if (_reportedReads.Add((statement ?? node, item)))
      this.Record(statement ?? node, item, $"Reads a setting NativeForms does not have. {map.Note} "
        + (statement is null ? "Replace the read." : $"Statement kept under #if {WinFormsFallbacks.OriginalSymbol}."), MigrationOutcome.NeedsAttention);
  }

  public override SyntaxNode? VisitMemberBindingExpression(MemberBindingExpressionSyntax node) {
    var receiver = node.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault(c => c.WhenNotNull.Span.Contains(node.Span))?.Expression;
    if (receiver is not null)
      this.DroppedRead(node, receiver, node.Name.Identifier.ValueText);
    return base.VisitMemberBindingExpression(node);
  }

  public override SyntaxNode? VisitSubpattern(SubpatternSyntax node) {
    if (!_initializing && node is { NameColon.Name: { } name, Parent.Parent: RecursivePatternSyntax pattern }
        && model.GetSymbolInfo(name).Symbol is { } symbol && IsFormsProperty(symbol)
        && this.MappedOwner((model.GetTypeInfo(pattern).ConvertedType ?? model.GetTypeInfo(pattern).Type) as INamedTypeSymbol) is { } owner
        && Mapping.FindProperty(owner, name.Identifier.ValueText) is { Kind: WinFormsMemberKind.Drop } map)
      this.ReportDroppedRead(name, owner, name.Identifier.ValueText, map);
    return base.VisitSubpattern(node);
  }

  /// <summary>Puts the converted statements of one that reads a dropped property under <c>#if WINFORMS_ORIGINAL</c>.</summary>
  private void KeepUnreadable(StatementSyntax original, List<StatementSyntax> rewritten) {
    if (rewritten.Count == 0 || !_unreadable.Contains(original))
      return;

    rewritten[0] = rewritten[0].WithLeadingTrivia(rewritten[0].GetLeadingTrivia().AddRange(ParseLeadingTrivia($"\n#if {WinFormsFallbacks.OriginalSymbol}\n")));
    rewritten[^1] = rewritten[^1].WithTrailingTrivia(ParseLeadingTrivia("\n#endif\n").AddRange(rewritten[^1].GetTrailingTrivia()));
  }

  private static bool IsFormsProperty(ISymbol symbol)
    => symbol is IPropertySymbol && symbol.ContainingType?.ContainingNamespace?.ToDisplayString() == Forms;

  private static bool IsRead(ExpressionSyntax node) => node.Parent switch {
    AssignmentExpressionSyntax assignment => assignment.Left != node,
    PrefixUnaryExpressionSyntax prefix => prefix.Kind() is not (SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression),
    PostfixUnaryExpressionSyntax postfix => postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression),
    ArgumentSyntax { RefKindKeyword.RawKind: not 0 } => false,
    ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } } => false,
    InvocationExpressionSyntax call => call.Expression != node,
    _ => true,
  };
}
