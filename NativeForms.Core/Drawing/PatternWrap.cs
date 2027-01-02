namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// How a <see cref="PixelPattern"/> covers the plane beyond its own pixels, with the names and values of
/// GDI+'s <c>System.Drawing.Drawing2D.WrapMode</c>.
/// </summary>
public enum PatternWrap {
  /// <summary>Repeated in both directions.</summary>
  Tile,

  /// <summary>Repeated, every other column of tiles mirrored left to right.</summary>
  TileFlipX,

  /// <summary>Repeated, every other row of tiles mirrored top to bottom.</summary>
  TileFlipY,

  /// <summary>Repeated, mirrored in both directions every other tile.</summary>
  TileFlipXY,

  /// <summary>Not repeated: outside the pattern's pixels nothing is filled.</summary>
  Clamp,
}
