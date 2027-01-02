using System.Drawing;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Turns a <see cref="DesignValue"/> back into the object it stands for, so the design surface can
/// replay a document onto live controls: literals, enums (flags and casts included), colors, the
/// constructed geometry types and component references. Anything else is refused, and the property
/// keeps its default on the surface.
/// </summary>
public static class DesignValueConverter {
  /// <summary>Converts a value to an instance of <paramref name="targetType"/>.</summary>
  /// <param name="value">The value as the document holds it.</param>
  /// <param name="targetType">The property's type.</param>
  /// <param name="resolveComponent">Finds the live instance of a referenced component, or <see langword="null"/>.</param>
  /// <param name="result">The converted value.</param>
  /// <returns>Whether the value could be converted.</returns>
  public static bool TryConvert(DesignValue value, Type targetType, Func<string, object?>? resolveComponent, out object? result) {
    ArgumentNullException.ThrowIfNull(value);
    ArgumentNullException.ThrowIfNull(targetType);
    result = null;
    value = value.Plain;
    var target = Nullable.GetUnderlyingType(targetType) ?? targetType;
    var nullable = !targetType.IsValueType || target != targetType;
    try {
      var expression = SyntaxFactory.ParseExpression(value.Code);
      if (expression.ContainsDiagnostics)
        return false;

      if (value.Kind == DesignValueKind.ComponentReference) {
        result = resolveComponent?.Invoke(ReferencedName(expression));
        return result is not null && targetType.IsInstanceOfType(result);
      }

      var evaluated = Evaluate(expression, target);
      if (evaluated is null)
        return nullable && value.Kind == DesignValueKind.Null;

      result = Coerce(evaluated, target);
      return result is not null;
    } catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or ArgumentException) {
      result = null;
      return false;
    }
  }

  /// <summary>Converts a constant expression as written, without a document's value around it.</summary>
  internal static bool TryConvert(ExpressionSyntax expression, Type targetType, out object? result) {
    result = null;
    var target = Nullable.GetUnderlyingType(targetType) ?? targetType;
    if (expression.ContainsDiagnostics)
      return false;
    if (expression.IsKind(SyntaxKind.NullLiteralExpression))
      return !targetType.IsValueType || target != targetType;

    try {
      return Evaluate(expression, target) is { } evaluated && (result = Coerce(evaluated, target)) is not null;
    } catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or ArgumentException) {
      return false;
    }
  }

  private static string ReferencedName(ExpressionSyntax expression) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } m => m.Name.Identifier.ValueText,
    IdentifierNameSyntax i => i.Identifier.ValueText,
    _ => string.Empty,
  };

  /// <summary>Evaluates a constant expression; <paramref name="expected"/> resolves enum member names.</summary>
  private static object? Evaluate(ExpressionSyntax expression, Type expected) {
    switch (expression) {
      case LiteralExpressionSyntax literal:
        return literal.Token.Value;

      case PrefixUnaryExpressionSyntax prefix when Evaluate(prefix.Operand, expected) is { } operand:
        return prefix.IsKind(SyntaxKind.UnaryMinusExpression) ? Negate(operand) : operand;

      case ParenthesizedExpressionSyntax parenthesized:
        return Evaluate(parenthesized.Expression, expected);

      case CastExpressionSyntax cast:
        return CastTo(Evaluate(cast.Expression, expected), cast.Type is PredefinedTypeSyntax p ? p.Keyword.ValueText : DesignValue.LastIdentifier(cast.Type), expected);

      case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.BitwiseOrExpression) && expected.IsEnum:
        var left = Evaluate(binary.Left, expected);
        var right = Evaluate(binary.Right, expected);
        return left is null || right is null ? null : Enum.ToObject(expected, ToInt64(left) | ToInt64(right));

      // The designer breaks a long text into literals.
      case BinaryExpressionSyntax joined when joined.IsKind(SyntaxKind.AddExpression):
        return Evaluate(joined.Left, expected) is string head && Evaluate(joined.Right, expected) is string tail ? head + tail : null;

      case MemberAccessExpressionSyntax member:
        return Member(DesignValue.LastIdentifier(member.Expression), member.Name.Identifier.ValueText, expected);

      case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "FromArgb" } } invocation:
        var argb = Arguments(invocation.ArgumentList.Arguments);
        return argb.Length switch {
          1 => Color.FromArgb(argb[0]),
          3 => Color.FromArgb(argb[0], argb[1], argb[2]),
          4 => Color.FromArgb(argb[0], argb[1], argb[2], argb[3]),
          _ => null,
        };

      case ObjectCreationExpressionSyntax creation when DesignValue.LastIdentifier(creation.Type) == "DataGridViewCellStyle":
        return CellStyle(creation.Initializer);

      case ObjectCreationExpressionSyntax { ArgumentList: { } parts } gradient when DesignValue.LastIdentifier(gradient.Type) is "LinearGradientFill" or "RadialGradientFill":
        return Gradient(DesignValue.LastIdentifier(gradient.Type), parts.Arguments, gradient.Initializer);

      case ObjectCreationExpressionSyntax { ArgumentList: { } list } creation:
        return Construct(DesignValue.LastIdentifier(creation.Type), list.Arguments);

      case ArrayCreationExpressionSyntax { Initializer: { } strings } when expected == typeof(string[]):
        return strings.Expressions.Select(static e => e is LiteralExpressionSyntax { Token.Value: string text } ? text : null).ToArray() is var lines && !lines.Contains(null)
            ? lines
            : null;

      case ArrayCreationExpressionSyntax { Initializer: { } numbers } when expected == typeof(float[]):
        return numbers.Expressions.Select(static e => Single(e)).ToArray();

      default:
        return null;
    }
  }

  private static object? Member(string type, string name, Type expected) {
    if (type == "Color" && name == "Empty")
      return Color.Empty;
    if (type is "Double" or "double" or "Single" or "float" && name is "NaN" or "MaxValue" or "MinValue") {
      var single = type is "Single" or "float";
      return name switch {
        "NaN" => double.NaN,
        "MaxValue" => single ? float.MaxValue : double.MaxValue,
        _ => single ? float.MinValue : double.MinValue,
      };
    }

    if (type is "Color" or "SystemColors")
      return Enum.TryParse<KnownColor>(name, out var known) ? Color.FromKnownColor(known) : null;

    return expected.IsEnum && expected.Name == type ? Enum.Parse(expected, name) : null;
  }

  private static object? Construct(string type, SeparatedSyntaxList<ArgumentSyntax> arguments) {
    if (type is "PointF" or "SizeF" or "RectangleF") {
      var f = new float[arguments.Count];
      for (var i = 0; i < f.Length; ++i)
        f[i] = Convert.ToSingle(Evaluate(arguments[i].Expression, typeof(float)), CultureInfo.InvariantCulture);

      return (type, f.Length) switch {
        ("PointF", 2) => new PointF(f[0], f[1]),
        ("SizeF", 2) => new SizeF(f[0], f[1]),
        ("RectangleF", 4) => new RectangleF(f[0], f[1], f[2], f[3]),
        _ => null,
      };
    }

    if (type == "Font" && arguments.Count is 2 or 3 && Evaluate(arguments[0].Expression, typeof(string)) is string family) {
      var size = Convert.ToSingle(Evaluate(arguments[1].Expression, typeof(float)), CultureInfo.InvariantCulture);
      var style = arguments.Count == 3 ? Evaluate(arguments[2].Expression, typeof(Drawing.FontStyle)) : Drawing.FontStyle.Regular;
      return style is Drawing.FontStyle s ? new Drawing.Font(family, size, s) : null;
    }

    var a = Arguments(arguments);
    return (type, a.Length) switch {
      ("Point", 2) => new Point(a[0], a[1]),
      ("Size", 2) => new Size(a[0], a[1]),
      ("Rectangle", 4) => new Rectangle(a[0], a[1], a[2], a[3]),
      ("Padding", 1) => new Padding(a[0]),
      ("Padding", 4) => new Padding(a[0], a[1], a[2], a[3]),
      ("LinkArea", 2) => new LinkArea(a[0], a[1]),
      _ => null,
    };
  }

  private static float Single(ExpressionSyntax expression)
    => Convert.ToSingle(Evaluate(expression, typeof(float)) ?? throw new FormatException(), CultureInfo.InvariantCulture);

  /// <summary>Builds a gradient from its places, for a radial one its radii, and its stops.</summary>
  private static Drawing.GradientFill? Gradient(string type, SeparatedSyntaxList<ArgumentSyntax> arguments, InitializerExpressionSyntax? initializer) {
    var isLinear = type == "LinearGradientFill";
    var head = isLinear ? 2 : 4;
    if (arguments.Count < head || Evaluate(arguments[0].Expression, typeof(PointF)) is not PointF first || Evaluate(arguments[1].Expression, typeof(PointF)) is not PointF second)
      return null;

    var stops = new Drawing.GradientStop[arguments.Count - head];
    for (var i = 0; i < stops.Length; ++i)
      stops[i] = arguments[head + i].Expression is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var color, var offset] } && Evaluate(color.Expression, typeof(Color)) is Color own
        ? new(own, Single(offset.Expression)) : throw new FormatException();

    var spread = initializer?.Expressions is [AssignmentExpressionSyntax { Right: var how }] && Evaluate(how, typeof(Drawing.GradientSpread)) is Drawing.GradientSpread set ? set : default;
    return isLinear ? new Drawing.LinearGradientFill(first, second, stops) { Spread = spread }
      : new Drawing.RadialGradientFill(first, second, Single(arguments[2].Expression), Single(arguments[3].Expression), stops) { Spread = spread };
  }

  /// <summary>Builds a cell style from its object initializer, member by member.</summary>
  private static DataGridViewCellStyle? CellStyle(InitializerExpressionSyntax? initializer) {
    var style = new DataGridViewCellStyle();
    foreach (var expression in initializer?.Expressions ?? default) {
      if (expression is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name, Right: var value })
        return null;

      switch (name.Identifier.ValueText) {
        case "BackColor": style.BackColor = Required<Color>(value); break;
        case "ForeColor": style.ForeColor = Required<Color>(value); break;
        case "SelectionBackColor": style.SelectionBackColor = Required<Color>(value); break;
        case "SelectionForeColor": style.SelectionForeColor = Required<Color>(value); break;
        case "Alignment": style.Alignment = Required<Drawing.ContentAlignment>(value); break;
        case "WrapMode": style.WrapMode = Required<DataGridViewTriState>(value); break;
        case "Padding": style.Padding = Required<Padding>(value); break;
        case "Font": style.Font = Required<Drawing.Font>(value); break;
        case "Format": style.Format = Evaluate(value, typeof(string)) as string ?? string.Empty; break;
        case "NullValue": style.NullValue = Evaluate(value, typeof(object)); break;
        case "DataSourceNullValue": style.DataSourceNullValue = Evaluate(value, typeof(object)); break;
        case "Tag": style.Tag = Evaluate(value, typeof(object)); break;
        default: return null;
      }
    }

    return style;

    static T Required<T>(ExpressionSyntax value) where T : struct
      => Evaluate(value, typeof(T)) is { } evaluated && Coerce(evaluated, typeof(T)) is T typed ? typed : throw new FormatException();
  }

  private static int[] Arguments(SeparatedSyntaxList<ArgumentSyntax> arguments) {
    var result = new int[arguments.Count];
    for (var i = 0; i < result.Length; ++i)
      result[i] = Convert.ToInt32(Evaluate(arguments[i].Expression, typeof(int)) ?? throw new FormatException(), CultureInfo.InvariantCulture);

    return result;
  }

  private static object? CastTo(object? value, string type, Type expected) {
    if (value is null)
      return null;

    if (expected.IsEnum && expected.Name == type)
      return Enum.ToObject(expected, ToInt64(value));

    return type switch {
      "byte" or "Byte" => Convert.ToByte(value, CultureInfo.InvariantCulture),
      "sbyte" or "SByte" => Convert.ToSByte(value, CultureInfo.InvariantCulture),
      "short" or "Int16" => Convert.ToInt16(value, CultureInfo.InvariantCulture),
      "ushort" or "UInt16" => Convert.ToUInt16(value, CultureInfo.InvariantCulture),
      "int" or "Int32" => Convert.ToInt32(value, CultureInfo.InvariantCulture),
      "uint" or "UInt32" => Convert.ToUInt32(value, CultureInfo.InvariantCulture),
      "long" or "Int64" => Convert.ToInt64(value, CultureInfo.InvariantCulture),
      "ulong" or "UInt64" => Convert.ToUInt64(value, CultureInfo.InvariantCulture),
      "float" or "Single" => Convert.ToSingle(value, CultureInfo.InvariantCulture),
      "double" or "Double" => Convert.ToDouble(value, CultureInfo.InvariantCulture),
      "decimal" or "Decimal" => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
      "char" or "Char" => Convert.ToChar(value, CultureInfo.InvariantCulture),
      _ => value,
    };
  }

  private static object Negate(object value) => value switch {
    int i => -i,
    long l => -l,
    float f => -f,
    double d => -d,
    decimal m => -m,
    uint u => -(long)u,
    _ => throw new InvalidCastException(),
  };

  private static long ToInt64(object value) => Convert.ToInt64(value, CultureInfo.InvariantCulture);

  private static object? Coerce(object value, Type target) {
    if (target.IsInstanceOfType(value))
      return value;

    if (target.IsEnum)
      return value is IConvertible and not string ? Enum.ToObject(target, ToInt64(value)) : null;

    return value is IConvertible && (target.IsPrimitive || target == typeof(decimal) || target == typeof(string))
      ? Convert.ChangeType(value, target, CultureInfo.InvariantCulture)
      : null;
  }
}
