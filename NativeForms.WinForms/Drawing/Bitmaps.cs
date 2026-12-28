using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>new Bitmap(width, height)</c>: an off-screen bitmap of the running backend that
/// <see cref="Graphics.FromImage"/> draws on and any surface draws as an image.
/// </summary>
/// <remarks>
/// The bitmap is opaque (see <see cref="IBitmapSurface"/>): it starts white rather than transparent, and what is
/// drawn on it is blended over that. Dispose it when done.
/// </remarks>
public static class Bitmaps {
  /// <summary>A white bitmap of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height) => Create(width, height, Color.White);

  /// <summary>
  /// A bitmap of <paramref name="width"/> × <paramref name="height"/> pixels, as GDI+'s
  /// <c>new Bitmap(width, height, format)</c>: white in a format with alpha, whose pixels GDI+ starts transparent, and
  /// black in any other, as in GDI+. It draws 32-bit pixels whatever the format; in an indexed one it keeps the palette
  /// indices beside them, which <c>LockBits</c> gives and <c>Palette</c> recolours.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height, PixelFormat format) {
    if (!PixelCodec.IsStored(format))
      throw new ArgumentException($"{format} is no format a bitmap is kept in.", nameof(format));

    var bitmap = Create(width, height, (format & PixelFormat.Alpha) != 0 ? Color.White : Color.Black);
    if (PixelCodec.IsIndexed(format))
      return ImageStore.Keep(bitmap, new(format, Halftone.DefaultPalette(format), new byte[width * height]));
    return format == PixelFormat.Format32bppArgb ? bitmap : ImageStore.Keep(bitmap, new(format));
  }

  /// <summary>
  /// A white bitmap of <paramref name="width"/> × <paramref name="height"/> pixels, as GDI+'s
  /// <c>new Bitmap(width, height, graphics)</c>, which takes the resolution of <paramref name="graphics"/>: every
  /// NativeForms surface is at 96 DPI, so it is the plain off-screen bitmap.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="graphics"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height, Graphics graphics) {
    ArgumentNullException.ThrowIfNull(graphics);
    return Create(width, height, Color.White);
  }

  /// <summary>A bitmap of <paramref name="width"/> × <paramref name="height"/> pixels filled with the opaque <paramref name="background"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException"><paramref name="background"/> is not opaque.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height, Color background) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    return BackendRegistry.Resolve().CreateBitmapSurface(width, height, background);
  }

  /// <summary>
  /// A bitmap of <paramref name="image"/>'s size with the image drawn on it, as GDI+'s <c>new Bitmap(image)</c>: a
  /// copy that can be drawn on and set pixel by pixel. The bitmap is opaque, so transparent parts of the image
  /// come out white.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    return Create(image, image.Width, image.Height);
  }

  /// <summary>A bitmap of <paramref name="size"/> with <paramref name="original"/> drawn scaled onto it, as GDI+'s <c>new Bitmap(image, size)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="original"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(IImage original, Size size) => Create(original, size.Width, size.Height);

  /// <summary>A bitmap of <paramref name="width"/> × <paramref name="height"/> pixels with <paramref name="original"/> drawn scaled onto it, as GDI+'s <c>new Bitmap(image, width, height)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="original"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(IImage original, int width, int height) {
    ArgumentNullException.ThrowIfNull(original);
    var bitmap = Create(width, height);
    bitmap.Graphics.DrawImage(Graphics.Frame(original), new Rectangle(0, 0, width, height), ImageScaling.Smooth);
    return bitmap;
  }

  /// <summary>The image in the file, as GDI+'s <c>new Bitmap(filename)</c>; see <c>IImage.FromFile</c> of <see cref="ImageCompat"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="OutOfMemoryException">The file is no image NativeForms reads, as GDI+ reports it.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromFile(string filename) => IImage.FromFile(filename);

  /// <summary>The image the stream holds, as GDI+'s <c>new Bitmap(stream)</c>; see <c>IImage.FromStream</c> of <see cref="ImageCompat"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The stream holds no image NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromStream(Stream stream) => IImage.FromStream(stream);
}
