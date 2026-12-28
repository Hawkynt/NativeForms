using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Edits that need a look at the whole project before any file is rewritten (#1030): what flows into a parameter
// decides its type, and that can be written in another file. Each pass plans its edits per syntax node of the original
// sources; the rewriter applies the one of a node when it comes to it.
internal sealed partial class WinFormsRewriter {
  /// <summary>Writes a planned node: gets the rewriter of its file and the original node.</summary>
  internal delegate SyntaxNode? PlannedEdit(WinFormsRewriter rewriter, SyntaxNode node);

  /// <summary>The project-wide edits, by the original node.</summary>
  internal IReadOnlyDictionary<SyntaxNode, PlannedEdit>? Planned { get; init; }

  /// <summary>Plans the project-wide edits of the hand-written files and the designed components.</summary>
  /// <param name="original">The sources before the import.</param>
  /// <param name="trees">Their files.</param>
  /// <param name="designers">The designer files of forms and user controls, which keep the shape the designer reads.</param>
  internal static Dictionary<SyntaxNode, PlannedEdit> Plan(CSharpCompilation original, IReadOnlyList<SyntaxTree> trees, IReadOnlySet<string> designers) {
    var plan = new Dictionary<SyntaxNode, PlannedEdit>();
    var code = trees.Where(t => !designers.Contains(t.FilePath)).Select(t => (Tree: t, Text: t.GetText().ToString())).ToList();
    Strips(original, Mentioning("ToolStrip"), plan);
    Containers(original, Mentioning("Container"), plan);
    Fonts(original, Mentioning("Font"), plan);
    Editors(original, Mentioning("Design"), plan);
    DropDownParents(original, Mentioning("ToolStripDropDown", "ContextMenuStrip", "ToolStripControlHost"), plan);
    return plan;

    List<(SyntaxNode Root, SemanticModel Model)> Mentioning(params string[] words) {
      if (!code.Any(c => words.Any(w => c.Text.Contains(w, StringComparison.Ordinal))))
        return [];
      return [.. code.Select(c => (c.Tree.GetRoot(), original.GetSemanticModel(c.Tree)))];
    }
  }

  public override SyntaxNode? Visit(SyntaxNode? node)
    => node is not null && Planned?.GetValueOrDefault(node) is { } edit ? edit(this, node) : base.Visit(node);

  /// <summary>The node as it converts without its planned edit.</summary>
  private T Unplanned<T>(T node) where T : SyntaxNode => (T)base.Visit(node)!;

  /// <summary>A type name replaced by <paramref name="target"/> (full name).</summary>
  private static PlannedEdit Retype(string target, string item, string reason) => (rewriter, node) => {
    rewriter.Record(node, item, reason);
    return ParseName("global::" + target).WithTriviaFrom(node);
  };

  private static bool IsSource(ISymbol? symbol) => symbol is not null && symbol.Locations.Any(static l => l.IsInSource);

  private static ExpressionSyntax Bare(ExpressionSyntax expression) {
    while (expression is ParenthesizedExpressionSyntax parenthesized)
      expression = parenthesized.Expression;
    return expression;
  }

  /// <summary>Plans the property grid editors (<c>UITypeEditor</c>) out of the build, with the reason (#1030).</summary>
  private static void Editors(CSharpCompilation original, List<(SyntaxNode Root, SemanticModel Model)> files, Dictionary<SyntaxNode, PlannedEdit> plan) {
    foreach (var (root, model) in files) {
      foreach (var node in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        if (node.BaseList is not null && model.GetDeclaredSymbol(node) is ITypeSymbol type && Derives(type, "System.Drawing.Design.UITypeEditor"))
          plan.TryAdd(node, static (rewriter, n) => rewriter.KeepOriginal((ClassDeclarationSyntax)n, ((ClassDeclarationSyntax)n).Identifier.ValueText,
            "WinForms' property grid finds an editor by reflection, which a trimmed or AOT build cannot rely on. Give the property's row PropertyGridEditor.Custom and open the editor from its EditValue."));
      foreach (var node in root.DescendantNodes().OfType<EnumDeclarationSyntax>())
        if (node.AttributeLists.Count > 0)
          plan.TryAdd(node, static (rewriter, n) => rewriter.DesignerAttributesOf((EnumDeclarationSyntax)n, rewriter.Unplanned((EnumDeclarationSyntax)n)));
      foreach (var node in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        if (node is { Alias: null, StaticKeyword.RawKind: 0, Name: { } name } && name.ToString() is "System.Drawing.Design" or Forms + ".Design")
          plan.TryAdd(node, static (rewriter, n) => {
            rewriter.Record(n, ((UsingDirectiveSyntax)n).Name!.ToString(), "The namespace of WinForms' designer and property grid editors; NativeForms has none of its types.");
            return null;
          });
    }
  }

  /// <summary>
  /// Plans a control whose <c>Parent</c> is a drop-down (#1030): a WinForms drop-down is a control, a toolkit one a
  /// component, so the package's <c>DropDownParent</c> keeps the link. A control hosted in a drop-down is reported,
  /// as the toolkit's menus show items only.
  /// </summary>
  private static void DropDownParents(CSharpCompilation original, List<(SyntaxNode Root, SemanticModel Model)> files, Dictionary<SyntaxNode, PlannedEdit> plan) {
    const string dropDown = Forms + ".ToolStripDropDown";
    foreach (var (root, model) in files)
      foreach (var node in root.DescendantNodes()) {
        switch (node) {
          case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var left, Right: var right }
              when IsParent(model, left) && Derives(model.GetTypeInfo(right).Type, dropDown):
            plan.TryAdd(left, Linked);
            break;
          case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression or (int)SyntaxKind.IsExpression, Left: var read, Right: TypeSyntax type }
              when IsParent(model, read) && Derives(model.GetTypeInfo(type).Type, dropDown):
            plan.TryAdd(read, Linked);
            break;
          case CastExpressionSyntax { Expression: var read, Type: var type } when IsParent(model, read) && Derives(model.GetTypeInfo(type).Type, dropDown):
            plan.TryAdd(read, Linked);
            break;
          case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add", Expression: var items }, ArgumentList.Arguments: [var item] } call
              when IsPlainHost(model.GetTypeInfo(item.Expression).Type) && ItemsOwner(model, items) is { } owner && Derives(owner, dropDown):
            plan.TryAdd(call, static (rewriter, n) => {
              rewriter.Record(n, "ToolStripControlHost", "NativeForms' drop-downs show menu items only: a control hosted in a drop-down is not shown. Show the control in a borderless form at the same place instead.",
                MigrationOutcome.NeedsAttention);
              return rewriter.Unplanned(n);
            });
            break;
        }
      }

    static SyntaxNode Linked(WinFormsRewriter rewriter, SyntaxNode node) {
      rewriter._imports.Add(WinFormsMapping.CompatNamespace);
      rewriter.UsesCompat = true;
      rewriter.Record(node, "Parent", $"A NativeForms drop-down is not a control, so it cannot be a parent; {WinFormsMapping.CompatPackage}'s DropDownParent keeps the link.");
      var receiver = node is MemberAccessExpressionSyntax access ? rewriter.Visit(access.Expression)!.ToString() : "this";
      return ParseExpression(receiver + ".DropDownParent").WithTriviaFrom(node);
    }

    static bool IsParent(SemanticModel model, ExpressionSyntax expression)
      => expression is IdentifierNameSyntax { Identifier.ValueText: "Parent" } or MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Parent" }
         && model.GetSymbolInfo(expression).Symbol is IPropertySymbol { ContainingType: var owner } && owner.ToDisplayString() == Forms + ".Control";

    // The text box, combo box and progress bar items derive from it as well and have a look of their own in a menu.
    static bool IsPlainHost(ITypeSymbol? type) => type?.ToDisplayString() == Forms + ".ToolStripControlHost";

    static ITypeSymbol? ItemsOwner(SemanticModel model, ExpressionSyntax items) => items switch {
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Items", Expression: BaseExpressionSyntax or ThisExpressionSyntax } or IdentifierNameSyntax { Identifier.ValueText: "Items" }
        => model.GetEnclosingSymbol(items.SpanStart)?.ContainingType,
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Items", Expression: var owner } => model.GetTypeInfo(owner).Type,
      _ => null,
    };
  }

  /// <summary>
  /// The base call of the project's own arguments class in converted drawing code: a GDI+ <c>Graphics</c> goes to the
  /// toolkit's paint arguments as its surface (#1030), as a creation of them gets it.
  /// </summary>
  public override SyntaxNode? VisitConstructorInitializer(ConstructorInitializerSyntax node) {
    var visited = (ConstructorInitializerSyntax)base.VisitConstructorInitializer(node)!;
    if (!node.IsKind(SyntaxKind.BaseConstructorInitializer) || model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ContainingType: { } owner }
        || !(owner.ToDisplayString() == Forms + ".PaintEventArgs" || TakesSurface(owner.ToDisplayString())))
      return visited;

    var arguments = visited.ArgumentList.Arguments;
    for (var i = 0; i < arguments.Count; ++i)
      if (model.GetTypeInfo(node.ArgumentList.Arguments[i].Expression).Type?.ToDisplayString() == DrawingGraphics)
        arguments = arguments.Replace(arguments[i], arguments[i].WithExpression(this.SurfaceOf(node.ArgumentList.Arguments[i].Expression, arguments[i].Expression)));
    return visited.WithArgumentList(visited.ArgumentList.WithArguments(arguments));
  }

  /// <summary>Whether <paramref name="node"/> is WinForms' <c>DragEventArgs.Data</c>, as the package's <c>DataObject</c>: the toolkit hands out the object that was dragged (#1030).</summary>
  private ExpressionSyntax? DragData(MemberAccessExpressionSyntax node) {
    if (node.Name.Identifier.ValueText != "Data" || model.GetSymbolInfo(node).Symbol is not IPropertySymbol { ContainingType: { } owner } || owner.ToDisplayString() != Forms + ".DragEventArgs")
      return null;
    _imports.Add(WinFormsMapping.CompatNamespace);
    this.UsesCompat = true;
    this.Record(node, "DragEventArgs.Data", $"Use {WinFormsMapping.CompatPackage}'s DataObject: NativeForms' Data is the object that was dragged, whatever it is.");
    return node.WithExpression((ExpressionSyntax)this.Visit(node.Expression)!).WithName(IdentifierName("DataObject").WithTriviaFrom(node.Name));
  }
}
