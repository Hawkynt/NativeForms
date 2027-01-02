using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>Distances from the four sides; <see cref="double.NaN"/> for <c>Auto</c>.</summary>
internal readonly record struct XamlThickness(double Left, double Top, double Right, double Bottom);

internal readonly record struct XamlCornerRadius(double TopLeft, double TopRight, double BottomRight, double BottomLeft);

internal enum XamlGridUnit { Auto, Pixel, Star }

/// <summary>The height of a row or width of a column.</summary>
internal readonly record struct XamlGridLength(double Value, XamlGridUnit Unit);

/// <summary>A weight from 1 to 999; 400 is normal and 700 bold.</summary>
internal readonly record struct XamlFontWeight(int Value);

/// <summary>Families in order of preference, as the file names them.</summary>
internal sealed record XamlFontFamily(IReadOnlyList<string> Names) {
  public bool Equals(XamlFontFamily? other) => other is not null && this.Names.SequenceEqual(other.Names);

  public override int GetHashCode() => this.Names.Count == 0 ? 0 : this.Names[0].GetHashCode(StringComparison.Ordinal);
}

internal readonly record struct XamlPoint(double X, double Y);

internal readonly record struct XamlRect(double X, double Y, double Width, double Height) {
  internal static XamlRect Empty => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
  internal bool IsEmpty => double.IsNegativeInfinity(this.Width);
}

/// <summary>How long an animation takes: a time, forever, or as long as what is in it.</summary>
internal readonly record struct XamlDuration(TimeSpan? Time, bool Forever);

/// <summary>When a key frame is due: at a time, at a part of the duration, or as <c>Paced</c> and <c>Uniform</c> spread them.</summary>
internal readonly record struct XamlKeyTime(TimeSpan? Time, double? Percent, bool Paced);

/// <summary>A value of an enumeration, or several of a combinable one.</summary>
internal sealed record XamlEnum(string Type, IReadOnlyList<string> Values) {
  public bool Equals(XamlEnum? other) => other is not null && this.Type == other.Type && this.Values.SequenceEqual(other.Values);

  public override int GetHashCode() => HashCode.Combine(this.Type, this.Values.Count);
}

/// <summary>Reads the texts XAML writes for values. Each reader answers <see langword="null"/> for a text its type does not take.</summary>
internal static class XamlValues {
  private const NumberStyles _Number = NumberStyles.Float | NumberStyles.AllowThousands;

  /// <summary>Reads a text as a type of the dialect.</summary>
  /// <returns>The value; the text itself for a type without a grammar of its own; <see langword="null"/> when the type does not take the text.</returns>
  internal static object? Convert(string type, string text, XamlDialect dialect) {
    type = type.TrimEnd('?');
    return type switch {
      "Thickness" => Thickness(text, dialect),
      "CornerRadius" => CornerRadius(text, dialect),
      "GridLength" => GridLength(text, dialect),
      "Double" or "Single" => Length(text, dialect),
      "Int32" => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null,
      "Boolean" => bool.TryParse(text, out var flag) ? flag : null,
      "Color" or "Brush" => Color(text, dialect),
      "FontWeight" when dialect.Find("FontWeight")?.Values is null => FontWeight(text),
      "FontFamily" => FontFamily(text),
      "Point" => Point(text),
      "Rect" => Rect(text),
      "Geometry" or "PathFigureCollection" => Drawing.PathGeometry.Parse(text),
      "Duration" => Duration(text),
      "KeyTime" => KeyTime(text),
      "TimeSpan" => Time(text),
      _ => dialect.Find(type) is { Values: not null } values ? Enumeration(text, values) : text,
    };
  }

  /// <summary>One number for all sides, two for the axes, four for the sides. MAUI reads numbers separated by spaces in the order of CSS.</summary>
  internal static XamlThickness? Thickness(string text, XamlDialect dialect) {
    if (Lengths(text, dialect) is not { } n)
      return null;

    var isCss = dialect == XamlDialect.Maui && !text.Contains(',');
    return n.Length switch {
      1 => new(n[0], n[0], n[0], n[0]),
      2 => isCss ? new(n[1], n[0], n[1], n[0]) : new(n[0], n[1], n[0], n[1]),
      3 when isCss => new(n[1], n[0], n[1], n[2]),
      4 => isCss ? new(n[3], n[0], n[1], n[2]) : new(n[0], n[1], n[2], n[3]),
      _ => null,
    };
  }

  /// <summary>One number for all corners or four, clockwise from the top left; MAUI has the bottom left before the bottom right.</summary>
  internal static XamlCornerRadius? CornerRadius(string text, XamlDialect dialect) {
    if (Lengths(text, dialect) is not { } n)
      return null;

    var isMaui = dialect == XamlDialect.Maui;
    var isCss = isMaui && !text.Contains(',');
    return n.Length switch {
      1 => new(n[0], n[0], n[0], n[0]),
      2 when isCss => new(n[0], n[1], n[0], n[1]),
      3 when isCss => new(n[0], n[1], n[2], n[1]),
      2 or 3 when isMaui => new(n[0], n[0], n[0], n[0]),
      4 => isMaui ? new(n[0], n[1], n[3], n[2]) : new(n[0], n[1], n[2], n[3]),
      _ => null,
    };
  }

  /// <summary><c>Auto</c>, <c>*</c>, <c>2*</c> or a length.</summary>
  internal static XamlGridLength? GridLength(string text, XamlDialect dialect) {
    text = text.Trim();
    if (text.Equals("Auto", StringComparison.OrdinalIgnoreCase))
      return new(1, XamlGridUnit.Auto);
    if (text == "*")
      return new(1, XamlGridUnit.Star);
    if (text.EndsWith('*'))
      return Number(text[..^1]) is { } weight ? new(weight, XamlGridUnit.Star) : null;

    return text.Length > 0 && Length(text, dialect) is { } length ? new(length, XamlGridUnit.Pixel) : null;
  }

  /// <summary>A number in units of 1/96 inch; WPF takes other units, WinUI only <c>px</c>, and both <c>Auto</c> (<see cref="double.NaN"/>).</summary>
  internal static double? Length(string text, XamlDialect dialect) {
    text = text.Trim();
    if (dialect != XamlDialect.Maui && text.Equals("Auto", StringComparison.OrdinalIgnoreCase))
      return double.NaN;

    var factor = 1.0;
    if (dialect != XamlDialect.Maui)
      foreach (var (unit, size) in dialect == XamlDialect.Wpf ? (ReadOnlySpan<(string, double)>)[("px", 1), ("in", 96), ("cm", 96 / 2.54), ("pt", 96 / 72.0)] : [("px", 1)])
        if (text.EndsWith(unit, StringComparison.OrdinalIgnoreCase)) {
          (text, factor) = (text[..^2], size);
          break;
        }

    return Number(text) * factor;
  }

  /// <summary>A color's name, its hexadecimal digits, WPF's <c>sc#</c>, or one of MAUI's functions.</summary>
  internal static Color? Color(string text, XamlDialect dialect) {
    text = text.Trim();
    if (text.StartsWith('#')) {
      if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex))
        return null;

      return text.Length switch {
        4 => Argb(255, hex >> 8 & 15, hex >> 4 & 15, hex & 15, 17),
        5 => Argb((hex >> 12) * 17, hex >> 8 & 15, hex >> 4 & 15, hex & 15, 17),
        7 => Argb(255, hex >> 16, hex >> 8 & 255, hex & 255, 1),
        9 => Argb(hex >> 24, hex >> 16 & 255, hex >> 8 & 255, hex & 255, 1),
        _ => null,
      };
    }

    if (dialect == XamlDialect.Wpf && text.StartsWith("sc#", StringComparison.Ordinal))
      return Numbers(text[3..]) switch {
        [var r, var g, var b] => System.Drawing.Color.FromArgb(ToSrgb(r), ToSrgb(g), ToSrgb(b)),
        [var a, var r, var g, var b] => System.Drawing.Color.FromArgb(ToByte(a), ToSrgb(r), ToSrgb(g), ToSrgb(b)),
        _ => null,
      };
    if (dialect == XamlDialect.Maui && text.IndexOf('(') is > 0 and var at && text.EndsWith(')'))
      return Function(text[..at], text[(at + 1)..^1].Split(','));

    // MAUI has both spellings of the greys. WPF's names are those of System.Drawing without the later RebeccaPurple.
    if (dialect == XamlDialect.Maui)
      text = text.Replace("grey", "gray", StringComparison.OrdinalIgnoreCase);
    return !text.Contains(',') && Enum.TryParse<KnownColor>(text, true, out var known) && !char.IsDigit(text[0]) && known != KnownColor.RebeccaPurple
      && System.Drawing.Color.FromKnownColor(known) is { IsSystemColor: false } color ? System.Drawing.Color.FromArgb(color.ToArgb()) : null;

    static Color Argb(uint a, uint r, uint g, uint b, uint scale) => System.Drawing.Color.FromArgb((int)a, (int)(r * scale), (int)(g * scale), (int)(b * scale));
  }

  private static int ToByte(double part) => (int)(Math.Clamp(part, 0, 1) * 255 + 0.5);

  private static int ToSrgb(double linear) => linear switch {
    <= 0 => 0,
    <= 0.0031308 => (int)(255 * linear * 12.92 + 0.5),
    < 1 => (int)(255 * (1.055 * Math.Pow(linear, 1 / 2.4) - 0.055) + 0.5),
    _ => 255,
  };

  private static Color? Function(string name, string[] parts) {
    name = name.Trim().ToLowerInvariant();
    if (name is not ("rgb" or "rgba" or "hsl" or "hsla" or "hsv" or "hsva") || parts.Length != name.Length)
      return null;

    var isRgb = name[0] == 'r';
    var values = parts.Select((p, i) => Part(p, i == 3 ? 1 : isRgb ? 255 : i == 0 ? 360 : 100, i < 3 && (isRgb || i > 0))).ToArray();
    if (values.Contains(null))
      return null;

    var (x, y, z, alpha) = (values[0]!.Value, values[1]!.Value, values[2]!.Value, values.Length == 4 ? values[3]!.Value : 1);
    var (r, g, b) = isRgb ? (x, y, z) : FromHue(x, y, z, name[2] == 'l');
    return System.Drawing.Color.FromArgb(ToByte(alpha), ToByte(r), ToByte(g), ToByte(b));

    static double? Part(string text, double maximum, bool takesPercent) {
      text = text.Trim();
      return takesPercent && text.EndsWith('%') ? Number(text[..^1]) / 100 is { } percent ? Math.Clamp(percent, 0, 1) : null
        : Number(text) / maximum is { } part ? Math.Clamp(part, 0, 1) : null;
    }
  }

  /// <summary>Red, green and blue of a hue with its saturation and its lightness, or its value.</summary>
  private static (double, double, double) FromHue(double hue, double saturation, double level, bool isLightness) {
    var highest = isLightness ? level + saturation * Math.Min(level, 1 - level) : level;
    var chroma = isLightness ? 2 * (highest - level) : level * saturation;
    return (Channel(5), Channel(3), Channel(1));

    double Channel(int offset) {
      var k = (offset + hue * 6) % 6;
      return highest - chroma * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1));
    }
  }

  /// <summary>A weight's name or its number.</summary>
  internal static XamlFontWeight? FontWeight(string text) => text.Trim().ToLowerInvariant() switch {
    "thin" => new(100), "extralight" or "ultralight" => new(200), "light" => new(300), "semilight" => new(350), "normal" or "regular" => new(400), "medium" => new(500),
    "semibold" or "demibold" => new(600), "bold" => new(700), "extrabold" or "ultrabold" => new(800), "black" or "heavy" => new(900), "extrablack" or "ultrablack" => new(950),
    var other => int.TryParse(other, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight) && weight is >= 1 and <= 999 ? new(weight) : null,
  };

  internal static XamlFontFamily? FontFamily(string text)
    => text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } names ? new(names) : null;

  internal static XamlPoint? Point(string text) => Numbers(text) is [var x, var y] ? new(x, y) : null;

  internal static XamlRect? Rect(string text)
    => text.Trim() == "Empty" ? XamlRect.Empty : Numbers(text) is [var x, var y, >= 0 and var width, >= 0 and var height] ? new(x, y, width, height) : null;

  /// <summary>A place and a size in MAUI's <c>AbsoluteLayout</c>, where <c>AutoSize</c> (<see cref="double.NaN"/>) stands for a size, as a missing one does.</summary>
  internal static XamlRect? Bounds(string text)
    => All(text, t => t.Equals("AutoSize", StringComparison.OrdinalIgnoreCase) ? double.NaN : Number(t)) switch {
      [var x, var y] => new(x, y, double.NaN, double.NaN),
      [var x, var y, var width, var height] when double.IsFinite(x) && double.IsFinite(y) => new(x, y, width, height),
      _ => null,
    };

  internal static XamlDuration? Duration(string text) => text.Trim() switch {
    "Automatic" => new(null, false),
    "Forever" => new(null, true),
    var time => Time(time) is { } span ? new(span, false) : null,
  };

  internal static XamlKeyTime? KeyTime(string text) => text.Trim() switch {
    "Uniform" => new(null, null, false),
    "Paced" => new(null, null, true),
    [.. var percent, '%'] => Number(percent) / 100 is >= 0 and <= 1 and var part ? new(null, part, false) : null,
    var time => Time(time) is { } span ? new(span, null, false) : null,
  };

  internal static TimeSpan? Time(string text) => TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var time) ? time : null;

  /// <summary>Names or numbers, several with commas between them for a combinable enumeration.</summary>
  private static XamlEnum? Enumeration(string text, XamlTypeInfo type) {
    var names = new List<string>();
    foreach (var part in text.Split(',', StringSplitOptions.TrimEntries)) {
      var isNumber = long.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number);
      var name = type.Values!.FirstOrDefault(v => isNumber ? v.Value == number : v.Name.Equals(part, StringComparison.OrdinalIgnoreCase)).Name;
      if (name is null)
        return null;

      if (!names.Contains(name))
        names.Add(name);
    }

    return names.Count == 1 || type.IsFlags ? new(type.Name, names) : null;
  }

  private static double? Number(string text) => double.TryParse(text, _Number, CultureInfo.InvariantCulture, out var value) ? value : null;

  private static double[]? Numbers(string text) => All(text, Number);

  private static double[]? Lengths(string text, XamlDialect dialect) => All(text, t => Length(t, dialect));

  private static double[]? All(string text, Func<string, double?> read) {
    if (Split(text) is not { } parts)
      return null;

    var values = new double[parts.Count];
    for (var i = 0; i < values.Length; ++i) {
      if (read(parts[i]) is not { } value)
        return null;
      values[i] = value;
    }

    return values;
  }

  /// <summary>Parts between which there is whitespace or one comma; <see langword="null"/> when a part is missing.</summary>
  private static List<string>? Split(string text) {
    var parts = new List<string>();
    foreach (var section in text.Split(',')) {
      var words = section.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
      if (words.Length == 0)
        return null;
      parts.AddRange(words);
    }

    return parts;
  }
}
