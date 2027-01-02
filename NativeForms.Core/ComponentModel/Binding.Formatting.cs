using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>
/// The value conversions of a <see cref="Binding"/> with formatting enabled: a data source value into the
/// control property's type (<see cref="FormatObject"/>) and back (<see cref="ParseObject"/>), with the format
/// string, the format provider and the two null values. Converted from the internal <c>Formatter</c> of
/// dotnet/winforms (MIT, see THIRD-PARTY-NOTICE.dotnet-winforms.txt); where Windows Forms consults type
/// converters and finds a static <c>Parse</c> by reflection, this calls the framework's own parsers for the
/// types they exist for and <see cref="IConvertible"/> for the rest.
/// </summary>
internal static class BindingFormatter {
  /// <summary>Formats a data source value for a control property of type <paramref name="targetType"/>.</summary>
  /// <exception cref="FormatException">The value cannot become a <paramref name="targetType"/>.</exception>
  public static object? FormatObject(object? value, Type targetType, string? formatString, IFormatProvider? formatInfo, object? formattedNullValue, object? dataSourceNullValue) {
    if (IsNullData(value, dataSourceNullValue))
      value = DBNull.Value;

    var underlying = Nullable.GetUnderlyingType(targetType);
    var type = underlying ?? targetType;
    var result = FormatCore(value, type, formatString, formatInfo, formattedNullValue);
    if (targetType.IsValueType && result is null && underlying is null)
      throw new FormatException(CannotConvert(value, type));

    return result;
  }

  private static object? FormatCore(object? value, Type targetType, string? formatString, IFormatProvider? formatInfo, object? formattedNullValue) {
    if (value is null or DBNull) {
      if (formattedNullValue is not null)
        return formattedNullValue;
      if (targetType == typeof(string))
        return string.Empty;
      if (targetType == typeof(CheckState))
        return CheckState.Indeterminate;

      return null;
    }

    if (targetType == typeof(string) && value is IFormattable formattable && !string.IsNullOrEmpty(formatString))
      return formattable.ToString(formatString, formatInfo);
    if (targetType == typeof(CheckState) && value is bool flag)
      return flag ? CheckState.Checked : CheckState.Unchecked;
    if (targetType.IsInstanceOfType(value))
      return value;
    if (targetType == typeof(string))
      return value is IFormattable text ? text.ToString(null, Culture(formatInfo)) : value.ToString();
    if (targetType.IsEnum)
      return value is string name ? Enum.Parse(targetType, name, ignoreCase: true) : Enum.ToObject(targetType, value);
    if (value is IConvertible)
      return ChangeType(value, targetType, formatInfo);

    throw new FormatException(CannotConvert(value, targetType));
  }

  /// <summary>Parses a control property value into a data source member of type <paramref name="targetType"/>.</summary>
  /// <exception cref="FormatException">The value cannot become a <paramref name="targetType"/>.</exception>
  public static object? ParseObject(object? value, Type targetType, IFormatProvider? formatInfo, object? formattedNullValue, object? dataSourceNullValue) {
    var result = ParseCore(value, Nullable.GetUnderlyingType(targetType) ?? targetType, formatInfo, formattedNullValue);
    return result is DBNull ? NullData(targetType, dataSourceNullValue) : result;
  }

  private static object? ParseCore(object? value, Type targetType, IFormatProvider? formatInfo, object? formattedNullValue) {
    if (EqualsFormattedNullValue(value, formattedNullValue, formatInfo) || value is DBNull)
      return DBNull.Value;

    switch (value) {
      case string text:
        if (Parse(text, targetType, formatInfo) is var (parsed, found) && found)
          return parsed;
        break;
      case CheckState state:
        if (state == CheckState.Indeterminate)
          return DBNull.Value;
        if (targetType == typeof(bool))
          return state == CheckState.Checked;
        break;
      case not null when targetType.IsInstanceOfType(value):
        return value;
    }

    if (targetType == typeof(object))
      return value;
    if (targetType == typeof(string))
      return value is IFormattable formattable ? formattable.ToString(null, Culture(formatInfo)) : value?.ToString();
    if (targetType.IsEnum && value is not null)
      return Enum.ToObject(targetType, value);
    if (value is IConvertible)
      return ChangeType(value, targetType, formatInfo);

    throw new FormatException(CannotConvert(value, targetType));
  }

  /// <summary>The framework's own parser for <paramref name="type"/>; <c>found</c> is <see langword="false"/> for a type without one.</summary>
  private static (object? Value, bool Found) Parse(string text, Type type, IFormatProvider? formatInfo) {
    const NumberStyles any = NumberStyles.Any;
    try {
      if (type == typeof(string))
        return (text, true);
      if (type.IsEnum)
        return (Enum.Parse(type, text, ignoreCase: true), true);

      return Type.GetTypeCode(type) switch {
        TypeCode.Boolean => (bool.Parse(text), true),
        TypeCode.Char => (char.Parse(text), true),
        TypeCode.SByte => (sbyte.Parse(text, any, formatInfo), true),
        TypeCode.Byte => (byte.Parse(text, any, formatInfo), true),
        TypeCode.Int16 => (short.Parse(text, any, formatInfo), true),
        TypeCode.UInt16 => (ushort.Parse(text, any, formatInfo), true),
        TypeCode.Int32 => (int.Parse(text, any, formatInfo), true),
        TypeCode.UInt32 => (uint.Parse(text, any, formatInfo), true),
        TypeCode.Int64 => (long.Parse(text, any, formatInfo), true),
        TypeCode.UInt64 => (ulong.Parse(text, any, formatInfo), true),
        TypeCode.Single => (float.Parse(text, any, formatInfo), true),
        TypeCode.Double => (double.Parse(text, any, formatInfo), true),
        TypeCode.Decimal => (decimal.Parse(text, any, formatInfo), true),
        TypeCode.DateTime => (DateTime.Parse(text, formatInfo), true),
        _ when type == typeof(TimeSpan) => (TimeSpan.Parse(text, formatInfo), true),
        _ when type == typeof(DateTimeOffset) => (DateTimeOffset.Parse(text, formatInfo), true),
        _ when type == typeof(Guid) => (Guid.Parse(text), true),
        _ => (null, false),
      };
    } catch (OverflowException ex) {
      throw new FormatException(ex.Message, ex);
    }
  }

  private static object ChangeType(object value, Type type, IFormatProvider? formatInfo) {
    try {
      return Convert.ChangeType(value, type, formatInfo ?? CultureInfo.CurrentCulture);
    } catch (InvalidCastException ex) {
      throw new FormatException(ex.Message, ex);
    } catch (OverflowException ex) {
      throw new FormatException(ex.Message, ex);
    }
  }

  private static bool EqualsFormattedNullValue(object? value, object? formattedNullValue, IFormatProvider? formatInfo)
    => formattedNullValue is string nullText && value is string text
      ? nullText.Length == text.Length && string.Compare(text, nullText, ignoreCase: true, Culture(formatInfo)) == 0
      : Equals(value, formattedNullValue);

  /// <summary>Whether a data source value stands for "no value": <see langword="null"/>, <see cref="DBNull"/> or the data source null value.</summary>
  public static bool IsNullData(object? value, object? dataSourceNullValue)
    => value is null or DBNull || Equals(value, NullData(value.GetType(), dataSourceNullValue));

  /// <summary>The data source null value as a member of <paramref name="type"/> stores it: <see langword="null"/> for a nullable value type.</summary>
  public static object? NullData(Type type, object? dataSourceNullValue)
    => Nullable.GetUnderlyingType(type) is not null && dataSourceNullValue is null or DBNull ? null : dataSourceNullValue;

  /// <summary>The data source null value a member of <paramref name="type"/> gets by default: <see langword="null"/> for a reference type, <see cref="DBNull"/> otherwise.</summary>
  public static object? DefaultDataSourceNullValue(Type? type) => type is { IsValueType: false } ? null : DBNull.Value;

  private static CultureInfo Culture(IFormatProvider? formatInfo) => formatInfo as CultureInfo ?? CultureInfo.CurrentCulture;

  private static string CannotConvert(object? value, Type type)
    => value is null or DBNull ? $"A null value cannot be converted to {type.Name}." : $"'{value}' cannot be converted to {type.Name}.";
}
