using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.TabRenderer</c>: a tab as the toolkit's <see cref="ThemePart.TabItem"/> and the
/// page under the tabs as its <see cref="ThemePart.TabPane"/>, with the caption, image and focus cue 3 pixels in.
/// </summary>
public static class TabRenderer {
  /// <summary>Always <see langword="true"/>: every backend draws the parts, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>Draws the page under the tabs.</summary>
  public static void DrawTabPage(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "TAB", 9, 1, bounds);

  /// <summary>Draws a tab.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, TabItemState state) => DrawTabItem(g, bounds, null, default, Renderers.Centred, null, default, false, state);

  /// <summary>Draws a tab, with the focus cue when <paramref name="focused"/>.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, bool focused, TabItemState state) => DrawTabItem(g, bounds, null, default, Renderers.Centred, null, default, focused, state);

  /// <summary>Draws a tab with its caption centred.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, string? tabItemText, Font font, TabItemState state)
      => DrawTabItem(g, bounds, tabItemText, font, Renderers.Centred, null, default, false, state);

  /// <summary>Draws a tab with its caption centred, and the focus cue when <paramref name="focused"/>.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, string? tabItemText, Font font, bool focused, TabItemState state)
      => DrawTabItem(g, bounds, tabItemText, font, Renderers.Centred, null, default, focused, state);

  /// <summary>Draws a tab with its caption laid out as <paramref name="flags"/> say.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, string? tabItemText, Font font, TextFormatFlags flags, bool focused, TabItemState state)
      => DrawTabItem(g, bounds, tabItemText, font, flags, null, default, focused, state);

  /// <summary>Draws a tab with an image.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, IImage image, Rectangle imageRectangle, bool focused, TabItemState state)
      => DrawTabItem(g, bounds, null, default, Renderers.Centred, image, imageRectangle, focused, state);

  /// <summary>Draws a tab with its caption centred and an image.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, string? tabItemText, Font font, IImage? image, Rectangle imageRectangle, bool focused, TabItemState state)
      => DrawTabItem(g, bounds, tabItemText, font, Renderers.Centred, image, imageRectangle, focused, state);

  /// <summary>Draws a tab with its caption laid out as <paramref name="flags"/> say and an image.</summary>
  public static void DrawTabItem(Graphics g, Rectangle bounds, string? tabItemText, Font font, TextFormatFlags flags, IImage? image, Rectangle imageRectangle, bool focused, TabItemState state) {
    ArgumentNullException.ThrowIfNull(g);
    VisualStyleParts.Draw(g, "TAB", 1, (int)state, bounds);
    var content = Rectangle.Inflate(bounds, -3, -3);
    Renderers.Content(g, tabItemText, font, content, flags, image, imageRectangle, state == TabItemState.Disabled, focused, content);
  }
}
