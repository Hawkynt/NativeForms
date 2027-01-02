using System.Drawing;
#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

public sealed partial class Graphics {
  /// <summary>Draws text inside <paramref name="layoutRectangle"/>, wrapped at its width and aligned as <paramref name="format"/> says.</summary>
  public void DrawString(ReadOnlySpan<char> s, Font font, Brush brush, RectangleF layoutRectangle, StringFormat? format = null) => this.DrawString(s.ToString(), font, brush, layoutRectangle, format);

  /// <summary>Draws text at <paramref name="point"/>: its top left, or, as <paramref name="format"/> aligns it, its centre or far edge.</summary>
  public void DrawString(ReadOnlySpan<char> s, Font font, Brush brush, PointF point, StringFormat? format = null) => this.DrawString(s.ToString(), font, brush, point, format);

  /// <summary>Draws text with its top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
  public void DrawString(ReadOnlySpan<char> s, Font font, Brush brush, float x, float y, StringFormat? format = null) => this.DrawString(s.ToString(), font, brush, new PointF(x, y), format);

  /// <summary>The size the text takes on one line per hard break.</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font) => this.MeasureString(text.ToString(), font, 0, null);

  /// <summary>The size the text takes when wrapped at <paramref name="width"/> pixels (0 for no wrapping).</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, int width) => this.MeasureString(text.ToString(), font, width, null);

  /// <summary>The size the text takes when wrapped at <paramref name="width"/> pixels (0 for no wrapping).</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, int width, StringFormat? format) => this.MeasureString(text.ToString(), font, width, format);

  /// <summary>The size the text takes when wrapped at the layout's width.</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, SizeF layoutArea) => this.MeasureString(text.ToString(), font, layoutArea, null);

  /// <summary>The size the text takes when wrapped at the layout's width.</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, SizeF layoutArea, StringFormat? stringFormat) => this.MeasureString(text.ToString(), font, layoutArea, stringFormat);

  /// <summary>The size the text takes on one line per hard break.</summary>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, PointF origin, StringFormat? stringFormat) => this.MeasureString(text.ToString(), font, origin, stringFormat);

  /// <inheritdoc cref="MeasureString(string, Font, SizeF, StringFormat, out int, out int)"/>
  public SizeF MeasureString(ReadOnlySpan<char> text, Font font, SizeF layoutArea, StringFormat? stringFormat, out int charactersFitted, out int linesFilled)
    => this.MeasureString(text.ToString(), font, layoutArea, stringFormat, out charactersFitted, out linesFilled);

  /// <inheritdoc cref="MeasureString(string, Font, SizeF, StringFormat, out int, out int)"/>
  public SizeF MeasureStringInternal(ReadOnlySpan<char> text, Font font, RectangleF layoutArea, StringFormat? stringFormat, out int charactersFitted, out int linesFilled)
    => this.MeasureString(text.ToString(), font, layoutArea.Size, stringFormat, out charactersFitted, out linesFilled);

  /// <inheritdoc cref="MeasureCharacterRanges(string, Font, RectangleF, StringFormat)"/>
  public Region[] MeasureCharacterRanges(ReadOnlySpan<char> text, Font font, RectangleF layoutRect, StringFormat? stringFormat) => this.MeasureCharacterRanges(text.ToString(), font, layoutRect, stringFormat);

  /// <summary>
  /// The size of what fits of the text in the layout's area, and how much that is: code that prints page after page goes
  /// on with the characters after <paramref name="charactersFitted"/>.
  /// </summary>
  /// <remarks>
  /// As in GDI+ a last line with a quarter of its height inside counts, unless the format has
  /// <see cref="StringFormatFlags.LineLimit"/>, and the characters of a line are those up to the next one's first, the
  /// blank or line break between them included. Text on one line always fits. The lines are those
  /// <see cref="DrawString(string, Font, Brush, RectangleF, StringFormat)"/> draws, so a word wider than the area counts whole.
  /// </remarks>
  /// <param name="text">The text.</param>
  /// <param name="font">The font.</param>
  /// <param name="layoutArea">The area; a side of 0 has no end.</param>
  /// <param name="stringFormat">How the text is laid out.</param>
  /// <param name="charactersFitted">How many characters fit, hotkey ampersands included.</param>
  /// <param name="linesFilled">On how many lines they stand.</param>
  public SizeF MeasureString(string? text, Font font, SizeF layoutArea, StringFormat? stringFormat, out int charactersFitted, out int linesFilled) {
    (charactersFitted, linesFilled) = (0, 0);
    if (string.IsNullOrEmpty(text))
      return SizeF.Empty;

    var flags = stringFormat?.FormatFlags ?? 0;
    var width = layoutArea.Width > 0 ? (int)layoutArea.Width : int.MaxValue;
    var tabs = HasTabStops(text, stringFormat);
    var wraps = (flags & StringFormatFlags.NoWrap) == 0 && !tabs;
    var (drawn, at) = Placed(text, stringFormat);
    var lines = this.Segments(drawn, font, wraps ? width : int.MaxValue);
    if (lines.Count > 1 && lines[^1].Length == 0 && drawn[^1] is '\r' or '\n')
      lines.RemoveAt(lines.Count - 1);

    var height = this.Measure("Ag", font, int.MaxValue).Height;
    var count = lines.Count;
    if (count > 1 && layoutArea.Height > 0) {
      var room = (flags & StringFormatFlags.LineLimit) != 0
        ? layoutArea.Height / height
        : ((layoutArea.Height - (height / 4f)) / height) + 1;
      count = Math.Clamp((int)room, 0, count);
    }

    if (count == 0)
      return SizeF.Empty;

    var end = count == lines.Count ? drawn.Length : lines[count].Start;
    var size = tabs ? this.Tabbed(drawn[..end].TrimEnd('\r', '\n'), font, stringFormat!, default, null) : default;
    if (!tabs)
      for (var i = 0; i < count; ++i) {
        var (start, length) = lines[i];
        if (!wraps && width != int.MaxValue) {
          var fitted = this.Fitting(drawn, start, length, font, width);
          if (i == count - 1 && fitted < length)
            end = start + fitted;
          length = fitted;
        }

        size.Width = Math.Max(size.Width, this.Width(drawn.Substring(start, length), font));
      }

    // The first character of the original that is drawn past the end.
    charactersFitted = text.Length;
    if (end < drawn.Length)
      for (charactersFitted = 0; at[charactersFitted + 1] <= end;)
        ++charactersFitted;
    linesFilled = count;
    size.Height = layoutArea.Height > 0 ? Math.Min(layoutArea.Height, count * height) : count * height;
    return size;
  }

  /// <summary>How many characters of a line that does not wrap fit a width.</summary>
  private int Fitting(string text, int start, int length, Font font, int width) {
    int low = 0, high = length;
    while (low < high) {
      var middle = (low + high + 1) / 2;
      if (this.Width(text.Substring(start, middle), font) <= width)
        low = middle;
      else
        high = middle - 1;
    }

    return low;
  }
}
