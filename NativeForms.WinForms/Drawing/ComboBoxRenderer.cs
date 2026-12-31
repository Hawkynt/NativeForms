using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ComboBoxRenderer</c>: the drop-down arrow as the toolkit's
/// <see cref="ThemePart.ComboDropDownButton"/> and the edit portion as its <see cref="ThemePart.TextField"/>.
/// </summary>
public static class ComboBoxRenderer {
  /// <summary>Always <see langword="true"/>: every backend draws the parts, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>Draws the drop-down arrow button.</summary>
  public static void DrawDropDownButton(Graphics g, Rectangle bounds, ComboBoxState state) => VisualStyleParts.Draw(g, "COMBOBOX", 1, (int)state, bounds);

  /// <summary>Draws the edit portion.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, ComboBoxState state) => VisualStyleParts.Draw(g, "EDIT", 1, (int)state, bounds);

  /// <summary>Draws the edit portion and its text as an edit control lays it out.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? comboBoxText, Font font, ComboBoxState state)
      => DrawTextBox(g, bounds, comboBoxText, font, Renderers.Inside(bounds), TextFormatFlags.TextBoxControl, state);

  /// <summary>Draws the edit portion and its text in <paramref name="textBounds"/>.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? comboBoxText, Font font, Rectangle textBounds, ComboBoxState state)
      => DrawTextBox(g, bounds, comboBoxText, font, textBounds, TextFormatFlags.TextBoxControl, state);

  /// <summary>Draws the edit portion and its text laid out as <paramref name="flags"/> say.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? comboBoxText, Font font, TextFormatFlags flags, ComboBoxState state)
      => DrawTextBox(g, bounds, comboBoxText, font, Renderers.Inside(bounds), flags, state);

  /// <summary>Draws the edit portion and its text in <paramref name="textBounds"/>, laid out as <paramref name="flags"/> say.</summary>
  public static void DrawTextBox(Graphics g, Rectangle bounds, string? comboBoxText, Font font, Rectangle textBounds, TextFormatFlags flags, ComboBoxState state) {
    DrawTextBox(g, bounds, state);
    if (!string.IsNullOrEmpty(comboBoxText))
      TextRenderer.DrawText(g, comboBoxText, font, textBounds, Renderers.Ink(state == ComboBoxState.Disabled), flags);
  }
}
