using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The small paint helpers every strip surface shares: mnemonic-underlined captions and the check and
/// radio marks of menu rows. One drawing lives here so a caption looks the same in the menu bar, a
/// drop-down and a toolbar button.
/// </summary>
internal static class ToolStripRenderer {
  /// <summary>
  /// Draws an item's caption middle-left in <paramref name="bounds"/> and underlines its mnemonic
  /// character. The item caches its parsed mnemonic strings, so this measures but never allocates.
  /// </summary>
  public static void PaintMnemonicText(IGraphics g, Font font, Color color, ToolStripItem item, Rectangle bounds) {
    var text = item.DisplayText;
    g.DrawText(text, font, color, bounds, ContentAlignment.MiddleLeft);
    if (item.MnemonicIndex < 0)
      return;

    var textSize = g.MeasureText(text, font);
    var prefixWidth = item.MnemonicPrefix.Length > 0 ? g.MeasureText(item.MnemonicPrefix, font).Width : 0;
    var charWidth = g.MeasureText(item.MnemonicCharText, font).Width;
    var x = bounds.X + prefixWidth;
    var y = bounds.Y + ((bounds.Height + textSize.Height) / 2) - 1;
    g.DrawLine(color, x, y, x + charWidth - 1, y);
  }

  /// <summary>Draws the two-stroke check mark of a checked menu item, centered in the leading column.</summary>
  public static void PaintCheckMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight) {
    var cx = x + (columnWidth / 2);
    var cy = y + (rowHeight / 2);
    g.DrawLine(color, cx - 4, cy, cx - 1, cy + 3, 2);
    g.DrawLine(color, cx - 1, cy + 3, cx + 4, cy - 4, 2);
  }

  /// <summary>Draws the mixed mark of an <see cref="CheckState.Indeterminate"/> menu item — a short
  /// bar, the menu sibling of a mixed check box — centered in the leading column.</summary>
  public static void PaintMixedMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight)
      => g.FillRectangle(color, new(x + (columnWidth / 2) - 4, y + (rowHeight / 2) - 1, 8, 2));

  /// <summary>Draws the filled radio bullet of a group-checked menu item, centered in the leading column.</summary>
  public static void PaintRadioMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight)
      => g.FillEllipse(color, new(x + ((columnWidth - 6) / 2), y + ((rowHeight - 6) / 2), 6, 6));

  /// <summary>
  /// Draws the edges of <paramref name="bounds"/> named by <paramref name="sides"/> in
  /// <paramref name="style"/>: one line in the border colour when flat, otherwise a bevel of the
  /// border colour as shade and the field background as light, one line wide for the
  /// <c>…Inner</c>/<c>…Outer</c> styles and two lines for the others.
  /// </summary>
  public static void PaintBorder(IGraphics g, ITheme theme, Rectangle bounds, ToolStripStatusLabelBorderSides sides, Border3DStyle style) {
    if (sides == ToolStripStatusLabelBorderSides.None || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var shade = theme.Border;
    var light = theme.FieldBackground;
    switch (style) {
      case Border3DStyle.Raised:
        PaintEdges(g, bounds, sides, light, shade);
        PaintEdges(g, Inset(bounds), sides, light, shade);
        return;

      case Border3DStyle.RaisedInner or Border3DStyle.RaisedOuter:
        PaintEdges(g, bounds, sides, light, shade);
        return;

      case Border3DStyle.Sunken:
        PaintEdges(g, bounds, sides, shade, light);
        PaintEdges(g, Inset(bounds), sides, shade, light);
        return;

      case Border3DStyle.SunkenInner or Border3DStyle.SunkenOuter:
        PaintEdges(g, bounds, sides, shade, light);
        return;

      case Border3DStyle.Etched:
        PaintEdges(g, bounds, sides, shade, light);
        PaintEdges(g, Inset(bounds), sides, light, shade);
        return;

      case Border3DStyle.Bump:
        PaintEdges(g, bounds, sides, light, shade);
        PaintEdges(g, Inset(bounds), sides, shade, light);
        return;

      default:
        PaintEdges(g, bounds, sides, shade, shade);
        return;
    }
  }

  private static Rectangle Inset(Rectangle bounds) => new(bounds.X + 1, bounds.Y + 1, Math.Max(0, bounds.Width - 2), Math.Max(0, bounds.Height - 2));

  /// <summary>One line along each named edge: <paramref name="topLeft"/> on the top and left ones,
  /// <paramref name="bottomRight"/> on the bottom and right ones.</summary>
  private static void PaintEdges(IGraphics g, Rectangle b, ToolStripStatusLabelBorderSides sides, Color topLeft, Color bottomRight) {
    if (b.Width <= 0 || b.Height <= 0)
      return;

    var right = b.Right - 1;
    var bottom = b.Bottom - 1;
    if ((sides & ToolStripStatusLabelBorderSides.Top) != 0)
      g.DrawLine(topLeft, b.X, b.Y, right, b.Y);
    if ((sides & ToolStripStatusLabelBorderSides.Left) != 0)
      g.DrawLine(topLeft, b.X, b.Y, b.X, bottom);
    if ((sides & ToolStripStatusLabelBorderSides.Bottom) != 0)
      g.DrawLine(bottomRight, b.X, bottom, right, bottom);
    if ((sides & ToolStripStatusLabelBorderSides.Right) != 0)
      g.DrawLine(bottomRight, right, b.Y, right, bottom);
  }
}
