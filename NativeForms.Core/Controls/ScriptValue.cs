using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms;

/// <summary>
/// Converts between JSON, as a page's values cross a <see cref="WebView"/>'s script bridge, and .NET values: the
/// conversions an <see cref="IScriptObject"/> the source generator writes uses. Reading is lenient, as COM
/// coerced Internet Explorer's arguments: a number may come as a string of digits, a Boolean as a number or the
/// words <c>true</c> and <c>false</c>, a string as any value's text.
/// </summary>
public static class ScriptValue {
  /// <summary>Whether <paramref name="json"/> is <c>null</c> (or <c>undefined</c>, which arrives as nothing).</summary>
  public static bool IsNull(string? json) => string.IsNullOrWhiteSpace(json) || json.Trim() is "null" or "undefined";

  /// <summary>The value as a string: a string's text, any other value's JSON text, <see langword="null"/> for null.</summary>
  public static string? ToString(string? json) {
    if (IsNull(json))
      return null;

    using var document = JsonDocument.Parse(json!);
    var root = document.RootElement;
    return root.ValueKind switch {
      JsonValueKind.String => root.GetString(),
      JsonValueKind.True => "true",
      JsonValueKind.False => "false",
      _ => root.GetRawText(),
    };
  }

  /// <summary>The value as a number: a number, a string of one, <c>1</c> and <c>0</c> for Booleans, <c>0</c> for null.</summary>
  /// <exception cref="FormatException">The value is no number.</exception>
  public static double ToDouble(string? json) {
    if (IsNull(json))
      return 0;

    using var document = JsonDocument.Parse(json!);
    var root = document.RootElement;
    return root.ValueKind switch {
      JsonValueKind.Number => root.GetDouble(),
      JsonValueKind.True => 1,
      JsonValueKind.False => 0,
      JsonValueKind.String when double.TryParse(root.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
      _ => throw new FormatException($"'{json}' is no number."),
    };
  }

  /// <summary>The value as a decimal, read as <see cref="ToDouble"/> reads it but without going through a double where it is a number.</summary>
  /// <exception cref="FormatException">The value is no number.</exception>
  public static decimal ToDecimal(string? json) {
    if (IsNull(json))
      return 0;

    using var document = JsonDocument.Parse(json!);
    var root = document.RootElement;
    return root.ValueKind == JsonValueKind.Number && decimal.TryParse(root.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? exact
      : root.ValueKind == JsonValueKind.String && decimal.TryParse(root.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed
      : (decimal)ToDouble(json);
  }

  /// <summary>The value as a Boolean: a Boolean, a number other than zero, the words <c>true</c> and <c>false</c>, <see langword="false"/> for null.</summary>
  /// <exception cref="FormatException">The value is no Boolean.</exception>
  public static bool ToBoolean(string? json) {
    if (IsNull(json))
      return false;

    using var document = JsonDocument.Parse(json!);
    var root = document.RootElement;
    return root.ValueKind switch {
      JsonValueKind.True => true,
      JsonValueKind.False => false,
      JsonValueKind.Number => root.GetDouble() != 0,
      JsonValueKind.String when bool.TryParse(root.GetString(), out var parsed) => parsed,
      _ => throw new FormatException($"'{json}' is no Boolean."),
    };
  }

  /// <summary>The value as a character: a string's first one, <c>'\0'</c> for null or an empty string.</summary>
  public static char ToChar(string? json) => ToString(json) is { Length: > 0 } text ? text[0] : '\0';

  /// <summary>The value as a plain .NET object: a <see cref="string"/>, a <see cref="double"/>, a <see cref="bool"/>, <see langword="null"/>, or an array's or object's JSON text.</summary>
  public static object? ToObject(string? json) {
    if (IsNull(json))
      return null;

    using var document = JsonDocument.Parse(json!);
    var root = document.RootElement;
    return root.ValueKind switch {
      JsonValueKind.String => root.GetString(),
      JsonValueKind.Number => root.GetDouble(),
      JsonValueKind.True => true,
      JsonValueKind.False => false,
      _ => root.GetRawText(),
    };
  }

  /// <summary>A string as JSON; <c>null</c> for <see langword="null"/>.</summary>
  public static string FromString(string? value) {
    if (value is null)
      return "null";

    var json = new StringBuilder(value.Length + 2).Append('"');
    foreach (var c in value)
      switch (c) {
        case '"': json.Append("\\\""); break;
        case '\\': json.Append("\\\\"); break;
        case '\n': json.Append("\\n"); break;
        case '\r': json.Append("\\r"); break;
        case '\t': json.Append("\\t"); break;
        case < ' ' or '\u2028' or '\u2029' or '<':
          json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
          break;
        default: json.Append(c); break;
      }

    return json.Append('"').ToString();
  }

  /// <summary>A Boolean as JSON.</summary>
  public static string FromBoolean(bool value) => value ? "true" : "false";

  /// <summary>A number as JSON; <c>null</c> for one JSON cannot write (NaN, infinities).</summary>
  public static string FromDouble(double value) => double.IsFinite(value) ? value.ToString("R", CultureInfo.InvariantCulture) : "null";

  /// <summary>A decimal as JSON.</summary>
  public static string FromDecimal(decimal value) => value.ToString(CultureInfo.InvariantCulture);

  /// <summary>A plain value as JSON: strings, Booleans, characters, numbers, enums as numbers, anything else as its text.</summary>
  public static string FromObject(object? value) => value switch {
    null => "null",
    string text => FromString(text),
    bool flag => FromBoolean(flag),
    char c => FromString(c.ToString()),
    decimal number => FromDecimal(number),
    double number => FromDouble(number),
    float number => FromDouble(number),
    Enum e => Convert.ToInt64(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
    IConvertible number when value is sbyte or byte or short or ushort or int or uint or long or ulong
      => number.ToString(CultureInfo.InvariantCulture),
    _ => FromString(value.ToString()),
  };
}
