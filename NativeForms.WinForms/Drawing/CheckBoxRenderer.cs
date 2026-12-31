using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.CheckBoxRenderer</c>: a check box glyph as the toolkit's
/// <see cref="ThemePart.CheckBox"/> in the platform's or the theme's style, with its caption, image and focus cue.
/// </summary>
public static class CheckBoxRenderer {
  /// <summary>Kept for WinForms' sake: every backend draws in the application's style either way.</summary>
  public static bool RenderMatchingApplicationState { get; set; } = true;

  /// <summary>Always <see langword="true"/>: the glyph leaves the space around it to the parent.</summary>
  public static bool IsBackgroundPartiallyTransparent(CheckBoxState state) => true;

  /// <summary>Fills <paramref name="bounds"/> with the background of <paramref name="childControl"/>'s parent.</summary>
  public static void DrawParentBackground(Graphics g, Rectangle bounds, Control childControl) => Renderers.ParentBackground(g, bounds, childControl);

  /// <summary>The glyph's size: the platform's check box at the current DPI (<see cref="ITheme.CheckBoxSize"/>).</summary>
  public static Size GetGlyphSize(Graphics g, CheckBoxState state) {
    ArgumentNullException.ThrowIfNull(g);
    var size = Renderers.Theme.CheckBoxSize;
    return new(size, size);
  }

  /// <summary>Draws the glyph with its top left at <paramref name="glyphLocation"/>.</summary>
  public static void DrawCheckBox(Graphics g, Point glyphLocation, CheckBoxState state)
      => DrawCheckBox(g, glyphLocation, default, null, default, Renderers.Centred, null, default, false, state);

  /// <summary>Draws the glyph and its caption centred in <paramref name="textBounds"/>.</summary>
  public static void DrawCheckBox(Graphics g, Point glyphLocation, Rectangle textBounds, string? checkBoxText, Font font, bool focused, CheckBoxState state)
      => DrawCheckBox(g, glyphLocation, textBounds, checkBoxText, font, Renderers.Centred, null, default, focused, state);

  /// <summary>Draws the glyph and its caption laid out as <paramref name="flags"/> say.</summary>
  public static void DrawCheckBox(Graphics g, Point glyphLocation, Rectangle textBounds, string? checkBoxText, Font font, TextFormatFlags flags, bool focused, CheckBoxState state)
      => DrawCheckBox(g, glyphLocation, textBounds, checkBoxText, font, flags, null, default, focused, state);

  /// <summary>Draws the glyph, its caption centred and an image.</summary>
  public static void DrawCheckBox(Graphics g, Point glyphLocation, Rectangle textBounds, string? checkBoxText, Font font, IImage? image, Rectangle imageBounds, bool focused, CheckBoxState state)
      => DrawCheckBox(g, glyphLocation, textBounds, checkBoxText, font, Renderers.Centred, image, imageBounds, focused, state);

  /// <summary>Draws the glyph, its caption laid out as <paramref name="flags"/> say and an image; the focus cue goes round the caption.</summary>
  public static void DrawCheckBox(Graphics g, Point glyphLocation, Rectangle textBounds, string? checkBoxText, Font font, TextFormatFlags flags, IImage? image,
      Rectangle imageBounds, bool focused, CheckBoxState state) {
    var glyph = GetGlyphSize(g, state);
    VisualStyleParts.Draw(g, "BUTTON", 3, (int)state, new Rectangle(glyphLocation, glyph));
    var disabled = state is CheckBoxState.UncheckedDisabled or CheckBoxState.CheckedDisabled or CheckBoxState.MixedDisabled;
    Renderers.Content(g, checkBoxText, font, textBounds, flags, image, imageBounds, disabled, focused, textBounds);
  }
}
