using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A WebBrowser's ObjectForScripting is a [ComVisible(true)] class whose public methods a page calls through
// window.external, found by COM's IDispatch at run time. A WebView calls an IScriptObject instead, whose switch the
// toolkit's generator writes for a [ScriptObject] partial class: so every [ComVisible(true)] class of the project
// is marked [ScriptObject] and partial, and so is every class containing one, since the generated part reopens
// the whole chain.
internal sealed partial class WinFormsRewriter {
  private const string ScriptObject = "global::" + Toolkit + ".ScriptObject";

  private static bool IsComVisible(INamedTypeSymbol type)
    => type.TypeKind == TypeKind.Class && type.GetAttributes().Any(static a
      => a.AttributeClass?.ToDisplayString() == "System.Runtime.InteropServices.ComVisibleAttribute"
      && a.ConstructorArguments is [{ Value: true }]);

  private static bool ContainsComVisible(INamedTypeSymbol type)
    => type.GetTypeMembers().Any(static nested => IsComVisible(nested) || ContainsComVisible(nested));

  private ClassDeclarationSyntax MarkScriptObject(ClassDeclarationSyntax node, ClassDeclarationSyntax visited) {
    if (model.GetDeclaredSymbol(node) is not { } symbol)
      return visited;

    var marked = IsComVisible(symbol);
    if (!marked && !ContainsComVisible(symbol))
      return visited;

    visited = MakePartial(visited);

    // The attribute goes on one declaration only: the first, where a partial class has several.
    if (!marked || symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() != node
        || node.AttributeLists.SelectMany(static a => a.Attributes).Any(static a => a.Name.ToString() is "ScriptObject" or "ScriptObjectAttribute"))
      return visited;

    var leading = visited.GetLeadingTrivia();
    var indent = leading.Count > 0 && leading[^1].IsKind(SyntaxKind.WhitespaceTrivia) ? leading[^1] : default;
    var attribute = AttributeList(SingletonSeparatedList(Attribute(ParseName(ScriptObject))))
      .WithLeadingTrivia(leading).WithTrailingTrivia(indent == default ? TriviaList(LineFeed) : TriviaList(LineFeed, indent));
    this.Record(node, symbol.Name, "Marked [ScriptObject] so a page reaches its public methods through window.external (WebView.ObjectForScripting) without COM; each call answers the page with a promise.");
    return visited.WithoutLeadingTrivia().WithAttributeLists(visited.AttributeLists.Insert(0, attribute));
  }

  private static ClassDeclarationSyntax MakePartial(ClassDeclarationSyntax visited) {
    if (visited.Modifiers.Any(SyntaxKind.PartialKeyword))
      return visited;

    var keyword = visited.Keyword;
    var partial = Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(Space);
    return visited.Modifiers.Count == 0
      ? visited.WithKeyword(keyword.WithLeadingTrivia()).WithModifiers(TokenList(partial.WithLeadingTrivia(keyword.LeadingTrivia)))
      : visited.WithModifiers(visited.Modifiers.Add(partial));
  }
}
