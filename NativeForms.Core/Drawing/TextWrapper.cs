using System.Text;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>Greedy word wrapping for painted text, which <see cref="IGraphics.DrawText(string, Font, System.Drawing.Color, System.Drawing.Rectangle, ContentAlignment)"/> does not do itself.</summary>
internal static class TextWrapper {
  /// <summary>
  /// Breaks <paramref name="text"/> into lines no wider than <paramref name="maxWidth"/>, keeping its
  /// explicit line breaks. A single word wider than the limit gets a line of its own rather than
  /// being split or dropped. It allocates the lines, so a painter caches the result.
  /// </summary>
  public static List<string> Wrap(string text, int maxWidth, Func<string, int> measureWidth) {
    var lines = new List<string>();
    var current = new StringBuilder();
    foreach (var rawParagraph in text.Split('\n')) {
      current.Clear();
      foreach (var word in rawParagraph.TrimEnd('\r').Split(' ')) {
        var candidate = current.Length == 0 ? word : current + " " + word;
        if (current.Length > 0 && measureWidth(candidate) > maxWidth) {
          lines.Add(current.ToString());
          current.Clear().Append(word);
        } else {
          current.Clear().Append(candidate);
        }
      }

      lines.Add(current.ToString());
    }

    return lines;
  }
}
