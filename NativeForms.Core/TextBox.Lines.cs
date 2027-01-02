using System.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

// The line and character position members Windows Forms declares on TextBoxBase (#766).
public partial class TextBox {
  /// <summary>The inset of the first character from the box's top-left where the core measures the text itself.</summary>
  private const int _MeasuredInset = 1;

  /// <summary>What <see cref="PreferredHeight"/> adds to a line for the frame: Windows Forms' four border widths and three pixels.</summary>
  private const int _FrameHeight = 7;

  /// <summary>The number of characters in <see cref="Text"/>.</summary>
  public int TextLength => _text.Length;

  /// <summary>
  /// The height a single-line box needs for one line of its font and its frame, as Windows Forms computes it (the
  /// line height plus seven pixels unless <see cref="BorderStyle"/> is <see cref="BorderStyle.None"/>). Before
  /// realization the line height is estimated from the font size.
  /// </summary>
  public int PreferredHeight
    => this.LineHeight() + (this.BorderStyle == BorderStyle.None ? 0 : _FrameHeight);

  /// <summary>
  /// The line, from 0, the character at <paramref name="index"/> is on (an index outside the text counts as its
  /// nearest end). Where the platform wraps lines (Win32, the GTK multiline view) the lines are counted as displayed;
  /// otherwise, and before realization, the line breaks in <see cref="Text"/> are counted.
  /// </summary>
  public virtual int GetLineFromCharIndex(int index)
    => _peer?.GetLineFromCharIndex(Math.Clamp(index, 0, _text.Length)) ?? TextLines.LineOf(_text, index);

  /// <summary>The index of the first character of line <paramref name="lineNumber"/>, counted as
  /// <see cref="GetLineFromCharIndex"/> counts, or -1 when the text has fewer lines.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="lineNumber"/> is negative.</exception>
  public int GetFirstCharIndexFromLine(int lineNumber) {
    ArgumentOutOfRangeException.ThrowIfNegative(lineNumber);
    return _peer?.GetFirstCharIndexFromLine(lineNumber) ?? TextLines.FirstCharOf(_text, lineNumber);
  }

  /// <summary>The index of the first character of the line the caret (the start of the selection) is on.</summary>
  public int GetFirstCharIndexOfCurrentLine()
    => this.GetFirstCharIndexFromLine(this.GetLineFromCharIndex(this.SelectionStart)) is var start and >= 0 ? start : 0;

  /// <summary>
  /// Where the character at <paramref name="index"/> is drawn: the top-left of its cell, in pixels from the box's
  /// top-left; <see cref="Point.Empty"/> for an index outside the text (a <see cref="RichTextBox"/> also places the end
  /// of the text) and before realization. The platform's editor answers where it can; otherwise the core measures the
  /// text line by line, without wrapping.
  /// </summary>
  public virtual Point GetPositionFromCharIndex(int index) {
    if (index < 0 || index > _text.Length || index == _text.Length && !this.PlacesTextEnd || this.Backend is not { } backend)
      return Point.Empty;

    return _peer?.GetPositionFromCharIndex(index) ?? this.MeasuredPosition(backend, index);
  }

  /// <summary>
  /// The index of the character nearest <paramref name="pt"/> (pixels from the box's top-left), a point past the
  /// middle of a character counting as the next one; a <see cref="TextBox"/> answers at most its last character, a
  /// <see cref="RichTextBox"/> up to the end of the text. 0 before realization.
  /// </summary>
  public virtual int GetCharIndexFromPosition(Point pt) {
    if (this.Backend is not { } backend)
      return 0;

    var index = _peer?.GetCharIndexFromPosition(pt) ?? -1;
    if (index < 0)
      index = this.MeasuredIndex(backend, pt);

    return Math.Clamp(index, 0, this.PlacesTextEnd ? _text.Length : Math.Max(0, _text.Length - 1));
  }

  /// <summary>The character nearest <paramref name="pt"/> (see <see cref="GetCharIndexFromPosition"/>), or <c>'\0'</c> where there is none.</summary>
  public virtual char GetCharFromPosition(Point pt) {
    var index = this.GetCharIndexFromPosition(pt);
    return index >= 0 && index < _text.Length ? _text[index] : '\0';
  }

  /// <summary>Whether <paramref name="keyCode"/> moves the caret: the arrows, Home, End, Page Up and Page Down.</summary>
  protected bool ContainsNavigationKeyCode(Keys keyCode)
    => keyCode is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Left or Keys.Right;

  /// <summary>Whether the end of the text has a position of its own (a rich editor's caret can sit there).</summary>
  private protected virtual bool PlacesTextEnd => false;

  /// <summary>The height of a line of the box's font: measured by the backend, or estimated before realization.</summary>
  private int LineHeight()
    => this.Backend is { } backend ? backend.MeasureText("Ag", this.Font).Height : (int)Math.Ceiling(this.Font.SizeInPoints * 96 / 72 * 1.34);

  /// <summary>The position of a character measured from the text: its line's top, the width of the line before it.</summary>
  private Point MeasuredPosition(Backends.IPlatformBackend backend, int index) {
    var (start, length) = TextLines.LineAt(_text, index);
    var font = this.Font;
    var line = TextLines.LineOf(_text, index);
    var x = this.MeasuredLineLeft(backend, start, length) + MeasuredWidth(backend, _text.Substring(start, Math.Min(index, start + length) - start), font);
    return new(x, _MeasuredInset + line * backend.MeasureText("Ag", font).Height);
  }

  /// <summary>The index nearest a point measured from the text.</summary>
  private int MeasuredIndex(Backends.IPlatformBackend backend, Point pt) {
    var font = this.Font;
    var lineHeight = Math.Max(1, backend.MeasureText("Ag", font).Height);
    var line = Math.Clamp((pt.Y - _MeasuredInset) / lineHeight, 0, TextLines.Count(_text) - 1);
    if (pt.Y < _MeasuredInset)
      line = 0;

    var start = TextLines.FirstCharOf(_text, line);
    var (_, length) = TextLines.LineAt(_text, start);
    var left = this.MeasuredLineLeft(backend, start, length);
    var previous = 0;
    for (var column = 1; column <= length; ++column) {
      var width = MeasuredWidth(backend, _text.Substring(start, column), font);
      if (pt.X - left < (previous + width) / 2.0)
        return start + column - 1;

      previous = width;
    }

    return start + length;
  }

  /// <summary>Where a measured line starts horizontally: the inset, moved for a centred or right-aligned single line.</summary>
  private int MeasuredLineLeft(Backends.IPlatformBackend backend, int start, int length) {
    var column = ((_flags & _AlignMask) >> _AlignShift);
    if (column == 0 || this.Multiline)
      return _MeasuredInset;

    var free = this.Width - 2 * _MeasuredInset - MeasuredWidth(backend, _text.Substring(start, length), this.Font);
    return _MeasuredInset + Math.Max(0, column == 1 ? free / 2 : free);
  }

  private static int MeasuredWidth(Backends.IPlatformBackend backend, string text, Drawing.Font font)
    => text.Length == 0 ? 0 : backend.MeasureText(text, font).Width;
}
