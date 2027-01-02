using Microsoft.VisualBasic.CompilerServices;

namespace Hawkynt.NativeForms.WinForms.VisualBasic;

public static partial class LateBound {
  /// <summary>Visual Basic's <c>left + right</c>: a sum in the type both operands fit, wider when it would overflow, or the texts one after the other.</summary>
  /// <param name="left">The left operand; <see langword="null"/> stands for the default value of the other's type.</param>
  /// <param name="right">The right operand.</param>
  /// <exception cref="InvalidCastException">Visual Basic has no such operator for the two types, or a string is no number.</exception>
  public static object? Add(object? left, object? right) {
    if (left is char[] leftCharacters && right is null or string or char[])
      left = new string(leftCharacters);
    if (right is char[] rightCharacters && left is null or string)
      right = new string(rightCharacters);
    switch (Convert.GetTypeCode(left), Convert.GetTypeCode(right)) {
      case (TypeCode.Empty, TypeCode.Single or TypeCode.Double or TypeCode.Decimal or TypeCode.String):
      case (TypeCode.DBNull, TypeCode.String):
        return right;
      case (TypeCode.Single or TypeCode.Double or TypeCode.Decimal or TypeCode.String, TypeCode.Empty):
      case (TypeCode.String, TypeCode.DBNull):
        return left;
      case (TypeCode.Empty, TypeCode.Char):
        return "\0" + right;
      case (TypeCode.Char, TypeCode.Empty):
        return left + "\0";
      case (TypeCode.Empty, TypeCode.DateTime) or (TypeCode.DateTime, TypeCode.Empty):
        return Conversions.ToString(default(DateTime)) + Conversions.ToString((DateTime)(left ?? right!));
      case (TypeCode.DateTime, TypeCode.DateTime or TypeCode.String) or (TypeCode.String, TypeCode.DateTime):
      case (TypeCode.Char or TypeCode.String, TypeCode.Char or TypeCode.String):
        return Text(left) + Text(right);
      case var (l, r):
        return Calculate(l, left, r, right, "+");
    }
  }

  /// <summary>Visual Basic's <c>left - right</c>.</summary>
  /// <inheritdoc cref="Add"/>
  public static object? Subtract(object? left, object? right) => Calculate(Convert.GetTypeCode(left), left, Convert.GetTypeCode(right), right, "-");

  /// <summary>Visual Basic's <c>left * right</c>.</summary>
  /// <inheritdoc cref="Add"/>
  public static object? Multiply(object? left, object? right) => Calculate(Convert.GetTypeCode(left), left, Convert.GetTypeCode(right), right, "*");

  /// <summary>Visual Basic's <c>left / right</c>, never a whole-number division.</summary>
  /// <inheritdoc cref="Add"/>
  public static object? Divide(object? left, object? right) => Calculate(Convert.GetTypeCode(left), left, Convert.GetTypeCode(right), right, "/");

  /// <summary>Visual Basic's <c>left \ right</c>: fractions round to whole numbers before the division.</summary>
  /// <inheritdoc cref="Add"/>
  /// <exception cref="DivideByZeroException"><paramref name="right"/> is zero.</exception>
  public static object? IntegerDivide(object? left, object? right) => Calculate(Convert.GetTypeCode(left), left, Convert.GetTypeCode(right), right, "\\");

  /// <summary>Visual Basic's <c>left Mod right</c>.</summary>
  /// <inheritdoc cref="Add"/>
  /// <exception cref="DivideByZeroException"><paramref name="right"/> is a zero of a whole-number type or <see cref="decimal"/>.</exception>
  public static object? Modulo(object? left, object? right) => Calculate(Convert.GetTypeCode(left), left, Convert.GetTypeCode(right), right, "Mod");

  /// <summary>Visual Basic's <c>left ^ right</c>, a <see cref="double"/>.</summary>
  /// <inheritdoc cref="Add"/>
  public static object? Power(object? left, object? right) {
    var l = Convert.GetTypeCode(left);
    var r = Convert.GetTypeCode(right);
    return IsOperand(l) && IsOperand(r) ? Math.Pow(ToDouble(left, l), ToDouble(right, r)) : throw Undefined("^", left, right);
  }

  /// <summary>Visual Basic's <c>left And right</c>: of two <see cref="bool"/> values, else of the bits of whole numbers.</summary>
  /// <inheritdoc cref="Add"/>
  public static object? And(object? left, object? right) => Bits(left, right, "And");

  /// <summary>Visual Basic's <c>left Or right</c>.</summary>
  /// <inheritdoc cref="And"/>
  public static object? Or(object? left, object? right) => Bits(left, right, "Or");

  /// <summary>Visual Basic's <c>left Xor right</c>.</summary>
  /// <inheritdoc cref="And"/>
  public static object? Xor(object? left, object? right) => Bits(left, right, "Xor");

  /// <summary>Visual Basic's <c>Not operand</c>: of a <see cref="bool"/>, else of the bits of a whole number.</summary>
  /// <param name="operand">The operand; <see langword="null"/> stands for <c>0</c>.</param>
  /// <exception cref="InvalidCastException">Visual Basic has no such operator for the type, or a string is no number.</exception>
  public static object? Not(object? operand) {
    var code = Convert.GetTypeCode(operand);
    object result = code switch {
      TypeCode.Empty => ~0,
      TypeCode.Boolean => !Convert.ToBoolean(operand),
      TypeCode.SByte => (sbyte)~Convert.ToSByte(operand),
      TypeCode.Byte => (byte)~Convert.ToByte(operand),
      TypeCode.Int16 => (short)~Convert.ToInt16(operand),
      TypeCode.UInt16 => (ushort)~Convert.ToUInt16(operand),
      TypeCode.Int32 => ~Convert.ToInt32(operand),
      TypeCode.UInt32 => ~Convert.ToUInt32(operand),
      TypeCode.UInt64 => ~Convert.ToUInt64(operand),
      TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal or TypeCode.String => ~ToInt64(operand, code),
      _ => throw Undefined("Not", operand),
    };
    return operand is Enum ? Enum.ToObject(operand.GetType(), result) : result;
  }

  /// <summary>Visual Basic's <c>-operand</c>, in a wider type when it would overflow.</summary>
  /// <inheritdoc cref="Not"/>
  public static object? Negate(object? operand) {
    var code = Convert.GetTypeCode(operand);
    return code switch {
      TypeCode.Empty => 0,
      TypeCode.Boolean => (short)-Whole(operand, code),
      TypeCode.Single => -Convert.ToSingle(operand),
      TypeCode.Double or TypeCode.String => -ToDouble(operand, code),
      TypeCode.Decimal => -Convert.ToDecimal(operand),
      TypeCode.Byte => (short)-Whole(operand, code),
      TypeCode.UInt16 => (int)-Whole(operand, code),
      TypeCode.UInt32 => (long)-Whole(operand, code),
      TypeCode.UInt64 => -Convert.ToDecimal(operand),
      _ when IsWhole(code) => Fitted(-Whole(operand, code), code),
      _ => throw Undefined("-", operand),
    };
  }

  /// <summary>Visual Basic's <c>operand &lt;&lt; amount</c>.</summary>
  /// <param name="operand">The number to shift.</param>
  /// <param name="amount">How far; the bits above the operand's width do not count.</param>
  /// <inheritdoc cref="Not"/>
  public static object? ShiftLeft(object? operand, object? amount) => Shift(operand, amount, left: true);

  /// <summary>Visual Basic's <c>operand &gt;&gt; amount</c>.</summary>
  /// <inheritdoc cref="ShiftLeft"/>
  public static object? ShiftRight(object? operand, object? amount) => Shift(operand, amount, left: false);

  /// <summary>
  /// An operand of Visual Basic's <c>&amp;</c> as text: empty for <see langword="null"/> and <see cref="DBNull"/>, a date without its time at
  /// midnight, an enum value as its number.
  /// </summary>
  /// <param name="value">The operand.</param>
  /// <exception cref="InvalidCastException">Visual Basic has no text for the type.</exception>
  public static string Text(object? value) => value switch {
    null or DBNull => "",
    string text => text,
    char[] characters => new(characters),
    IConvertible => Conversions.ToString(value) ?? "",
    _ => throw Undefined("&", value),
  };

  /// <summary>The operators that compute with numbers; the type of the result is the narrowest one both operands fit.</summary>
  private static object? Calculate(TypeCode l, object? left, TypeCode r, object? right, string @operator) {
    if (!IsOperand(l) || !IsOperand(r))
      return CalculateKnown(left, right, @operator) ?? throw Undefined(@operator, left, right);
    // Nothing leaves the other operand's type; without a string it is not even converted.
    if (@operator is "+" or "-" && r == TypeCode.Empty && l is not (TypeCode.String or TypeCode.Boolean or TypeCode.Empty))
      return Value(left, l);

    var type = Result(l, r);
    // Nothing times anything is the zero of its type, also beside NaN.
    if (@operator == "*" && (l == TypeCode.Empty || r == TypeCode.Empty) && l != TypeCode.String && r != TypeCode.String)
      return type switch { TypeCode.Single => 0f, TypeCode.Double => 0d, TypeCode.Decimal => 0m, _ => Fitted(0, type) };
    if (@operator == "/" && (IsWhole(type) || type == TypeCode.Decimal && l != TypeCode.Decimal && r != TypeCode.Decimal))
      type = TypeCode.Double;
    else if (@operator == "\\" && !IsWhole(type))
      type = TypeCode.Int64;

    switch (type) {
      case TypeCode.Double:
        return Operate(ToDouble(left, l), ToDouble(right, r), @operator);
      case TypeCode.Single: {
        var a = ToSingle(left, l);
        var b = ToSingle(right, r);
        if (@operator == "Mod")
          return a % b;
        // A quotient is rounded to Single; the other results are Double where a Single would overflow.
        var wide = @operator == "/" ? a / b : Operate(a, b, @operator);
        if (double.IsInfinity((float)wide) && !float.IsInfinity(a) && !float.IsInfinity(b))
          return @operator == "/" ? (double)a / b : wide;
        if (double.IsNaN(wide) && @operator != "/")
          return wide;
        return (float)wide;
      }
      case TypeCode.Decimal: {
        var a = ToDecimal(left, l);
        var b = ToDecimal(right, r);
        try {
          return @operator switch { "+" => a + b, "-" => a - b, "*" => a * b, "/" => a / b, _ => a % b };
        } catch (OverflowException) {
          if (@operator == "/")
            return (float)a / (float)b;
          return Operate((double)a, (double)b, @operator);
        }
      }
      case TypeCode.Int64 when @operator == "\\":
        return ToInt64(left, l) / ToInt64(right, r);
    }

    var x = Whole(left, l);
    var y = Whole(right, r);
    // Beyond the range of a Decimal, a product of two whole numbers is a Double.
    if (@operator == "*" && Math.Abs((double)x * (double)y) >= (double)decimal.MaxValue)
      return (double)x * (double)y;
    var value = @operator switch { "+" => x + y, "-" => x - y, "*" => Product(x, y), "\\" => x / y, _ => x % y };
    return Fitted(value, type);
  }

#if NET7_0_OR_GREATER
  private static Int128 Product(Int128 x, Int128 y) => x * y;
#else
  /// <summary>The product of the magnitudes, then the sign: the Int128 of Backports 1.0.1.251 loses a carry when a factor is negative.</summary>
  private static Int128 Product(Int128 x, Int128 y) {
    var product = (x < 0 ? -x : x) * (y < 0 ? -y : y);
    return x < 0 != y < 0 ? -product : product;
  }
#endif

  private static double Operate(double a, double b, string @operator) => @operator switch { "+" => a + b, "-" => a - b, "*" => a * b, "/" => a / b, _ => a % b };

  /// <summary>A whole number in <paramref name="type"/>, or in the next type of Visual Basic's that holds it.</summary>
  private static object Fitted(Int128 value, TypeCode type) {
    while (true) {
      switch (type) {
        case TypeCode.SByte when value >= sbyte.MinValue && value <= sbyte.MaxValue:
          return (sbyte)value;
        case TypeCode.Byte when value >= 0 && value <= byte.MaxValue:
          return (byte)value;
        case TypeCode.Int16 when value >= short.MinValue && value <= short.MaxValue:
          return (short)value;
        case TypeCode.UInt16 when value >= 0 && value <= ushort.MaxValue:
          return (ushort)value;
        case TypeCode.Int32 when value >= int.MinValue && value <= int.MaxValue:
          return (int)value;
        case TypeCode.UInt32 when value >= 0 && value <= uint.MaxValue:
          return (uint)value;
        case TypeCode.Int64 when value >= long.MinValue && value <= long.MaxValue:
          return (long)value;
        case TypeCode.UInt64 when value >= 0 && value <= ulong.MaxValue:
          return (ulong)value;
      }
      if (type is TypeCode.Int64 or TypeCode.UInt64)
        return (decimal)value;
      type = type switch { TypeCode.SByte or TypeCode.Byte => TypeCode.Int16, TypeCode.Int16 or TypeCode.UInt16 => TypeCode.Int32, _ => TypeCode.Int64 };
    }
  }

  /// <summary>The type of a sum of two numbers; a string counts as <see cref="double"/>.</summary>
  private static TypeCode Result(TypeCode l, TypeCode r) {
    if (l == TypeCode.Empty && r == TypeCode.Empty)
      return TypeCode.Int32;
    if (l == TypeCode.Empty || r == TypeCode.Empty) {
      var only = l == TypeCode.Empty ? r : l;
      return only switch { TypeCode.Boolean => TypeCode.Int16, TypeCode.String => TypeCode.Double, _ => only };
    }
    if (l is TypeCode.String or TypeCode.Double || r is TypeCode.String or TypeCode.Double)
      return TypeCode.Double;
    if (l == TypeCode.Single || r == TypeCode.Single)
      return TypeCode.Single;
    if (l == TypeCode.Decimal || r == TypeCode.Decimal)
      return TypeCode.Decimal;
    // True is -1: an Int16, or an SByte beside one.
    if (l == TypeCode.Boolean)
      l = r == TypeCode.SByte ? TypeCode.SByte : TypeCode.Int16;
    if (r == TypeCode.Boolean)
      r = l == TypeCode.SByte ? TypeCode.SByte : TypeCode.Int16;
    var wider = (TypeCode)Math.Max((int)l, (int)r);
    var narrower = (TypeCode)Math.Min((int)l, (int)r);
    // An unsigned type as wide as the signed one, or wider, needs the next signed type.
    if (IsSigned(wider) || !IsSigned(narrower))
      return wider;
    return wider switch { TypeCode.Byte => TypeCode.Int16, TypeCode.UInt16 => TypeCode.Int32, TypeCode.UInt32 => TypeCode.Int64, _ => TypeCode.Decimal };
  }

  private static object Bits(object? left, object? right, string @operator) {
    var l = Convert.GetTypeCode(left);
    var r = Convert.GetTypeCode(right);
    if (!IsOperand(l) || !IsOperand(r))
      throw Undefined(@operator, left, right);
    if ((l is TypeCode.Boolean or TypeCode.String or TypeCode.Empty) && (r is TypeCode.Boolean or TypeCode.String or TypeCode.Empty) && (l == TypeCode.Boolean || r == TypeCode.Boolean)) {
      var a = ToBoolean(left, l);
      var b = ToBoolean(right, r);
      return @operator switch { "And" => a & b, "Or" => a | b, _ => a ^ b };
    }
    var type = Result(l, r);
    if (!IsWhole(type) || type == TypeCode.Int64) {
      var a = ToInt64(left, l);
      var b = ToInt64(right, r);
      return EnumResult(left, right, @operator switch { "And" => a & b, "Or" => a | b, _ => a ^ b });
    }
    var x = Whole(left, l);
    var y = Whole(right, r);
    return EnumResult(left, right, Fitted(@operator switch { "And" => x & y, "Or" => x | y, _ => x ^ y }, type));
  }

  /// <summary>Two values of one enum, or one beside <c>Nothing</c>, combine to a value of that enum.</summary>
  private static object EnumResult(object? left, object? right, object value) {
    var type = (left ?? right)?.GetType();
    return type is { IsEnum: true } && (left is null || right is null || left.GetType() == right.GetType()) ? Enum.ToObject(type, value) : value;
  }

  private static object? Shift(object? operand, object? amount, bool left) {
    var code = Convert.GetTypeCode(operand);
    if (!IsOperand(code) || amount is not (null or IConvertible))
      throw Undefined(left ? "<<" : ">>", operand);
    // The operand converts before the amount does.
    var value = IsNumber(code) && !IsWhole(code) || code == TypeCode.String ? ToInt64(operand, code) : 0;
    var by = Conversions.ToInteger(amount);
    switch (code) {
      case TypeCode.UInt64:
        return left ? Convert.ToUInt64(operand) << by : Convert.ToUInt64(operand) >> by;
      case TypeCode.UInt32:
        return left ? Convert.ToUInt32(operand) << by : Convert.ToUInt32(operand) >> by;
      case TypeCode.Int32:
        return left ? Convert.ToInt32(operand) << by : Convert.ToInt32(operand) >> by;
      case TypeCode.Empty:
        return 0;
      case TypeCode.Boolean or TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16:
        var small = (int)Whole(operand, code);
        by &= code is TypeCode.SByte or TypeCode.Byte ? 7 : 15;
        small = left ? small << by : small >> by;
        return code switch { TypeCode.SByte => (sbyte)small, TypeCode.Byte => (byte)small, TypeCode.UInt16 => (ushort)small, _ => (object)(short)small };
    }
    if (code == TypeCode.Int64)
      value = Convert.ToInt64(operand);
    return left ? value << by : value >> by;
  }

  /// <summary>The operators the base library's own types bring; null for any other.</summary>
  private static object? CalculateKnown(object? left, object? right, string @operator) => (left, right, @operator) switch {
    (DateTime date, TimeSpan span, "+") => date + span,
    (DateTime date, TimeSpan span, "-") => date - span,
    (DateTime or null, DateTime or null, "-") => (DateTime)(left ?? default(DateTime)) - (DateTime)(right ?? default(DateTime)),
    (DateTimeOffset date, TimeSpan span, "+") => date + span,
    (DateTimeOffset date, TimeSpan span, "-") => date - span,
    (DateTimeOffset date, DateTimeOffset other, "-") => date - other,
    (TimeSpan span, TimeSpan other, "+") => span + other,
    (TimeSpan span, TimeSpan other, "-") => span - other,
    _ => null,
  };

  // Nothing, True and False, a number or a string that may be one.
  private static bool IsOperand(TypeCode code) => code is TypeCode.Empty or TypeCode.Boolean or TypeCode.String || IsNumber(code);

  private static bool IsSigned(TypeCode code) => code is TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64;

  /// <summary>A number without the enum it may be a value of.</summary>
  private static object Value(object? value, TypeCode code) => IsWhole(code) ? Fitted(Whole(value, code), code) : value!;

  private static Int128 Whole(object? value, TypeCode code) => code switch {
    TypeCode.Empty => 0,
    TypeCode.Boolean => Convert.ToBoolean(value) ? -1 : 0,
    TypeCode.UInt64 => Convert.ToUInt64(value),
    _ => Convert.ToInt64(value),
  };

  private static long ToInt64(object? value, TypeCode code) => code switch {
    TypeCode.String => Conversions.ToLong(Convert.ToString(value)),
    TypeCode.Boolean => -Convert.ToInt64(value),
    _ => Convert.ToInt64(value),
  };

  private static float ToSingle(object? value, TypeCode code) => code == TypeCode.Boolean ? (float)Whole(value, code) : Convert.ToSingle(value);

  private static InvalidCastException Undefined(string @operator, object? left, object? right)
    => new($"Operator '{@operator}' is not defined for type '{Name(left)}' and type '{Name(right)}'.");

  private static InvalidCastException Undefined(string @operator, object? operand) => new($"Operator '{@operator}' is not defined for type '{Name(operand)}'.");
}
