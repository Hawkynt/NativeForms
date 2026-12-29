using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// XAML's whitespace rules for text content, as WPF has them (<c>System.Xaml</c>'s <c>XamlText</c>, checked by <c>XamlOracleTests</c>).
/// </summary>
internal static class XamlWhitespace {
  internal static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r';

  internal static bool IsSpace(string text) => text.All(IsSpace);

  /// <summary>One space for each run, except for a line break of two characters between two East Asian ones.</summary>
  internal static string Collapse(string text) {
    var result = new StringBuilder(text.Length);
    for (var i = 0; i < text.Length;) {
      if (!IsSpace(text[i])) {
        result.Append(text[i++]);
        continue;
      }

      var start = i;
      while (i < text.Length && IsSpace(text[i]))
        ++i;
      if (!(text[start] == '\n' && i - start == 2 && start > 0 && i < text.Length && IsEastAsian(text[start - 1]) && IsEastAsian(text[i])))
        result.Append(' ');
    }

    return result.ToString();
  }

  // The ranges of XamlText.EastAsianCodePointRanges within one UTF-16 unit.
  private static bool IsEastAsian(char c)
    => c is >= '\u1100' and <= '\u11FF' or >= '\u2E80' and <= '\u2FD5' or >= '\u2FF0' and <= '\u2FFB' or >= '\u3040' and <= '\u319F'
      or >= '\u31F0' and <= '\uA4CF' or >= '\uAC00' and <= '\uD7A3' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFFEF';
}
