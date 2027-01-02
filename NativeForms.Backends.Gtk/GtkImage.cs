using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// A native bitmap backed by a Cairo image surface. Built decoder-free from 32-bit ARGB pixels: the
/// straight-alpha source is premultiplied into a private, unmanaged buffer kept alive for the surface's
/// lifetime, since <c>cairo_image_surface_create_for_data</c> does not copy the pixels it wraps.
/// </summary>
internal sealed partial class GtkImage : IImage {
  private nint _surface;
  private nint _buffer;
  private readonly int _stride;

  /// <summary>Halved copies of a large image, each half the size of the one before, built when first drawn that small.</summary>
  private readonly List<Level> _levels = [];

  private readonly record struct Level(nint Buffer, nint Surface, int Width, int Height, int Stride);

  /// <summary>Premultiplies the ARGB pixels into a Cairo ARGB32 surface (native-endian 0xAARRGGBB).</summary>
  internal GtkImage(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

    this.Width = width;
    this.Height = height;

    var stride = _stride = NativeMethods.cairo_format_stride_for_width(NativeMethods.CAIRO_FORMAT_ARGB32, width);
    _buffer = Marshal.AllocHGlobal(stride * height);

    unsafe {
      Premultiply(argb, width, height, (byte*)_buffer, stride);
    }

    _surface = NativeMethods.cairo_image_surface_create_for_data(
        _buffer, NativeMethods.CAIRO_FORMAT_ARGB32, width, height, stride);
    NativeMethods.cairo_surface_mark_dirty(_surface);

    // The halved copies are made here, on the thread that creates the image, rather than at its
    // first paint: an application that prepares pictures off the window's thread keeps that work off it.
    this.SurfaceFor(1, 1, out _, out _);
  }

  /// <summary>How many pixels an image needs before its rows are premultiplied on several threads.</summary>
  private const int ParallelPixels = 1 << 20;

  /// <summary>
  /// Writes straight-alpha 0xAARRGGBB pixels as Cairo ARGB32: premultiplied, native-endian, rows
  /// <paramref name="stride"/> bytes apart.
  /// </summary>
  /// <remarks>
  /// An opaque pixel is the same number in both forms, and a photograph is nothing but opaque
  /// pixels, so a row that is opaque throughout is copied as it stands — the check is a vector
  /// compare. Rows with any transparency are premultiplied a pixel at a time as before. A large image
  /// has its rows spread over the thread pool: a 24-megapixel photograph took 75 to 170 ms here, a
  /// pixel at a time on the calling thread, which is the window's whenever the picture was shown
  /// straight from a decode.
  /// </remarks>
  internal static unsafe void Premultiply(ReadOnlySpan<int> argb, int width, int height, byte* destination, int stride) {
    if (argb.Length < width * height)
      throw new ArgumentException("Fewer pixels than the size says.", nameof(argb));

    fixed (int* source = argb) {
      var from = (nint)source;
      var to = (nint)destination;
      if ((long)width * height < ParallelPixels)
        for (var y = 0; y < height; ++y)
          PremultiplyRow((uint*)from + (nint)y * width, (uint*)(to + (nint)y * stride), width);
      else
        Parallel.For(0, height, y => PremultiplyRow((uint*)from + (nint)y * width, (uint*)(to + (nint)y * stride), width));
    }
  }

  private static unsafe void PremultiplyRow(uint* source, uint* target, int width) {
    var row = new ReadOnlySpan<uint>(source, width);
    if (IsOpaque(row)) {
      row.CopyTo(new Span<uint>(target, width));
      return;
    }

    for (var x = 0; x < width; ++x) {
      var pixel = source[x];
      var a = (pixel >> 24) & 0xFF;
      var r = (pixel >> 16) & 0xFF;
      var g = (pixel >> 8) & 0xFF;
      var b = pixel & 0xFF;

      // Cairo ARGB32 stores premultiplied, native-endian 0xAARRGGBB (little-endian: B,G,R,A).
      r = r * a / 255;
      g = g * a / 255;
      b = b * a / 255;
      target[x] = (a << 24) | (r << 16) | (g << 8) | b;
    }
  }

  /// <summary>Whether every pixel of the row has an alpha of 255, which as an unsigned number is 0xFF000000 or more.</summary>
  private static bool IsOpaque(ReadOnlySpan<uint> row) {
    var x = 0;
    if (Vector.IsHardwareAccelerated) {
      var opaque = new Vector<uint>(0xFF000000u);
      for (; x <= row.Length - Vector<uint>.Count; x += Vector<uint>.Count)
#if NETCOREAPP3_0_OR_GREATER
        if (!Vector.GreaterThanOrEqualAll(new Vector<uint>(row[x..]), opaque))
#else
        if (!Vector.GreaterThanOrEqualAll(MemoryMarshal.Read<Vector<uint>>(MemoryMarshal.AsBytes(row[x..])), opaque))
#endif
          return false;
    }

    for (; x < row.Length; ++x)
      if (row[x] < 0xFF000000u)
        return false;

    return true;
  }

  /// <inheritdoc />
  public int Width { get; }

  /// <inheritdoc />
  public int Height { get; }

  /// <summary>The underlying Cairo surface handle, drawn by <see cref="GtkGraphics.DrawImage(IImage, System.Drawing.Rectangle)"/>.</summary>
  internal nint Surface => _surface;

  /// <summary>Copies enlarged by a whole factor for native widgets on a HiDPI window, one per factor asked for.</summary>
  private readonly List<Level> _enlarged = [];

  /// <summary>
  /// The surface a native widget — a button's or a label's image, a custom cursor — shows on a
  /// window GTK paints at a <paramref name="scale"/> factor: this image for 1, otherwise a copy
  /// <paramref name="scale"/> times as large in each direction, each pixel repeated
  /// (nearest-neighbour), with a device scale of <paramref name="scale"/>.
  /// </summary>
  /// <remarks>
  /// A directly set image is an icon, and GTK draws a 1× surface onto a 2× window through Cairo's
  /// interpolating filter. A copy at the window's own pixels with the matching device scale keeps
  /// the widget's size and is drawn pixel for pixel. The copy is made once per factor and freed
  /// with the image.
  /// </remarks>
  internal nint SurfaceAtScale(int scale) {
    if (scale <= 1 || _surface == 0)
      return _surface;

    foreach (var level in _enlarged)
      if (level.Width == this.Width * scale)
        return level.Surface;

    var (width, height) = (this.Width * scale, this.Height * scale);
    var stride = NativeMethods.cairo_format_stride_for_width(NativeMethods.CAIRO_FORMAT_ARGB32, width);
    var buffer = Marshal.AllocHGlobal(stride * height);
    unsafe {
      for (var y = 0; y < height; ++y) {
        var source = (uint*)(_buffer + (nint)(y / scale) * _stride);
        var target = (uint*)(buffer + (nint)y * stride);
        for (var x = 0; x < width; ++x)
          target[x] = source[x / scale];
      }
    }

    var surface = NativeMethods.cairo_image_surface_create_for_data(buffer, NativeMethods.CAIRO_FORMAT_ARGB32, width, height, stride);
    NativeMethods.cairo_surface_mark_dirty(surface);
    NativeMethods.cairo_surface_set_device_scale(surface, scale, scale);
    _enlarged.Add(new(buffer, surface, width, height, stride));
    return surface;
  }

  /// <summary>How many pixels an image needs before a reduced draw paints from a halved copy.</summary>
  internal const int ReducedCopyPixels = 1 << 20;

  /// <summary>
  /// The surface to paint for a draw at <paramref name="width"/> × <paramref name="height"/>: this
  /// image, or for a large image drawn at less than half its size, the smallest halved copy that is
  /// still at least that size.
  /// </summary>
  /// <remarks>
  /// Cairo scales an image down with an area filter over every source pixel it covers, on every
  /// paint: a 24-megapixel photograph fitted into a window took 125 to 180 ms each time it was
  /// painted. Painting from a copy within a factor of two of the drawn size, bilinearly, costs a few
  /// milliseconds and looks the same. The copies are box-averaged 2×2 from the premultiplied pixels,
  /// built with the image (a third more memory, for large images only) and freed with it. Small
  /// images, icons above all, paint from their own pixels exactly as before.
  /// </remarks>
  internal nint SurfaceFor(int width, int height, out int surfaceWidth, out int surfaceHeight) {
    surfaceWidth = this.Width;
    surfaceHeight = this.Height;
    if ((long)this.Width * this.Height < ReducedCopyPixels || _surface == 0)
      return _surface;

    var surface = _surface;
    var buffer = _buffer;
    var stride = _stride;
    for (var i = 0; surfaceWidth / 2 >= Math.Max(1, width) && surfaceHeight / 2 >= Math.Max(1, height); ++i) {
      if (i == _levels.Count)
        _levels.Add(Halve(buffer, surfaceWidth, surfaceHeight, stride));

      var level = _levels[i];
      (surface, buffer, stride, surfaceWidth, surfaceHeight) = (level.Surface, level.Buffer, level.Stride, level.Width, level.Height);
    }

    return surface;
  }

  private static Level Halve(nint source, int width, int height, int sourceStride) {
    var half = (Width: width / 2, Height: height / 2);
    var stride = NativeMethods.cairo_format_stride_for_width(NativeMethods.CAIRO_FORMAT_ARGB32, half.Width);
    var buffer = Marshal.AllocHGlobal(stride * half.Height);
    unsafe {
      Average2x2((byte*)source, sourceStride, (byte*)buffer, stride, half.Width, half.Height);
    }

    var surface = NativeMethods.cairo_image_surface_create_for_data(
        buffer, NativeMethods.CAIRO_FORMAT_ARGB32, half.Width, half.Height, stride);
    NativeMethods.cairo_surface_mark_dirty(surface);
    return new(buffer, surface, half.Width, half.Height, stride);
  }

  /// <summary>
  /// Writes a <paramref name="width"/> × <paramref name="height"/> image whose every pixel is the
  /// rounded average of a 2×2 block of the source, channel by channel. An odd last row or column of
  /// the source is left out. Averaging premultiplied pixels keeps them premultiplied.
  /// </summary>
  internal static unsafe void Average2x2(byte* source, int sourceStride, byte* destination, int stride, int width, int height) {
    var from = (nint)source;
    var to = (nint)destination;
    if ((long)width * height * 4 < ParallelPixels)
      for (var y = 0; y < height; ++y)
        AverageRow(from, sourceStride, to, stride, width, y);
    else
      Parallel.For(0, height, y => AverageRow(from, sourceStride, to, stride, width, y));
  }

  private static unsafe void AverageRow(nint source, int sourceStride, nint destination, int stride, int width, int y) {
    var top = (uint*)(source + (nint)(2 * y) * sourceStride);
    var bottom = (uint*)(source + (nint)(2 * y + 1) * sourceStride);
    var target = (uint*)(destination + (nint)y * stride);
    for (var x = 0; x < width; ++x) {
      uint p = top[2 * x], q = top[2 * x + 1], r = bottom[2 * x], t = bottom[2 * x + 1];

      // Two channels at a time, each in its own 16-bit lane: four bytes sum to at most 1020.
      var redBlue = (p & 0x00FF00FFu) + (q & 0x00FF00FFu) + (r & 0x00FF00FFu) + (t & 0x00FF00FFu);
      var alphaGreen = ((p >> 8) & 0x00FF00FFu) + ((q >> 8) & 0x00FF00FFu) + ((r >> 8) & 0x00FF00FFu) + ((t >> 8) & 0x00FF00FFu);
      target[x] = ((((alphaGreen + 0x00020002u) >> 2) & 0x00FF00FFu) << 8) | (((redBlue + 0x00020002u) >> 2) & 0x00FF00FFu);
    }
  }

  /// <inheritdoc />
  /// <remarks>Read back from the premultiplied surface, so a translucent pixel's colour is rounded as Cairo keeps it.</remarks>
  public bool TryCopyPixels(Span<int> argb) {
    if (_buffer == 0 || argb.Length < this.Width * this.Height)
      return false;

    unsafe {
      var rows = (byte*)_buffer;
      for (var y = 0; y < this.Height; ++y) {
        var pixel = (uint*)(rows + ((nint)y * _stride));
        for (var x = 0; x < this.Width; ++x)
          argb[(y * this.Width) + x] = unchecked((int)Unpremultiply(pixel[x]));
      }
    }

    return true;
  }

  private static uint Unpremultiply(uint p) {
    var a = (p >> 24) & 0xFF;
    if (a is 0 or 255)
      return a == 0 ? 0 : p;

    uint r = ((p >> 16) & 0xFF) * 255 / a, g = ((p >> 8) & 0xFF) * 255 / a, b = (p & 0xFF) * 255 / a;
    return (a << 24) | (Math.Min(r, 255) << 16) | (Math.Min(g, 255) << 8) | Math.Min(b, 255);
  }

  private GtkImage? _disabled;

  /// <inheritdoc />
  public IImage? DisabledImage => _disabled ??= this.CreateGrayscale();

  /// <summary>Realises a greyscale sibling for the disabled look, un-premultiplying this surface's own
  /// pixels so no separate source copy has to be kept alive.</summary>
  private GtkImage CreateGrayscale() {
    var argb = new int[this.Width * this.Height];
    var stride = NativeMethods.cairo_format_stride_for_width(NativeMethods.CAIRO_FORMAT_ARGB32, this.Width);
    unsafe {
      var rows = (byte*)_buffer;
      for (var y = 0; y < this.Height; ++y) {
        var pixel = (uint*)(rows + (y * stride));
        for (var x = 0; x < this.Width; ++x) {
          var p = pixel[x];
          var a = (p >> 24) & 0xFF;
          uint r = (p >> 16) & 0xFF, g = (p >> 8) & 0xFF, b = p & 0xFF;
          if (a > 0) // undo Cairo's premultiplication before weighting the channels
          {
            r = r * 255 / a;
            g = g * 255 / a;
            b = b * 255 / a;
          }

          var lum = ((r * 77) + (g * 150) + (b * 29)) >> 8;
          argb[(y * this.Width) + x] = unchecked((int)((a << 24) | (lum << 16) | (lum << 8) | lum));
        }
      }
    }

    return new GtkImage(this.Width, this.Height, argb);
  }

  /// <inheritdoc />
  public void Dispose() {
    _disabled?.Dispose();
    _disabled = null;

    foreach (var level in _levels) {
      NativeMethods.cairo_surface_destroy(level.Surface);
      Marshal.FreeHGlobal(level.Buffer);
    }

    _levels.Clear();

    foreach (var level in _enlarged) {
      NativeMethods.cairo_surface_destroy(level.Surface);
      Marshal.FreeHGlobal(level.Buffer);
    }

    _enlarged.Clear();

    if (_surface != 0) {
      NativeMethods.cairo_surface_destroy(_surface);
      _surface = 0;
    }

    if (_buffer != 0) {
      Marshal.FreeHGlobal(_buffer);
      _buffer = 0;
    }
  }
}
