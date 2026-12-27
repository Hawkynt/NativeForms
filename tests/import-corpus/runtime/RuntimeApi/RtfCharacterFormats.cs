using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // The font picker, bold, highlighter and superscript buttons of a small word processor.
  public static class RtfCharacterFormats {
    public static void Code(RichTextBox box) => box.SelectionFont = new Font("Courier New", 10, FontStyle.Regular);

    public static void ToggleBold(RichTextBox box) {
      if (box.SelectionFont != null)
        box.SelectionFont = new Font(box.SelectionFont, box.SelectionFont.Style ^ FontStyle.Bold);
    }

    public static string Describe(RichTextBox box) => box.SelectionFont.Name + " " + box.SelectionFont.Size + (box.SelectionFont.Bold ? " bold" : "");

    public static void Highlight(RichTextBox box) {
      box.SelectionBackColor = box.SelectionBackColor == Color.Yellow ? box.BackColor : Color.Yellow;
    }

    public static void Superscript(RichTextBox box) => box.SelectionCharOffset = box.SelectionCharOffset > 0 ? 0 : 4;
  }
}
