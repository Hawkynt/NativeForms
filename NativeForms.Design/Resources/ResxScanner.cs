namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Finds the top-level elements of a <c>.resx</c> file's <c>&lt;root&gt;</c> as text spans, so that
/// <see cref="ResxDocument"/> can keep every byte it does not edit. It knows just enough XML for that:
/// comments, processing instructions, CDATA sections, quoted attribute values and nesting.
/// </summary>
internal static class ResxScanner {
  /// <summary>One element directly under <c>&lt;root&gt;</c>: its local name and its span in the text.</summary>
  internal readonly record struct Span(string Name, int Start, int End);

  /// <summary>
  /// Scans <paramref name="text"/>. Returns where the content of <c>&lt;root&gt;</c> starts and ends
  /// (the end is the index of <c>&lt;/root&gt;</c>), and the elements in between.
  /// </summary>
  /// <exception cref="FormatException">The text is not a resource file's XML.</exception>
  public static (int ContentStart, int ContentEnd, List<Span> Elements) Scan(string text) {
    var position = 0;
    while (true) {
      position = SkipMisc(text, position);
      if (position >= text.Length)
        throw new FormatException("The file has no <root> element.");

      if (text[position] != '<')
        throw new FormatException($"Unexpected text at offset {position}.");

      if (string.CompareOrdinal(text, position, "<!DOCTYPE", 0, 9) == 0) {
        position = SkipDocType(text, position);
        continue;
      }

      break;
    }

    var rootName = ReadName(text, position + 1);
    if (rootName != "root")
      throw new FormatException($"The root element is <{rootName}>, not <root>.");

    var (tagEnd, selfClosing) = SkipStartTag(text, position);
    var elements = new List<Span>();
    if (selfClosing)
      return (tagEnd, tagEnd, elements);

    var cursor = tagEnd;
    while (true) {
      cursor = SkipMisc(text, cursor);
      if (cursor >= text.Length)
        throw new FormatException("<root> is not closed.");

      if (text[cursor] != '<')
        throw new FormatException($"Unexpected text inside <root> at offset {cursor}.");

      if (text.Length > cursor + 1 && text[cursor + 1] == '/')
        return (tagEnd, cursor, elements);

      if (string.CompareOrdinal(text, cursor, "<![CDATA[", 0, 9) == 0)
        throw new FormatException($"Unexpected CDATA inside <root> at offset {cursor}.");

      var name = ReadName(text, cursor + 1);
      var end = SkipElement(text, cursor);
      elements.Add(new(LocalName(name), cursor, end));
      cursor = end;
    }
  }

  /// <summary>The name without its namespace prefix (<c>xsd:schema</c> → <c>schema</c>).</summary>
  private static string LocalName(string name) {
    var colon = name.IndexOf(':');
    return colon < 0 ? name : name[(colon + 1)..];
  }

  /// <summary>Skips whitespace, comments and processing instructions; returns the next other index.</summary>
  private static int SkipMisc(string text, int position) {
    while (position < text.Length) {
      var c = text[position];
      if (c is ' ' or '\t' or '\r' or '\n' or '\uFEFF') {
        ++position;
        continue;
      }

      if (string.CompareOrdinal(text, position, "<!--", 0, 4) == 0) {
        position = IndexAfter(text, position + 4, "-->");
        continue;
      }

      if (string.CompareOrdinal(text, position, "<?", 0, 2) == 0) {
        position = IndexAfter(text, position + 2, "?>");
        continue;
      }

      break;
    }

    return position;
  }

  private static int SkipDocType(string text, int position) {
    var depth = 0;
    for (var i = position + 9; i < text.Length; ++i)
      switch (text[i]) {
        case '[': ++depth; break;
        case ']': --depth; break;
        case '>' when depth <= 0: return i + 1;
      }

    throw new FormatException("<!DOCTYPE is not closed.");
  }

  /// <summary>Returns the index just after <paramref name="terminator"/>, searching from <paramref name="from"/>.</summary>
  private static int IndexAfter(string text, int from, string terminator) {
    var index = text.IndexOf(terminator, from, StringComparison.Ordinal);
    if (index < 0)
      throw new FormatException($"'{terminator}' is missing after offset {from}.");

    return index + terminator.Length;
  }

  private static string ReadName(string text, int position) {
    var start = position;
    while (position < text.Length && !char.IsWhiteSpace(text[position]) && text[position] is not ('>' or '/'))
      ++position;

    if (position == start)
      throw new FormatException($"An element name is missing at offset {start}.");

    return text[start..position];
  }

  /// <summary>Skips a start tag from its <c>&lt;</c>, honouring quoted attribute values.</summary>
  private static (int End, bool SelfClosing) SkipStartTag(string text, int position) {
    char quote = '\0';
    for (var i = position + 1; i < text.Length; ++i) {
      var c = text[i];
      if (quote != '\0') {
        if (c == quote)
          quote = '\0';

        continue;
      }

      switch (c) {
        case '"' or '\'':
          quote = c;
          break;
        case '>':
          return (i + 1, text[i - 1] == '/');
      }
    }

    throw new FormatException($"The tag at offset {position} is not closed.");
  }

  /// <summary>Skips a whole element from its <c>&lt;</c>; returns the index after its end tag.</summary>
  private static int SkipElement(string text, int position) {
    var (cursor, selfClosing) = SkipStartTag(text, position);
    if (selfClosing)
      return cursor;

    var depth = 1;
    while (depth > 0) {
      var open = text.IndexOf('<', cursor);
      if (open < 0)
        throw new FormatException($"The element at offset {position} is not closed.");

      if (string.CompareOrdinal(text, open, "<!--", 0, 4) == 0)
        cursor = IndexAfter(text, open + 4, "-->");
      else if (string.CompareOrdinal(text, open, "<![CDATA[", 0, 9) == 0)
        cursor = IndexAfter(text, open + 9, "]]>");
      else if (string.CompareOrdinal(text, open, "<?", 0, 2) == 0)
        cursor = IndexAfter(text, open + 2, "?>");
      else if (text.Length > open + 1 && text[open + 1] == '/') {
        cursor = IndexAfter(text, open + 2, ">");
        --depth;
      } else {
        (cursor, selfClosing) = SkipStartTag(text, open);
        if (!selfClosing)
          ++depth;
      }
    }

    return cursor;
  }
}
