namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>ImageCodecFlags</c> (#768): what an <see cref="ImageCodecInfo"/> does.</summary>
[Flags]
public enum ImageCodecFlags {
  /// <summary>It writes images.</summary>
  Encoder = 1,

  /// <summary>It reads images.</summary>
  Decoder = 2,

  /// <summary>It works on bitmaps.</summary>
  SupportBitmap = 4,

  /// <summary>It works on metafiles.</summary>
  SupportVector = 8,

  /// <summary>It writes only where it can seek.</summary>
  SeekableEncode = 16,

  /// <summary>It waits while it reads.</summary>
  BlockingDecode = 32,

  /// <summary>It is GDI+'s own.</summary>
  Builtin = 65536,

  /// <summary>Not used by GDI+.</summary>
  System = 131072,

  /// <summary>Not used by GDI+.</summary>
  User = 262144,
}

/// <summary>GDI+'s <c>ImageFlags</c> (#768): what <c>Image.Flags</c> says about an image.</summary>
[Flags]
public enum ImageFlags {
  /// <summary>Nothing.</summary>
  None = 0,

  /// <summary>A metafile.</summary>
  Scalable = 1,

  /// <summary>It has alpha.</summary>
  HasAlpha = 2,

  /// <summary>It has alpha other than none and full.</summary>
  HasTranslucent = 4,

  /// <summary>Not used by GDI+.</summary>
  PartiallyScalable = 8,

  /// <summary>Its colours are RGB.</summary>
  ColorSpaceRgb = 16,

  /// <summary>Its colours are CMYK.</summary>
  ColorSpaceCmyk = 32,

  /// <summary>It is grey.</summary>
  ColorSpaceGray = 64,

  /// <summary>Its colours are YCbCr.</summary>
  ColorSpaceYcbcr = 128,

  /// <summary>Its colours are YCCK.</summary>
  ColorSpaceYcck = 256,

  /// <summary>Its file says its resolution.</summary>
  HasRealDpi = 4096,

  /// <summary>Its file says its size.</summary>
  HasRealPixelSize = 8192,

  /// <summary>Its pixels are the file's.</summary>
  ReadOnly = 65536,

  /// <summary>Its pixels may be kept.</summary>
  Caching = 131072,
}

/// <summary>
/// An image encoder or decoder, as <c>System.Drawing.Imaging.ImageCodecInfo</c> (#768): GDI+'s five encoders and eight
/// decoders with GDI+'s names, GUIDs and signatures, so code that finds one by its MIME type or format works. The codecs
/// are NativeForms' own; the two of the metafiles are listed but nothing reads them.
/// </summary>
public sealed class ImageCodecInfo {
  internal ImageCodecInfo() { }

  /// <summary>The GUID of the codec.</summary>
  public Guid Clsid { get; set; }

  /// <summary>The GUID of the format, as <see cref="ImageFormat.Guid"/>.</summary>
  public Guid FormatID { get; set; }

  /// <summary>The name, such as <c>Built-in PNG Codec</c>.</summary>
  public string? CodecName { get; set; }

  /// <summary>The library of a codec that is not built in; always <see langword="null"/>.</summary>
  public string? DllName { get; set; }

  /// <summary>The name of the format, such as <c>PNG</c>.</summary>
  public string? FormatDescription { get; set; }

  /// <summary>The file name patterns, separated by semicolons.</summary>
  public string? FilenameExtension { get; set; }

  /// <summary>The MIME type.</summary>
  public string? MimeType { get; set; }

  /// <summary>What it does.</summary>
  public ImageCodecFlags Flags { get; set; }

  /// <summary>1, as in GDI+.</summary>
  public int Version { get; set; }

  /// <summary>The bytes a file starts with, one pattern per kind.</summary>
  public byte[][]? SignaturePatterns { get; set; }

  /// <summary>Which bits of each pattern count.</summary>
  public byte[][]? SignatureMasks { get; set; }

  /// <summary>GDI+'s decoders, in its order.</summary>
  public static ImageCodecInfo[] GetImageDecoders() => [
    Codec(ImageFormat.Bmp), Codec(ImageFormat.Jpeg), Codec(ImageFormat.Gif), Codec(ImageFormat.Emf), Codec(ImageFormat.Wmf),
    Codec(ImageFormat.Tiff), Codec(ImageFormat.Png), Codec(ImageFormat.Icon)];

  /// <summary>GDI+'s encoders, in its order.</summary>
  public static ImageCodecInfo[] GetImageEncoders() => [
    Codec(ImageFormat.Bmp), Codec(ImageFormat.Jpeg), Codec(ImageFormat.Gif), Codec(ImageFormat.Tiff), Codec(ImageFormat.Png)];

  /// <summary>The format the codec writes, or <see langword="null"/> where <paramref name="clsid"/> is no encoder.</summary>
  internal static ImageFormat? Encodes(Guid clsid) {
    foreach (var format in (ReadOnlySpan<ImageFormat>)[ImageFormat.Bmp, ImageFormat.Jpeg, ImageFormat.Gif, ImageFormat.Tiff, ImageFormat.Png])
      if (Id(format) == clsid)
        return format;
    return null;
  }

  private static Guid Id(ImageFormat format) => new(0x557CF400 + Number(format), 0x1A04, 0x11D3, 0x9A, 0x73, 0, 0, 0xF8, 0x1E, 0xF3, 0x2E);

  private static int Number(ImageFormat format)
    => format.Equals(ImageFormat.Bmp) ? 0 : format.Equals(ImageFormat.Jpeg) ? 1 : format.Equals(ImageFormat.Gif) ? 2 : format.Equals(ImageFormat.Emf) ? 3
      : format.Equals(ImageFormat.Wmf) ? 4 : format.Equals(ImageFormat.Tiff) ? 5 : format.Equals(ImageFormat.Png) ? 6 : 7;

  private static ImageCodecInfo Codec(ImageFormat format) {
    var (name, files, mime, signatures) = Number(format) switch {
      0 => ("BMP", "*.BMP;*.DIB;*.RLE", "image/bmp", (byte[][])[[0x42, 0x4D]]),
      1 => ("JPEG", "*.JPG;*.JPEG;*.JPE;*.JFIF", "image/jpeg", [[0xFF, 0xD8]]),
      2 => ("GIF", "*.GIF", "image/gif", [[0x47, 0x49, 0x46, 0x38, 0x39, 0x61], [0x47, 0x49, 0x46, 0x38, 0x37, 0x61]]),
      3 => ("EMF", "*.EMF", "image/x-emf", [[.. new byte[40], 0x20, 0x45, 0x4D, 0x46]]),
      4 => ("WMF", "*.WMF", "image/x-wmf", [[0xD7, 0xCD, 0xC6, 0x9A]]),
      5 => ("TIFF", "*.TIF;*.TIFF", "image/tiff", [[0x49, 0x49], [0x4D, 0x4D]]),
      6 => ("PNG", "*.PNG", "image/png", [[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]]),
      _ => ("ICO", "*.ICO", "image/x-icon", [[0, 0, 1, 0]]),
    };
    var masks = new byte[signatures.Length][];
    for (var i = 0; i < masks.Length; ++i) {
      masks[i] = new byte[signatures[i].Length];
      // An EMF is known by the four bytes at 40, everything else from its first byte on.
      masks[i].AsSpan(name == "EMF" ? 40 : 0).Fill(0xFF);
    }

    return new() {
      Clsid = Id(format),
      FormatID = format.Guid,
      CodecName = $"Built-in {name} Codec",
      FormatDescription = name,
      FilenameExtension = files,
      MimeType = mime,
      Flags = ImageCodecFlags.Builtin | ImageCodecFlags.SupportBitmap | ImageCodecFlags.Decoder | (Number(format) is 3 or 4 or 7 ? 0 : ImageCodecFlags.Encoder),
      Version = 1,
      SignaturePatterns = signatures,
      SignatureMasks = masks,
    };
  }
}

/// <summary>What the frames of an image are, as <c>System.Drawing.Imaging.FrameDimension</c> (#768): pages, times or resolutions.</summary>
public sealed class FrameDimension(Guid guid) {
  /// <summary>Frames in time, as those of an animated GIF.</summary>
  public static FrameDimension Time { get; } = new(new("6aedbd6d-3fb5-418a-83a6-7f45229dc872"));

  /// <summary>The same picture in several resolutions.</summary>
  public static FrameDimension Resolution { get; } = new(new("84236f7b-3bd3-428f-8dab-4ea1439ca315"));

  /// <summary>Pages, as those of a TIFF.</summary>
  public static FrameDimension Page { get; } = new(new("7462dc86-6180-4c7e-8e3f-ee7333a7a483"));

  /// <summary>The GUID GDI+ names the dimension by.</summary>
  public Guid Guid => guid;

  /// <summary>Whether <paramref name="o"/> is the same dimension.</summary>
  public override bool Equals(object? o) => o is FrameDimension other && other.Guid == guid;

  /// <summary>The GUID's hash.</summary>
  public override int GetHashCode() => guid.GetHashCode();

  /// <summary>The name of a known dimension, or <c>[FrameDimension: guid]</c>.</summary>
  public override string ToString()
    => ReferenceEquals(this, Time) ? "Time" : ReferenceEquals(this, Resolution) ? "Resolution" : ReferenceEquals(this, Page) ? "Page" : $"[FrameDimension: {guid}]";
}

/// <summary>One entry of an image's metadata, such as an Exif field, as <c>System.Drawing.Imaging.PropertyItem</c> (#768).</summary>
/// <remarks>GDI+ hides the constructor; it is public here, so converted code need not make one by reflection.</remarks>
public sealed class PropertyItem {
  /// <summary>The tag, such as 0x0112 for the orientation.</summary>
  public int Id { get; set; }

  /// <summary>The bytes of <see cref="Value"/> that count.</summary>
  public int Len { get; set; }

  /// <summary>What the value is: 1 bytes, 2 a zero-terminated string, 3 16-bit and 4 32-bit integers, 5 rational numbers, 7 bytes of any kind, 9 and 10 signed 4 and 5.</summary>
  public short Type { get; set; }

  /// <summary>The value's bytes, little-endian.</summary>
  public byte[]? Value { get; set; }

  internal PropertyItem Copy() => new() { Id = this.Id, Len = this.Len, Type = this.Type, Value = (byte[]?)this.Value?.Clone() };

  internal static PropertyItem Of(int id, short type, ReadOnlySpan<byte> value) => new() { Id = id, Type = type, Len = value.Length, Value = value.ToArray() };
}
