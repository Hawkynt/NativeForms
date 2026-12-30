using System.IO;
using System.Windows.Forms;

namespace RuntimeApi {
  // A log view that appends formatted lines, and a notes editor that opens and saves RTF or plain text.
  public static class RtfDocuments {
    public static void AppendError(RichTextBox log, string message) {
      log.Select(log.Text.Length, 0);
      log.SelectedRtf = @"{\rtf1\ansi{\colortbl ;\red200\green0\blue0;}\par{\b\cf1 error:} " + message + "}";
    }

    public static string CopySelection(RichTextBox editor) => editor.SelectedRtf;

    public static void Open(RichTextBox editor, string path) {
      var type = Path.GetExtension(path) == ".rtf" ? RichTextBoxStreamType.RichText : RichTextBoxStreamType.PlainText;
      editor.LoadFile(path, type);
    }

    public static void Save(RichTextBox editor, string path, bool plain) {
      if (plain)
        editor.SaveFile(path, RichTextBoxStreamType.PlainText);
      else
        editor.SaveFile(path);
    }

    public static void Export(RichTextBox editor, Stream target) => editor.SaveFile(target, RichTextBoxStreamType.UnicodePlainText);

    public static void Import(RichTextBox editor, Stream source) => editor.LoadFile(source, RichTextBoxStreamType.RichNoOleObjs);
  }
}
