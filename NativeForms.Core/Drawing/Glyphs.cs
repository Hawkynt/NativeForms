using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>The direction a triangular glyph points.</summary>
internal enum GlyphDirection {
  /// <summary>Apex on the left edge.</summary>
  Left,

  /// <summary>Apex on the right edge.</summary>
  Right,

  /// <summary>Apex on the top edge.</summary>
  Up,

  /// <summary>Apex on the bottom edge.</summary>
  Down,
}

/// <summary>
/// Draws the small vector glyphs owner-drawn chrome needs (expander arrows, drop-down and tab-strip
/// scroll triangles) as 1-px fill rows, so no image assets or per-frame allocations are involved and
/// the result is pixel-exact on every backend: a stroked line would straddle two pixel rows under Cairo.
/// </summary>
internal static class Glyphs {
  /// <summary>
  /// Fills a solid triangle in <paramref name="bounds"/>, pointing <paramref name="direction"/>. Each row
  /// narrows by one pixel per side until the tip (1 px for an odd base, 2 px for an even one), so the
  /// glyph uses as many rows as its base allows, centred along the pointing axis.
  /// </summary>
  public static void PaintTriangle(IGraphics g, Color color, Rectangle bounds, GlyphDirection direction) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var horizontal = direction is GlyphDirection.Left or GlyphDirection.Right;
    var breadth = horizontal ? bounds.Height : bounds.Width; // the base
    var depth = horizontal ? bounds.Width : bounds.Height;   // base to tip
    var rows = Math.Min(depth, (breadth + 1) / 2);
    var offset = (depth - rows) / 2;
    var tipFirst = direction is GlyphDirection.Up or GlyphDirection.Left;
    for (var i = 0; i < rows; ++i) {
      var inset = tipFirst ? rows - 1 - i : i;
      var along = offset + i;
      g.FillRectangle(color, horizontal
          ? new Rectangle(bounds.X + along, bounds.Y + inset, 1, breadth - (2 * inset))
          : new Rectangle(bounds.X + inset, bounds.Y + along, breadth - (2 * inset), 1));
    }
  }
}
