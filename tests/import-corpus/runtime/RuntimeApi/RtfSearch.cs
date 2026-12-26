using System.Windows.Forms;

namespace RuntimeApi {
  // Find-next in a rich text box: whole words, case, backwards, and a stop-character scan.
  public static class RtfSearch {
    public static int Next(RichTextBox box, string word, bool matchCase, bool up) {
      var options = RichTextBoxFinds.WholeWord;
      if (matchCase)
        options |= RichTextBoxFinds.MatchCase;
      if (up)
        return box.Find(word, 0, box.SelectionStart, options | RichTextBoxFinds.Reverse);
      return box.Find(word, box.SelectionStart + box.SelectionLength, options);
    }

    public static int Count(RichTextBox box, string word) {
      var count = 0;
      var length = box.Text.Length;
      for (var at = box.Find(word, RichTextBoxFinds.NoHighlight); at >= 0; at = at + 1 < length ? box.Find(word, at + 1, -1, RichTextBoxFinds.NoHighlight) : -1)
        ++count;
      return count;
    }

    public static int SentenceEnd(RichTextBox box) => box.Find(new[] { '.', '!', '?' }, box.SelectionStart);

    public static bool Contains(RichTextBox box, string word) => box.Find(word) >= 0;
  }
}
