using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A NativeForms font is a value: it cannot be null and there is nothing to dispose (#1030). The empty font,
// default(Font), equals no font that was made, so it stands for null in the project's own fields and parameters.
internal sealed partial class WinFormsRewriter {
  private const string SourceFont = "System.Drawing.Font";
  private const string NoFont = "A NativeForms font is a value and never null: the empty font stands for none.";

  /// <summary>Plans <c>null</c> fonts and fonts in a <c>using</c>.</summary>
  private static void Fonts(CSharpCompilation original, List<(SyntaxNode Root, SemanticModel Model)> files, Dictionary<SyntaxNode, PlannedEdit> plan) {
    foreach (var (root, model) in files)
      foreach (var node in root.DescendantNodes())
        switch (node) {
          case LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } literal when IsNoFont(model, literal):
            plan.TryAdd(literal, static (rewriter, n) => {
              rewriter.Record(n, "Font", NoFont);
              return Default(n);
            });
            break;
          case IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } } } test when IsOwnFont(model, test.Expression):
            plan.TryAdd(test, static (rewriter, n) => Compared(rewriter, (IsPatternExpressionSyntax)n, "=="));
            break;
          case IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } } } } test when IsOwnFont(model, test.Expression):
            plan.TryAdd(test, static (rewriter, n) => Compared(rewriter, (IsPatternExpressionSyntax)n, "!="));
            break;
          case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Left: IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } } either when IsOwnFont(model, either.Left):
            plan.TryAdd(either, static (rewriter, n) => {
              var choice = (BinaryExpressionSyntax)n;
              rewriter.Record(n, "Font", NoFont);
              var left = rewriter.Visit(choice.Left)!.WithoutTrivia();
              return ParseExpression($"({left} != default ? {left} : {rewriter.Visit(choice.Right)!.WithoutTrivia()})").WithTriviaFrom(n);
            });
            break;
          case UsingStatementSyntax { Declaration: { } declaration } scope when IsFont(model.GetTypeInfo(declaration.Type).Type):
            plan.TryAdd(scope, static (rewriter, n) => Unscoped(rewriter, (UsingStatementSyntax)n));
            break;
          case LocalDeclarationStatementSyntax { UsingKeyword.RawKind: not 0 } local when IsFont(model.GetTypeInfo(local.Declaration.Type).Type):
            plan.TryAdd(local, static (rewriter, n) => {
              rewriter.Record(n, "Font", "A NativeForms font holds nothing to dispose.");
              var visited = rewriter.Unplanned((LocalDeclarationStatementSyntax)n);
              return visited.WithUsingKeyword(default).WithDeclaration(visited.Declaration.WithLeadingTrivia(visited.GetLeadingTrivia()));
            });
            break;
        }
  }

  private static bool IsFont(ITypeSymbol? type) => type?.ToDisplayString().TrimEnd('?') == SourceFont;

  private static SyntaxNode Default(SyntaxNode at) => LiteralExpression(SyntaxKind.DefaultLiteralExpression, Token(SyntaxKind.DefaultKeyword)).WithTriviaFrom(at);

  /// <summary>
  /// Whether the font is one the project declares: a control's own Font can be <c>null</c> in the toolkit as well
  /// (it takes its parent's), and an override of a framework member follows the toolkit's declaration.
  /// </summary>
  private static bool IsOwnFont(SemanticModel model, ExpressionSyntax expression)
    => model.GetSymbolInfo(expression).Symbol is { IsOverride: false } symbol && IsSource(symbol)
       && IsFont(symbol switch { ILocalSymbol s => s.Type, IFieldSymbol s => s.Type, IParameterSymbol s => s.Type, IPropertySymbol s => s.Type, IMethodSymbol s => s.ReturnType, _ => null });

  private static bool IsNoFont(SemanticModel model, LiteralExpressionSyntax literal) {
    SyntaxNode node = literal;
    while (node.Parent is ParenthesizedExpressionSyntax)
      node = node.Parent;
    switch (node.Parent) {
      case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } test:
        return IsOwnFont(model, Bare(test.Left == node ? test.Right : test.Left));
      case AssignmentExpressionSyntax assignment when assignment.Right == node:
        return IsOwnFont(model, assignment.Left);
      case ArgumentSyntax argument:
        return model.GetOperation(argument) is Microsoft.CodeAnalysis.Operations.IArgumentOperation { Parameter: { } parameter } && IsSource(parameter) && IsFont(parameter.Type);
      case EqualsValueClauseSyntax { Parent: (VariableDeclaratorSyntax or PropertyDeclarationSyntax or ParameterSyntax) and var owner }:
        return model.GetDeclaredSymbol(owner) is { } declared && IsSource(declared)
          && IsFont(declared switch { ILocalSymbol s => s.Type, IFieldSymbol s => s.Type, IParameterSymbol s => s.Type, IPropertySymbol s => s.Type, _ => null });
      case ConditionalExpressionSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax:
        return IsFont(model.GetTypeInfo(literal).ConvertedType) && model.GetEnclosingSymbol(literal.SpanStart) is IMethodSymbol { IsOverride: false };
      default:
        return false;
    }
  }

  private static SyntaxNode Compared(WinFormsRewriter rewriter, IsPatternExpressionSyntax node, string comparison) {
    rewriter.Record(node, "Font", NoFont);
    return ParseExpression($"{rewriter.Visit(node.Expression)!.WithoutTrivia()} {comparison} default").WithTriviaFrom(node);
  }

  /// <summary><c>using (var f = new Font(…)) body</c> as a block that declares the font and holds the body.</summary>
  private static SyntaxNode Unscoped(WinFormsRewriter rewriter, UsingStatementSyntax node) {
    rewriter.Record(node, "Font", "A NativeForms font holds nothing to dispose.");
    var indent = node.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    var declaration = ((VariableDeclarationSyntax)rewriter.Visit(node.Declaration)!).WithoutTrivia();
    var local = LocalDeclarationStatement(declaration).WithLeadingTrivia(indent, Whitespace("    ")).WithTrailingTrivia(LineFeed);
    var body = (StatementSyntax)rewriter.Visit(node.Statement)!;
    var statements = body is BlockSyntax block ? block.Statements.Insert(0, local) : List([local, body]);
    return Block(statements)
      .WithOpenBraceToken(Token(SyntaxKind.OpenBraceToken).WithLeadingTrivia(node.GetLeadingTrivia()).WithTrailingTrivia(LineFeed))
      .WithCloseBraceToken(Token(SyntaxKind.CloseBraceToken).WithLeadingTrivia(body is BlockSyntax kept ? kept.CloseBraceToken.LeadingTrivia : TriviaList(indent)).WithTrailingTrivia(node.GetTrailingTrivia()));
  }
}
