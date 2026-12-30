using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// A native image backed by a 32bpp top-down DIB section (an <c>HBITMAP</c>). Constructed decoder-free
/// from ARGB pixels (0xAARRGGBB): the channels are premultiplied and stored in the DIB's native BGRA
/// byte order so <c>AlphaBlend</c> can composite it with correct per-pixel alpha. The handle is owned by
/// this instance and released on <see cref="Dispose"/>.
/// </summary>
internal sealed unsafe partial class Win32Image : IImage {
  private nint _bitmap;

  /// <summary>Creates the DIB section and fills it with premultiplied pixels from <paramref name="argb"/>.</summary>
  public Win32Image(int width, int height, ReadOnlySpan<int> argb) {
    this.Width = width;
    this.Height = height;
    var destination = this.CreateBits();
    var count = Math.Min(destination.Length, argb.Length);
    for (var i = 0; i < count; ++i)
      destination[i] = Premultiply(unchecked((uint)argb[i]));
  }

  /// <summary>Creates the left-to-right mirror image of <paramref name="source"/>'s pixels, already premultiplied.</summary>
  private Win32Image(Win32Image source) {
    this.Width = source.Width;
    this.Height = source.Height;
    var destination = this.CreateBits();
    if (destination.IsEmpty || source._bits == 0)
      return;

    var pixels = new ReadOnlySpan<uint>((void*)source._bits, destination.Length);
    for (var y = 0; y < this.Height; ++y) {
      var row = y * this.Width;
      for (var x = 0; x < this.Width; ++x)
        destination[row + x] = pixels[row + this.Width - 1 - x];
    }
  }

  /// <summary>Creates the top-down 32bpp DIB section and returns its pixels; empty when the size or the creation fails.</summary>
  private Span<uint> CreateBits() {
    var (width, height) = (this.Width, this.Height);
    if (width <= 0 || height <= 0)
      return [];

    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = (uint)sizeof(NativeMethods.BITMAPINFOHEADER),
        biWidth = width,

        // Negative height => a top-down DIB whose first row is the top of the image.
        biHeight = -height,
        biPlanes = 1,
        biBitCount = 32,
        biCompression = NativeMethods.BI_RGB,
      },
    };

    this._bitmap = NativeMethods.CreateDIBSection(0, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    if (this._bitmap == 0 || bits == 0)
      return [];

    this._bits = bits;
    return new Span<uint>((void*)bits, width * height);
  }

  private nint _bits;
  private Win32Image? _disabled;
  private Win32Image? _mirrored;

  /// <summary>The image flipped left to right, made on the first request (<c>RightToLeftAutoMirrorImage</c>); this image when it has no pixels.</summary>
  internal Win32Image Mirrored => this._bitmap == 0 || this._bits == 0 ? this : (this._mirrored ??= new Win32Image(this));

  /// <inheritdoc/>
  public IImage? DisabledImage => this._bitmap == 0 || this._bits == 0 ? null : (this._disabled ??= this.CreateGrayscale());

  /// <summary>The image's straight-alpha ARGB pixels, row-major from the top: the DIB's premultiplied pixels undone.</summary>
  internal int[] ToArgb() {
    var argb = new int[Math.Max(0, this.Width * this.Height)];
    if (this._bits == 0)
      return argb;

    var source = new Span<uint>((void*)this._bits, argb.Length);
    for (var i = 0; i < argb.Length; ++i) {
      var p = source[i];
      var a = (p >> 24) & 0xFF;
      if (a is 0 or 0xFF) {
        argb[i] = unchecked((int)p);
        continue;
      }

      var r = Math.Min(255u, (((p >> 16) & 0xFF) * 255) / a);
      var g = Math.Min(255u, (((p >> 8) & 0xFF) * 255) / a);
      var b = Math.Min(255u, ((p & 0xFF) * 255) / a);
      argb[i] = unchecked((int)((a << 24) | (r << 16) | (g << 8) | b));
    }

    return argb;
  }

  /// <summary>Realises a greyscale sibling for the disabled look, un-premultiplying the DIB's own
  /// pixels so no separate source copy is retained.</summary>
  private Win32Image CreateGrayscale() {
    var argb = new int[this.Width * this.Height];
    var source = new Span<uint>((void*)this._bits, argb.Length);
    for (var i = 0; i < argb.Length; ++i) {
      var p = source[i];
      var a = (p >> 24) & 0xFF;
      uint r = (p >> 16) & 0xFF, g = (p >> 8) & 0xFF, b = p & 0xFF;
      if (a > 0) // undo the premultiplication before weighting the channels
      {
        r = r * 255 / a;
        g = g * 255 / a;
        b = b * 255 / a;
      }

      var lum = ((r * 77) + (g * 150) + (b * 29)) >> 8;
      argb[i] = unchecked((int)((a << 24) | (lum << 16) | (lum << 8) | lum));
    }

    return new Win32Image(this.Width, this.Height, argb);
  }

  /// <inheritdoc/>
  /// <remarks>Read back from the premultiplied DIB, so a translucent pixel's colour is rounded as it is kept.</remarks>
  public bool TryCopyPixels(Span<int> argb) {
    var count = this.Width * this.Height;
    if (this._bits == 0 || argb.Length < count)
      return false;

    var source = new ReadOnlySpan<uint>((void*)this._bits, count);
    for (var i = 0; i < count; ++i) {
      var p = source[i];
      var a = (p >> 24) & 0xFF;
      if (a is 0 or 255) {
        argb[i] = a == 0 ? 0 : unchecked((int)p);
        continue;
      }

      uint r = Math.Min(((p >> 16) & 0xFF) * 255 / a, 255), g = Math.Min(((p >> 8) & 0xFF) * 255 / a, 255), b = Math.Min((p & 0xFF) * 255 / a, 255);
      argb[i] = unchecked((int)((a << 24) | (r << 16) | (g << 8) | b));
    }

    return true;
  }

  /// <summary>The DIB's premultiplied pixels, top row first; 0 when the bitmap could not be made.</summary>
  internal nint Bits => this._bits;

  /// <inheritdoc/>
  public int Width { get; }

  /// <inheritdoc/>
  public int Height { get; }

  /// <summary>The underlying DIB section handle, or 0 if creation failed / after disposal.</summary>
  internal nint Handle => this._bitmap;

  /// <summary>
  /// Premultiplies an <c>0xAARRGGBB</c> pixel's color channels by its alpha. The little-endian layout
  /// of the returned <see cref="uint"/> is B, G, R, A in memory — exactly the BGRA order a Windows DIB
  /// (and <c>AlphaBlend</c> with <c>AC_SRC_ALPHA</c>) expects.
  /// </summary>
  private static uint Premultiply(uint argb) {
    var a = (argb >> 24) & 0xFF;
    var r = (argb >> 16) & 0xFF;
    var g = (argb >> 8) & 0xFF;
    var b = argb & 0xFF;

    r = r * a / 255;
    g = g * a / 255;
    b = b * a / 255;

    return (a << 24) | (r << 16) | (g << 8) | b;
  }

  /// <inheritdoc/>
  public void Dispose() {
    this._disabled?.Dispose();
    this._disabled = null;
    this._mirrored?.Dispose();
    this._mirrored = null;
    this._bits = 0; // the bits belong to the DIB section freed below

    if (this._bitmap == 0)
      return;

    NativeMethods.DeleteObject(this._bitmap);
    this._bitmap = 0;
  }
}
