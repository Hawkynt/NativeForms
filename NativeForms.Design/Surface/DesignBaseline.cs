using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Where a control's single line of text sits: the baseline as an offset from the control's top, for
/// the baseline snap lines. It is derived from the font's em size and the text's vertical alignment,
/// with the typical proportions of a UI font (ascent 0.905 em, descent 0.212 em), so it needs no
/// platform text metrics and gives the same answer on every backend and in a test.
/// </summary>
public static class DesignBaseline {
  /// <summary>The ascent of a typical UI font, as a fraction of its em size.</summary>
  public const double Ascent = 0.905;

  /// <summary>The descent of a typical UI font, as a fraction of its em size.</summary>
  public const double Descent = 0.212;

  /// <summary>The baseline of a control's text as an offset from its top, or <see langword="null"/> when it shows no single line of text.</summary>
  public static int? Of(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    var align = control switch {
      Label label => label.TextAlign,
      IconLabel icon => icon.TextAlign,
      LinkLabel => ContentAlignment.TopLeft,
      TextBox { Multiline: true } => (ContentAlignment?)null,
      TextBox or ComboBox or NumericUpDown or DateTimePicker => ContentAlignment.MiddleLeft,
      Button or CheckBox or RadioButton => ContentAlignment.MiddleCenter,
      _ => null,
    };

    return align is { } a ? Offset(control.Font, a, control.Height, control.Padding) : null;
  }

  /// <summary>The baseline offset of one line of text in a box of the given height.</summary>
  /// <param name="font">The text's font.</param>
  /// <param name="align">Where the text sits; only the vertical part counts.</param>
  /// <param name="height">The box's height.</param>
  /// <param name="padding">The box's padding, which insets the text.</param>
  public static int Offset(Font font, ContentAlignment align, int height, Padding padding = default) {
    var em = font.SizeInPoints * 96 / 72.0;
    var ascent = em * Ascent;
    var line = em * (Ascent + Descent);
    var top = padding.Top;
    var room = height - padding.Vertical;
    var y = align switch {
      ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => top + ascent,
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => top + room - (line - ascent),
      _ => top + ((room - line) / 2) + ascent,
    };

    return (int)Math.Round(y);
  }
}
