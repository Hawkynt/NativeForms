using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A responsive breakpoint of the form (#264, #265): one <c>this.Breakpoints.Add(new Breakpoint("Narrow", 0));</c>
/// statement in <c>InitializeComponent</c>.
/// </summary>
/// <param name="Name">The breakpoint's name.</param>
/// <param name="MinWidth">The smallest client width, in logical pixels, at which it applies.</param>
/// <param name="MinDpiScale">The smallest DPI scale it needs; 0 for any.</param>
/// <param name="Orientation"><c>Landscape</c>, <c>Portrait</c>, or <see langword="null"/> for any.</param>
public sealed record DesignBreakpoint(string Name, int MinWidth, double MinDpiScale = 0, string? Orientation = null) {
  private static readonly string[] _Orientations = ["Any", "Landscape", "Portrait"];

  internal void Validate() {
    if (string.IsNullOrEmpty(this.Name))
      throw new ArgumentException("A breakpoint needs a name.", nameof(this.Name));
    if (this.MinWidth < 0)
      throw new ArgumentException("The minimum width cannot be negative.", nameof(this.MinWidth));
    if (this.MinDpiScale < 0 || double.IsNaN(this.MinDpiScale) || double.IsInfinity(this.MinDpiScale))
      throw new ArgumentException("The minimum DPI scale must be 0 or more.", nameof(this.MinDpiScale));
    if (this.Orientation is { } o && !_Orientations.Contains(o, StringComparer.Ordinal))
      throw new ArgumentException($"'{o}' is not an orientation (Landscape, Portrait).", nameof(this.Orientation));
  }

  internal string Render(string breakpoints) {
    var init = new List<string>();
    if (this.MinDpiScale > 0)
      init.Add("MinDpiScale = " + this.MinDpiScale.ToString("R", CultureInfo.InvariantCulture));
    if (this.Orientation is { } o and not "Any")
      init.Add("Orientation = BreakpointOrientation." + o);

    var creation = $"new Breakpoint({Literal(this.Name)}, {this.MinWidth.ToString(CultureInfo.InvariantCulture)})";
    if (init.Count > 0)
      creation += " { " + string.Join(", ", init) + " }";

    return $"{breakpoints}.Add({creation});";
  }

  internal static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);

  /// <summary>Reads <c>new Breakpoint("Name", 0) { MinDpiScale = 1.5, Orientation = BreakpointOrientation.Portrait }</c>.</summary>
  internal static DesignBreakpoint? TryParse(ExpressionSyntax expression) {
    if (expression is not ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var nameArg, var widthArg] } creation
        || TypeName(creation.Type) != "Breakpoint"
        || nameArg.NameColon is not null || widthArg.NameColon is not null
        || StringOf(nameArg.Expression) is not { Length: > 0 } name
        || widthArg.Expression is not LiteralExpressionSyntax { Token.Value: int width })
      return null;

    var breakpoint = new DesignBreakpoint(name, width);
    foreach (var assignment in creation.Initializer?.Expressions ?? [])
      switch (assignment) {
        case AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "MinDpiScale" }, Right: LiteralExpressionSyntax { Token.Value: var scale } }
          when scale is double or int or float:
          breakpoint = breakpoint with { MinDpiScale = Convert.ToDouble(scale, CultureInfo.InvariantCulture) };
          break;
        case AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.ValueText: "Orientation" }, Right: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } access }
          when TypeName(access.Expression) == "BreakpointOrientation" && _Orientations.Contains(member):
          breakpoint = breakpoint with { Orientation = member == "Any" ? null : member };
          break;
        default:
          return null;
      }

    // A shape the writer would not reproduce stays opaque, so a round trip never changes the file.
    return breakpoint;
  }

  internal static string? StringOf(ExpressionSyntax expression)
    => expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression, Token.ValueText: var text } ? text : null;

  /// <summary>The simple name of a possibly qualified type (<c>Hawkynt.NativeForms.Breakpoint</c> → <c>Breakpoint</c>).</summary>
  internal static string? TypeName(SyntaxNode node) => node switch {
    IdentifierNameSyntax n => n.Identifier.ValueText,
    QualifiedNameSyntax q => q.Right.Identifier.ValueText,
    MemberAccessExpressionSyntax m => m.Name.Identifier.ValueText,
    AliasQualifiedNameSyntax a => a.Name.Identifier.ValueText,
    _ => null,
  };
}

/// <summary>
/// What one property of one component is while a breakpoint is active: one
/// <c>this.AddBreakpointOverride("Narrow", this.sidePanel, "Visible", static c =&gt; c.Visible, static (c, v) =&gt; c.Visible = v, false);</c>
/// statement. The base value stays in the component's ordinary assignment.
/// </summary>
/// <param name="Breakpoint">The breakpoint's name.</param>
/// <param name="Component">The component, or <see cref="DesignDocument.RootName"/> for the form.</param>
/// <param name="Property">The property path (<c>Visible</c>, <c>Padding</c>).</param>
/// <param name="Value">The value while the breakpoint is active.</param>
public sealed record DesignBreakpointOverride(string Breakpoint, string Component, string Property, DesignValue Value) {
  internal string Render(string method, string component)
    => $"{method}({DesignBreakpoint.Literal(this.Breakpoint)}, {component}, {DesignBreakpoint.Literal(this.Property)}, static c => c.{CodeNames.EscapePath(this.Property)}, static (c, v) => c.{CodeNames.EscapePath(this.Property)} = v, {this.Value.Code});";

  /// <summary>The property path a lambda reads (<c>c =&gt; c.A.B</c>) or writes (<c>(c, v) =&gt; c.A.B = v</c>).</summary>
  internal static string? PathOf(ExpressionSyntax lambda, bool write) {
    switch (lambda) {
      case SimpleLambdaExpressionSyntax { Parameter.Identifier.ValueText: var c, ExpressionBody: { } body } when !write:
        return PathFrom(body, c);
      case ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var p0, var p1], ExpressionBody: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var left, Right: IdentifierNameSyntax right } }
        when write && right.Identifier.ValueText == p1.Identifier.ValueText && p0.Type is null && p1.Type is null:
        return PathFrom(left, p0.Identifier.ValueText);
      default:
        return null;
    }
  }

  private static string? PathFrom(ExpressionSyntax expression, string parameter) {
    var parts = new List<string>();
    while (expression is MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } access) {
      parts.Insert(0, name.Identifier.ValueText);
      expression = access.Expression;
    }

    return expression is IdentifierNameSyntax root && root.Identifier.ValueText == parameter && parts.Count > 0 ? string.Join('.', parts) : null;
  }
}
