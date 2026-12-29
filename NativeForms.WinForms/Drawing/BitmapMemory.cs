using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The caller's memory an off-screen bitmap was made over, as GDI+'s <c>new Bitmap(width, height, stride, format, scan0)</c>
/// (#768). GDI+ draws straight from it; here the bitmap takes up what was written there when it is next used, and writes
/// back what was drawn on it.
/// </summary>
internal sealed class BitmapMemory(nint scan0, int stride, PixelFormat format, int rowBytes) {
  /// <summary>Held as long as the bitmap lives.</summary>
  private static readonly ConditionalWeakTable<IImage, BitmapMemory> _all = new();

  /// <summary>Whether any bitmap has such memory: without, a draw asks no further.</summary>
  private static bool _any;

  /// <summary>The rows as they were last read or written, one after the other, and the pixels the bitmap showed for them.</summary>
  private byte[]? _rows;
  private int[] _shown = [];

  /// <summary>A row and a picture to work in, kept so that drawing a bitmap over and over allocates nothing.</summary>
  private readonly byte[] _row = new byte[rowBytes];
  private int[] _pixels = [];

  /// <summary>Lays the bitmap over the memory and shows what is there.</summary>
  public static IBitmapSurface Attach(IBitmapSurface bitmap, nint scan0, int stride, PixelFormat format) {
    _any = true;
    _all.AddOrUpdate(bitmap, new(scan0, stride, format, PixelCodec.RowBytes(bitmap.Width, format)));
    Load(bitmap);
    return bitmap;
  }

  /// <summary>Lets go of the memory: the bitmap was given another format, and with it pixels of its own.</summary>
  public static void Detach(IImage image) => _all.Remove(image);

  /// <summary>Takes up what was written into the memory since.</summary>
  public static void Load(IImage image) {
    if (_any && image is IBitmapSurface bitmap && _all.TryGetValue(image, out var memory))
      memory.Load(bitmap);
  }

  /// <summary>Writes what was drawn on the bitmap since into the memory.</summary>
  public static void Save(IImage image) {
    if (_any && image is IBitmapSurface bitmap && _all.TryGetValue(image, out var memory))
      memory.Save(bitmap);
  }

  private void Load(IBitmapSurface bitmap) {
    var (width, height, length) = (bitmap.Width, bitmap.Height, rowBytes);
    var changed = _rows is null;
    var rows = _rows ??= new byte[length * height];
    var row = _row;
    for (var y = 0; y < height; ++y) {
      Marshal.Copy(this.Row(y), row, 0, length);
      if (!changed && row.AsSpan().SequenceEqual(rows.AsSpan(y * length, length)))
        continue;
      changed = true;
      row.CopyTo(rows.AsSpan(y * length));
    }

    if (!changed)
      return;

    int[] pixels;
    if (ImageStore.Of(bitmap) is { Indices: { } indices } store) {
      for (var y = 0; y < height; ++y)
        PixelCodec.Unpack(rows.AsSpan(y * length, length), indices.AsSpan(y * width, width), format);
      pixels = store.Colors(indices);
    } else {
      pixels = this.Pixels(width * height);
      for (var y = 0; y < height; ++y)
        PixelCodec.Decode(rows.AsSpan(y * length, length), pixels.AsSpan(y * width, width), format);
    }

    ImageStore.Replace(bitmap, pixels, new(0, 0, width, height));
    if (_shown.Length == 0)
      _shown = new int[width * height];
    bitmap.CopyPixels(_shown);
  }

  private void Save(IBitmapSurface bitmap) {
    var (width, height, length) = (bitmap.Width, bitmap.Height, rowBytes);
    if (_rows is not { } rows)
      return;

    var pixels = this.Pixels(width * height);
    bitmap.CopyPixels(pixels);
    var indices = ImageStore.Of(bitmap)?.Indices;
    var row = _row;
    for (var y = 0; y < height; ++y) {
      var now = pixels.AsSpan(y * width, width);
      var before = _shown.AsSpan(y * width, width);
      if (now.SequenceEqual(before))
        continue;

      row.AsSpan().Clear();
      if (indices is not null) {
        PixelCodec.Pack(indices.AsSpan(y * width, width), row, format);
      } else {
        // A pixel nobody drew on keeps its bytes, and its alpha with them, which the bitmap itself does not hold.
        PixelCodec.Encode(now, row, format);
        var size = PixelCodec.Bits(format) / 8;
        for (var x = 0; x < width; ++x)
          if (now[x] == before[x])
            rows.AsSpan(y * length + x * size, size).CopyTo(row.AsSpan(x * size));
      }

      Marshal.Copy(row, 0, this.Row(y), length);
      row.CopyTo(rows.AsSpan(y * length));
      now.CopyTo(before);
    }
  }

  private int[] Pixels(int count) => _pixels.Length == count ? _pixels : _pixels = new int[count];

  private nint Row(int y) => scan0 + (y * (nint)stride);
}
