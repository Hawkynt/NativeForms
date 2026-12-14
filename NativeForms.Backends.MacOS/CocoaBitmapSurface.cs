using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// An off-screen bitmap: a CoreGraphics bitmap context that owns its pixels, flipped to the toolkit's
/// top-left origin, with a <see cref="CocoaGraphics"/> over it.
/// </summary>
/// <remarks>
/// <para>
/// The context is opaque (<c>kCGImageAlphaNoneSkipFirst</c>), as every surface is
/// (<see cref="IBitmapSurface"/>). It is flipped once, here, the way the canvas view flips its context
/// by answering <c>isFlipped</c>, so <see cref="CocoaGraphics"/> sees the coordinates it sees on screen
/// and its text and image paths, which already expect a flipped context, need nothing new.
/// </para>
/// <para>
/// Drawn as an image through <c>CGBitmapContextCreateImage</c>, a copy-on-write snapshot taken per draw
/// and released straight after, so later drawing on the surface shows on the next draw.
/// </para>
/// </remarks>
internal sealed unsafe partial class CocoaBitmapSurface : IBitmapSurface {
  // kCGImageAlphaNoneSkipFirst | kCGBitmapByteOrder32Little: one little-endian 0x??RRGGBB word per
  // pixel, the layout the core's ARGB integers have, with the alpha byte ignored.
  private const uint _Format = 6 | (2u << 12);

  private nint _context;
  private CocoaGraphics? _graphics;

  /// <summary>Creates the bitmap context and fills it with <paramref name="background"/>.</summary>
  internal CocoaBitmapSurface(int width, int height, Color background) {
    BitmapSurfaces.Validate(width, height, background);
    this.Width = width;
    this.Height = height;

    var space = CocoaNative.CGColorSpaceCreateDeviceRGB();
    if (space == 0)
      throw new OutOfMemoryException("CoreGraphics could not create an RGB colour space.");

    _context = CocoaNative.CGBitmapContextCreate(0, width, height, 8, 0, space, _Format);
    CocoaNative.CGColorSpaceRelease(space);
    if (_context == 0)
      throw new OutOfMemoryException($"CoreGraphics could not create a {width} × {height} bitmap context.");

    CocoaNative.CGContextTranslateCTM(_context, 0, height);
    CocoaNative.CGContextScaleCTM(_context, 1, -1);
    _graphics = new CocoaGraphics(_context);
    _graphics.FillRectangle(background, new Rectangle(0, 0, width, height));
  }

  /// <inheritdoc/>
  public int Width { get; }

  /// <inheritdoc/>
  public int Height { get; }

  /// <inheritdoc/>
  public IGraphics Graphics => _graphics ?? throw new ObjectDisposedException(nameof(CocoaBitmapSurface));

  /// <summary>
  /// A snapshot of the pixels as a <c>CGImage</c>, or zero once disposed. The caller releases it.
  /// </summary>
  internal nint CreateSnapshot() => _context == 0 ? 0 : CocoaNative.CGBitmapContextCreateImage(_context);

  /// <inheritdoc/>
  public void CopyPixels(Span<int> argb) {
    ObjectDisposedException.ThrowIf(_context == 0, this);
    BitmapSurfaces.ValidateDestination(argb.Length, this.Width, this.Height);

    var rows = (byte*)CocoaNative.CGBitmapContextGetData(_context);
    if (rows == null)
      throw new InvalidOperationException("CoreGraphics did not expose the bitmap's pixels.");

    // Memory row 0 is the top of the picture: the context's own y runs upward from the last row, and
    // the flip set up in the constructor maps the toolkit's y = 0 onto that top row.
    var stride = (nint)CocoaNative.CGBitmapContextGetBytesPerRow(_context);
    for (var y = 0; y < this.Height; ++y) {
      var source = new ReadOnlySpan<int>(rows + (y * stride), this.Width);
      var target = argb.Slice(y * this.Width, this.Width);
      for (var x = 0; x < source.Length; ++x)
        target[x] = source[x] | unchecked((int)0xFF000000);
    }
  }

  /// <inheritdoc/>
  public void Dispose() {
    _graphics?.Dispose();
    _graphics = null;

    if (_context == 0)
      return;

    CocoaNative.CGContextRelease(_context);
    _context = 0;
  }
}
