using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// An off-screen bitmap: a Cairo ARGB32 image surface that owns its pixels, with a
/// <see cref="GtkGraphics"/> over a context of its own. <see cref="GtkGraphics.DrawImage(IImage, System.Drawing.Rectangle)"/> paints it
/// like a <see cref="GtkImage"/>; <see cref="CopyPixels"/> flushes Cairo and reads the buffer back.
/// </summary>
internal sealed partial class GtkBitmapSurface : IBitmapSurface {
  private nint _surface;
  private nint _cr;
  private GtkGraphics? _graphics;

  /// <summary>Creates the surface and fills it with <paramref name="background"/>.</summary>
  internal GtkBitmapSurface(int width, int height, Color background) {
    BitmapSurfaces.Validate(width, height, background);
    this.Width = width;
    this.Height = height;

    _surface = NativeMethods.cairo_image_surface_create(NativeMethods.CAIRO_FORMAT_ARGB32, width, height);
    if (NativeMethods.cairo_surface_status(_surface) != 0) {
      NativeMethods.cairo_surface_destroy(_surface);
      _surface = 0;
      throw new OutOfMemoryException($"Cairo could not create a {width} × {height} image surface.");
    }

    _cr = NativeMethods.cairo_create(_surface);
    _graphics = new GtkGraphics(_cr);
    _graphics.FillRectangle(background, new Rectangle(0, 0, width, height));
  }

  /// <inheritdoc />
  public int Width { get; }

  /// <inheritdoc />
  public int Height { get; }

  /// <summary>The Cairo surface, drawn by <see cref="GtkGraphics.DrawImage(IImage, System.Drawing.Rectangle)"/>; 0 once disposed.</summary>
  internal nint Surface => _surface;

  /// <inheritdoc />
  public IGraphics Graphics => _graphics ?? throw new ObjectDisposedException(nameof(GtkBitmapSurface));

  /// <inheritdoc />
  public unsafe void CopyPixels(Span<int> argb) {
    ObjectDisposedException.ThrowIf(_surface == 0, this);
    BitmapSurfaces.ValidateDestination(argb.Length, this.Width, this.Height);

    NativeMethods.cairo_surface_flush(_surface);
    var rows = (byte*)NativeMethods.cairo_image_surface_get_data(_surface);
    var stride = NativeMethods.cairo_image_surface_get_stride(_surface);

    // Cairo keeps native-endian, premultiplied 0xAARRGGBB; every pixel here is opaque, so the
    // premultiplied colour already is the straight one and only the alpha byte is pinned.
    for (var y = 0; y < this.Height; ++y) {
      var source = new ReadOnlySpan<int>(rows + ((nint)y * stride), this.Width);
      var target = argb.Slice(y * this.Width, this.Width);
      for (var x = 0; x < source.Length; ++x)
        target[x] = source[x] | unchecked((int)0xFF000000);
    }
  }

  /// <inheritdoc />
  public void Dispose() {
    _graphics?.Dispose();
    _graphics = null;

    if (_cr != 0) {
      NativeMethods.cairo_destroy(_cr);
      _cr = 0;
    }

    if (_surface != 0) {
      NativeMethods.cairo_surface_destroy(_surface);
      _surface = 0;
    }
  }
}
