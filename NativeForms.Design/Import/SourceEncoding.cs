using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Reads the text files of a project whatever their encoding and stages them as UTF-8 (#586). Sources from
/// the .NET Framework era are often saved in the system's ANSI code page or as UTF-16, and the importer and
/// Roslyn read UTF-8. The order is: byte-order mark, UTF-16 without one, the encoding an XML declaration
/// names, strict UTF-8, then the project's <c>CodePage</c> or <see cref="ProjectImportOptions.LegacyCodePage"/>.
/// </summary>
internal static partial class SourceEncoding {
  internal static readonly UTF8Encoding Utf8 = new(false, true);
  private static readonly UTF8Encoding Utf8WithBom = new(true, true);

  static SourceEncoding() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

  /// <summary>The files the importer reads as text: C#, resources, project and settings files.</summary>
  internal static bool IsText(string path) => Path.GetExtension(path).ToLowerInvariant()
    is ".cs" or ".resx" or ".csproj" or ".props" or ".targets" or ".settings" or ".config" or ".vb" or ".vbproj" or ".myapp";

  private static bool IsXml(string path) => Path.GetExtension(path).ToLowerInvariant() is not (".cs" or ".vb");

  /// <summary>Decodes the bytes. Throws <see cref="DecoderFallbackException"/> when no candidate reads them.</summary>
  internal static (string Text, Encoding Encoding, bool Bom) Decode(byte[] bytes, int codePage, bool xml = false) {
    var span = bytes.AsSpan();
    if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
      return (Utf8.GetString(bytes, 3, bytes.Length - 3), Utf8, true);
    if (span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE, 0, 0]) || span.StartsWith((ReadOnlySpan<byte>)[0, 0, 0xFE, 0xFF])) {
      var utf32 = new UTF32Encoding(bigEndian: span[0] == 0, byteOrderMark: true, throwOnInvalidCharacters: true);
      return (utf32.GetString(bytes, 4, bytes.Length - 4), utf32, true);
    }
    if (span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || span.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])) {
      var utf16 = new UnicodeEncoding(bigEndian: span[0] == 0xFE, byteOrderMark: true, throwOnInvalidBytes: true);
      return (utf16.GetString(bytes, 2, bytes.Length - 2), utf16, true);
    }
    if (Utf16WithoutBom(span) is { } unmarked)
      return (unmarked.GetString(bytes), unmarked, false);
    if (xml && !System.Text.Ascii.IsValid(span) && Declared(span) is { } declared)
      return (declared.GetString(bytes), declared, false);
    try {
      return (Utf8.GetString(bytes), Utf8, false);
    } catch (DecoderFallbackException) {
      var legacy = Legacy(codePage);
      return (legacy.GetString(bytes), legacy, false);
    }
  }

  /// <summary>The strict decoder of a code page.</summary>
  internal static Encoding Legacy(int codePage) => Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

  /// <summary>Loads an XML file in whatever encoding it was saved in.</summary>
  internal static XElement LoadXml(string path, int codePage, LoadOptions options = LoadOptions.None) {
    try {
      return XElement.Parse(Decode(File.ReadAllBytes(path), codePage, xml: true).Text, options);
    } catch (DecoderFallbackException) {
      return XElement.Load(path, options);
    }
  }

  /// <summary>The <c>CodePage</c> a project sets for its sources, else <paramref name="fallback"/>.</summary>
  internal static int ProjectCodePage(string project, int fallback) {
    try {
      var match = CodePageProperty().Match(Decode(File.ReadAllBytes(project), fallback, xml: true).Text);
      return match.Success && int.TryParse(match.Groups[1].Value, out var page) && IsKnown(page) ? page : fallback;
    } catch (DecoderFallbackException) {
      return fallback;
    }
  }

  /// <summary>Writes a copy of <paramref name="source"/> to <paramref name="target"/>, as UTF-8 when it was in
  /// another encoding (with a byte-order mark when the original had one), and reports the change.</summary>
  internal static void Stage(string source, string target, string relative, int codePage, MigrationReport report) {
    var bytes = File.ReadAllBytes(source);
    var xml = IsXml(source);
    (string Text, Encoding Encoding, bool Bom) decoded;
    try {
      decoded = Decode(bytes, codePage, xml);
    } catch (DecoderFallbackException) {
      File.WriteAllBytes(target, bytes);
      report.Add(new(relative, 0, "Encoding", MigrationOutcome.NeedsAttention,
        $"Neither UTF-8 nor {Legacy(codePage).WebName} decodes this file, so it was copied unchanged and not converted. "
        + "Save it as UTF-8, or set the project's CodePage, and import again."));
      return;
    }

    if (decoded.Encoding is UTF8Encoding) {
      File.WriteAllBytes(target, bytes);
      return;
    }

    var text = xml ? DeclaredEncoding().Replace(decoded.Text, "${1}utf-8${3}", 1) : decoded.Text;
    File.WriteAllText(target, text, decoded.Bom ? Utf8WithBom : Utf8);
    report.Add(new(relative, 0, "Encoding", MigrationOutcome.Adjusted,
      $"Read as {decoded.Encoding.WebName} and saved as UTF-8{(decoded.Bom ? " with a byte-order mark" : "")}."));
  }

  // C# and XML text has no NUL characters, so NULs in every other byte mean UTF-16 without a byte-order mark.
  private static UnicodeEncoding? Utf16WithoutBom(ReadOnlySpan<byte> bytes) {
    if (bytes.Length < 2 || bytes.Length % 2 != 0)
      return null;
    int even = 0, odd = 0;
    for (var i = 0; i < bytes.Length; ++i)
      if (bytes[i] == 0) {
        if (i % 2 == 0)
          ++even;
        else
          ++odd;
      }
    var half = bytes.Length / 4;
    if (odd > half && even == 0)
      return new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
    if (even > half && odd == 0)
      return new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
    return null;
  }

  // The encoding an XML declaration names, unless it is a Unicode one (which the checks before handle).
  private static Encoding? Declared(ReadOnlySpan<byte> bytes) {
    var head = Encoding.Latin1.GetString(bytes[..Math.Min(bytes.Length, 256)]);
    var match = DeclaredEncoding().Match(head);
    if (!match.Success)
      return null;
    var name = match.Groups[2].Value;
    if (name.StartsWith("utf", StringComparison.OrdinalIgnoreCase) || name.StartsWith("unicode", StringComparison.OrdinalIgnoreCase))
      return null;
    try {
      return Encoding.GetEncoding(name, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    } catch (ArgumentException) {
      return null;
    }
  }

  private static bool IsKnown(int codePage) {
    try {
      _ = Encoding.GetEncoding(codePage);
      return true;
    } catch (Exception e) when (e is ArgumentException or NotSupportedException) {
      return false;
    }
  }

  [GeneratedRegex("""^(\s*<\?xml\b[^>]*?\bencoding\s*=\s*["'])([^"']*)(["'])""")]
  private static partial Regex DeclaredEncoding();

  [GeneratedRegex(@"<CodePage>\s*(\d+)\s*</CodePage>", RegexOptions.IgnoreCase)]
  private static partial Regex CodePageProperty();
}
