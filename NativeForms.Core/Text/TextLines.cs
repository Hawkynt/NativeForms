namespace Hawkynt.NativeForms.Text;

/// <summary>Logical lines of a text: what lies between its line breaks (<c>\n</c>, <c>\r\n</c> or <c>\r</c>).</summary>
internal static class TextLines {
  /// <summary>The line the character at <paramref name="index"/> (clamped to the text) is on; a break belongs to the line it ends.</summary>
  public static int LineOf(string text, int index) {
    var end = Math.Clamp(index, 0, text.Length);
    var line = 0;
    for (var i = 0; i < end; ++i)
      if (IsBreakEnd(text, i))
        ++line;

    return line;
  }

  /// <summary>The index of the first character of line <paramref name="line"/>, or -1 past the last line.</summary>
  public static int FirstCharOf(string text, int line) {
    if (line == 0)
      return 0;

    var seen = 0;
    for (var i = 0; i < text.Length; ++i)
      if (IsBreakEnd(text, i) && ++seen == line)
        return i + 1;

    return -1;
  }

  /// <summary>The start and the length, without its break, of the line the character at <paramref name="index"/> is on.</summary>
  public static (int Start, int Length) LineAt(string text, int index) {
    var line = LineOf(text, index);
    var start = FirstCharOf(text, line);
    var end = start;
    while (end < text.Length && text[end] is not ('\n' or '\r'))
      ++end;

    return (start, end - start);
  }

  /// <summary>How many lines the text has; an empty one has one.</summary>
  public static int Count(string text) => LineOf(text, text.Length) + 1;

  /// <summary>Whether position <paramref name="i"/> ends a line break (the <c>\n</c> of <c>\r\n</c>, a lone <c>\r</c> or <c>\n</c>).</summary>
  private static bool IsBreakEnd(string text, int i)
    => text[i] == '\n' || text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n');
}
