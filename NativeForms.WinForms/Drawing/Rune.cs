#if !NETCOREAPP3_0_OR_GREATER
using System.Buffers;
using System.Globalization;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>A Unicode scalar value: the part of <c>System.Text.Rune</c> the text layout uses, for frameworks before it.</summary>
internal readonly record struct Rune {
  /// <summary>U+FFFD, which stands for text that is no character.</summary>
  public static Rune ReplacementChar => new(0xFFFD);

  /// <summary>The scalar <paramref name="value"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">It is a surrogate or beyond U+10FFFF.</exception>
  public Rune(int value) => this.Value = IsValid(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));

  /// <summary>The code point.</summary>
  public int Value { get; }

  /// <summary>Whether <paramref name="value"/> is a code point that is no surrogate.</summary>
  public static bool IsValid(int value) => value is >= 0 and < 0xD800 or > 0xDFFF and <= 0x10FFFF;

  /// <summary>The first scalar of <paramref name="text"/> and how many characters it takes; a lone surrogate is invalid and takes one.</summary>
  public static OperationStatus DecodeFromUtf16(ReadOnlySpan<char> text, out Rune rune, out int length) {
    (rune, length) = (ReplacementChar, 0);
    if (text.IsEmpty)
      return OperationStatus.NeedMoreData;

    length = 1;
    if (!char.IsSurrogate(text[0])) {
      rune = new(text[0]);
      return OperationStatus.Done;
    }

    if (!char.IsHighSurrogate(text[0]))
      return OperationStatus.InvalidData;
    if (text.Length < 2)
      return OperationStatus.NeedMoreData;
    if (!char.IsLowSurrogate(text[1]))
      return OperationStatus.InvalidData;

    (rune, length) = (new(char.ConvertToUtf32(text[0], text[1])), 2);
    return OperationStatus.Done;
  }

  /// <summary>The scalar's Unicode category.</summary>
  public static UnicodeCategory GetUnicodeCategory(Rune rune) => CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(rune.Value), 0);

  /// <summary>Whether the scalar is a letter.</summary>
  public static bool IsLetter(Rune rune) => char.IsLetter(char.ConvertFromUtf32(rune.Value), 0);

  /// <summary>Whether the scalar is white space, all of which lies in the basic plane.</summary>
  public static bool IsWhiteSpace(Rune rune) => rune.Value <= char.MaxValue && char.IsWhiteSpace((char)rune.Value);
}
#endif
