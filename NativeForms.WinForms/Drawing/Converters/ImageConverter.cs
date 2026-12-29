using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.ImageConverter</c>: an image to and from the bytes of a picture file, as databases and resource files hold it.</summary>
/// <remarks>Written from System.Drawing.Common of dotnet/winforms, MIT licence, © .NET Foundation and Contributors, without its reflection.</remarks>
public class ImageConverter : TypeConverter {
  /// <summary>Whether the type is a picture's bytes or an icon, which is an image already.</summary>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(byte[]) || typeof(IImage).IsAssignableFrom(sourceType);

  /// <inheritdoc/>
  public override bool CanConvertTo(ITypeDescriptorContext? context, [NotNullWhen(true)] Type? destinationType) => destinationType == typeof(byte[]) || destinationType == typeof(string);

  /// <summary>Reads an image from the bytes of a picture file, also of one that a database wrapped in an OLE object's header.</summary>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value switch {
    IImage image => image,
    byte[] bytes => IImage.FromStream(Embedded(bytes) ?? new MemoryStream(bytes)),
    _ => base.ConvertFrom(context, culture, value),
  };

  /// <summary>
  /// Writes an image as a picture file (PNG for one made in memory) or as its type's name; <see langword="null"/> as no
  /// bytes or as <c>(none)</c>.
  /// </summary>
  /// <exception cref="NotSupportedException">It cannot be written so.</exception>
  public override object ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) {
    if (destinationType == typeof(string))
      switch (value) {
        case null:
          return "(none)";
        case IImage image:
          return image.ToString()!;
      }

    if (destinationType == typeof(byte[]))
      switch (value) {
        case null:
          return Array.Empty<byte>();
        case IImage image:
          using (var stream = new MemoryStream()) {
            image.Save(stream, image.RawFormat);
            return stream.ToArray();
          }
      }

    throw this.GetConvertFromException(value);
  }

  /// <inheritdoc/>
  public override bool GetPropertiesSupported(ITypeDescriptorContext? context) => true;

  /// <summary>The image's properties.</summary>
  [RequiresUnreferencedCode(ConverterProperties.Reflects)]
  public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext? context, object? value, Attribute[]? attributes) => ConverterProperties.With(Properties, attributes);

  internal static PropertyDescriptor[] Properties { get; } = [
    ConverterProperties.Of<IImage, object?>("Tag", static i => i.Tag, static (i, tag) => i.Tag = tag),
    ConverterProperties.Of<IImage, SizeF>("PhysicalDimension", static i => i.PhysicalDimension),
    ConverterProperties.Of<IImage, Size>("Size", static i => i.Size),
    ConverterProperties.Of<IImage, int>("Width", static i => i.Width, browsable: false),
    ConverterProperties.Of<IImage, int>("Height", static i => i.Height, browsable: false),
    ConverterProperties.Of<IImage, float>("HorizontalResolution", static i => i.HorizontalResolution),
    ConverterProperties.Of<IImage, float>("VerticalResolution", static i => i.VerticalResolution),
    ConverterProperties.Of<IImage, ImageFormat>("RawFormat", static i => i.RawFormat),
    ConverterProperties.Of<IImage, PixelFormat>("PixelFormat", static i => i.PixelFormat),
  ];

  /// <summary>
  /// The bitmap file in an OLE object as Access stores a Paint picture: a header of 20 bytes, the names it gives the
  /// lengths of, then an embedded object of class <c>PBrush</c> ([MS-OLEDS] 2.2.5). <see langword="null"/> for other bytes.
  /// </summary>
  private static MemoryStream? Embedded(byte[] data) {
    const int headerLength = 20;
    if (data.Length < headerLength || U16(0) != 0x1C15)
      return null;

    var (header, kind, name, type) = (U16(2), I32(4), U16(8), U16(10));
    if (kind != 2 || U16(12) != headerLength || U16(14) != headerLength + name || header != headerLength + name + type || I32(16) != -1)
      return null;

    // The OLE version, the format (2: embedded), then the class, topic and item names, each after its length.
    var at = header;
    if (at + 12 > data.Length || I32(at + 4) != 2 || I32(at + 8) != 7 || at + 31 > data.Length || !data.AsSpan(at + 12, 7).SequenceEqual("PBrush\0"u8))
      return null;

    at += 19;
    if (I32(at) != 0 || I32(at + 4) != 0)
      return null;

    var length = I32(at + 8);
    at += 12;
    return length >= 0 && length <= data.Length - at ? new(data, at, length, writable: false) : null;

    int U16(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));
    int I32(int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset));
  }
}
