using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>new Icon(…)</c>: an icon file or stream loaded as the running backend's image, the entry closest to the
/// asked size picked as GDI+ picks it, or an icon made in another size.
/// </summary>
/// <remarks>
/// An icon is an <see cref="IImage"/> as any other image: it keeps its transparency and never changes. Without a
/// size the largest entry is loaded. A file that holds another image format (PNG, BMP) loads as that image.
/// </remarks>
public static class Icons {
  /// <summary>The icon in the file, as GDI+'s <c>new Icon(filename)</c>: its largest entry.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="ArgumentException">The file holds no icon NativeForms reads, as GDI+ reports it.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromFile(string filename) => FromFile(filename, 0, 0);

  /// <summary>The entry of the icon in the file closest to <paramref name="size"/>, as GDI+'s <c>new Icon(filename, size)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="ArgumentException">The file holds no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromFile(string filename, Size size) => FromFile(filename, size.Width, size.Height);

  /// <summary>The entry of the icon in the file whose width is closest to <paramref name="width"/>, as GDI+'s <c>new Icon(filename, width, height)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="ArgumentException">The file holds no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromFile(string filename, int width, int height) {
    ArgumentNullException.ThrowIfNull(filename);
    var path = Path.GetFullPath(filename);
    if (!File.Exists(path))
      throw new FileNotFoundException(message: null, fileName: path);
    return Load(File.ReadAllBytes(path), width, nameof(filename));
  }

  /// <summary>The icon the stream holds from its current position, as GDI+'s <c>new Icon(stream)</c>: its largest entry.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The stream holds no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromStream(Stream stream) => FromStream(stream, 0, 0);

  /// <summary>The entry of the icon the stream holds closest to <paramref name="size"/>, as GDI+'s <c>new Icon(stream, size)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The stream holds no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromStream(Stream stream, Size size) => FromStream(stream, size.Width, size.Height);

  /// <summary>The entry of the icon the stream holds whose width is closest to <paramref name="width"/>, as GDI+'s <c>new Icon(stream, width, height)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The stream holds no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromStream(Stream stream, int width, int height) {
    ArgumentNullException.ThrowIfNull(stream);
    using var buffer = new MemoryStream();
    stream.CopyTo(buffer);
    return Load(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), width, nameof(stream));
  }

  /// <summary>
  /// The icon in the resource <paramref name="resource"/> next to <paramref name="type"/>, as GDI+'s
  /// <c>new Icon(type, resource)</c>: its largest entry.
  /// </summary>
  /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">There is no such resource, or it is no icon NativeForms reads.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage FromResource(Type type, string resource) {
    using var stream = Bitmaps.Resource(type, resource);
    return FromStream(stream);
  }

  /// <summary>
  /// <paramref name="original"/> in <paramref name="size"/>, as GDI+'s <c>new Icon(original, size)</c>. GDI+ picks
  /// the closest entry of the original's file; a NativeForms icon holds one picture, so it is scaled, each pixel
  /// the average of those it covers, transparency included. The same size gives a copy.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="original"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException">The original gives no pixels (an animated image).</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage Create(IImage original, Size size) => Create(original, size.Width, size.Height);

  /// <summary><paramref name="original"/> in <paramref name="width"/> × <paramref name="height"/> pixels, as GDI+'s <c>new Icon(original, width, height)</c>; see <see cref="Create(IImage, Size)"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="original"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException">The original gives no pixels (an animated image).</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IImage Create(IImage original, int width, int height) {
    ArgumentNullException.ThrowIfNull(original);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    var source = new int[original.Width * original.Height];
    if (!original.TryCopyPixels(source))
      throw new ArgumentException("The icon gives no pixels to scale.", nameof(original));

    var pixels = width == original.Width && height == original.Height ? source : Scale(source, original.Width, original.Height, width, height);
    return BackendRegistry.Resolve().CreateImage(width, height, pixels);
  }

  private static IImage Load(ReadOnlySpan<byte> data, int width, string parameter) {
    try {
      if (data.Length >= 4 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0) {
        var (w, h, argb) = ImageDecoder.DecodeIco(data, width);
        return BackendRegistry.Resolve().CreateImage(w, h, argb);
      }

      return ImageCompat.Load(data);
    } catch (FormatException e) {
      throw new ArgumentException($"The data holds no icon NativeForms reads: {e.Message}", parameter, e);
    }
  }

  /// <summary>Area-averaged scaling with premultiplied alpha, so a transparent pixel adds no colour to its neighbours.</summary>
  internal static int[] Scale(int[] source, int sourceWidth, int sourceHeight, int width, int height) {
    var result = new int[width * height];
    for (var y = 0; y < height; ++y) {
      var top = y * sourceHeight / height;
      var bottom = Math.Max(top + 1, (y + 1) * sourceHeight / height);
      for (var x = 0; x < width; ++x) {
        var left = x * sourceWidth / width;
        var right = Math.Max(left + 1, (x + 1) * sourceWidth / width);
        long a = 0, r = 0, g = 0, b = 0;
        for (var sy = top; sy < bottom; ++sy)
          for (var sx = left; sx < right; ++sx) {
            var c = (uint)source[(sy * sourceWidth) + sx];
            var alpha = c >> 24;
            a += alpha;
            r += ((c >> 16) & 0xFF) * alpha;
            g += ((c >> 8) & 0xFF) * alpha;
            b += (c & 0xFF) * alpha;
          }

        var count = (right - left) * (bottom - top);
        result[(y * width) + x] = a == 0 ? 0 : (int)(((uint)(a / count) << 24) | ((uint)(r / a) << 16) | ((uint)(g / a) << 8) | (uint)(b / a));
      }
    }

    return result;
  }
}
