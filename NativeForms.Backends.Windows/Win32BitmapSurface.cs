using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// An off-screen bitmap: a 32 bpp top-down DIB section selected into a memory DC of its own, with a
/// <see cref="Win32Graphics"/> over that DC — the same GDI and GDI+ drawing a window gets.
/// </summary>
/// <remarks>
/// <para>
/// GDI writes 0 into the alpha byte of every DIB pixel it touches and GDI+ on a DC treats the bitmap as
/// having no alpha, so the alpha channel of this bitmap means nothing. That is why a surface is opaque
/// (<see cref="IBitmapSurface"/>): it is filled with an opaque background, it is drawn as an opaque
/// block (<see cref="Win32Graphics.DrawImage(IImage, Rectangle)"/> blends it with a constant alpha, never per pixel), and
/// <see cref="CopyPixels"/> sets every alpha to 255. Text, ClearType included, has a real colour under
/// it to blend with, so <c>DrawText</c> works here as on screen.
/// </para>
/// <para>
/// A bitmap can be selected into only one DC at a time, so the DIB stays in <see cref="Hdc"/> for its
/// whole life and anything drawing it blits from that DC.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32BitmapSurface : IBitmapSurface {
  private nint _dc;
  private nint _bitmap;
  private nint _oldBitmap;
  private nint _bits;
  private Win32Graphics? _graphics;

  /// <summary>Creates the DIB section and its DC and fills it with <paramref name="background"/>.</summary>
  internal Win32BitmapSurface(int width, int height, Color background) {
    BitmapSurfaces.Validate(width, height, background);
    this.Width = width;
    this.Height = height;

    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = (uint)sizeof(NativeMethods.BITMAPINFOHEADER),
        biWidth = width,
        biHeight = -height, // top-down: the first row in memory is the top of the picture
        biPlanes = 1,
        biBitCount = 32,
        biCompression = NativeMethods.BI_RGB,
      },
    };

    _dc = NativeMethods.CreateCompatibleDC(0);
    if (_dc == 0)
      throw new OutOfMemoryException("GDI could not create a memory device context.");

    _bitmap = NativeMethods.CreateDIBSection(_dc, in info, NativeMethods.DIB_RGB_COLORS, out _bits, 0, 0);
    if (_bitmap == 0 || _bits == 0) {
      this.Dispose();
      throw new OutOfMemoryException($"GDI could not create a {width} × {height} DIB section.");
    }

    _oldBitmap = NativeMethods.SelectObject(_dc, _bitmap);

    // Written straight into the bits: 0xAARRGGBB in a little-endian word is B, G, R, A in memory,
    // the DIB's own byte order.
    new Span<int>((void*)_bits, width * height).Fill(background.ToArgb());
    _graphics = new Win32Graphics(_dc);
  }

  /// <inheritdoc/>
  public int Width { get; }

  /// <inheritdoc/>
  public int Height { get; }

  /// <summary>The memory DC holding the DIB, blitted from by <see cref="Win32Graphics.DrawImage(IImage, Rectangle)"/>; 0 once disposed.</summary>
  internal nint Hdc => _graphics == null ? 0 : _dc;

  /// <summary>The DIB's pixels, top row first, alpha bytes undefined; 0 once disposed.</summary>
  internal nint Bits => _graphics == null ? 0 : _bits;

  /// <inheritdoc/>
  public IGraphics Graphics => _graphics ?? throw new ObjectDisposedException(nameof(Win32BitmapSurface));

  /// <inheritdoc/>
  public void CopyPixels(Span<int> argb) {
    ObjectDisposedException.ThrowIf(_graphics == null, this);
    BitmapSurfaces.ValidateDestination(argb.Length, this.Width, this.Height);

    // GDI batches calls per thread; the bits are only current once the batch has gone out.
    NativeMethods.GdiFlush();
    var source = new ReadOnlySpan<int>((void*)_bits, this.Width * this.Height);
    for (var i = 0; i < source.Length; ++i)
      argb[i] = source[i] | unchecked((int)0xFF000000);
  }

  /// <inheritdoc/>
  public void Dispose() {
    _graphics = null;
    _bits = 0; // owned by the DIB section freed below

    if (_dc != 0 && _oldBitmap != 0)
      NativeMethods.SelectObject(_dc, _oldBitmap);
    _oldBitmap = 0;

    if (_bitmap != 0) {
      NativeMethods.DeleteObject(_bitmap);
      _bitmap = 0;
    }

    if (_dc != 0) {
      NativeMethods.DeleteDC(_dc);
      _dc = 0;
    }
  }
}
