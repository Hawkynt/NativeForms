using System.Drawing;
using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// How the inspector shows a property value as text, which grid editor it uses, how it reads typed text
/// back and how it writes the value as code. Covers strings, characters, numbers, booleans, enums (flags
/// included), colors, points, sizes, rectangles, paddings and link areas; any other type is shown read-only.
/// </summary>
internal static class DesignPropertyText {
  /// <summary>Whether the inspector can read and write values of a type.</summary>
  public static bool IsEditable(Type type) {
    var t = Nullable.GetUnderlyingType(type) ?? type;
    return t == typeof(string) || t == typeof(char) || t == typeof(bool) || t.IsEnum || IsNumeric(t)
      || t == typeof(Color) || t == typeof(Point) || t == typeof(Size) || t == typeof(Rectangle) || t == typeof(Padding) || t == typeof(LinkArea);
  }

  /// <summary>The grid editor for a type.</summary>
  public static PropertyGridEditor EditorOf(Type type) {
    var t = Nullable.GetUnderlyingType(type) ?? type;
    return t == typeof(bool) ? (t != type ? PropertyGridEditor.TriState : PropertyGridEditor.Boolean)
      : t.IsEnum ? (IsFlags(t) ? PropertyGridEditor.Flags : PropertyGridEditor.Choice)
      : t == typeof(Color) ? PropertyGridEditor.Color
      : IsNumeric(t) ? PropertyGridEditor.Number
      : PropertyGridEditor.Text;
  }

  /// <summary>The members an enum row offers: every name, or for flags every non-zero one.</summary>
  public static IReadOnlyList<string>? ChoicesOf(Type type) {
    var t = Nullable.GetUnderlyingType(type) ?? type;
    if (!t.IsEnum)
      return null;

    var names = Enum.GetNames(t);
    return IsFlags(t) ? [.. names.Where(n => ToInt64(Enum.Parse(t, n)) != 0)] : names;
  }

  /// <summary>
  /// Whether an enum is a <c>[Flags]</c> enum, told without reading attributes: two disjoint single-bit
  /// members whose union is no member format as a comma-separated list only on a flags enum.
  /// </summary>
  public static bool IsFlags(Type enumType) {
    var values = Enum.GetNames(enumType).Select(n => ToInt64(Enum.Parse(enumType, n))).Distinct().ToList();
    var bits = values.Where(v => v > 0 && (v & (v - 1)) == 0).ToList();
    for (var i = 0; i < bits.Count; ++i)
      for (var j = i + 1; j < bits.Count; ++j)
        if (!values.Contains(bits[i] | bits[j]))
          return Enum.ToObject(enumType, bits[i] | bits[j]).ToString()!.Contains(',', StringComparison.Ordinal);

    return false;
  }

  /// <summary>A value as the grid shows it.</summary>
  public static string Format(object? value) => value switch {
    null => string.Empty,
    bool b => b ? "True" : "False",
    Color c => c.A < 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}" : $"#{c.R:X2}{c.G:X2}{c.B:X2}",
    Point p => Join(p.X, p.Y),
    Size s => Join(s.Width, s.Height),
    Rectangle r => Join(r.X, r.Y, r.Width, r.Height),
    Padding p => Join(p.Left, p.Top, p.Right, p.Bottom),
    LinkArea l => Join(l.Start, l.Length),
    Enum e => e.ToString(),
    float[] numbers => string.Join(", ", numbers.Select(static n => n.ToString(CultureInfo.InvariantCulture))),
    Drawing.GradientFill fill => $"{fill.GetType().Name}, {fill.Stops.Count} stops",
    IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
    _ => value.ToString() ?? string.Empty,
  };

  /// <summary>Reads typed text as a value of the type.</summary>
  /// <exception cref="FormatException">The text is not a value of the type.</exception>
  public static object? Parse(string text, Type type) {
    ArgumentNullException.ThrowIfNull(text);
    var t = Nullable.GetUnderlyingType(type) ?? type;
    if (t != type && string.IsNullOrWhiteSpace(text))
      return null;
    if (t == typeof(string))
      return text;

    var trimmed = text.Trim();
    if (t == typeof(char))
      return trimmed.Length == 1 ? trimmed[0] : throw new FormatException("Type exactly one character.");
    if (t == typeof(bool))
      return bool.TryParse(trimmed, out var b) ? b : throw new FormatException($"'{text}' is neither True nor False.");
    if (t.IsEnum) {
      var flags = IsFlags(t);
      if (flags && trimmed.Length == 0)
        return Enum.ToObject(t, 0);
      if (Enum.TryParse(t, trimmed, ignoreCase: false, out var e) && (flags || Enum.IsDefined(t, e!)))
        return e;

      throw new FormatException($"'{text}' is not a member of {t.Name}.");
    }
    if (t == typeof(Color))
      return ParseColor(trimmed);
    if (IsNumeric(t))
      try {
        return Convert.ChangeType(trimmed, t, CultureInfo.InvariantCulture);
      } catch (Exception x) when (x is InvalidCastException or OverflowException) {
        throw new FormatException($"'{text}' is not a valid {t.Name}.", x);
      }

    var n = Integers(trimmed);
    return (t.Name, n.Length) switch {
      ("Point", 2) when t == typeof(Point) => new Point(n[0], n[1]),
      ("Size", 2) when t == typeof(Size) => new Size(n[0], n[1]),
      ("Rectangle", 4) when t == typeof(Rectangle) => new Rectangle(n[0], n[1], n[2], n[3]),
      ("Padding", 1) when t == typeof(Padding) => new Padding(n[0]),
      ("Padding", 4) when t == typeof(Padding) => new Padding(n[0], n[1], n[2], n[3]),
      ("LinkArea", 2) when t == typeof(LinkArea) => new LinkArea(n[0], n[1]),
      _ => throw new FormatException($"'{text}' is not a {t.Name}; write {Shape(t)}."),
    };
  }

  /// <summary>A value as the code the designer writes for it.</summary>
  public static DesignValue ToCode(object? value) => value switch {
    null => DesignValue.Null,
    string s => DesignValue.String(s),
    char c => new(DesignValueKind.Literal, SymbolDisplay.FormatLiteral(c, quote: true)),
    bool b => DesignValue.Bool(b),
    Enum e => EnumCode(e),
    Color c => ColorCode(c),
    Point p => DesignValue.Point(p.X, p.Y),
    Size s => DesignValue.Size(s.Width, s.Height),
    Rectangle r => new(DesignValueKind.Constructed, "new Rectangle(" + Join(r.X, r.Y, r.Width, r.Height) + ")"),
    Padding p => new(DesignValueKind.Constructed, p.Left == p.Top && p.Top == p.Right && p.Right == p.Bottom
      ? "new Padding(" + Join(p.Left) + ")"
      : "new Padding(" + Join(p.Left, p.Top, p.Right, p.Bottom) + ")"),
    LinkArea l => new(DesignValueKind.Constructed, "new LinkArea(" + Join(l.Start, l.Length) + ")"),
    _ => NumberCode(value),
  };

  private static DesignValue EnumCode(Enum value) {
    var type = value.GetType();
    var text = value.ToString();
    if (text.Length > 0 && (char.IsDigit(text[0]) || text[0] == '-'))
      return new(DesignValueKind.Enum, $"(({type.Name})({text}))");

    return DesignValue.Enum(type.Name, text.Split(", "));
  }

  private static DesignValue ColorCode(Color c) {
    if (c.IsKnownColor)
      return new(DesignValueKind.Color, (c.IsSystemColor ? "SystemColors." : "Color.") + c.Name);

    return new(DesignValueKind.Color, c.A == 255
      ? "Color.FromArgb(" + Join(c.R, c.G, c.B) + ")"
      : "Color.FromArgb(" + Join(c.A, c.R, c.G, c.B) + ")");
  }

  private static DesignValue NumberCode(object value) {
    var text = value switch {
      float f => f.ToString("R", CultureInfo.InvariantCulture) + "F",
      double d => WithPoint(d.ToString("R", CultureInfo.InvariantCulture)),
      decimal m => m.ToString(CultureInfo.InvariantCulture) + "M",
      long l => l.ToString(CultureInfo.InvariantCulture) + "L",
      ulong u => u.ToString(CultureInfo.InvariantCulture) + "UL",
      uint u => u.ToString(CultureInfo.InvariantCulture) + "U",
      int or short or byte or sbyte or ushort => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
      _ => throw new ArgumentException($"A {value.GetType().Name} cannot be written as code.", nameof(value)),
    };

    return new(DesignValueKind.Literal, text);
  }

  private static string WithPoint(string number)
    => number.Contains('.', StringComparison.Ordinal) || number.Contains('E', StringComparison.Ordinal) || number.Contains("Infinity", StringComparison.Ordinal) || number == "NaN"
      ? number
      : number + "D";

  private static Color ParseColor(string text) {
    var hex = text.StartsWith('#') ? text[1..] : text;
    if (hex.Length is 6 or 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
      return hex.Length == 6
        ? Color.FromArgb((int)(v >> 16 & 0xFF), (int)(v >> 8 & 0xFF), (int)(v & 0xFF))
        : Color.FromArgb((int)(v & 0xFF), (int)(v >> 24 & 0xFF), (int)(v >> 16 & 0xFF), (int)(v >> 8 & 0xFF));

    if (Enum.TryParse<KnownColor>(text, ignoreCase: true, out var known))
      return Color.FromKnownColor(known);

    throw new FormatException($"'{text}' is not a colour; write #RRGGBB, #RRGGBBAA or a colour name.");
  }

  private static int[] Integers(string text) {
    var parts = text.Split([',', ';'], StringSplitOptions.TrimEntries);
    var result = new int[parts.Length];
    for (var i = 0; i < parts.Length; ++i)
      if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out result[i]))
        return [];

    return result;
  }

  private static string Shape(Type t) => t == typeof(Rectangle) ? "x, y, width, height"
    : t == typeof(Padding) ? "all, or left, top, right, bottom"
    : t == typeof(Size) ? "width, height"
    : t == typeof(LinkArea) ? "start, length"
    : "x, y";

  private static string Join(params int[] values) => string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));

  private static long ToInt64(object value) => Convert.ToInt64(value, CultureInfo.InvariantCulture);

  private static bool IsNumeric(Type t)
    => t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(sbyte)
      || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort)
      || t == typeof(double) || t == typeof(float) || t == typeof(decimal);
}
