using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Draws the themed expand/collapse square the tree-shaped controls share (<see cref="TreeView"/>,
/// the tree column of <see cref="TreeListView"/>): the classic field-colored box with a − (expanded)
/// or + (collapsed) inside. One drawing lives here so the glyph stays pixel-identical wherever it
/// appears.
/// </summary>
internal static class ExpandGlyph {
  /// <summary>The edge length of the square in pixels.</summary>
  public const int BoxSize = 9;

  /// <summary>
  /// The glyph's edge length for <paramref name="theme"/>: <see cref="BoxSize"/> at the default check
  /// size, growing with it — so the glyph keeps its proportion to the check boxes beside it at any DPI.
  /// </summary>
  public static int SizeFor(ITheme theme) => Math.Max(BoxSize, (theme.CheckBoxSize * BoxSize) / GlyphRenderer.CheckBoxSize);

  /// <summary>
  /// Draws the glyph centered in the cell at (<paramref name="cellLeft"/>, <paramref name="y"/>): the
  /// platform's own tree glyph when it has one and <paramref name="visualStyle"/> allows it, otherwise
  /// the classic box.
  /// </summary>
  public static void Draw(IGraphics g, ITheme theme, int cellLeft, int y, int cellWidth, int cellHeight, bool expanded, bool visualStyle = true) {
    var size = SizeFor(theme);
    var box = new Rectangle(cellLeft + ((cellWidth - size) / 2), y + ((cellHeight - size) / 2), size, size);
    if (visualStyle && g.TryDrawThemePart(expanded ? ThemePart.TreeGlyphExpanded : ThemePart.TreeGlyphCollapsed, ThemePartState.Normal, box))
      return;

    g.FillRectangle(theme.FieldBackground, box);
    g.DrawRectangle(theme.Border, box);

    var midX = box.X + (size / 2);
    var midY = box.Y + (size / 2);
    g.DrawLine(theme.ControlText, box.X + 2, midY, box.X + size - 2, midY);
    if (!expanded)
      g.DrawLine(theme.ControlText, midX, box.Y + 2, midX, box.Y + size - 2);
  }
}
