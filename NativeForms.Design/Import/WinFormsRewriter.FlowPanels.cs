using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Two looks of a Windows Forms flow panel the toolkit does not share (#1165). A flow from the right (the bottom) puts its
// children off by the left (top) padding once more: the same padding, all of it on the right (bottom), gives that place. And
// a flow break counts only while the panel wraps: one of a panel that never does is left out.
internal sealed partial class WinFormsRewriter {
  private const string FlowPanel = Forms + ".FlowLayoutPanel";

  /// <summary>The padding that puts the children of a flow from the right or the bottom where Windows Forms does.</summary>
  private ExpressionSyntax? FlowPadding(AssignmentExpressionSyntax node) {
    if (this.FlowMember(node, model) is not { Name: "Padding", Panel: var panel } || this.FlowValues(panel, node, "FlowDirection") is not { Count: > 0 } directions)
      return null;

    var names = directions.Select(static d => d.Value is MemberAccessExpressionSyntax or IdentifierNameSyntax ? DesignValue.LastIdentifier(d.Value) : "").Distinct(StringComparer.Ordinal).ToArray();
    if (!names.Any(static n => n is not ("LeftToRight" or "TopDown")))
      return null;

    if (names is not ["RightToLeft" or "BottomUp"] || Sides(node.Right, model) is not [var left, var top, var right, var bottom]) {
      if (Sides(node.Right, model) is not [0, 0, 0, 0])
        this.Record(node, node.Left.ToString(), "Windows Forms puts the children of a flow from the right (the bottom) off by the left (top) padding once more. Where the panel flows that way, add the left padding to the right one and set the left to 0 (top and bottom for a flow from the bottom).", MigrationOutcome.NeedsAttention);
      return null;
    }

    var across = names[0] == "RightToLeft";
    if ((across ? left : top) == 0)
      return null;

    this.Record(node, node.Left.ToString(), across
      ? "Keep the look of Windows Forms: a flow from the right puts its children off by the left padding once more, so all of it is on the right."
      : "Keep the look of Windows Forms: a flow from the bottom puts its children off by the top padding once more, so all of it is at the bottom.");
    return ParseExpression($"new global::{Toolkit}.Padding({(across ? $"0, {top}, {left + right}, {bottom}" : $"{left}, 0, {right}, {top + bottom}")})").WithTriviaFrom(node.Right);
  }

  /// <summary>Whether the statement sets a flow break Windows Forms ignores, because the panel never wraps.</summary>
  private bool IgnoredFlowBreak(StatementSyntax statement) {
    if (statement is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax {
          Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SetFlowBreak", Expression: var receiver },
          ArgumentList.Arguments: [{ Expression: var child }, { Expression: var set }],
        } call }
        || !Derives(model.GetTypeInfo(receiver).Type, FlowPanel) || model.GetSymbolInfo(receiver).Symbol is not { } panel
        || this.FlowValues(panel, statement, "WrapContents") is not { Count: > 0 } wraps)
      return false;

    var values = wraps.Select(static w => w.Model.GetConstantValue(w.Value) is { HasValue: true, Value: bool value } ? value : (bool?)null).Distinct().ToArray();
    if (!values.Contains(false) && !values.Contains(null))
      return false;

    if (values is [false] && IsPlain(child) && model.GetConstantValue(set).HasValue) {
      this.Record(call, "SetFlowBreak", "Left out: the panel does not wrap, and Windows Forms ignores the flow breaks of such a panel. NativeForms starts a new line there.");
      return true;
    }

    this.Record(call, "SetFlowBreak", "While WrapContents is off, Windows Forms ignores flow breaks and NativeForms starts a new line at them. Set the break only while the panel wraps.", MigrationOutcome.NeedsAttention);
    return false;
  }

  /// <summary>The member of a flow panel an assignment sets, and the variable, field or class that is the panel.</summary>
  private (ISymbol Panel, string Name)? FlowMember(AssignmentExpressionSyntax node, SemanticModel of) {
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression))
      return null;

    switch (node.Left) {
      case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax, Name.Identifier.ValueText: var own }:
        return Own(own);
      case MemberAccessExpressionSyntax { Expression: var receiver, Name.Identifier.ValueText: var name }:
        return Derives(of.GetTypeInfo(receiver).Type, FlowPanel) && of.GetSymbolInfo(receiver).Symbol is { } variable ? (variable, name) : null;
      case IdentifierNameSyntax { Identifier.ValueText: var name } when node.Parent is InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation }:
        if (!Derives(of.GetTypeInfo(creation).Type, FlowPanel))
          return null;
        var created = creation.Parent switch {
          AssignmentExpressionSyntax { Left: var left } => of.GetSymbolInfo(left).Symbol,
          EqualsValueClauseSyntax { Parent: { } declared } => of.GetDeclaredSymbol(declared),
          _ => null,
        };
        // One that goes straight into a collection has nothing but its initializer.
        return (created ?? of.GetTypeInfo(creation).Type!, name);
      case IdentifierNameSyntax { Identifier.ValueText: var name }:
        return Own(name);
      default:
        return null;
    }

    (ISymbol, string)? Own(string name)
      => node.FirstAncestorOrSelf<ClassDeclarationSyntax>() is { } owner && of.GetDeclaredSymbol(owner) is { } type && Derives(type, FlowPanel) ? (type, name) : null;
  }

  /// <summary>Every value the code gives <paramref name="member"/> of <paramref name="panel"/>, in all parts of the class around <paramref name="at"/>.</summary>
  private List<(ExpressionSyntax Value, SemanticModel Model)> FlowValues(ISymbol panel, SyntaxNode at, string member) {
    var values = new List<(ExpressionSyntax, SemanticModel)>();
    // An unnamed panel is only what its own initializer says.
    if (panel is ITypeSymbol && at.Parent is InitializerExpressionSyntax initializer) {
      foreach (var set in initializer.Expressions.OfType<AssignmentExpressionSyntax>())
        if (set.Left.ToString() == member)
          values.Add((set.Right, model));
      return values;
    }

    if (at.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } declaration || model.GetDeclaredSymbol(declaration) is not { } type)
      return values;

    foreach (var part in type.DeclaringSyntaxReferences) {
      var of = part.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(part.SyntaxTree);
      foreach (var set in part.GetSyntax().DescendantNodes().OfType<AssignmentExpressionSyntax>())
        if (DesignValue.LastIdentifier(set.Left) == member && this.FlowMember(set, of) is { Panel: var found } && SymbolEqualityComparer.Default.Equals(found, panel))
          values.Add((set.Right, of));
    }

    return values;
  }

  /// <summary>Left, top, right and bottom of a <c>new Padding(…)</c> of constants.</summary>
  private static int[]? Sides(ExpressionSyntax value, SemanticModel of) {
    if (value is not BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: var arguments, Initializer: null })
      return value.ToString().EndsWith("Padding.Empty", StringComparison.Ordinal) ? [0, 0, 0, 0] : null;

    var sides = arguments.Select(a => of.GetConstantValue(a.Expression) is { HasValue: true, Value: int side } ? side : (int?)null).ToArray();
    return sides switch {
      [] => [0, 0, 0, 0],
      [{ } all] => [all, all, all, all],
      [{ } left, { } top, { } right, { } bottom] => [left, top, right, bottom],
      _ => null,
    };
  }
}
