namespace Hawkynt.NativeForms;

/// <summary>
/// Text search, with the semantics of the Win32 Rich Edit <c>EM_FINDTEXT</c> WinForms wraps. It runs in the core over
/// <see cref="TextBox.Text"/>, whose indices are the selection's on every backend, so each one answers alike.
/// </summary>
public partial class RichTextBox {
  /// <summary>Searches the whole text for <paramref name="str"/>, ignoring case, and selects the first match.</summary>
  /// <returns>The index of the match, or -1.</returns>
  public int Find(string str) => this.Find(str, 0, 0, RichTextBoxFinds.None);

  /// <summary>Searches the whole text for <paramref name="str"/> as <paramref name="options"/> say.</summary>
  /// <returns>The index of the match, or -1.</returns>
  public int Find(string str, RichTextBoxFinds options) => this.Find(str, 0, 0, options);

  /// <summary>Searches from <paramref name="start"/> to the end of the text for <paramref name="str"/>.</summary>
  /// <returns>The index of the match, or -1.</returns>
  public int Find(string str, int start, RichTextBoxFinds options) => this.Find(str, start, -1, options);

  /// <summary>
  /// Searches <paramref name="start"/> up to <paramref name="end"/> (-1: the end of the text) for <paramref name="str"/>;
  /// a match must lie wholly inside the range. An empty range searches the whole text, as Rich Edit does. Unless
  /// <see cref="RichTextBoxFinds.NoHighlight"/> is given, the match is selected and scrolled into view.
  /// </summary>
  /// <returns>The index of the match, or -1.</returns>
  public int Find(string str, int start, int end, RichTextBoxFinds options) {
    ArgumentNullException.ThrowIfNull(str);
    var text = this.Text;
    (start, end) = FindRange(text.Length, start, end);
    if (start == end)
      (start, end) = (0, text.Length);

    var position = IndexOf(text, str, start, end, options);
    if (position >= 0 && (options & RichTextBoxFinds.NoHighlight) == 0) {
      this.Select(position, str.Length);
      this.ScrollToCaret();
    }

    return position;
  }

  /// <summary>Searches the whole text for the first character that is one of <paramref name="characterSet"/>.</summary>
  /// <returns>Its index, or -1. The selection stays.</returns>
  public int Find(char[] characterSet) => this.Find(characterSet, 0, -1);

  /// <summary>Searches from <paramref name="start"/> for the first character that is one of <paramref name="characterSet"/>.</summary>
  /// <returns>Its index, or -1. The selection stays.</returns>
  public int Find(char[] characterSet, int start) => this.Find(characterSet, start, -1);

  /// <summary>
  /// Searches <paramref name="start"/> up to <paramref name="end"/> (-1: the end of the text) for the first character
  /// that is one of <paramref name="characterSet"/>; an empty range searches the whole text.
  /// </summary>
  /// <returns>Its index, or -1. The selection stays.</returns>
  public int Find(char[] characterSet, int start, int end) {
    ArgumentNullException.ThrowIfNull(characterSet);
    var text = this.Text;
    ArgumentOutOfRangeException.ThrowIfNegative(start);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(start, text.Length);
    if (end != -1)
      ArgumentOutOfRangeException.ThrowIfLessThan(end, start);

    if (characterSet.Length == 0)
      return -1;

    if (start == end)
      (start, end) = (0, text.Length);
    else if (end == -1 || end > text.Length)
      end = text.Length;

    var found = text.AsSpan(start, end - start).IndexOfAny(characterSet);
    return found < 0 ? -1 : start + found;
  }

  /// <summary>Checks a string search's range as WinForms does and resolves an <paramref name="end"/> of -1.</summary>
  private static (int Start, int End) FindRange(int length, int start, int end) {
    ArgumentOutOfRangeException.ThrowIfNegative(start);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(start, length);
    if (end < -1)
      throw new ArgumentOutOfRangeException(nameof(end), end, "The end of the search range must be -1 or more.");

    if (end == -1 || end > length)
      end = length;
    if (start > end)
      throw new ArgumentException("The end of the search range lies before its start.", nameof(end));

    return (start, end);
  }

  /// <summary>The first (or with <see cref="RichTextBoxFinds.Reverse"/> the last) match wholly inside [start, end).</summary>
  private static int IndexOf(string text, string str, int start, int end, RichTextBoxFinds options) {
    if (str.Length == 0 || str.Length > end - start)
      return -1;

    var comparison = (options & RichTextBoxFinds.MatchCase) != 0 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    var wholeWord = (options & RichTextBoxFinds.WholeWord) != 0;
    var range = text.AsSpan(start, end - start);
    if ((options & RichTextBoxFinds.Reverse) == 0) {
      for (var from = 0; from <= range.Length - str.Length;) {
        var hit = range[from..].IndexOf(str, comparison);
        if (hit < 0)
          return -1;

        var at = start + from + hit;
        if (!wholeWord || IsWholeWord(text, at, str.Length))
          return at;

        from += hit + 1;
      }

      return -1;
    }

    for (var to = range.Length; to >= str.Length;) {
      var hit = range[..to].LastIndexOf(str, comparison);
      if (hit < 0)
        return -1;

      var at = start + hit;
      if (!wholeWord || IsWholeWord(text, at, str.Length))
        return at;

      to = hit + str.Length - 1;
    }

    return -1;
  }

  /// <summary>
  /// Whether the match at <paramref name="at"/> is bounded by non-word characters on both sides. A word character is a
  /// letter, a digit or an underscore; Rich Edit's own word-break rules are not documented in detail, so this is the
  /// common reading of <c>FR_WHOLEWORD</c>.
  /// </summary>
  private static bool IsWholeWord(string text, int at, int length) {
    var end = at + length;
    return (at == 0 || !IsWordChar(text[at - 1])) && (end >= text.Length || !IsWordChar(text[end]));

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
  }
}
