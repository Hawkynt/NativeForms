using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The themed up/down button column shared by every spinner surface: <see cref="UpDownBase"/> (and
/// through it <see cref="NumericUpDown"/> and <see cref="DomainUpDown"/>) and
/// <see cref="TimePicker"/>. Geometry and painting live here once so the column is pixel-identical
/// wherever it appears, and so a control that cannot host a native editor — because it needs the
/// caret itself — still gets the classic spinner without copying its drawing code.
/// </summary>
internal static class SpinnerRenderer {
  /// <summary>The number of stacked lines forming a spinner arrow glyph.</summary>
  private const int _ArrowRows = 3;

  /// <summary>The width of the button column at the right edge of a spinner field.</summary>
  public static int ColumnWidth(ITheme theme) => theme.ScrollBarSize + 1;

  /// <summary>The upper (increment) button of a spinner field of the given size; the column sits at the
  /// right edge, or at the left one when <paramref name="leftAligned"/>.</summary>
  public static Rectangle UpButton(ITheme theme, int width, int height, bool leftAligned = false) {
    var columnWidth = ColumnWidth(theme);
    return new(leftAligned ? 0 : width - columnWidth, 0, columnWidth, height / 2);
  }

  /// <summary>The lower (decrement) button of a spinner field of the given size; the column sits at the
  /// right edge, or at the left one when <paramref name="leftAligned"/>.</summary>
  public static Rectangle DownButton(ITheme theme, int width, int height, bool leftAligned = false) {
    var columnWidth = ColumnWidth(theme);
    var top = height / 2;
    return new(leftAligned ? 0 : width - columnWidth, top, columnWidth, height - top);
  }

  /// <summary>
  /// Paints the button column and the seams framing it over an already-filled field:
  /// <paramref name="pressedDirection"/> (+1 up, -1 down, 0 none) fills the held button with the
  /// accent color, and <paramref name="enabled"/> greys the resting arrows. <paramref name="leftAligned"/>
  /// puts the column at the left edge, and <paramref name="frame"/> off leaves out the outline around the
  /// whole field.
  /// </summary>
  public static void Paint(IGraphics g, ITheme theme, int width, int height, int pressedDirection, bool enabled, bool leftAligned = false, bool frame = true) {
    var up = UpButton(theme, width, height, leftAligned);
    var down = DownButton(theme, width, height, leftAligned);
    var rest = enabled ? ThemePartState.Normal : ThemePartState.Disabled;
    if (g.TryDrawThemePart(ThemePart.SpinUp, pressedDirection > 0 ? ThemePartState.Pressed : rest, up)) {
      g.TryDrawThemePart(ThemePart.SpinDown, pressedDirection < 0 ? ThemePartState.Pressed : rest, down);
      if (frame)
        g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, height - 1));
      return;
    }

    if (pressedDirection > 0)
      g.FillRectangle(theme.Accent, up);
    else if (pressedDirection < 0)
      g.FillRectangle(theme.Accent, down);

    var restingColor = enabled ? theme.ControlText : theme.DisabledText;
    DrawArrow(g, pressedDirection > 0 ? theme.SelectionText : restingColor, up, pointsUp: true);
    DrawArrow(g, pressedDirection < 0 ? theme.SelectionText : restingColor, down, pointsUp: false);

    // Seams between the field, the buttons, and around the whole control.
    var seam = leftAligned ? up.Right - 1 : up.X;
    g.DrawLine(theme.Border, seam, 0, seam, height - 1);
    g.DrawLine(theme.Border, up.X, down.Y, up.Right - 1, down.Y);
    if (frame)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, height - 1));
  }

  /// <summary>Draws a small spinner triangle centered in <paramref name="rect"/>.</summary>
  private static void DrawArrow(IGraphics g, Color color, Rectangle rect, bool pointsUp) {
    var centerX = rect.X + rect.Width / 2;
    var top = rect.Y + (rect.Height - _ArrowRows) / 2;
    for (var i = 0; i < _ArrowRows; ++i) {
      var half = pointsUp ? i : _ArrowRows - 1 - i;
      g.DrawLine(color, centerX - half, top + i, centerX + half, top + i);
    }
  }
}
