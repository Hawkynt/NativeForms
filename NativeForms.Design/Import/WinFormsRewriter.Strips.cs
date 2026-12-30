using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Strips handed around as ToolStrip (#1030). In WinForms every strip is one: the menu bar, the status bar, the
// drop-downs and context menus. In the toolkit the bars share ToolStripBase and all of them IToolStrip. So a
// declaration of the project's code that takes another strip than a tool strip becomes the type that fits; what
// flows from it into another declaration widens that one too.
internal sealed partial class WinFormsRewriter {
  private const string SourceStrip = Forms + ".ToolStrip";

  /// <summary>How wide a declaration has to be.</summary>
  private enum StripWidth { ToolStrip, AnyBar, AnyStrip }

  /// <summary>A declaration of the project whose type names <c>ToolStrip</c>, or a <c>var</c> of one.</summary>
  private sealed class StripSlot {
    public readonly List<SyntaxNode> Names = [];
    /// <summary>The members read on it, and whether it goes where only a control or a framework strip fits.</summary>
    public readonly HashSet<string> Members = new(StringComparer.Ordinal);
    public bool NeedsControl, NeedsToolStrip;
    public StripWidth Width;
  }

  /// <summary>Plans the declarations and type tests that name <c>ToolStrip</c>.</summary>
  private static void Strips(CSharpCompilation original, List<(SyntaxNode Root, SemanticModel Model)> files, Dictionary<SyntaxNode, PlannedEdit> plan) {
    if (files.Count == 0)
      return;

    var slots = new Dictionary<ISymbol, StripSlot>(SymbolEqualityComparer.Default);
    foreach (var (root, model) in files)
      foreach (var name in StripNames(root, model))
        foreach (var symbol in Declared(name, model))
          (slots.TryGetValue(symbol, out var slot) ? slot : slots[symbol] = new()).Names.Add(name);
    foreach (var (root, model) in files)
      foreach (var node in root.DescendantNodes())
        if ((node is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } } or ForEachStatementSyntax { Type.IsVar: true })
            && model.GetDeclaredSymbol(node) is ILocalSymbol local && Mentions(local.Type))
          slots.TryAdd(local, new());

    var flows = new List<(ISymbol? From, StripWidth Width, ISymbol To)>();
    foreach (var (root, model) in files)
      foreach (var node in root.DescendantNodes())
        Flows(node, model, slots, flows);

    foreach (var (from, width, to) in flows)
      if (from is null && width > slots[to].Width)
        slots[to].Width = width;
    Widen(flows, slots.ToDictionary(static s => s.Key, static s => s.Value.Width, SymbolEqualityComparer.Default), slots, apply: true);

    // A public method's strip can come from another project, which is converted on its own: as wide as its code allows.
    foreach (var symbol in slots.Keys.ToList())
      if (symbol is IParameterSymbol { Type: var type, ContainingSymbol: IMethodSymbol { DeclaredAccessibility: Accessibility.Public, IsVirtual: false } method }
          && type.ToDisplayString() == SourceStrip && method.ContainingType is { DeclaredAccessibility: Accessibility.Public } && slots[symbol].Width < StripWidth.AnyStrip
          && !HasBaseOverload(method, ((IParameterSymbol)symbol).Ordinal))
        foreach (var width in (StripWidth[])[StripWidth.AnyStrip, StripWidth.AnyBar]) {
          var tried = slots.ToDictionary(static s => s.Key, static s => s.Value.Width, SymbolEqualityComparer.Default);
          if (width <= tried[symbol])
            break;
          tried[symbol] = width;
          if (Widen(flows, tried, slots, apply: false))
            break;
        }

    foreach (var slot in slots.Values)
      if (slot.Width != StripWidth.ToolStrip)
        foreach (var name in slot.Names)
          plan.TryAdd(name, Retype(slot.Width == StripWidth.AnyBar ? Toolkit + ".ToolStripBase" : Toolkit + ".IToolStrip", "ToolStrip", slot.Width == StripWidth.AnyBar
            ? "Use ToolStripBase: the toolkit's menu bar and status bar are no ToolStrip, but share this base with it."
            : "Use IToolStrip: the toolkit's menus, drop-downs and status bar are no ToolStrip, but every strip is one of these."));

    foreach (var (root, model) in files)
      foreach (var test in root.DescendantNodes().OfType<BinaryExpressionSyntax>())
        PlanTest(test, model, plan);
  }

  /// <summary>
  /// Spreads the widths along the flows. With <paramref name="apply"/> the slots take them whatever their code does, as
  /// the strip that comes in leaves no choice; without, only when every declaration it widens can be used that way.
  /// </summary>
  private static bool Widen(List<(ISymbol? From, StripWidth Width, ISymbol To)> flows, Dictionary<ISymbol, StripWidth> widths, Dictionary<ISymbol, StripSlot> slots, bool apply) {
    for (var changed = true; changed; ) {
      changed = false;
      foreach (var (from, _, to) in flows)
        if (from is not null && widths[from] > widths[to]) {
          widths[to] = widths[from];
          changed = true;
        }
    }

    if (!apply)
      foreach (var (symbol, width) in widths)
        if (width > slots[symbol].Width && !Fits(slots[symbol], width))
          return false;
    foreach (var (symbol, width) in widths)
      slots[symbol].Width = width;
    return true;
  }

  /// <summary>Whether an overload takes a base of <c>ToolStrip</c> in the same place (<c>Style(Control)</c>): a wider type would leave a tool strip to neither.</summary>
  private static bool HasBaseOverload(IMethodSymbol method, int ordinal)
    => method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().Any(other => !SymbolEqualityComparer.Default.Equals(other, method)
         && other.Parameters.Length > ordinal && other.Parameters[ordinal].Type is { SpecialType: not SpecialType.System_Object } type
         && !IsStrip(type) && Derives(method.Parameters[ordinal].Type, type.ToDisplayString()));

  private static bool Fits(StripSlot slot, StripWidth width) {
    if (slot.NeedsToolStrip || slot.NeedsControl && width == StripWidth.AnyStrip)
      return false;
    var type = ToolkitTypes.Value.GetTypeByMetadataName(width == StripWidth.AnyBar ? Toolkit + ".ToolStripBase" : Toolkit + ".IToolStrip")!;
    return slot.Members.All(m => {
      for (var t = type; t is not null; t = t.BaseType)
        if (t.GetMembers(m).Any(static s => s.DeclaredAccessibility == Accessibility.Public))
          return true;
      return false;
    });
  }

  private static IEnumerable<SyntaxNode> StripNames(SyntaxNode root, SemanticModel model)
    => root.DescendantNodes().OfType<IdentifierNameSyntax>()
      .Where(n => n.Identifier.ValueText == "ToolStrip" && model.GetSymbolInfo(n).Symbol is INamedTypeSymbol type && type.ToDisplayString() == SourceStrip)
      .Select(static n => n.Parent is QualifiedNameSyntax qualified && qualified.Right == n ? (SyntaxNode)qualified : n);

  /// <summary>The declarations a type name belongs to: also the one a creation of its type is assigned to in its declaration or in the constructor.</summary>
  private static IEnumerable<ISymbol> Declared(SyntaxNode name, SemanticModel model) {
    var type = name;
    while (type.Parent is TypeArgumentListSyntax or GenericNameSyntax or NullableTypeSyntax or ArrayTypeSyntax or QualifiedNameSyntax or AliasQualifiedNameSyntax)
      type = type.Parent;
    if (type.Parent is ObjectCreationExpressionSyntax creation) {
      // new ToolStrip() stays one; only a collection of strips is made as wide as what holds it.
      if (type == name)
        return [];
      return creation.Parent switch {
        EqualsValueClauseSyntax { Parent: (VariableDeclaratorSyntax or PropertyDeclarationSyntax) and var owner } when model.GetDeclaredSymbol(owner) is { } symbol => [symbol],
        AssignmentExpressionSyntax assignment when assignment.Right == creation && IsSource(model.GetSymbolInfo(assignment.Left).Symbol) => [model.GetSymbolInfo(assignment.Left).Symbol!],
        _ => [],
      };
    }

    return type.Parent switch {
      ParameterSyntax parameter when model.GetDeclaredSymbol(parameter) is { } symbol && !IsFixed(symbol) => [symbol],
      VariableDeclarationSyntax declaration => declaration.Variables.Select(v => model.GetDeclaredSymbol(v)).OfType<ISymbol>(),
      PropertyDeclarationSyntax property when model.GetDeclaredSymbol(property) is { IsOverride: false } symbol => [symbol],
      ForEachStatementSyntax loop when model.GetDeclaredSymbol(loop) is { } symbol => [symbol],
      _ => [],
    };

    // The parameter of an override, or of a method an interface or a delegate fixes the shape of.
    static bool IsFixed(IParameterSymbol parameter) => parameter.ContainingSymbol is IMethodSymbol method
      && (method.IsOverride || method.MethodKind is MethodKind.AnonymousFunction or MethodKind.DelegateInvoke || method.ContainingType.AllInterfaces.SelectMany(static i => i.GetMembers().OfType<IMethodSymbol>())
        .Any(m => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(m), method)));
  }

  private static bool Mentions(ITypeSymbol? type) => type switch {
    INamedTypeSymbol named => named.ToDisplayString() == SourceStrip || named.TypeArguments.Any(Mentions) || Mentions(named.ContainingType),
    IArrayTypeSymbol array => Mentions(array.ElementType),
    _ => false,
  };

  /// <summary>Collects what flows where at <paramref name="node"/>, and how a declaration is used there.</summary>
  private static void Flows(SyntaxNode node, SemanticModel model, Dictionary<ISymbol, StripSlot> slots, List<(ISymbol?, StripWidth, ISymbol)> flows) {
    switch (node) {
      case ArgumentSyntax argument when model.GetOperation(argument) is IArgumentOperation { Parameter: { } parameter }:
        if (slots.ContainsKey(parameter.OriginalDefinition))
          Flow(argument.Expression, parameter.OriginalDefinition);
        else if (parameter.Type.ToDisplayString() == SourceStrip) {
          var receiver = argument.Parent?.Parent switch {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } => access.Expression,
            ElementAccessExpressionSyntax element => element.Expression,
            _ => null,
          };
          if (parameter.OriginalDefinition.Type is ITypeParameterSymbol && receiver is not null && Slot(receiver) is { } holder)
            Flow(argument.Expression, holder);
          else if (parameter.OriginalDefinition.Type is not ITypeParameterSymbol && Slot(argument.Expression) is { } passed)
            slots[passed].NeedsToolStrip = true;
        }
        break;
      case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment:
        if (Slot(assignment.Left is ElementAccessExpressionSyntax into ? into.Expression : assignment.Left) is { } target
            && Mentions(model.GetTypeInfo(assignment.Right).Type ?? model.GetTypeInfo(assignment.Left).Type) | IsStrip(model.GetTypeInfo(assignment.Right).Type)
            && model.GetTypeInfo(assignment.Left).Type is { } leftType && Mentions(leftType))
          Flow(assignment.Right, target);
        break;
      case EqualsValueClauseSyntax { Parent: (VariableDeclaratorSyntax or PropertyDeclarationSyntax) and var owner } value when model.GetDeclaredSymbol(owner) is { } declared && slots.ContainsKey(declared):
        Flow(value.Value, declared);
        break;
      case ForEachStatementSyntax loop when model.GetDeclaredSymbol(loop) is { } item && slots.ContainsKey(item):
        Flow(loop.Expression, item);
        break;
      case ReturnStatementSyntax { Expression: { } returned } when model.GetEnclosingSymbol(node.SpanStart) is IMethodSymbol { AssociatedSymbol: IPropertySymbol property } && slots.ContainsKey(property):
        Flow(returned, property);
        break;
      case IdentifierNameSyntax identifier when model.GetSymbolInfo(identifier).Symbol is { } symbol && slots.TryGetValue(symbol, out var used): {
        ExpressionSyntax expression = identifier.Parent is MemberAccessExpressionSyntax { Name: var member } qualified && member == identifier ? qualified : identifier;
        var info = model.GetTypeInfo(expression);
        if (info.Type?.ToDisplayString() != SourceStrip)
          break;
        if (expression.Parent is MemberAccessExpressionSyntax access && access.Expression == expression)
          used.Members.Add(access.Name.Identifier.ValueText);
        else if (expression.Parent is ConditionalAccessExpressionSyntax { WhenNotNull: var rest } && rest.DescendantNodesAndSelf().OfType<MemberBindingExpressionSyntax>().FirstOrDefault() is { } bound)
          used.Members.Add(bound.Name.Identifier.ValueText);
        if (info.ConvertedType is { SpecialType: not SpecialType.System_Object } converted && converted.ToDisplayString() != SourceStrip)
          used.NeedsControl = true;
        break;
      }
    }

    void Flow(ExpressionSyntax expression, ISymbol to) {
      expression = Bare(expression);
      if (expression is ConditionalExpressionSyntax choice) {
        Flow(choice.WhenTrue, to);
        Flow(choice.WhenFalse, to);
        return;
      }
      if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } either) {
        Flow(either.Left, to);
        Flow(either.Right, to);
        return;
      }
      if (Slot(expression) is { } from && Mentions(model.GetTypeInfo(expression).Type))
        flows.Add((from, default, to));
      else if (WidthOf(model.GetTypeInfo(expression).Type, model.GetSymbolInfo(expression).Symbol) is var width and not StripWidth.ToolStrip)
        flows.Add((null, width, to));
    }

    // The declaration an expression reads: itself, or the collection it takes a strip from.
    ISymbol? Slot(ExpressionSyntax expression) {
      for (var current = Bare(expression); ; current = Bare(current)) {
        if (model.GetSymbolInfo(current).Symbol is { } symbol && slots.ContainsKey(symbol.OriginalDefinition))
          return symbol.OriginalDefinition;
        switch (current) {
          case MemberAccessExpressionSyntax access when model.GetSymbolInfo(access.Expression).Symbol is not (ITypeSymbol or INamespaceSymbol or null): current = access.Expression; break;
          case InvocationExpressionSyntax call when call.Expression is MemberAccessExpressionSyntax: current = call.Expression; break;
          case ElementAccessExpressionSyntax element: current = element.Expression; break;
          default: return null;
        }
      }
    }
  }

  private static bool IsStrip(ITypeSymbol? type) => Derives(type, SourceStrip);

  /// <summary>How wide a declaration that holds a value of <paramref name="type"/> must be, by what the toolkit has for it.</summary>
  private static StripWidth WidthOf(ITypeSymbol? type, ISymbol? read) {
    if (Derives(type, Forms + ".ToolStripDropDown"))
      return StripWidth.AnyStrip;
    if (Derives(type, Forms + ".MenuStrip") || Derives(type, Forms + ".StatusStrip"))
      return StripWidth.AnyBar;
    if (type?.ToDisplayString() != SourceStrip || read is not (IPropertySymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary }) || IsSource(read))
      return StripWidth.ToolStrip;
    // The framework's own: a renderer paints bars, an item's owner is any strip.
    return read.ContainingType.Name.EndsWith("RenderEventArgs", StringComparison.Ordinal) ? StripWidth.AnyBar : StripWidth.AnyStrip;
  }

  /// <summary>
  /// <c>x is ToolStrip</c> asks for any strip in WinForms, so it does here; a strip a renderer paints is asked for a
  /// drop-down through <c>object</c>, as a bar can never be one in the toolkit.
  /// </summary>
  private static void PlanTest(BinaryExpressionSyntax test, SemanticModel model, Dictionary<SyntaxNode, PlannedEdit> plan) {
    if (!(test.IsKind(SyntaxKind.IsExpression) || test.IsKind(SyntaxKind.AsExpression)) || model.GetSymbolInfo(test.Right).Symbol is not INamedTypeSymbol asked)
      return;
    var tested = model.GetTypeInfo(test.Left).Type;
    if (test.IsKind(SyntaxKind.AsExpression) && Derives(asked, Forms + ".ToolStripDropDown") && WidthOf(tested, model.GetSymbolInfo(Bare(test.Left)).Symbol) == StripWidth.AnyBar) {
      plan.TryAdd(test.Left, (rewriter, node) => {
        rewriter.Record(node, asked.Name, "NativeForms paints a drop-down in its menu's theme, never through the strip renderer, so this is always null.");
        var left = rewriter.Unplanned((ExpressionSyntax)node);
        return CastExpression(PredefinedType(Token(SyntaxKind.ObjectKeyword)), left.WithoutTrivia()).WithTriviaFrom(node);
      });
      return;
    }

    if (!test.IsKind(SyntaxKind.IsExpression) || asked.ToDisplayString() != SourceStrip || tested is null || IsStrip(tested))
      return;
    // Where the code goes on to cast it to ToolStrip, the test has to ask for just that.
    var member = test.FirstAncestorOrSelf<MemberDeclarationSyntax>() ?? test.SyntaxTree.GetRoot();
    if (member.DescendantNodes().Any(n => n is CastExpressionSyntax cast && IsToolStrip(cast.Type) || n is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression } other && IsToolStrip(other.Right)))
      return;
    var bar = Derives(tested, Forms + ".Control");
    plan.TryAdd(test.Right, Retype(bar ? Toolkit + ".ToolStripBase" : Toolkit + ".IToolStrip", "ToolStrip", bar
      ? "Ask for ToolStripBase: the toolkit's menu bar and status bar are no ToolStrip."
      : "Ask for IToolStrip: the toolkit's menus, drop-downs and status bar are no ToolStrip."));

    bool IsToolStrip(ExpressionSyntax type) => model.GetSymbolInfo(type).Symbol is INamedTypeSymbol named && named.ToDisplayString() == SourceStrip;
  }
}
