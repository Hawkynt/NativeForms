using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// What <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{System.Drawing.Point}, ReadOnlySpan{int}, FillMode)"/>
/// fills with: a picture of straight-alpha 0xAARRGGBB pixels, row by row, placed on the surface by a
/// transform and repeated as <see cref="Wrap"/> says — a hatch's 8 × 8 tile, a texture, a gradient computed
/// into pixels. A <see langword="ref struct"/> over the caller's pixels, so filling with it allocates nothing.
/// </summary>
/// <remarks>
/// Pixel (x, y) of the pattern covers the square [x, x+1) × [y, y+1) of the pattern's own space;
/// <see cref="Transform"/> maps that space onto the surface's pixels (a translation of (dx, dy) puts the
/// pattern's top-left corner at (dx, dy)). The identity lines the pattern up with the surface's origin.
/// </remarks>
public readonly ref struct PixelPattern {
  /// <summary>A pattern over <paramref name="argb"/>, <paramref name="width"/> pixels a row.</summary>
  /// <param name="argb">The pixels, row-major, straight alpha; at least <paramref name="width"/> × <paramref name="height"/>.</param>
  /// <param name="width">Pixels a row.</param>
  /// <param name="height">Rows.</param>
  /// <param name="transform">From the pattern's pixels to the surface's.</param>
  /// <param name="wrap">How the pattern repeats.</param>
  /// <exception cref="ArgumentOutOfRangeException">A size is zero or less.</exception>
  /// <exception cref="ArgumentException"><paramref name="argb"/> holds fewer pixels than the size says.</exception>
  public PixelPattern(ReadOnlySpan<int> argb, int width, int height, Matrix3x2 transform, PatternWrap wrap = PatternWrap.Tile) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    if (argb.Length < (long)width * height)
      throw new ArgumentException($"The pattern holds {argb.Length} pixels; {width} × {height} are needed.", nameof(argb));

    this.Argb = argb;
    this.Width = width;
    this.Height = height;
    this.Transform = transform;
    this.Wrap = wrap;
  }

  /// <summary>The pixels, row-major 0xAARRGGBB, straight alpha.</summary>
  public ReadOnlySpan<int> Argb { get; }

  /// <summary>Pixels a row.</summary>
  public int Width { get; }

  /// <summary>Rows.</summary>
  public int Height { get; }

  /// <summary>From the pattern's pixel space to the surface's.</summary>
  public Matrix3x2 Transform { get; }

  /// <summary>How the pattern repeats beyond its pixels.</summary>
  public PatternWrap Wrap { get; }

  /// <summary>
  /// The pattern's colour at the point (<paramref name="u"/>, <paramref name="v"/>) of its own space, wrapped
  /// as <see cref="Wrap"/> says; transparent outside a clamped pattern.
  /// </summary>
  public int Sample(double u, double v) {
    var x = (long)Math.Floor(u);
    var y = (long)Math.Floor(v);
    if (this.Wrap == PatternWrap.Clamp) {
      if (x < 0 || y < 0 || x >= this.Width || y >= this.Height)
        return 0;

      return this.Argb[(int)((y * this.Width) + x)];
    }

    var column = (int)Mod(x, this.Width);
    var row = (int)Mod(y, this.Height);
    if (this.Wrap is PatternWrap.TileFlipX or PatternWrap.TileFlipXY && (FloorDiv(x, this.Width) & 1) != 0)
      column = this.Width - 1 - column;
    if (this.Wrap is PatternWrap.TileFlipY or PatternWrap.TileFlipXY && (FloorDiv(y, this.Height) & 1) != 0)
      row = this.Height - 1 - row;

    return this.Argb[(row * this.Width) + column];

    static long Mod(long a, int n) => ((a % n) + n) % n;

    static long FloorDiv(long a, int n) => a >= 0 ? a / n : ((a + 1) / n) - 1;
  }

  /// <summary>
  /// The tile a native pattern repeats plainly to show this one: its own pixels, or for a mirrored wrap
  /// the 2 × 1, 1 × 2 or 2 × 2 block of the tile and its mirror images. Writes it into
  /// <paramref name="into"/> (straight alpha) and returns its size.
  /// </summary>
  /// <param name="into">At least <see cref="RepeatedSize"/>'s width × height pixels.</param>
  public (int Width, int Height) WriteRepeatedTile(Span<int> into) {
    var (width, height) = this.RepeatedSize;
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x)
        into[(y * width) + x] = this.Sample(x + 0.5, y + 0.5);

    return (width, height);
  }

  /// <summary>The size of <see cref="WriteRepeatedTile"/>'s tile.</summary>
  public (int Width, int Height) RepeatedSize => this.Wrap switch {
    PatternWrap.TileFlipX => (this.Width * 2, this.Height),
    PatternWrap.TileFlipY => (this.Width, this.Height * 2),
    PatternWrap.TileFlipXY => (this.Width * 2, this.Height * 2),
    _ => (this.Width, this.Height),
  };
}
