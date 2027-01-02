using System.ComponentModel;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Unicode;
#endif
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

public partial class RichTextBox {
  /// <summary>Loads an RTF file into the box, replacing its content.</summary>
  /// <exception cref="ArgumentException">The file is not an RTF document.</exception>
  public void LoadFile(string path) => this.LoadFile(path, RichTextBoxStreamType.RichText);

  /// <summary>Loads a file of the given kind into the box, replacing its content.</summary>
  /// <exception cref="ArgumentException"><paramref name="fileType"/> is a rich kind and the file is not an RTF document.</exception>
  /// <exception cref="InvalidEnumArgumentException"><paramref name="fileType"/> is not a defined <see cref="RichTextBoxStreamType"/>.</exception>
  public void LoadFile(string path, RichTextBoxStreamType fileType) {
    ArgumentNullException.ThrowIfNull(path);
    CheckStreamType(fileType);
    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    this.LoadFile(file, fileType);
  }

  /// <summary>
  /// Loads the rest of <paramref name="data"/>, from its position, into the box as the given kind, replacing its
  /// content; the stream stays open. Rich text goes in as <see cref="Rtf"/>, plain text as <see cref="TextBox.Text"/>
  /// with its line breaks as <c>\n</c>.
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="fileType"/> is a rich kind and the data is not an RTF document.</exception>
  /// <exception cref="InvalidEnumArgumentException"><paramref name="fileType"/> is not a defined <see cref="RichTextBoxStreamType"/>.</exception>
  public void LoadFile(Stream data, RichTextBoxStreamType fileType) {
    ArgumentNullException.ThrowIfNull(data);
    CheckStreamType(fileType);
    var bytes = ReadToEnd(data);
    switch (fileType) {
      case RichTextBoxStreamType.RichText or RichTextBoxStreamType.RichNoOleObjs:
        // RTF is 7-bit by construction; Latin-1 hands any stray high byte through unchanged.
        var rtf = Encoding.Latin1.GetString(bytes);
        if (!RtfSerializer.IsRtf(rtf))
          throw new ArgumentException("The data is not an RTF document.", nameof(data));

        this.Rtf = rtf;
        break;

      case RichTextBoxStreamType.UnicodePlainText:
        this.Text = UnifyLineBreaks(DecodeUnicode(bytes));
        break;

      default:
        this.Text = UnifyLineBreaks(DecodePlain(bytes));
        break;
    }
  }

  /// <summary>Saves the box's content to an RTF file, replacing any file there.</summary>
  public void SaveFile(string path) => this.SaveFile(path, RichTextBoxStreamType.RichText);

  /// <summary>Saves the box's content to a file of the given kind, replacing any file there.</summary>
  /// <exception cref="InvalidEnumArgumentException"><paramref name="fileType"/> is not a defined <see cref="RichTextBoxStreamType"/>.</exception>
  public void SaveFile(string path, RichTextBoxStreamType fileType) {
    ArgumentNullException.ThrowIfNull(path);
    CheckStreamType(fileType);
    using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
    this.SaveFile(file, fileType);
  }

  /// <summary>
  /// Writes the box's content to <paramref name="data"/> as the given kind; the stream stays open. Rich text is
  /// <see cref="Rtf"/> (the platform's own writer where it has one), plain text is <see cref="TextBox.Text"/> in UTF-8
  /// and Unicode plain text the same in UTF-16, neither with a byte order mark.
  /// </summary>
  /// <exception cref="InvalidEnumArgumentException"><paramref name="fileType"/> is not a defined <see cref="RichTextBoxStreamType"/>.</exception>
  public void SaveFile(Stream data, RichTextBoxStreamType fileType) {
    ArgumentNullException.ThrowIfNull(data);
    CheckStreamType(fileType);
    var bytes = fileType switch {
      RichTextBoxStreamType.RichText or RichTextBoxStreamType.RichNoOleObjs => Encoding.Latin1.GetBytes(this.Rtf),
      RichTextBoxStreamType.UnicodePlainText => Encoding.Unicode.GetBytes(this.Text),
      _ => Encoding.UTF8.GetBytes(this.Text),
    };
    data.Write(bytes);
    data.Flush();
  }

  private static void CheckStreamType(RichTextBoxStreamType fileType) {
    if (fileType is < RichTextBoxStreamType.RichText or > RichTextBoxStreamType.UnicodePlainText)
      throw new InvalidEnumArgumentException(nameof(fileType), (int)fileType, typeof(RichTextBoxStreamType));
  }

  private static byte[] ReadToEnd(Stream data) {
    using var buffer = new MemoryStream();
    data.CopyTo(buffer);
    return buffer.ToArray();
  }

  /// <summary>Plain text by its byte order mark, else as UTF-8 where it is valid UTF-8, else as Latin-1.</summary>
  private static string DecodePlain(byte[] bytes) {
    ReadOnlySpan<byte> span = bytes;
    if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
      return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
    if (span.StartsWith(_LittleEndianMark) || span.StartsWith(_BigEndianMark))
      return DecodeUnicode(bytes);

#if NET8_0_OR_GREATER
    return Utf8.IsValid(span) ? Encoding.UTF8.GetString(span) : Encoding.Latin1.GetString(span);
#else
    try {
      return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
    } catch (DecoderFallbackException) {
      return Encoding.Latin1.GetString(bytes);
    }
#endif
  }

  /// <summary>UTF-16 by its byte order mark, little-endian without one.</summary>
  private static string DecodeUnicode(byte[] bytes) {
    ReadOnlySpan<byte> span = bytes;
    if (span.StartsWith(_BigEndianMark))
      return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

    var start = span.StartsWith(_LittleEndianMark) ? 2 : 0;
    return Encoding.Unicode.GetString(bytes, start, bytes.Length - start);
  }

  private static ReadOnlySpan<byte> _LittleEndianMark => [0xFF, 0xFE];

  private static ReadOnlySpan<byte> _BigEndianMark => [0xFE, 0xFF];

  /// <summary>Every line break as <c>\n</c>, as a rich editor keeps them.</summary>
  private static string UnifyLineBreaks(string text) => text.Contains('\r') ? text.Replace("\r\n", "\n").Replace('\r', '\n') : text;
}
