using System.Windows.Forms;

namespace RuntimeApi {
  // The indent buttons and the hanging-indent paragraph style of a small word processor.
  public static class RtfIndents {
    public static void Increase(RichTextBox box) => box.SelectionIndent += 20;

    public static void Decrease(RichTextBox box) {
      if (box.SelectionIndent >= 20)
        box.SelectionIndent -= 20;
    }

    public static void Hanging(RichTextBox box, int pixels) {
      box.SelectionIndent = 0;
      box.SelectionHangingIndent = pixels;
      box.SelectionRightIndent = 10;
    }
  }
}
