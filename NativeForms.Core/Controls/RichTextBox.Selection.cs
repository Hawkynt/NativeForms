namespace Hawkynt.NativeForms;

/// <summary>What the selection of a rich text box holds.</summary>
public partial class RichTextBox {
  /// <summary>
  /// What the selection holds: <see cref="RichTextBoxSelectionTypes.Empty"/> while nothing is selected,
  /// <see cref="RichTextBoxSelectionTypes.Text"/> for one character, and with <see cref="RichTextBoxSelectionTypes.MultiChar"/>
  /// for more, as Rich Edit's <c>EM_SELECTIONTYPE</c> answers. The text holds no embedded objects, so the object kinds
  /// never appear; the answer is the core's on every backend.
  /// </summary>
  public RichTextBoxSelectionTypes SelectionType => this.SelectionLength switch {
    <= 0 => RichTextBoxSelectionTypes.Empty,
    1 => RichTextBoxSelectionTypes.Text,
    _ => RichTextBoxSelectionTypes.Text | RichTextBoxSelectionTypes.MultiChar,
  };
}
