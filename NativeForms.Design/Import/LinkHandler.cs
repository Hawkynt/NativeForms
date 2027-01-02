using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Turns a handler of WPF's <c>Hyperlink.RequestNavigate</c> into one of <c>LinkLabel.LinkClicked</c> (#489): the address is that
/// of the link, and there is no navigation left to mark as handled.
/// </summary>
internal sealed class LinkHandler : CSharpSyntaxRewriter {
  private readonly string _argument;

  private LinkHandler(string argument) => _argument = argument;

  /// <summary>Converts <paramref name="method"/>; one that does not ask for the address stays as it is.</summary>
  internal static MethodDeclarationSyntax Convert(MethodDeclarationSyntax method) {
    if (method.ParameterList.Parameters is not [_, { Type: { } type, Identifier.ValueText: var argument }])
      return method;

    var rewriter = new LinkHandler(argument);
    if (!method.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(rewriter.IsAddress))
      return method;

    var body = (MethodDeclarationSyntax)rewriter.Visit(method);
    return body.ReplaceNode(body.ParameterList.Parameters[1].Type!, SyntaxFactory.ParseTypeName("LinkLabelLinkClickedEventArgs").WithTriviaFrom(type));
  }

  private bool IsAddress(MemberAccessExpressionSyntax node) => this.IsArgument(node, "Uri");

  private bool IsArgument(MemberAccessExpressionSyntax node, string member)
    => node is { Expression: IdentifierNameSyntax { Identifier.ValueText: var name } } && name == _argument && node.Name.Identifier.ValueText == member;

  public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node)
    => node is { Parent: BlockSyntax, Expression: AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax left } } && this.IsArgument(left, "Handled") ? null : base.VisitExpressionStatement(node);

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    => this.IsAddress(node)
      ? SyntaxFactory.ParseExpression($"new System.Uri((string){_argument}.Link.LinkData, System.UriKind.RelativeOrAbsolute)").WithTriviaFrom(node)
      : node.Update((ExpressionSyntax)this.Visit(node.Expression), node.OperatorToken, node.Name);

  public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node) => node;

  // The usings of the file are not carried over.
  public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
    => node.Identifier.ValueText is "Process" or "ProcessStartInfo" ? SyntaxFactory.ParseName("System.Diagnostics." + node.Identifier.ValueText).WithTriviaFrom(node) : node;
}
