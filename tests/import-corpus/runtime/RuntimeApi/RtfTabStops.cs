using System.Windows.Forms;

namespace RuntimeApi {
  // The column layout of a small invoice editor: a tab stop per column, and the ruler that reads them back.
  public static class RtfTabStops {
    public static void Columns(RichTextBox box) => box.SelectionTabs = new[] { 80, 200, 320 };

    public static int Count(RichTextBox box) => box.SelectionTabs.Length;

    public static void Clear(RichTextBox box) => box.SelectionTabs = new int[0];
  }
}
