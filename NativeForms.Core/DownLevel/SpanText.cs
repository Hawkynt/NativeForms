#if !(NETCOREAPP || NETSTANDARD2_1_OR_GREATER)
using System.Text;

namespace Hawkynt.NativeForms;

/// <summary>The span overloads of encodings and writers, for frameworks that take arrays only.</summary>
internal static class SpanText {
  /// <summary>How many bytes <paramref name="text"/> takes.</summary>
  public static int GetByteCount(this Encoding encoding, ReadOnlySpan<char> text) => encoding.GetByteCount(text.ToArray());

  /// <summary>How many characters <paramref name="bytes"/> hold.</summary>
  public static int GetCharCount(this Encoding encoding, ReadOnlySpan<byte> bytes) => encoding.GetCharCount(bytes.ToArray());

  /// <summary>Decodes <paramref name="bytes"/> into <paramref name="chars"/> and returns how many characters there were.</summary>
  public static int GetChars(this Encoding encoding, ReadOnlySpan<byte> bytes, Span<char> chars) {
    var decoded = encoding.GetChars(bytes.ToArray());
    decoded.AsSpan().CopyTo(chars);
    return decoded.Length;
  }

  /// <summary>The text of <paramref name="bytes"/>.</summary>
  public static string GetString(this Encoding encoding, ReadOnlySpan<byte> bytes) => encoding.GetString(bytes.ToArray());

  /// <summary>Writes <paramref name="bytes"/>.</summary>
  public static void Write(this BinaryWriter writer, ReadOnlySpan<byte> bytes) => writer.Write(bytes.ToArray());
}
#endif
