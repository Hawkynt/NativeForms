using System.Text;

namespace Hawkynt.NativeForms.Designer;

/// <summary>How a source file is encoded on disk: which byte-order mark it starts with, if any.</summary>
internal enum TextFileEncoding {
  /// <summary>UTF-8 without a byte-order mark.</summary>
  Utf8,

  /// <summary>UTF-8 with the byte-order mark <c>EF BB BF</c>.</summary>
  Utf8Bom,

  /// <summary>UTF-16, little endian, with its byte-order mark.</summary>
  Utf16LittleEndian,

  /// <summary>UTF-16, big endian, with its byte-order mark.</summary>
  Utf16BigEndian,
}

/// <summary>
/// Reads and writes source files so that a save changes only what the designer changed: the byte-order
/// mark comes back as it was (the text keeps its own line endings), and a write never leaves a half-written
/// file behind.
/// </summary>
internal static class TextFile {
  /// <summary>Reads a file's text and remembers its encoding. Bytes that are not valid UTF-8 are refused rather than mangled.</summary>
  /// <exception cref="DesignerException">The file cannot be read or is not UTF-8 or UTF-16.</exception>
  public static (string Text, TextFileEncoding Encoding) Read(string path) {
    byte[] bytes;
    try {
      bytes = File.ReadAllBytes(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      throw new DesignerException($"'{path}' cannot be read: {e.Message}", e);
    }

    return Decode(bytes, path);
  }

  /// <summary>Decodes file bytes; see <see cref="Read"/>.</summary>
  public static (string Text, TextFileEncoding Encoding) Decode(ReadOnlySpan<byte> bytes, string path) {
    var encoding = bytes switch {
      [0xEF, 0xBB, 0xBF, ..] => TextFileEncoding.Utf8Bom,
      [0xFF, 0xFE, ..] => TextFileEncoding.Utf16LittleEndian,
      [0xFE, 0xFF, ..] => TextFileEncoding.Utf16BigEndian,
      _ => TextFileEncoding.Utf8,
    };

    var codec = Codec(encoding);
    var body = bytes[codec.Preamble.Length..];
    try {
      return (codec.GetString(body), encoding);
    } catch (DecoderFallbackException e) {
      throw new DesignerException($"'{path}' is neither UTF-8 nor UTF-16. Save it as UTF-8 first.", e);
    }
  }

  /// <summary>The bytes of a text in an encoding, byte-order mark included.</summary>
  public static byte[] Encode(string text, TextFileEncoding encoding) {
    ArgumentNullException.ThrowIfNull(text);
    var codec = Codec(encoding);
    var preamble = codec.Preamble;
    var bytes = new byte[preamble.Length + codec.GetByteCount(text)];
    preamble.CopyTo(bytes);
    codec.GetBytes(text, bytes.AsSpan(preamble.Length));
    return bytes;
  }

  /// <summary>
  /// Writes a file atomically: the text goes to a temporary file in the same folder, which then replaces
  /// the target in one rename, so a crash or a full disk leaves either the old file or the new one.
  /// </summary>
  /// <exception cref="DesignerException">The file cannot be written.</exception>
  public static void Write(string path, string text, TextFileEncoding encoding) {
    var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
    var temporary = Path.Combine(folder, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
    try {
      File.WriteAllBytes(temporary, Encode(text, encoding));
      File.Move(temporary, path, overwrite: true);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      TryDelete(temporary);
      throw new DesignerException($"'{path}' cannot be written: {e.Message}", e);
    }
  }

  // Stage all files first, then move them without replacing any pre-existing form or translation.
  internal static void CreateCopies(IReadOnlyDictionary<string, byte[]> files) {
    List<string> temporary = [];
    List<string> created = [];
    try {
      foreach (var (file, bytes) in files) {
        var path = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        temporary.Add(path);
        stream.Write(bytes);
      }
      foreach (var file in files.Keys) {
        File.Move(temporary[created.Count], file);
        created.Add(file);
      }
    } catch {
      foreach (var file in created)
        TryDelete(file);
      foreach (var file in temporary)
        TryDelete(file);
      throw;
    }
  }

  private static void TryDelete(string path) {
    try {
      File.Delete(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      // Best effort: a leftover temporary file is harmless, the original is intact.
    }
  }

  private static Encoding Codec(TextFileEncoding encoding) => encoding switch {
    TextFileEncoding.Utf8Bom => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true),
    TextFileEncoding.Utf16LittleEndian => new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
    TextFileEncoding.Utf16BigEndian => new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
    _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
  };
}
