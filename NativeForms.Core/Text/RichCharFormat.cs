using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Text;

/// <summary>
/// The character format a range of a rich document has in common — what a rich editor reports for its selection.
/// <see cref="FontFamily"/>, <see cref="FontSize"/>, <see cref="BackColor"/> and <see cref="Offset"/> follow
/// <see cref="RichTextRun"/>: <see langword="null"/>, 0 and <see cref="Color.Empty"/> are the control's defaults.
/// </summary>
/// <param name="Style">The style flags every character of the range carries.</param>
/// <param name="FontSize">The size, in points, of the range's first character; 0 is the default.</param>
/// <param name="FontFamily">The family of the range's first character; <see langword="null"/> is the default, or unknown where a platform reports no face for a mix.</param>
/// <param name="MixedFamily">Whether the range is set in more than one family.</param>
/// <param name="BackColor">The highlight of the range; <see cref="Color.Empty"/> is none, or several when <paramref name="MixedBackColor"/>.</param>
/// <param name="MixedBackColor">Whether the range has more than one highlight.</param>
/// <param name="Offset">The baseline offset, in pixels, of the range; 0 also when it has several.</param>
public readonly record struct RichCharFormat(
    FontStyle Style,
    float FontSize,
    string? FontFamily,
    bool MixedFamily,
    Color BackColor,
    bool MixedBackColor,
    int Offset) {
  /// <summary>
  /// The format the characters <paramref name="start"/> to <paramref name="start"/> + <paramref name="length"/> of
  /// <paramref name="document"/> share. An empty range reads the character before it, as typing there continues it, or
  /// the first character at the start; an empty document has the default format.
  /// </summary>
  public static RichCharFormat Of(RichDocument document, int start, int length) {
    ArgumentNullException.ThrowIfNull(document);
    var total = document.Length;
    start = Math.Clamp(start, 0, total);
    length = Math.Clamp(length, 0, total - start);
    if (length == 0) {
      if (total == 0)
        return default;

      (start, length) = start > 0 ? (start - 1, 1) : (0, 1);
    }

    var any = false;
    var result = default(RichCharFormat);
    foreach (var paragraph in document.Slice(start, length).Paragraphs)
      foreach (var run in paragraph.Runs) {
        if (run.Text.Length == 0)
          continue;

        if (!any) {
          any = true;
          result = new(run.Style, run.FontSize, run.FontFamily, false, run.BackColor, false, run.Offset);
          continue;
        }

        result = result with {
          Style = result.Style & run.Style,
          MixedFamily = result.MixedFamily || !string.Equals(result.FontFamily, run.FontFamily, StringComparison.Ordinal),
          MixedBackColor = result.MixedBackColor || result.BackColor != run.BackColor,
          Offset = result.Offset == run.Offset ? result.Offset : 0,
        };
      }

    if (result.MixedBackColor)
      result = result with { BackColor = Color.Empty };

    return result;
  }
}
