using System.Windows.Forms;

namespace RuntimeApi {
  // A notes box that keeps its own Ctrl+E (export) instead of the rich edit's centring.
  public static class PlainNotes {
    public static RichTextBox Create() => new RichTextBox { RichTextShortcutsEnabled = false, DetectUrls = false };

    public static bool AlignsWithKeys(RichTextBox box) => box.RichTextShortcutsEnabled;
  }
}
