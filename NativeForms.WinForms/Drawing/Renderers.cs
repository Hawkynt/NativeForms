using System.Drawing;
using Hawkynt.NativeForms.Drawing;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>What the WinForms control renderers share: the caption, the image and the focus cue beside a part.</summary>
internal static class Renderers {
  /// <summary>WinForms' flags for a button's, a check box's, a radio button's and a tab's caption.</summary>
  public const TextFormatFlags Centred = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

  public static ITheme Theme => VisualStyles.VisualStyleParts.Theme;

  /// <summary>Where an edit field's text goes: inside its 1-pixel frame and WinForms' 2-pixel margin.</summary>
  public static Rectangle Inside(Rectangle bounds) => Rectangle.Inflate(bounds, -3, -3);

  /// <summary>The caption colour: the theme's text, or its disabled text.</summary>
  public static Color Ink(bool disabled) => disabled ? Theme.DisabledText : Theme.ControlText;

  /// <summary>Draws the image, the caption and, when focused, the focus rectangle around <paramref name="focusBounds"/>.</summary>
  public static void Content(Graphics g, string? text, Font font, Rectangle textBounds, TextFormatFlags flags, IImage? image, Rectangle imageBounds,
      bool disabled, bool focused, Rectangle focusBounds) {
    if (image is not null)
      g.DrawImage(image, imageBounds);
    if (!string.IsNullOrEmpty(text))
      TextRenderer.DrawText(g, text, font, textBounds, Ink(disabled), flags);
    if (focused)
      ControlPaint.DrawFocusRectangle(g, focusBounds);
  }

  /// <summary>Fills <paramref name="bounds"/> with the background of <paramref name="childControl"/>'s parent.</summary>
  public static void ParentBackground(Graphics g, Rectangle bounds, Control childControl) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(childControl);
    if (childControl.Parent is { } parent)
      g.Fill(parent.BackColor, bounds);
  }
}
