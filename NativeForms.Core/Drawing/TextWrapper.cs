using System.Text;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>Greedy word wrapping for painted text, which <see cref="IGraphics.DrawText(string, Font, System.Drawing.Color, System.Drawing.Rectangle, ContentAlignment)"/> does not do itself.</summary>
internal static class TextWrapper {
  /// <summary>
  /// Breaks <paramref name="text"/> into lines no wider than <paramref name="maxWidth"/>, keeping its
  /// explicit line breaks. A single word wider than the limit gets a line of its own, or, with
  /// <paramref name="breakLongWords"/>, is split by character over as many lines as it needs, so
  /// nothing is clipped away. Every line is a contiguous run of the text. It allocates the lines, so
  /// a painter caches the result.
  /// </summary>
  public static List<string> Wrap(string text, int maxWidth, Func<string, int> measureWidth, bool breakLongWords = false) {
    var lines = new List<string>();
    var current = new StringBuilder();
    foreach (var rawParagraph in text.Split('\n')) {
      current.Clear();
      foreach (var piece in rawParagraph.TrimEnd('\r').Split(' ')) {
        var word = piece;
        if (current.Length > 0) {
          var candidate = current + " " + word;
          if (measureWidth(candidate) <= maxWidth) {
            current.Clear().Append(candidate);
            continue;
          }

          lines.Add(current.ToString());
          current.Clear();
        }

        if (breakLongWords)
          while (word.Length > 1 && measureWidth(word) > maxWidth) {
            var fit = 1; // at least one character per line, however narrow the box
            while (fit < word.Length - 1 && measureWidth(word[..(fit + 1)]) <= maxWidth)
              ++fit;

            lines.Add(word[..fit]);
            word = word[fit..];
          }

        current.Append(word);
      }

      lines.Add(current.ToString());
    }

    return lines;
  }
}
