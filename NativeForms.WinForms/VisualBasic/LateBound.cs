using System.Drawing;
using Microsoft.VisualBasic.CompilerServices;

namespace Hawkynt.NativeForms.WinForms.VisualBasic;

/// <summary>
/// Visual Basic's operators on <c>Object</c> values (<c>Option Strict Off</c>), for code imported from Visual Basic:
/// they work by the types the operands have at run time, so <c>1</c> equals <c>1.0</c>, <c>"1"</c> and
/// <c>"1" + 1</c> is <c>2.0</c>, and <c>True</c> equals <c>-1</c> (#1029, #1056).
/// </summary>
/// <remarks>
/// The rules are those of the Visual Basic runtime's <c>Operators.ConditionalCompareObjectEqual</c>, <c>AddObject</c> and their siblings,
/// which find a type's own operators through reflection and so do not survive trimming. Here the operators of
/// <see cref="TimeSpan"/>, <see cref="DateTimeOffset"/>, <see cref="Guid"/>, <see cref="Color"/>, <see cref="Point"/>,
/// <see cref="Size"/>, <see cref="Rectangle"/> and <see cref="Type"/> are known; any other type that is not a number, <see cref="bool"/>,
/// <see cref="char"/>, <see cref="string"/> or date is not compared, as when it had no operator.
/// </remarks>
public static partial class LateBound {
  /// <summary>
  /// What Visual Basic throws for a member it does not find at run time. The import tells the types that have the member
  /// apart and throws this for any other.
  /// </summary>
  /// <param name="target">The object the member is called on.</param>
  /// <param name="member">The name of the member.</param>
  /// <returns>A <see cref="NullReferenceException"/> for <see langword="null"/>, else a <see cref="MissingMemberException"/>.</returns>
  public static Exception Missing(object? target, string member)
    => target is null ? new NullReferenceException() : new MissingMemberException($"Public member '{member}' on type '{NameOf(target.GetType())}' not found.");

  /// <summary>A type as the Visual Basic runtime names it in a message: <c>Integer</c>, <c>List(Of String)</c>, <c>Byte()</c>.</summary>
  private static string NameOf(Type type) {
    var ranks = "";
    for (; type.IsArray; type = type.GetElementType()!)
      ranks += "(" + new string(',', type.GetArrayRank() - 1) + ")";
    var name = type.IsEnum ? type.Name : Type.GetTypeCode(type) switch {
      TypeCode.Int16 => "Short",
      TypeCode.UInt16 => "UShort",
      TypeCode.Int32 => "Integer",
      TypeCode.UInt32 => "UInteger",
      TypeCode.Int64 => "Long",
      TypeCode.UInt64 => "ULong",
      TypeCode.DateTime => "Date",
      _ => type.Name,
    };
    if (type.IsGenericType && name.LastIndexOf('`') is var mark and > 0)
      name = name[..mark] + "(Of " + string.Join(",", Array.ConvertAll(type.GetGenericArguments(), NameOf)) + ")";
    return name + ranks;
  }


  /// <summary>Visual Basic's <c>left = right</c>.</summary>
  /// <param name="left">The left operand; <see langword="null"/> stands for the default value of the other's type.</param>
  /// <param name="right">The right operand.</param>
  /// <param name="ignoreCase">Whether strings are compared as under <c>Option Compare Text</c>.</param>
  /// <exception cref="InvalidCastException">Visual Basic does not compare the two types, or a string does not convert to the other's.</exception>
  public static bool Equal(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, "=") == 0;

  /// <summary>Visual Basic's <c>left &lt;&gt; right</c>.</summary>
  /// <inheritdoc cref="Equal"/>
  public static bool NotEqual(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, "<>") != 0;

  /// <summary>Visual Basic's <c>left &lt; right</c>.</summary>
  /// <inheritdoc cref="Equal"/>
  public static bool Less(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, "<") < 0;

  /// <summary>Visual Basic's <c>left &lt;= right</c>.</summary>
  /// <inheritdoc cref="Equal"/>
  public static bool LessOrEqual(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, "<=") <= 0;

  /// <summary>Visual Basic's <c>left &gt; right</c>.</summary>
  /// <inheritdoc cref="Equal"/>
  public static bool Greater(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, ">") > 0;

  /// <summary>Visual Basic's <c>left &gt;= right</c>.</summary>
  /// <inheritdoc cref="Equal"/>
  public static bool GreaterOrEqual(object? left, object? right, bool ignoreCase = false) => Compare(left, right, ignoreCase, ">=") >= 0;

  // The order of the operands; null when a NaN has none, which answers every comparison but <> with False.
  private static int? Compare(object? left, object? right, bool ignoreCase, string @operator) {
    // An array of characters is a string beside one.
    if (left is char[] leftCharacters && right is null or string or char[])
      left = new string(leftCharacters);
    if (right is char[] rightCharacters && left is null or string)
      right = new string(rightCharacters);

    var leftCode = Convert.GetTypeCode(left);
    var rightCode = Convert.GetTypeCode(right);
    if (leftCode == TypeCode.Empty && rightCode == TypeCode.Empty)
      return 0;

    switch (Common(leftCode, rightCode)) {
      case TypeCode.Boolean:
        // True is -1, so it comes before False.
        return ToBoolean(right, rightCode).CompareTo(ToBoolean(left, leftCode));
      case TypeCode.Decimal:
        return ToDecimal(left, leftCode).CompareTo(ToDecimal(right, rightCode));
      case TypeCode.Single:
        return Order(leftCode == TypeCode.Boolean ? -Convert.ToSingle(left) : Convert.ToSingle(left), rightCode == TypeCode.Boolean ? -Convert.ToSingle(right) : Convert.ToSingle(right));
      case TypeCode.Double:
        return Order(ToDouble(left, leftCode), ToDouble(right, rightCode));
      case TypeCode.DateTime:
        return ToDate(left, leftCode).CompareTo(ToDate(right, rightCode));
      case TypeCode.Char:
        return Convert.ToChar(left ?? '\0').CompareTo(Convert.ToChar(right ?? '\0'));
      case TypeCode.String:
        return Operators.CompareString(left is null ? null : Convert.ToString(left), right is null ? null : Convert.ToString(right), ignoreCase);
    }
    return CompareKnown(left, right, @operator) ?? throw Undefined(@operator, left, right);
  }

  /// <summary>The type two operands are compared in; <see cref="TypeCode.Object"/> when Visual Basic has none.</summary>
  private static TypeCode Common(TypeCode left, TypeCode right) {
    // Nothing is the default value of the other's type; every whole number fits a Decimal.
    if (left == TypeCode.Empty || left == right)
      return IsWhole(right) ? TypeCode.Decimal : right;
    if (right == TypeCode.Empty)
      return IsWhole(left) ? TypeCode.Decimal : left;
    if (left == TypeCode.String || right == TypeCode.String) {
      var other = left == TypeCode.String ? right : left;
      return other switch {
        TypeCode.Char => TypeCode.String,
        TypeCode.Boolean or TypeCode.DateTime => other,
        _ => IsNumber(other) ? TypeCode.Double : TypeCode.Object,
      };
    }
    if (!(IsNumber(left) || left == TypeCode.Boolean) || !(IsNumber(right) || right == TypeCode.Boolean))
      return TypeCode.Object;
    return left == TypeCode.Double || right == TypeCode.Double ? TypeCode.Double
      : left == TypeCode.Single || right == TypeCode.Single ? TypeCode.Single : TypeCode.Decimal;
  }

  private static bool IsWhole(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.UInt64;

  private static bool IsNumber(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.Decimal;

  private static int? Order(double left, double right) => left == right ? 0 : left < right ? -1 : left > right ? 1 : null;

  private static bool ToBoolean(object? value, TypeCode code) => code == TypeCode.String ? Conversions.ToBoolean(Convert.ToString(value)) : Convert.ToBoolean(value);

  private static decimal ToDecimal(object? value, TypeCode code) => code == TypeCode.Boolean ? -Convert.ToDecimal(value) : Convert.ToDecimal(value);

  private static double ToDouble(object? value, TypeCode code) => code switch {
    TypeCode.String => Conversions.ToDouble(Convert.ToString(value)),
    TypeCode.Boolean => (double)Whole(value, code),
    _ => Convert.ToDouble(value),
  };

  private static DateTime ToDate(object? value, TypeCode code) => code == TypeCode.String ? Conversions.ToDate(Convert.ToString(value)) : Convert.ToDateTime(value);

  /// <summary>The types of the base library whose own operators Visual Basic would call; null for any other type or operator.</summary>
  private static int? CompareKnown(object? left, object? right, string @operator) => (left ?? right) switch {
    _ when left is DateTimeOffset || right is DateTimeOffset => ToOffset(left) is { } a && ToOffset(right) is { } b ? a.CompareTo(b) : null,
    TimeSpan => Ordered<TimeSpan>(left, right),
    Guid => Ordered<Guid>(left, right),
    _ when @operator is not ("=" or "<>") => null,
    Color => Same<Color>(left, right),
    Point => Same<Point>(left, right),
    Size => Same<Size>(left, right),
    Rectangle => Same<Rectangle>(left, right),
    Type => left is Type or null && right is Type or null ? ReferenceEquals(left, right) ? 0 : 1 : null,
    _ => null,
  };

  // A date converts to one with an offset, and a string to a date.
  private static DateTimeOffset? ToOffset(object? value) => value switch {
    null => default(DateTimeOffset),
    DateTimeOffset offset => offset,
    DateTime date => date,
    string text => Conversions.ToDate(text),
    _ => null,
  };

  // Nothing is the structure's default value.
  private static int? Ordered<T>(object? left, object? right) where T : struct, IComparable<T>
    => left is T or null && right is T or null ? ((T)(left ?? default(T))).CompareTo((T)(right ?? default(T))) : null;

  private static int? Same<T>(object? left, object? right) where T : struct
    => left is T or null && right is T or null ? EqualityComparer<T>.Default.Equals((T)(left ?? default(T)), (T)(right ?? default(T))) ? 0 : 1 : null;

  private static string Name(object? value) => value?.GetType().Name ?? "Nothing";
}
