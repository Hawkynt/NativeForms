using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ButtonRenderer</c>: a push button face as the toolkit's
/// <see cref="ThemePart.PushButton"/>, which the platform's visual style paints where the surface has one and the
/// theme elsewhere, with the caption, image and focus cue on it.
/// </summary>
public static class ButtonRenderer {
  /// <summary>Kept for WinForms' sake: every backend draws in the application's style either way.</summary>
  public static bool RenderMatchingApplicationState { get; set; } = true;

  /// <summary>Whether the face leaves its corners to the parent: on a theme that rounds its buttons.</summary>
  public static bool IsBackgroundPartiallyTransparent(PushButtonState state) => Renderers.Theme.ButtonCornerRadius > 0;

  /// <summary>Fills <paramref name="bounds"/> with the background of <paramref name="childControl"/>'s parent.</summary>
  public static void DrawParentBackground(Graphics g, Rectangle bounds, Control childControl) => Renderers.ParentBackground(g, bounds, childControl);

  /// <summary>Draws the face.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, PushButtonState state) => DrawButton(g, bounds, null, default, Renderers.Centred, null, default, false, state);

  /// <summary>Draws the face, with the focus cue when <paramref name="focused"/>.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, bool focused, PushButtonState state) => DrawButton(g, bounds, null, default, Renderers.Centred, null, default, focused, state);

  /// <summary>Draws the face with an image.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, IImage image, Rectangle imageBounds, bool focused, PushButtonState state)
      => DrawButton(g, bounds, null, default, Renderers.Centred, image, imageBounds, focused, state);

  /// <summary>Draws the face with its caption centred.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, string? buttonText, Font font, bool focused, PushButtonState state)
      => DrawButton(g, bounds, buttonText, font, Renderers.Centred, null, default, focused, state);

  /// <summary>Draws the face with its caption laid out as <paramref name="flags"/> say.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, string? buttonText, Font font, TextFormatFlags flags, bool focused, PushButtonState state)
      => DrawButton(g, bounds, buttonText, font, flags, null, default, focused, state);

  /// <summary>Draws the face with its caption centred and an image.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, string? buttonText, Font font, IImage? image, Rectangle imageBounds, bool focused, PushButtonState state)
      => DrawButton(g, bounds, buttonText, font, Renderers.Centred, image, imageBounds, focused, state);

  /// <summary>Draws the face with its caption laid out as <paramref name="flags"/> say and an image.</summary>
  public static void DrawButton(Graphics g, Rectangle bounds, string? buttonText, Font font, TextFormatFlags flags, IImage? image, Rectangle imageBounds, bool focused, PushButtonState state) {
    ArgumentNullException.ThrowIfNull(g);
    VisualStyleParts.Draw(g, "BUTTON", 1, (int)state, bounds);
    var content = Rectangle.Inflate(bounds, -3, -3);
    Renderers.Content(g, buttonText, font, content, flags, image, imageBounds, state == PushButtonState.Disabled, focused, content);
  }
}
