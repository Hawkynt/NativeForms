using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ScrollBarRenderer</c>: arrows, thumbs, grippers, tracks and the size box as the
/// toolkit's scroll bar <see cref="ThemePart"/>s.
/// </summary>
public static class ScrollBarRenderer {
  /// <summary>Always <see langword="true"/>: every backend draws the parts, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>Draws an arrow button; the state names its direction too.</summary>
  public static void DrawArrowButton(Graphics g, Rectangle bounds, ScrollBarArrowButtonState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 1, (int)state, bounds);

  /// <summary>Draws the thumb of a horizontal bar.</summary>
  public static void DrawHorizontalThumb(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 2, (int)state, bounds);

  /// <summary>Draws the thumb of a vertical bar.</summary>
  public static void DrawVerticalThumb(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 3, (int)state, bounds);

  /// <summary>Draws the grip on the thumb of a horizontal bar.</summary>
  public static void DrawHorizontalThumbGrip(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 8, (int)state, bounds);

  /// <summary>Draws the grip on the thumb of a vertical bar.</summary>
  public static void DrawVerticalThumbGrip(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 9, (int)state, bounds);

  /// <summary>Draws the track of a horizontal bar left of the thumb.</summary>
  public static void DrawLeftHorizontalTrack(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 5, (int)state, bounds);

  /// <summary>Draws the track of a horizontal bar right of the thumb.</summary>
  public static void DrawRightHorizontalTrack(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 4, (int)state, bounds);

  /// <summary>Draws the track of a vertical bar above the thumb.</summary>
  public static void DrawUpperVerticalTrack(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 7, (int)state, bounds);

  /// <summary>Draws the track of a vertical bar below the thumb.</summary>
  public static void DrawLowerVerticalTrack(Graphics g, Rectangle bounds, ScrollBarState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 6, (int)state, bounds);

  /// <summary>Draws the size box where a horizontal and a vertical bar meet.</summary>
  public static void DrawSizeBox(Graphics g, Rectangle bounds, ScrollBarSizeBoxState state) => VisualStyleParts.Draw(g, "SCROLLBAR", 10, (int)state, bounds);

  /// <summary>The grip's size.</summary>
  public static Size GetThumbGripSize(Graphics g, ScrollBarState state) {
    ArgumentNullException.ThrowIfNull(g);
    return VisualStyleParts.TrueSize(ThemePart.ScrollBarGripperHorizontal) ?? Size.Empty;
  }

  /// <summary>The size box's size: a scroll bar's width square.</summary>
  public static Size GetSizeBoxSize(Graphics g, ScrollBarState state) {
    ArgumentNullException.ThrowIfNull(g);
    return VisualStyleParts.TrueSize(ThemePart.ScrollBarSizeBox) ?? Size.Empty;
  }
}
