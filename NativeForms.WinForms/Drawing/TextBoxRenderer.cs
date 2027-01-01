using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.TextBoxRenderer</c>: an edit field as the toolkit's
/// <see cref="ThemePart.TextField"/>, with its text 3 pixels inside the frame.
/// </summary>
public static class TextBoxRenderer {
  /// <summary>Always <see langword="true"/>: every backend draws the field, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>Draws the field.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, TextBoxState state) => VisualStyleParts.Draw(g, "EDIT", 1, (int)state, bounds);

  /// <summary>Draws the field and its text as an edit control lays it out.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? textBoxText, Font font, TextBoxState state)
      => DrawTextBox(g, bounds, textBoxText, font, Renderers.Inside(bounds), TextFormatFlags.TextBoxControl, state);

  /// <summary>Draws the field and its text in <paramref name="textBounds"/>.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? textBoxText, Font font, Rectangle textBounds, TextBoxState state)
      => DrawTextBox(g, bounds, textBoxText, font, textBounds, TextFormatFlags.TextBoxControl, state);

  /// <summary>Draws the field and its text laid out as <paramref name="flags"/> say.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? textBoxText, Font font, TextFormatFlags flags, TextBoxState state)
      => DrawTextBox(g, bounds, textBoxText, font, Renderers.Inside(bounds), flags, state);

  /// <summary>Draws the field and its text in <paramref name="textBounds"/>, laid out as <paramref name="flags"/> say.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? textBoxText, Font font, Rectangle textBounds, TextFormatFlags flags, TextBoxState state) {
    DrawTextBox(g, bounds, state);
    if (!string.IsNullOrEmpty(textBoxText))
      TextRenderer.DrawText(g, textBoxText, font, textBounds, Renderers.Ink(state == TextBoxState.Disabled), flags);
  }
}
