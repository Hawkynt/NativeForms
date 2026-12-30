namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s image file formats (<c>System.Drawing.Imaging.ImageFormat</c>), each named by GDI+'s GUID. <c>Save</c>
/// encodes <see cref="Png"/>, <see cref="Jpeg"/>, <see cref="Bmp"/>, <see cref="Gif"/>, <see cref="Tiff"/> and <see cref="Icon"/> in-house
/// (<see cref="MemoryBmp"/> as PNG, as GDI+ writes a bitmap made in memory); the others have no encoder, in GDI+ neither.
/// </summary>
public sealed class ImageFormat(Guid guid) : IEquatable<ImageFormat> {
  /// <summary>The GUID GDI+ names the format by.</summary>
  public Guid Guid => guid;

  /// <summary>A bitmap made in memory.</summary>
  public static ImageFormat MemoryBmp { get; } = new(new("b96b3caa-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Windows bitmap.</summary>
  public static ImageFormat Bmp { get; } = new(new("b96b3cab-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Enhanced metafile.</summary>
  public static ImageFormat Emf { get; } = new(new("b96b3cac-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Windows metafile.</summary>
  public static ImageFormat Wmf { get; } = new(new("b96b3cad-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>JPEG.</summary>
  public static ImageFormat Jpeg { get; } = new(new("b96b3cae-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Portable Network Graphics.</summary>
  public static ImageFormat Png { get; } = new(new("b96b3caf-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Graphics Interchange Format.</summary>
  public static ImageFormat Gif { get; } = new(new("b96b3cb0-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Tagged Image File Format.</summary>
  public static ImageFormat Tiff { get; } = new(new("b96b3cb1-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Exchangeable Image File format.</summary>
  public static ImageFormat Exif { get; } = new(new("b96b3cb2-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>Windows icon.</summary>
  public static ImageFormat Icon { get; } = new(new("b96b3cb5-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>High Efficiency Image Format.</summary>
  public static ImageFormat Heif { get; } = new(new("b96b3cb6-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>WebP.</summary>
  public static ImageFormat Webp { get; } = new(new("b96b3cb7-0728-11d3-9d7b-0000f81ef32e"));

  /// <summary>The formats by GDI+'s names, in its order.</summary>
  internal static (string Name, ImageFormat Format)[] Named { get; } = [
    ("MemoryBMP", MemoryBmp), ("Bmp", Bmp), ("Emf", Emf), ("Wmf", Wmf), ("Gif", Gif), ("Jpeg", Jpeg), ("Png", Png),
    ("Tiff", Tiff), ("Exif", Exif), ("Icon", Icon), ("Heif", Heif), ("Webp", Webp),
  ];

  /// <summary>Whether <paramref name="other"/> names the same format.</summary>
  public bool Equals(ImageFormat? other) => other is not null && other.Guid == guid;

  /// <summary>Whether <paramref name="o"/> is an <see cref="ImageFormat"/> of the same GUID.</summary>
  public override bool Equals(object? o) => o is ImageFormat other && this.Equals(other);

  /// <summary>The GUID's hash.</summary>
  public override int GetHashCode() => guid.GetHashCode();

  /// <summary>The format's name as GDI+ gives it (<c>MemoryBMP</c>, <c>Png</c>, …), or <c>[ImageFormat: guid]</c>.</summary>
  public override string ToString() {
    foreach (var (name, format) in Named)
      if (format.Guid == guid)
        return name;
    return $"[ImageFormat: {guid}]";
  }
}
