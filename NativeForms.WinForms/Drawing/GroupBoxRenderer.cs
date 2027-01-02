using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.GroupBoxRenderer</c>: a group box frame as the toolkit's
/// <see cref="ThemePart.GroupBox"/>, its top edge broken by the caption, which starts 8 pixels in as in WinForms.
/// </summary>
public static class GroupBoxRenderer {
  private const int _TEXT_OFFSET = 8;

  /// <summary>Kept for WinForms' sake: every backend draws in the application's style either way.</summary>
  public static bool RenderMatchingApplicationState { get; set; } = true;

  /// <summary>Always <see langword="true"/>: the frame leaves its inside to the parent.</summary>
  public static bool IsBackgroundPartiallyTransparent(GroupBoxState state) => true;

  /// <summary>Fills <paramref name="bounds"/> with the background of <paramref name="childControl"/>'s parent.</summary>
  public static void DrawParentBackground(Graphics g, Rectangle bounds, Control childControl) => Renderers.ParentBackground(g, bounds, childControl);

  /// <summary>Draws the frame.</summary>
  public static void DrawGroupBox(Graphics g, Rectangle bounds, GroupBoxState state) => DrawGroupBox(g, bounds, null, default, Color.Empty, TextFormatFlags.Default, state);

  /// <summary>Draws the frame and its caption.</summary>
  public static void DrawGroupBox(Graphics g, Rectangle bounds, string? groupBoxText, Font font, GroupBoxState state)
      => DrawGroupBox(g, bounds, groupBoxText, font, Color.Empty, TextFormatFlags.Default, state);

  /// <summary>Draws the frame and its caption in <paramref name="textColor"/>.</summary>
  public static void DrawGroupBox(Graphics g, Rectangle bounds, string? groupBoxText, Font font, Color textColor, GroupBoxState state)
      => DrawGroupBox(g, bounds, groupBoxText, font, textColor, TextFormatFlags.Default, state);

  /// <summary>Draws the frame and its caption laid out as <paramref name="flags"/> say.</summary>
  public static void DrawGroupBox(Graphics g, Rectangle bounds, string? groupBoxText, Font font, TextFormatFlags flags, GroupBoxState state)
      => DrawGroupBox(g, bounds, groupBoxText, font, Color.Empty, flags, state);

  /// <summary>
  /// Draws the frame and its caption in <paramref name="textColor"/> (the theme's text colour when empty), laid out as
  /// <paramref name="flags"/> say; <see cref="TextFormatFlags.Right"/> puts the caption at the right.
  /// </summary>
  public static void DrawGroupBox(Graphics g, Rectangle bounds, string? groupBoxText, Font font, Color textColor, TextFormatFlags flags, GroupBoxState state) {
    ArgumentNullException.ThrowIfNull(g);
    if (string.IsNullOrEmpty(groupBoxText)) {
      VisualStyleParts.Draw(g, "BUTTON", 4, (int)state, bounds);
      return;
    }

    var size = TextRenderer.MeasureText(g, groupBoxText, font, new Size(Math.Max(0, bounds.Width - 2 * _TEXT_OFFSET), bounds.Height), flags);
    var text = new Rectangle((flags & TextFormatFlags.Right) != 0 ? bounds.Right - size.Width - _TEXT_OFFSET : bounds.X + _TEXT_OFFSET, bounds.Y, size.Width, size.Height);
    var top = bounds.Y + size.Height / 2;
    var box = new Rectangle(bounds.X, top, bounds.Width, Math.Max(0, bounds.Bottom - top));

    // The frame left of, right of and below the caption, so its top edge stops 2 pixels short of the text.
    Clipped(g, box, Rectangle.FromLTRB(box.Left, box.Top, text.Left - 2, box.Bottom), state);
    Clipped(g, box, Rectangle.FromLTRB(text.Right + 2, box.Top, box.Right, box.Bottom), state);
    Clipped(g, box, Rectangle.FromLTRB(text.Left - 2, text.Bottom, text.Right + 2, box.Bottom), state);

    var color = !textColor.IsEmpty ? textColor : Renderers.Ink(state == GroupBoxState.Disabled);
    TextRenderer.DrawText(g, groupBoxText, font, text, color, flags);
  }

  private static void Clipped(Graphics g, Rectangle box, Rectangle clip, GroupBoxState state) {
    if (clip.Width <= 0 || clip.Height <= 0)
      return;
    var surface = g.Surface;
    surface.PushClip(g.DeviceRect(clip));
    try {
      VisualStyleParts.Draw(g, "BUTTON", 4, (int)state, box);
    } finally {
      surface.PopClip();
    }
  }
}
