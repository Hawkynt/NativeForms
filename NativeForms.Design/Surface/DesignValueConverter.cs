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

      case ObjectCreationExpressionSyntax { ArgumentList: { } list } creation:
        return Construct(DesignValue.LastIdentifier(creation.Type), list.Arguments);

      case ArrayCreationExpressionSyntax { Initializer: { } strings } when expected == typeof(string[]):
        return strings.Expressions.Select(static e => e is LiteralExpressionSyntax { Token.Value: string text } ? text : null).ToArray() is var lines && !lines.Contains(null)
            ? lines
            : null;

      default:
        return null;
    }
  }

  private static object? Member(string type, string name, Type expected) {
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
      _ => null,
    };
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
