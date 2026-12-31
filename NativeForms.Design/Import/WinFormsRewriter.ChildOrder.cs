using System.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// The first child of a Windows Forms container is on top, and a filling one docks at its turn, under the children docked
// after it (#1165). The toolkit has the last child on top and fills what is left. A container says it keeps the order of
// Windows Forms where the difference can show: children that overlap, a fill after a docked child, or an order only known
// at run time.
internal sealed partial class WinFormsRewriter {
  private const string ChildOrderReason = "Keep the order of Windows Forms: the first child is on top, and a filling child docks at its turn, under the children before it.";
  private const string ChildOrderByHand = "Docks or stacks its children as Windows Forms does only with ChildOrder = ContainerChildOrder.WindowsForms. Set it before this.";

  /// <summary>The statements that add the first child of a container that needs the order, with the container.</summary>
  private Dictionary<SyntaxNode, List<ExpressionSyntax?>>? _childOrders;

  private sealed class OrderedChild {
    public readonly List<string?> Docks = [];
    public Point? Location = Point.Empty;
    public Size? Size;
    public string Default = "None";
    public bool Coded;

    public bool Fills => this.Docks.Count == 0 ? this.Default == "Fill" : this.Docks.Exists(static d => d is null or "Fill");
    public bool Edged => this.Docks.Count == 0 ? this.Default is not ("None" or "Fill") : this.Docks.Exists(static d => d is null or "Top" or "Bottom" or "Left" or "Right");
    public bool Floats => this.Docks.Count == 0 ? this.Default == "None" : this.Docks.Contains("None");

    /// <summary>What it covers as far as the code says; a child docked to the top or left covers that strip.</summary>
    public Rectangle Area => (this.Docks.Count == 0 ? this.Default : this.Docks[^1]) switch {
      "None" when this is { Location: { } at, Size: { } size } => new(at, size),
      "Top" when this.Size is { } size => new(0, 0, short.MaxValue, size.Height),
      "Left" when this.Size is { } size => new(0, 0, size.Width, short.MaxValue),
      _ => Rectangle.Empty,
    };
  }

  private sealed class OrderedContainer {
    public readonly List<OrderedChild> Children = [];
    public readonly List<(SyntaxNode Node, ExpressionSyntax? Receiver, bool Designer)> Adds = [];
    public bool Reordered;

    public bool NeedsOrder {
      get {
        var children = this.Children.Distinct().ToArray();
        if (this.Reordered || this.Adds.Exists(static a => !a.Designer) || Array.Exists(children, static c => c.Coded)) {
          // The order is only known at run time.
          if (Array.Exists(children, c => c.Fills && Array.Exists(children, o => o != c && (o.Edged || o.Floats)))
              || this.Reordered && children.Count(static c => c.Edged) > 1)
            return true;
        } else
          for (var i = 0; i < children.Length; ++i)
            for (var j = i + 1; j < children.Length; ++j)
              if (children[i].Edged && children[j].Fills || children[i].Floats && children[j].Fills || children[i].Fills && children[j].Floats)
                return true;

        for (var i = 0; i < children.Length; ++i)
          for (var j = i + 1; j < children.Length; ++j)
            if ((children[i].Floats || children[j].Floats) && children[i].Area.IntersectsWith(children[j].Area))
              return true;
        return false;
      }
    }
  }

  /// <summary>The opt-ins after a statement that adds the first child to a container.</summary>
  private IEnumerable<StatementSyntax> ChildOrderStatements(StatementSyntax statement) {
    if (_childOrders is null) {
      _childOrders = [];
      foreach (var type in model.SyntaxTree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        this.PlanChildOrders(type, _childOrders);
    }

    if (!_childOrders.TryGetValue(statement, out var receivers))
      yield break;

    var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    foreach (var receiver in receivers) {
      this.Record(statement, receiver?.ToString() ?? "Controls", ChildOrderReason);
      var target = receiver is null ? "" : ((ExpressionSyntax)this.Visit(receiver)!).WithoutTrivia() + ".";
      yield return ParseStatement($"{target}ChildOrder = global::{Toolkit}.ContainerChildOrder.WindowsForms;\n").WithLeadingTrivia(indent);
    }
  }

  private void PlanChildOrders(ClassDeclarationSyntax declaration, Dictionary<SyntaxNode, List<ExpressionSyntax?>> plan) {
    if (model.GetDeclaredSymbol(declaration) is not { } type)
      return;

    var containers = new Dictionary<string, OrderedContainer>(StringComparer.Ordinal);
    var children = new Dictionary<string, OrderedChild>(StringComparer.Ordinal);
    var moved = new List<string>();
    foreach (var part in type.DeclaringSyntaxReferences.Select(static r => r.GetSyntax())) {
      var of = part.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(part.SyntaxTree);
      foreach (var node in part.DescendantNodes(n => n == part || n is not TypeDeclarationSyntax))
        switch (node) {
          case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var method, Expression: var target } } call:
            if (method is "BringToFront" or "SendToBack")
              moved.Add(OrderKey(target, of));
            else if (method is "Add" or "AddRange" or "SetChildIndex" && ControlsOf(target) is { } owner)
              Join(owner.Item1, method, call, of);
            break;
          case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } set when DesignValue.LastIdentifier(set.Left) is "Dock" or "Location" or "Size" or "Bounds" or "Parent":
            Assign(set, of);
            break;
        }
    }

    foreach (var container in containers.Values) {
      container.Reordered |= moved.Exists(m => children.TryGetValue(m, out var child) && container.Children.Contains(child));
      if (!container.NeedsOrder)
        continue;

      // The designer adds before any other code runs.
      var adds = container.Adds.Exists(static a => a.Designer) ? container.Adds.Where(static a => a.Designer).Take(1)
        : container.Adds.OrderBy(static a => AddingStatement(a.Node) is null).DistinctBy(static a => a.Node.FirstAncestorOrSelf<MemberDeclarationSyntax>());
      foreach (var (node, receiver, _) in adds) {
        if (node.SyntaxTree != model.SyntaxTree)
          continue;

        if (AddingStatement(node) is not { } statement) {
          this.Record(node, receiver?.ToString() ?? "Controls", ChildOrderByHand, MigrationOutcome.NeedsAttention);
          continue;
        }

        if (!plan.TryGetValue(statement, out var receivers))
          plan[statement] = receivers = [];
        receivers.Add(receiver);
      }
    }

    OrderedChild ChildAt(ExpressionSyntax expression, SemanticModel of) {
      var key = OrderKey(expression, of);
      if (children.TryGetValue(key, out var known))
        return known;

      var child = children[key] = new() { Default = DefaultDock(of.GetTypeInfo(expression).Type) };
      if (expression is BaseObjectCreationExpressionSyntax creation)
        foreach (var set in creation.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [])
          SetOn(child, set, of);
      return child;
    }

    void Join(ExpressionSyntax? owner, string method, InvocationExpressionSyntax call, SemanticModel of) {
      if ((owner is null ? type : of.GetTypeInfo(owner).Type) is not { } kind || !OrdersChildren(kind) || owner is not null && !IsPlain(owner))
        return;

      var key = owner is null ? "this" : OrderKey(owner, of);
      if (!containers.TryGetValue(key, out var container))
        containers[key] = container = new();
      if (method == "SetChildIndex") {
        container.Reordered = true;
        return;
      }

      container.Adds.Add((call, owner, InDesigner(call)));
      foreach (var added in Added(call, method))
        container.Children.Add(ChildAt(added, of));
    }

    void Assign(AssignmentExpressionSyntax set, SemanticModel of) {
      if (set.Left is MemberAccessExpressionSyntax { Expression: not (ThisExpressionSyntax or BaseExpressionSyntax) and var receiver }) {
        if (!Derives(of.GetTypeInfo(receiver).Type, Forms + ".Control"))
          return;

        var child = ChildAt(receiver, of);
        if (DesignValue.LastIdentifier(set.Left) != "Parent") {
          SetOn(child, set, of);
          return;
        }

        if (set.Right is not LiteralExpressionSyntax && of.GetTypeInfo(set.Right).Type is { } parent && OrdersChildren(parent) && IsPlain(set.Right)) {
          var key = OrderKey(set.Right, of);
          if (!containers.TryGetValue(key, out var container))
            containers[key] = container = new();
          container.Adds.Add((set, set.Right, InDesigner(set)));
          container.Children.Add(child);
        }
      } else if (set.Parent is InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation }) {
        // What the initializer of a variable's creation sets, sets it on the variable; an unnamed one reads it when it is added.
        var name = creation.Parent switch {
          AssignmentExpressionSyntax { Left: var left } when left is not IdentifierNameSyntax || creation.Parent.Parent is not InitializerExpressionSyntax => OrderKey(left, of),
          EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable } => OrderKey(variable.Identifier.ValueText, variable, of.GetDeclaredSymbol(variable)),
          _ => null,
        };
        if (name is null || !Derives(of.GetTypeInfo(creation).Type, Forms + ".Control"))
          return;

        if (!children.TryGetValue(name, out var child))
          children[name] = child = new() { Default = DefaultDock(of.GetTypeInfo(creation).Type) };
        SetOn(child, set, of);
      }
    }
  }

  private static void SetOn(OrderedChild child, AssignmentExpressionSyntax set, SemanticModel of) {
    var name = DesignValue.LastIdentifier(set.Left);
    if (name == "Dock") {
      child.Docks.Add(set.Right is MemberAccessExpressionSyntax or IdentifierNameSyntax && DesignValue.LastIdentifier(set.Right) is "None" or "Fill" or "Top" or "Bottom" or "Left" or "Right" ? DesignValue.LastIdentifier(set.Right) : null);
      child.Coded |= !InDesigner(set);
      return;
    }

    if (name is "Location" or "Bounds")
      child.Location = null; // until the code says where
    if (set.Right is not BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: var arguments })
      return;

    var values = arguments.Select(a => of.GetConstantValue(a.Expression) is { HasValue: true, Value: int number } ? number : (int?)null).ToArray();
    switch (name, values) {
      case ("Location", [{ } x, { } y]):
        child.Location = new(x, y);
        break;
      case ("Size", [{ } width, { } height]):
        child.Size = new(width, height);
        break;
      case ("Bounds", [{ } x, { } y, { } width, { } height]):
        (child.Location, child.Size) = (new(x, y), new(width, height));
        break;
    }
  }

  /// <summary>The statement of a block an opt-in can follow, unless a lambda without one adds the child.</summary>
  private static StatementSyntax? AddingStatement(SyntaxNode node)
    => node.Ancestors().TakeWhile(static a => a is not (AnonymousFunctionExpressionSyntax or MemberDeclarationSyntax))
      .OfType<StatementSyntax>().FirstOrDefault(static s => s.Parent is BlockSyntax);

  private static bool InDesigner(SyntaxNode node) => node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Identifier.ValueText: "InitializeComponent" };

  /// <summary>The control whose <c>Controls</c> this is: <see langword="null"/> in the outer tuple when it is none, in the inner one for the class itself.</summary>
  private static ValueTuple<ExpressionSyntax?>? ControlsOf(ExpressionSyntax collection) => collection switch {
    IdentifierNameSyntax { Identifier.ValueText: "Controls" } => new(null),
    MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Controls", Expression: ThisExpressionSyntax or BaseExpressionSyntax } => new(null),
    MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Controls", Expression: var owner } => new(owner),
    _ => null,
  };

  private static IEnumerable<ExpressionSyntax> Added(InvocationExpressionSyntax call, string method) {
    var arguments = call.ArgumentList.Arguments;
    if (method == "Add")
      return arguments.Take(1).Select(static a => a.Expression);

    return arguments is [{ Expression: var only }]
      ? only switch {
        ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
        ImplicitArrayCreationExpressionSyntax { Initializer: var initializer } => initializer.Expressions,
        CollectionExpressionSyntax list => list.Elements.OfType<ExpressionElementSyntax>().Select(static e => e.Expression),
        _ => [only],
      }
      : arguments.Select(static a => a.Expression);
  }

  /// <summary>Whether the toolkit's class of this container has a <c>ChildOrder</c> and docks its children.</summary>
  private static bool OrdersChildren(ITypeSymbol type)
    => (Derives(type, Forms + ".Panel") || Derives(type, Forms + ".UserControl") || Derives(type, Forms + ".Form") || Derives(type, Forms + ".GroupBox"))
      && !Derives(type, FlowPanel) && !Derives(type, Forms + ".TableLayoutPanel");

  private static string DefaultDock(ITypeSymbol? type)
    => Derives(type, Forms + ".StatusStrip") || Derives(type, Forms + ".StatusBar") ? "Bottom"
      : Derives(type, Forms + ".ToolStrip") || Derives(type, Forms + ".ToolBar") ? "Top"
      : Derives(type, Forms + ".Splitter") ? "Left"
      : "None";

  /// <summary>What names a control in all parts of a class: the text without <c>this</c>, a local with its member, a creation with its place.</summary>
  private static string OrderKey(ExpressionSyntax expression, SemanticModel of) {
    if (expression is ThisExpressionSyntax or BaseExpressionSyntax)
      return "this";
    if (expression is BaseObjectCreationExpressionSyntax)
      return $"{expression.SyntaxTree.FilePath}:{expression.SpanStart}";

    var root = expression;
    while (root is MemberAccessExpressionSyntax { Expression: var inner })
      root = inner;
    var text = expression.WithoutTrivia().ToString();
    return OrderKey(text.StartsWith("this.", StringComparison.Ordinal) ? text[5..] : text, expression, root is IdentifierNameSyntax ? of.GetSymbolInfo(root).Symbol : null);
  }

  private static string OrderKey(string text, SyntaxNode at, ISymbol? root)
    => root is ILocalSymbol or IParameterSymbol ? $"{at.FirstAncestorOrSelf<MemberDeclarationSyntax>()?.SpanStart}:{at.SyntaxTree.FilePath}:{text}" : text;
}
