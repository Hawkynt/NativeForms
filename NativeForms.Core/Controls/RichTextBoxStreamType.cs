namespace Hawkynt.NativeForms;

/// <summary>
/// What <see cref="RichTextBox.LoadFile(Stream, RichTextBoxStreamType)"/> reads and
/// <see cref="RichTextBox.SaveFile(Stream, RichTextBoxStreamType)"/> writes; the values are those of Windows Forms.
/// </summary>
public enum RichTextBoxStreamType {
  /// <summary>An RTF document.</summary>
  RichText = 0,

  /// <summary>Plain text: UTF-8 when written; read by its byte order mark, else as UTF-8, else as Latin-1.</summary>
  PlainText = 1,

  /// <summary>An RTF document with its embedded objects left out. A NativeForms document embeds none, so it is
  /// <see cref="RichText"/>.</summary>
  RichNoOleObjs = 2,

  /// <summary>Plain text with embedded objects as text. A NativeForms document embeds none, so it is
  /// <see cref="PlainText"/>.</summary>
  TextTextOleObjs = 3,

  /// <summary>Plain text in UTF-16 (little-endian): written without a byte order mark, read with or without one.</summary>
  UnicodePlainText = 4,
}
