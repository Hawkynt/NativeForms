using System.Windows.Forms;

namespace RuntimeApi {
  // Enables the formatting buttons only while the selection holds text.
  public static class RtfSelectionKind {
    public static bool HasText(RichTextBox box) => (box.SelectionType & RichTextBoxSelectionTypes.Text) != 0;

    public static bool IsWord(RichTextBox box) => box.SelectionType == (RichTextBoxSelectionTypes.Text | RichTextBoxSelectionTypes.MultiChar);

    public static bool IsEmpty(RichTextBox box) => box.SelectionType == RichTextBoxSelectionTypes.Empty;
  }
}
