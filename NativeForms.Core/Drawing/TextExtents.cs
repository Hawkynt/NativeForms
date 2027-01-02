namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Turns a fractional text extent, as a text engine reports it, into the whole pixels a caller lays
/// out with. Rounds up, so a box sized from a measurement never cuts the last column of ink: 139.4
/// becomes 140, and 140.0 stays 140.
/// </summary>
internal static class TextExtents {
  /// <summary>
  /// What a float sum of glyph advances may be off by — DirectWrite and Pango add up per-glyph
  /// values, so a width that is really 140 can arrive as 140.00001 and must not become 141.
  /// </summary>
  private const double _Tolerance = 1.0 / 1024;

  /// <summary>The smallest whole number of pixels that holds <paramref name="extent"/>; never negative.</summary>
  internal static int CeilingToPixels(double extent)
      => extent <= 0 || double.IsNaN(extent) ? 0 : (int)Math.Ceiling(extent - _Tolerance);
}
