using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.ImageFormatConverter</c>: an <see cref="ImageFormat"/> to and from its name.</summary>
/// <remarks>Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its reflection.</remarks>
public class ImageFormatConverter : TypeConverter {
  /// <inheritdoc/>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

  /// <inheritdoc/>
  public override bool CanConvertTo(ITypeDescriptorContext? context, [NotNullWhen(true)] Type? destinationType) => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

  /// <summary>Reads a format by its name, whatever its case, or from <c>[ImageFormat: guid]</c>.</summary>
  /// <exception cref="FormatException">There is no such format.</exception>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) {
    if (value is not string text)
      return base.ConvertFrom(context, culture, value);
    if (text.Length >= 50 && text[0] == '[' && Guid.TryParse(text.AsSpan(14, 36), out var guid))
      return new ImageFormat(guid);

    foreach (var (name, format) in ImageFormat.Named)
      if (name.Equals(text, StringComparison.OrdinalIgnoreCase))
        return format;
    throw new FormatException($"{text} is not a valid value for ImageFormat.");
  }

  /// <summary>Writes a format's name.</summary>
  public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
    => value is ImageFormat format && destinationType == typeof(string) ? format.ToString() : base.ConvertTo(context, culture, value, destinationType);

  /// <summary>The formats that have a name.</summary>
  public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => new(Array.ConvertAll(ImageFormat.Named, static f => f.Format));

  /// <inheritdoc/>
  public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
}
