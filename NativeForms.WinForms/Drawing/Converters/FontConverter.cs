using System.Collections;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.FontConverter</c>: a <see cref="Font"/> to and from the text <c>Arial, 8.25pt, style=Bold, Italic</c>
/// that settings files hold, and made anew from changed properties.
/// </summary>
/// <remarks>
/// Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its
/// reflection. A NativeForms font is sized in points, so a size in another unit is read as the points it comes to.
/// </remarks>
public class FontConverter : TypeConverter {
  private const string StylePrefix = "style=";
  private const float DefaultSize = 8.25f;

  /// <inheritdoc/>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

  /// <inheritdoc/>
  public override bool CanConvertTo(ITypeDescriptorContext? context, [NotNullWhen(true)] Type? destinationType) => destinationType == typeof(string);

  /// <summary>Writes a font as <c>name, sizept[, style=styles]</c>, with the culture's list separator and decimal sign.</summary>
  /// <exception cref="NotSupportedException"><paramref name="destinationType"/> is not text.</exception>
  public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) {
    if (value is not Font font || destinationType != typeof(string))
      return base.ConvertTo(context, culture, value, destinationType);

    culture ??= CultureInfo.CurrentCulture;
    var separator = culture.TextInfo.ListSeparator[0];
    var text = new StringBuilder(64).Append(font.Family).Append(separator).Append(' ').Append(font.SizeInPoints.ToString(culture)).Append("pt");
    if (font.Style != FontStyle.Regular)
      text.Append(separator).Append(' ').Append(StylePrefix).Append(font.Style);
    return text.ToString();
  }

  /// <summary>
  /// Reads a font from <c>name[, size[unit][, style=style[, style]]]</c>: the unit is <c>pt</c> (as without one),
  /// <c>px</c>, <c>in</c>, <c>mm</c>, <c>doc</c> or <c>world</c>, the size 8.25 points when there is none. Blank text reads as
  /// <see langword="null"/>.
  /// </summary>
  /// <exception cref="ArgumentException">The size, the unit or a style is none.</exception>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) {
    if (value is not string text)
      return base.ConvertFrom(context, culture, value);

    text = text.Trim();
    if (text.Length == 0)
      return null;

    culture ??= CultureInfo.CurrentCulture;
    var separator = culture.TextInfo.ListSeparator[0];
    var end = text.IndexOf(separator);
    if (end < 0)
      return Make(text, DefaultSize, FontStyle.Regular);

    var name = text[..end];
    var rest = text[(end + 1)..];
    var at = rest.IndexOf(StylePrefix, StringComparison.OrdinalIgnoreCase);
    var (size, unit) = Split((at < 0 ? rest : rest[..at]).Trim(), separator);

    var points = DefaultSize;
    if (size is not null && !float.TryParse(size, NumberStyles.Float, culture, out points))
      throw new ArgumentException($"Text \"{text}\" cannot be parsed. The expected text format is \"name{separator} size[units[{separator} style=style1[{separator} style2{separator} ...]]]\".", nameof(value));

    var measure = unit switch {
      "" or "pt" => GraphicsUnit.Point,
      "px" => GraphicsUnit.Pixel,
      "world" => GraphicsUnit.World,
      "in" => GraphicsUnit.Inch,
      "mm" => GraphicsUnit.Millimeter,
      "doc" => GraphicsUnit.Document,
      "display" => GraphicsUnit.Display,
      _ => throw new ArgumentException($"Value of '{unit}' is not valid for font size unit.", nameof(value)),
    };

    var style = FontStyle.Regular;
    if (at >= 0)
      foreach (var part in rest[(at + StylePrefix.Length)..].Split(separator))
        style |= Enum.Parse<FontStyle>(part.Trim(), ignoreCase: true);
    const FontStyle all = FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout;
    return (style & ~all) == 0 ? Make(name, Points(points, measure), style) : throw new InvalidEnumArgumentException(nameof(style), (int)style, typeof(FontStyle));
  }

  /// <summary>A size in points, at 96 pixels to the inch.</summary>
  private static float Points(float size, GraphicsUnit unit) => unit switch {
    GraphicsUnit.Point => size,
    GraphicsUnit.Pixel or GraphicsUnit.World => size * 72 / 96,
    GraphicsUnit.Inch => size * 72,
    GraphicsUnit.Millimeter => size * 72 / 25.4f,
    GraphicsUnit.Document => size * 72 / 300,
    _ => throw new ArgumentException("Parameter is not valid."),
  };

  /// <summary>The number of a size, <see langword="null"/> where no text comes first, and the letters after it.</summary>
  private static (string? Size, string Unit) Split(string text, char separator) {
    var letter = 0;
    while (letter < text.Length && !char.IsLetter(text[letter]))
      ++letter;
    return (letter == 0 ? null : text[..letter].Trim(separator, ' '), text[letter..].TrimEnd(separator, ' '));
  }

  /// <summary>The font, in the sans-serif face without a name. An <c>@</c> asks for vertical glyphs, which no NativeForms font has.</summary>
  private static Font Make(string name, float points, FontStyle style)
    => points > 0 && float.IsFinite(points)
      ? new(name.TrimStart('@') is { Length: > 0 } family ? family : FontFamily.GenericSansSerif.Name, points, style)
      : throw new ArgumentException($"Value of '{points}' is not valid for 'emSize'. 'emSize' should be greater than 0 and less than or equal to System.Single.MaxValue.", "emSize");

  /// <inheritdoc/>
  public override bool GetCreateInstanceSupported(ITypeDescriptorContext? context) => true;

  /// <summary>
  /// Makes a font of the properties <c>Name</c>, <c>Size</c>, <c>Unit</c>, <c>Bold</c>, <c>Italic</c>, <c>Underline</c> and
  /// <c>Strikeout</c>; those left out are 8 points, regular, in the platform's sans-serif face.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="propertyValues"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The size is not above zero, or its unit is <see cref="GraphicsUnit.Display"/>.</exception>
  /// <exception cref="InvalidCastException">A property is of another type.</exception>
  public override object CreateInstance(ITypeDescriptorContext? context, IDictionary propertyValues) {
    ArgumentNullException.ThrowIfNull(propertyValues);
    var size = Points((float?)propertyValues["Size"] ?? 8, (GraphicsUnit?)propertyValues["Unit"] ?? GraphicsUnit.Point);

    var style = FontStyle.Regular;
    foreach (var (name, flag) in new[] { ("Bold", FontStyle.Bold), ("Italic", FontStyle.Italic), ("Strikeout", FontStyle.Strikeout), ("Underline", FontStyle.Underline) })
      if ((bool?)propertyValues[name] == true)
        style |= flag;
    return Make((string?)propertyValues["Name"] ?? "", size, style);
  }

  /// <inheritdoc/>
  public override bool GetPropertiesSupported(ITypeDescriptorContext? context) => true;

  /// <summary>The font's properties: its name, size and unit, then the others by name.</summary>
  [RequiresUnreferencedCode(ConverterProperties.Reflects)]
  public override PropertyDescriptorCollection? GetProperties(ITypeDescriptorContext? context, object value, Attribute[]? attributes)
    => value is Font ? ConverterProperties.With(_properties, attributes) : base.GetProperties(context, value, attributes);

  private static readonly PropertyDescriptor[] _properties = [
    ConverterProperties.Of<Font, string>("Name", static f => f.Name),
    ConverterProperties.Of<Font, float>("Size", static f => f.Size),
    ConverterProperties.Of<Font, GraphicsUnit>("Unit", static f => f.Unit),
    ConverterProperties.Of<Font, bool>("Bold", static f => f.Bold),
    ConverterProperties.Of<Font, byte>("GdiCharSet", static f => f.GdiCharSet),
    ConverterProperties.Of<Font, bool>("GdiVerticalFont", static f => f.GdiVerticalFont),
    ConverterProperties.Of<Font, bool>("Italic", static f => f.Italic),
    ConverterProperties.Of<Font, bool>("Strikeout", static f => f.Strikeout),
    ConverterProperties.Of<Font, bool>("Underline", static f => f.Underline),
  ];
}
