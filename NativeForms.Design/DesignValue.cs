using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>How the code model understood a property value.</summary>
public enum DesignValueKind {
  /// <summary>A string, character, numeric or boolean literal (a negated number included).</summary>
  Literal,

  /// <summary><c>null</c>.</summary>
  Null,

  /// <summary>
  /// A member of an enum type such as <c>DockStyle.Fill</c>, or several joined by <c>|</c>, optionally cast.
  /// <c>Strings.Ok</c> has the same shape; which names are enum types is supplied by the caller.
  /// </summary>
  Enum,

  /// <summary><c>Color.Name</c>, <c>SystemColors.Name</c> or <c>Color.FromArgb(...)</c> with constant arguments.</summary>
  Color,

  /// <summary><c>new Point/PointF/Size/SizeF/Rectangle/Padding/Font(...)</c> with constant arguments.</summary>
  Constructed,

  /// <summary>Another component of the same form, such as <c>this.button1</c>.</summary>
  ComponentReference,
}

/// <summary>
/// A property value as C# source: its <see cref="Kind"/> and the expression text written to the file.
/// The factories write canonical code; <see cref="Parse"/> accepts only the readable subset.
/// </summary>
/// <param name="Kind">How the value is understood.</param>
/// <param name="Code">The expression, exactly as written to the file.</param>
public sealed record DesignValue(DesignValueKind Kind, string Code) {
  private static readonly HashSet<string> _ConstructedTypes = ["Point", "PointF", "Size", "SizeF", "Rectangle", "RectangleF", "Padding", "Font"];
  private static readonly HashSet<string> _ColorTypes = ["Color", "SystemColors"];

  /// <summary><c>null</c>.</summary>
  public static DesignValue Null { get; } = new(DesignValueKind.Null, "null");

  /// <summary>A string literal, escaped.</summary>
  public static DesignValue String(string value) {
    ArgumentNullException.ThrowIfNull(value);
    return new(DesignValueKind.Literal, SymbolDisplay.FormatLiteral(value, quote: true));
  }

  /// <summary>An integer literal.</summary>
  public static DesignValue Int(int value) => new(DesignValueKind.Literal, value.ToString(CultureInfo.InvariantCulture));

  /// <summary><c>true</c> or <c>false</c>.</summary>
  public static DesignValue Bool(bool value) => new(DesignValueKind.Literal, value ? "true" : "false");

  /// <summary>One enum member, or several joined by <c>|</c>.</summary>
  public static DesignValue Enum(string type, params string[] members) {
    ArgumentException.ThrowIfNullOrWhiteSpace(type);
    if (members is not { Length: > 0 })
      throw new ArgumentException("At least one member is required.", nameof(members));

    return new(DesignValueKind.Enum, string.Join(" | ", members.Select(m => $"{type}.{m}")));
  }

  /// <summary><c>new Point(x, y)</c>.</summary>
  public static DesignValue Point(int x, int y) => Constructed("Point", x, y);

  /// <summary><c>new Size(width, height)</c>.</summary>
  public static DesignValue Size(int width, int height) => Constructed("Size", width, height);

  /// <summary>A reference to another component of the form.</summary>
  public static DesignValue Reference(string component) {
    CodeNames.ThrowIfInvalid(component, nameof(component));
    return new(DesignValueKind.ComponentReference, "this." + CodeNames.Escape(component));
  }

  /// <summary>Parses an expression of the readable subset.</summary>
  /// <exception cref="ArgumentException">The text is not a single expression of the readable subset.</exception>
  /// <param name="code">The expression.</param>
  /// <param name="isEnumType">Tells enum types from other types by simple name (<c>DockStyle</c> yes, <c>Strings</c> no);
  /// <see langword="null"/> uses the toolkit's known enums until the design-time catalog provides them.</param>
  public static DesignValue Parse(string code, Func<string, bool>? isEnumType = null) {
    ArgumentNullException.ThrowIfNull(code);
    var expression = SyntaxFactory.ParseExpression(code);
    if (expression.ContainsDiagnostics || expression.FullSpan.Length != code.Length)
      throw new ArgumentException($"'{code}' is not a C# expression.", nameof(code));

    return Classify(expression, new(static _ => false, isEnumType ?? KnownEnums.Contains))
      ?? throw new ArgumentException($"'{code}' is outside the readable subset; the designer cannot model it.", nameof(code));
  }

  private static DesignValue Constructed(string type, int a, int b)
    => new(DesignValueKind.Constructed, string.Create(CultureInfo.InvariantCulture, $"new {type}({a}, {b})"));

  /// <summary>Classifies an expression, or returns <see langword="null"/> when it is outside the subset.</summary>
  internal static DesignValue? Classify(ExpressionSyntax expression, ValueScope scope) {
    var kind = KindOf(expression, scope);
    return kind is { } k ? new(k, expression.ToString()) : null;
  }

  private static DesignValueKind? KindOf(ExpressionSyntax expression, ValueScope scope) {
    switch (expression) {
      case LiteralExpressionSyntax literal:
        return literal.IsKind(SyntaxKind.NullLiteralExpression) ? DesignValueKind.Null
          : literal.IsKind(SyntaxKind.DefaultLiteralExpression) ? null
          : DesignValueKind.Literal;

      case PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression or (int)SyntaxKind.UnaryPlusExpression, Operand: LiteralExpressionSyntax operand }
        when operand.IsKind(SyntaxKind.NumericLiteralExpression):
        return DesignValueKind.Literal;

      case ParenthesizedExpressionSyntax parenthesized:
        return KindOf(parenthesized.Expression, scope);

      case CastExpressionSyntax cast:
        return KindOf(cast.Expression, scope) is { } inner and (DesignValueKind.Literal or DesignValueKind.Enum) ? inner : null;

      case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.BitwiseOrExpression):
        return KindOf(binary.Left, scope) == DesignValueKind.Enum && KindOf(binary.Right, scope) == DesignValueKind.Enum
          ? DesignValueKind.Enum
          : null;

      case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member when scope.IsComponent(member.Name.Identifier.ValueText):
        return DesignValueKind.ComponentReference;

      case MemberAccessExpressionSyntax member when IsDottedName(member.Expression) && member.Name is IdentifierNameSyntax:
        return _ColorTypes.Contains(LastIdentifier(member.Expression)) ? DesignValueKind.Color
          : scope.IsEnumType(LastIdentifier(member.Expression)) ? DesignValueKind.Enum
          : null;

      case IdentifierNameSyntax identifier when scope.IsComponent(identifier.Identifier.ValueText):
        return DesignValueKind.ComponentReference;

      case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callee } invocation
        when callee.Name.Identifier.ValueText == "FromArgb" && IsDottedName(callee.Expression) && LastIdentifier(callee.Expression) == "Color"
          && AllConstant(invocation.ArgumentList.Arguments, scope):
        return DesignValueKind.Color;

      case ObjectCreationExpressionSyntax { Initializer: null, ArgumentList: { } arguments } creation
        when _ConstructedTypes.Contains(LastIdentifier(creation.Type)) && AllConstant(arguments.Arguments, scope):
        return DesignValueKind.Constructed;

      default:
        return null;
    }
  }

  private static bool AllConstant(SeparatedSyntaxList<ArgumentSyntax> arguments, ValueScope scope) {
    foreach (var argument in arguments)
      if (argument.NameColon is not null || argument.RefKindKeyword.RawKind != 0
          || KindOf(argument.Expression, scope) is not (DesignValueKind.Literal or DesignValueKind.Enum))
        return false;

    return true;
  }

  private static bool IsDottedName(ExpressionSyntax expression) => expression switch {
    IdentifierNameSyntax => true,
    AliasQualifiedNameSyntax => true,
    QualifiedNameSyntax => true,
    MemberAccessExpressionSyntax { Name: IdentifierNameSyntax } m => IsDottedName(m.Expression),
    _ => false,
  };

  /// <summary>The right-most identifier of a dotted name or type (<c>System.Drawing.Point</c> gives <c>Point</c>).</summary>
  internal static string LastIdentifier(ExpressionSyntax expression) => expression switch {
    SimpleNameSyntax s => s.Identifier.ValueText,
    QualifiedNameSyntax q => q.Right.Identifier.ValueText,
    AliasQualifiedNameSyntax a => a.Name.Identifier.ValueText,
    MemberAccessExpressionSyntax m => m.Name.Identifier.ValueText,
    _ => string.Empty,
  };
}

/// <summary>Which simple names are components and which are enum types, for classifying a value.</summary>
internal readonly record struct ValueScope(Func<string, bool> IsComponent, Func<string, bool> IsEnumType);

/// <summary>
/// The enum types of the toolkit and the common Windows Forms ones, by simple name: the default answer to
/// "is this an enum?" until the generated design-time catalog (#111) supplies the real member knowledge.
/// </summary>
internal static class KnownEnums {
  private static readonly HashSet<string> _Names = [
    "AccessibleRole", "AnchorStyles", "Appearance", "AutoCompleteMode", "AutoScaleMode", "AutoSizeMode", "BorderStyle",
    "CharacterCasing", "CheckState", "ComboBoxStyle", "ContentAlignment", "DataGridViewAutoSizeColumnMode",
    "DataGridViewColumnSortMode", "DataGridViewEditMode", "DateTimePickerFormat", "DialogResult", "DockStyle",
    "FixedPanel", "FlatStyle", "FlowDirection", "FontStyle", "FormBorderStyle", "FormStartPosition", "FormWindowState",
    "GraphicsUnit", "HorizontalAlignment", "ImageLayout", "ImeMode", "Keys", "LeftRightAlignment", "ListViewView",
    "Orientation", "PictureBoxSizeMode", "ProgressBarStyle", "RightToLeft", "ScrollBars", "SelectionMode", "SizeGripStyle",
    "SizeType", "SortOrder", "TabAlignment", "TabAppearance", "TextImageRelation", "TickStyle", "ToolStripItemDisplayStyle",
    "View",
  ];

  public static bool Contains(string name) => _Names.Contains(name);
}
