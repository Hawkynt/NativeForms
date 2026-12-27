using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The one place that decides whether owner-drawn chrome is handed to the platform's visual style
/// (<see cref="IGraphics.DrawThemePart"/>) or painted from <see cref="ITheme"/>.
/// </summary>
/// <remarks>
/// A platform part is drawn in the desktop's style, whatever <see cref="Application.Theme"/> says, so
/// under an application theme of its own a light part would carry a caption in the application's
/// colours. While such a theme is set the parts are declined and every caller paints its toolkit
/// rendering from the theme. With no application theme, or with the backend's own theme instance
/// assigned, the platform keeps drawing them.
/// </remarks>
public static class ThemeParts {
  /// <summary>
  /// Whether platform parts are in use: no application theme is set, or the one set is the desktop's
  /// own (<see cref="Application.SystemTheme"/>).
  /// </summary>
  public static bool AreEnabled => Application.Theme is not { } theme || ReferenceEquals(theme, Application.SystemTheme);

  /// <summary>
  /// Draws <paramref name="part"/> through <see cref="IGraphics.DrawThemePart"/> while platform parts
  /// are in use (<see cref="AreEnabled"/>); returns <see langword="false"/> — draw your own from the
  /// theme — when they are not, or when the surface cannot.
  /// </summary>
  public static bool TryDrawThemePart(this IGraphics g, ThemePart part, ThemePartState state, Rectangle bounds)
      => AreEnabled && g.DrawThemePart(part, state, bounds);

  /// <summary>
  /// Draws <paramref name="part"/> in <paramref name="state"/> into <paramref name="bounds"/>: the platform's
  /// own part where the surface offers it (<see cref="TryDrawThemePart"/>), else the toolkit's rendering in
  /// <paramref name="theme"/>'s colours, so a part drawn by hand matches the controls beside it on every backend.
  /// </summary>
  /// <remarks>Strokes and fills only: nothing is allocated, so it can be called on the paint path.</remarks>
  public static void Draw(this IGraphics g, ITheme theme, ThemePart part, ThemePartState state, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(theme);
    if (bounds.Width <= 0 || bounds.Height <= 0 || g.TryDrawThemePart(part, state, bounds))
      return;

    var enabled = (state & ThemePartState.Disabled) == 0;
    var ink = enabled ? theme.ControlText : theme.DisabledText;
    var frame = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
    switch (part) {
      case ThemePart.CheckBox:
        GlyphRenderer.DrawCheckBox(g, theme, bounds, (state & ThemePartState.Mixed) != 0 ? CheckState.Indeterminate
            : (state & ThemePartState.Checked) != 0 ? CheckState.Checked : CheckState.Unchecked, enabled);
        break;

      case ThemePart.RadioButton:
        GlyphRenderer.DrawRadioButton(g, theme, bounds, (state & ThemePartState.Checked) != 0, enabled);
        break;

      case ThemePart.PushButton:
        GlyphRenderer.DrawButtonFace(g, theme, frame, enabled, (state & (ThemePartState.Pressed | ThemePartState.Checked)) != 0 ? theme.SelectionBackground : null);
        if ((state & (ThemePartState.Default | ThemePartState.Focused | ThemePartState.Hot)) != 0 && enabled && frame.Width > 2 && frame.Height > 2)
          g.DrawRectangle(theme.Accent, Rectangle.Inflate(frame, -1, -1));
        break;

      case ThemePart.GroupBox:
        g.DrawRectangle(enabled ? theme.Border : theme.DisabledText, frame);
        break;

      case ThemePart.TextField:
        g.FillRectangle(enabled && (state & ThemePartState.ReadOnly) == 0 ? theme.FieldBackground : theme.ControlBackground, bounds);
        g.DrawRectangle(enabled && (state & (ThemePartState.Focused | ThemePartState.Hot)) != 0 ? theme.Accent : theme.Border, frame);
        break;

      case ThemePart.ComboDropDownButton:
        Button(g, theme, bounds, state);
        GlyphRenderer.DrawComboArrow(g, ink, bounds, enabled);
        break;

      case ThemePart.ScrollBarArrowUp or ThemePart.ScrollBarArrowDown or ThemePart.ScrollBarArrowLeft or ThemePart.ScrollBarArrowRight
          or ThemePart.SpinUp or ThemePart.SpinDown:
        Button(g, theme, bounds, state);
        Arrow(g, ink, bounds, part);
        break;

      case ThemePart.ScrollBarTrackVertical or ThemePart.ScrollBarTrackHorizontal:
        g.FillRectangle((state & ThemePartState.Pressed) != 0 ? theme.Border : ScrollBarRenderer.TroughColor(theme), bounds);
        break;

      case ThemePart.ScrollBarThumbVertical or ThemePart.ScrollBarThumbHorizontal:
        g.FillRectangle((state & ThemePartState.Pressed) != 0 ? theme.Accent : theme.Border, bounds);
        break;

      case ThemePart.ScrollBarGripperVertical or ThemePart.ScrollBarGripperHorizontal:
        Gripper(g, theme.ControlBackground, bounds, part == ThemePart.ScrollBarGripperVertical);
        break;

      case ThemePart.ScrollBarSizeBox:
        g.FillRectangle(theme.ControlBackground, bounds);
        for (var i = 1; i <= 3; ++i) {
          var step = i * Math.Max(3, Math.Min(bounds.Width, bounds.Height) / 4);
          g.DrawLine(theme.Border, bounds.Right - 1 - step, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1 - step);
        }
        break;

      case ThemePart.TreeGlyphCollapsed or ThemePart.TreeGlyphExpanded: {
        var box = Math.Min(bounds.Width, bounds.Height) | 1;
        var square = new Rectangle(bounds.X + ((bounds.Width - box) / 2), bounds.Y + ((bounds.Height - box) / 2), box - 1, box - 1);
        g.FillRectangle(theme.FieldBackground, square);
        g.DrawRectangle(theme.Border, square);
        var middleX = square.X + (square.Width / 2);
        var middleY = square.Y + (square.Height / 2);
        g.DrawLine(ink, square.X + 2, middleY, square.Right - 2, middleY);
        if (part == ThemePart.TreeGlyphCollapsed)
          g.DrawLine(ink, middleX, square.Y + 2, middleX, square.Bottom - 2);
        break;
      }

      case ThemePart.HeaderItem:
        g.FillRectangle((state & ThemePartState.Pressed) != 0 ? theme.SelectionBackground : theme.HeaderBackground, bounds);
        g.DrawLine(theme.GridLine, bounds.Right - 1, bounds.Y, bounds.Right - 1, bounds.Bottom - 1);
        g.DrawLine(theme.GridLine, bounds.X, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
        break;

      case ThemePart.ProgressTrack or ThemePart.ProgressTrackVertical:
        g.FillRectangle(theme.FieldBackground, bounds);
        g.DrawRectangle(theme.Border, frame);
        break;

      case ThemePart.ProgressFill or ThemePart.ProgressFillVertical:
        g.FillRectangle(theme.Accent, bounds);
        break;

      case ThemePart.TrackBarTrackHorizontal or ThemePart.TrackBarTrackVertical:
        g.FillRectangle(ScrollBarRenderer.TroughColor(theme), bounds);
        g.DrawRectangle(theme.Border, frame);
        break;

      case ThemePart.TrackBarThumbHorizontal or ThemePart.TrackBarThumbVertical or ThemePart.TrackBarThumbUp
          or ThemePart.TrackBarThumbDown or ThemePart.TrackBarThumbLeft or ThemePart.TrackBarThumbRight:
        Thumb(g, !enabled ? theme.DisabledText : (state & (ThemePartState.Pressed | ThemePartState.Hot)) != 0 ? theme.Accent : theme.ControlBackground,
            theme.Border, bounds, part);
        break;

      case ThemePart.TabItem: {
        var selected = (state & ThemePartState.Checked) != 0;
        g.FillRectangle(selected ? theme.WindowBackground : (state & ThemePartState.Hot) != 0 ? theme.HeaderBackground : theme.ControlBackground, bounds);
        g.DrawLine(theme.Border, bounds.X, bounds.Bottom - 1, bounds.X, bounds.Y);
        g.DrawLine(theme.Border, bounds.X, bounds.Y, bounds.Right - 1, bounds.Y);
        g.DrawLine(theme.Border, bounds.Right - 1, bounds.Y, bounds.Right - 1, bounds.Bottom - 1);
        if (selected)
          g.DrawLine(theme.Accent, bounds.X + 1, bounds.Y + 1, bounds.Right - 2, bounds.Y + 1);
        else
          g.DrawLine(theme.Border, bounds.X, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
        break;
      }

      case ThemePart.TabPane:
        g.FillRectangle(theme.WindowBackground, bounds);
        g.DrawRectangle(theme.Border, frame);
        break;

      case ThemePart.TabCloseButton: {
        if ((state & ThemePartState.Hot) != 0)
          g.FillRectangle(theme.HeaderBackground, bounds);
        var inset = Math.Max(2, Math.Min(bounds.Width, bounds.Height) / 4);
        g.DrawLine(ink, bounds.X + inset, bounds.Y + inset, bounds.Right - 1 - inset, bounds.Bottom - 1 - inset);
        g.DrawLine(ink, bounds.X + inset, bounds.Bottom - 1 - inset, bounds.Right - 1 - inset, bounds.Y + inset);
        break;
      }
    }
  }

  /// <summary>A small button face: the fill a press, a hover or nothing gives it, framed.</summary>
  private static void Button(IGraphics g, ITheme theme, Rectangle bounds, ThemePartState state) {
    g.FillRectangle((state & ThemePartState.Pressed) != 0 ? theme.SelectionBackground : (state & ThemePartState.Hot) != 0 ? theme.HeaderBackground : theme.ControlBackground, bounds);
    g.DrawRectangle(theme.Border, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
  }

  /// <summary>A filled triangle centred in <paramref name="bounds"/>, pointing the way the arrow part does.</summary>
  private static void Arrow(IGraphics g, Color color, Rectangle bounds, ThemePart part) {
    var half = Math.Max(2, Math.Min(bounds.Width, bounds.Height) / 4);
    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    Span<Point> points = stackalloc Point[3];
    switch (part) {
      case ThemePart.ScrollBarArrowUp or ThemePart.SpinUp:
        points[0] = new(cx - half, cy + (half / 2)); points[1] = new(cx + half, cy + (half / 2)); points[2] = new(cx, cy - (half / 2) - 1);
        break;
      case ThemePart.ScrollBarArrowDown or ThemePart.SpinDown:
        points[0] = new(cx - half, cy - (half / 2)); points[1] = new(cx + half, cy - (half / 2)); points[2] = new(cx, cy + (half / 2) + 1);
        break;
      case ThemePart.ScrollBarArrowLeft:
        points[0] = new(cx + (half / 2), cy - half); points[1] = new(cx + (half / 2), cy + half); points[2] = new(cx - (half / 2) - 1, cy);
        break;
      default:
        points[0] = new(cx - (half / 2), cy - half); points[1] = new(cx - (half / 2), cy + half); points[2] = new(cx + (half / 2) + 1, cy);
        break;
    }
    g.FillPolygon(color, points);
  }

  /// <summary>Three grip lines across the middle of a thumb.</summary>
  private static void Gripper(IGraphics g, Color color, Rectangle bounds, bool vertical) {
    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    for (var i = -2; i <= 2; i += 2)
      if (vertical)
        g.DrawLine(color, bounds.X + 2, cy + i, bounds.Right - 3, cy + i);
      else
        g.DrawLine(color, cx + i, bounds.Y + 2, cx + i, bounds.Bottom - 3);
  }

  /// <summary>A track bar thumb: a block, or a block with a point toward the ticks.</summary>
  private static void Thumb(IGraphics g, Color fill, Color border, Rectangle bounds, ThemePart part) {
    var (l, t, r, b) = (bounds.X, bounds.Y, bounds.Right - 1, bounds.Bottom - 1);
    var tipW = Math.Max(1, bounds.Width / 2);
    var tipH = Math.Max(1, bounds.Height / 2);
    var cx = l + (bounds.Width / 2);
    var cy = t + (bounds.Height / 2);
    Span<Point> points = stackalloc Point[5];
    var count = 5;
    switch (part) {
      case ThemePart.TrackBarThumbUp:
        points[0] = new(cx, t); points[1] = new(r, t + tipW); points[2] = new(r, b); points[3] = new(l, b); points[4] = new(l, t + tipW);
        break;
      case ThemePart.TrackBarThumbDown:
        points[0] = new(l, t); points[1] = new(r, t); points[2] = new(r, b - tipW); points[3] = new(cx, b); points[4] = new(l, b - tipW);
        break;
      case ThemePart.TrackBarThumbLeft:
        points[0] = new(l, cy); points[1] = new(l + tipH, t); points[2] = new(r, t); points[3] = new(r, b); points[4] = new(l + tipH, b);
        break;
      case ThemePart.TrackBarThumbRight:
        points[0] = new(l, t); points[1] = new(r - tipH, t); points[2] = new(r, cy); points[3] = new(r - tipH, b); points[4] = new(l, b);
        break;
      default:
        points[0] = new(l, t); points[1] = new(r, t); points[2] = new(r, b); points[3] = new(l, b);
        count = 4;
        break;
    }
    g.FillPolygon(fill, points[..count]);
    g.DrawPolygon(border, points[..count]);
  }
}
