using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.IconConverter</c>: an icon to and from the bytes of an icon file, and to a bitmap.</summary>
/// <remarks>Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its reflection.</remarks>
public class IconConverter : ExpandableObjectConverter {
  /// <inheritdoc/>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(byte[]);

  /// <inheritdoc/>
  public override bool CanConvertTo(ITypeDescriptorContext? context, [NotNullWhen(true)] Type? destinationType)
    => destinationType == typeof(byte[]) || destinationType == typeof(string) || destinationType == typeof(IImage);

  /// <summary>Reads an icon from the bytes of an icon file.</summary>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    => value is byte[] bytes ? Icons.FromStream(new MemoryStream(bytes)) : base.ConvertFrom(context, culture, value);

  /// <summary>Writes an icon as an icon file, as an image or as <c>(Icon)</c>, and <see langword="null"/> as <c>(none)</c>.</summary>
  /// <exception cref="NotSupportedException">It cannot be written so.</exception>
  public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) {
    if (destinationType == typeof(string) && value is null or IImage)
      return value is null ? "(none)" : "(Icon)";
    if (value is not IImage icon)
      throw this.GetConvertFromException(value);
    if (destinationType == typeof(IImage))
      return icon;
    if (destinationType != typeof(byte[]))
      throw this.GetConvertFromException(value);

    using var stream = new MemoryStream();
    icon.Save(stream, ImageFormat.Icon);
    return stream.ToArray();
  }

  /// <summary>The icon's properties.</summary>
  [RequiresUnreferencedCode(ConverterProperties.Reflects)]
  public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext? context, object? value, Attribute[]? attributes) => ConverterProperties.With(_properties, attributes);

  private static readonly PropertyDescriptor[] _properties = [
    ConverterProperties.Of<IImage, int>("Height", static i => i.Height, browsable: false),
    ConverterProperties.Of<IImage, Size>("Size", static i => i.Size),
    ConverterProperties.Of<IImage, int>("Width", static i => i.Width, browsable: false),
  ];
}
