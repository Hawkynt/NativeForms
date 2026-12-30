using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.TrackBarRenderer</c>: tracks and thumbs as the toolkit's track bar
/// <see cref="ThemePart"/>s; the ticks are 2-pixel edges spread evenly over their bounds, as in WinForms.
/// </summary>
public static class TrackBarRenderer {
  private const int _LINE_WIDTH = 2;

  /// <summary>Always <see langword="true"/>: every backend draws the parts, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>Draws the track of a horizontal bar.</summary>
  public static void DrawHorizontalTrack(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "TRACKBAR", 1, 1, bounds);

  /// <summary>Draws the track of a vertical bar.</summary>
  public static void DrawVerticalTrack(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "TRACKBAR", 2, 1, bounds);

  /// <summary>Draws the rectangular thumb of a horizontal bar.</summary>
  public static void DrawHorizontalThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 3, (int)state, bounds);

  /// <summary>Draws the rectangular thumb of a vertical bar.</summary>
  public static void DrawVerticalThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 6, (int)state, bounds);

  /// <summary>Draws a thumb pointing up.</summary>
  public static void DrawTopPointingThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 5, (int)state, bounds);

  /// <summary>Draws a thumb pointing down.</summary>
  public static void DrawBottomPointingThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 4, (int)state, bounds);

  /// <summary>Draws a thumb pointing left.</summary>
  public static void DrawLeftPointingThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 7, (int)state, bounds);

  /// <summary>Draws a thumb pointing right.</summary>
  public static void DrawRightPointingThumb(Graphics g, Rectangle bounds, TrackBarThumbState state) => VisualStyleParts.Draw(g, "TRACKBAR", 8, (int)state, bounds);

  /// <summary>The size of a thumb pointing up.</summary>
  public static Size GetTopPointingThumbSize(Graphics g, TrackBarThumbState state) => ThumbSize(g, ThemePart.TrackBarThumbUp);

  /// <summary>The size of a thumb pointing down.</summary>
  public static Size GetBottomPointingThumbSize(Graphics g, TrackBarThumbState state) => ThumbSize(g, ThemePart.TrackBarThumbDown);

  /// <summary>The size of a thumb pointing left.</summary>
  public static Size GetLeftPointingThumbSize(Graphics g, TrackBarThumbState state) => ThumbSize(g, ThemePart.TrackBarThumbLeft);

  /// <summary>The size of a thumb pointing right.</summary>
  public static Size GetRightPointingThumbSize(Graphics g, TrackBarThumbState state) => ThumbSize(g, ThemePart.TrackBarThumbRight);

  /// <summary>Draws <paramref name="numTicks"/> vertical tick marks across <paramref name="bounds"/>, the first at its left, the last at its right.</summary>
  public static void DrawHorizontalTicks(Graphics g, Rectangle bounds, int numTicks, EdgeStyle edgeStyle) {
    ArgumentNullException.ThrowIfNull(g);
    if (numTicks <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;
    var step = numTicks == 1 ? 0f : (bounds.Width - _LINE_WIDTH) / (float)(numTicks - 1);
    for (var i = 0; i < numTicks; ++i)
      VisualStyleRenderer.Edge(g, new Rectangle(bounds.X + (int)MathF.Round(i * step), bounds.Y, _LINE_WIDTH, bounds.Height), Edges.Left, edgeStyle, EdgeEffects.None);
  }

  /// <summary>Draws <paramref name="numTicks"/> horizontal tick marks down <paramref name="bounds"/>, the first at its top, the last at its bottom.</summary>
  public static void DrawVerticalTicks(Graphics g, Rectangle bounds, int numTicks, EdgeStyle edgeStyle) {
    ArgumentNullException.ThrowIfNull(g);
    if (numTicks <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;
    var step = numTicks == 1 ? 0f : (bounds.Height - _LINE_WIDTH) / (float)(numTicks - 1);
    for (var i = 0; i < numTicks; ++i)
      VisualStyleRenderer.Edge(g, new Rectangle(bounds.X, bounds.Y + (int)MathF.Round(i * step), bounds.Width, _LINE_WIDTH), Edges.Top, edgeStyle, EdgeEffects.None);
  }

  private static Size ThumbSize(Graphics g, ThemePart part) {
    ArgumentNullException.ThrowIfNull(g);
    return VisualStyleParts.TrueSize(part) ?? Size.Empty;
  }
}
