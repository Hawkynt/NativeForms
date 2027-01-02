using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// View options: soft word wrap (rows that start inside a line), visible whitespace and line endings,
// indent guides, column rulers and zoom. With word wrap a row is a line and the column it starts at;
// without it a row starts at a line's beginning and, across folded sections, may run onto later lines.
public partial class CodeTextBox {
  private const int _MinZoom = 10, _MaxZoom = 500, _ZoomStep = 10;

  /// <summary>One visual row: the line and column it starts at (the column is 0 unless word wrap broke the line).</summary>
  private readonly record struct Row(int Line, int Col);

  /// <summary>A line's wrap points for one wrap width, kept per line string so an edited line recomputes
  /// and an unchanged one does not.</summary>
  private sealed class WrapEntry(int width, int[] breaks) {
    public int Width = width;
    public int[] Breaks = breaks;
  }

  private ConditionalWeakTable<string, WrapEntry>? _wraps;
  private int _topCol;                   // the column the top row starts at (word wrap only)
  private int[] _rulers = [];
  private string _lineEnding = "LF";     // the line-break style the text was set with
  private Font _metricsFont;              // the font CharWidth and LineHeight were measured in

  /// <summary>
  /// Wraps long lines onto further rows instead of clipping them: at <see cref="WordWrapColumn"/> or, when
  /// that is 0, at the viewport's width; after a space where possible. A wrapped row shows a hook in the
  /// gutter instead of a line number, and the arrow keys, Home and End move by row. Folded sections show
  /// expanded while wrapping is on. Defaults to <see langword="false"/>.
  /// </summary>
  public bool WordWrap {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _topCol = 0;
      _topLine = this.RowOf(Math.Clamp(_topLine, 0, _lines.Count - 1));
      this.EnsureCaretVisible();
      this.Invalidate();
    }
  }

  /// <summary>The column word wrap breaks at; 0 (the default) wraps at the viewport's width.</summary>
  public int WordWrapColumn {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Draws spaces as centred dots and tabs as arrows across their width. Defaults to <see langword="false"/>.</summary>
  public bool ShowWhitespace {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>Draws each line break as a small <c>CRLF</c>, <c>LF</c> or <c>CR</c> box — the style the text
  /// was set with (the editor keeps lines split, so one style holds for the document). Defaults to <see langword="false"/>.</summary>
  public bool ShowLineEndings {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>Draws a thin vertical guide at every indent level (each <see cref="TabWidth"/> columns) of a
  /// line's leading whitespace; a blank line continues the guides of the lines around it. Defaults to <see langword="false"/>.</summary>
  public bool IndentGuides {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>Columns at which a vertical ruler is drawn across the text, such as <c>[80, 120]</c>. Empty by default.</summary>
  public IReadOnlyList<int> ColumnRulers {
    get => _rulers;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _rulers = [.. value.Where(c => c > 0)];
      this.Invalidate();
    }
  }

  /// <summary>
  /// The text's zoom in percent (10–500, default 100): the editor's font, and with it the line height and
  /// character width, scale; the gutter follows. Ctrl+wheel and Ctrl+Plus/Minus step it by 10, Ctrl+0
  /// resets it. The caret stays on the same character.
  /// </summary>
  public int ZoomPercent {
    get => field;
    set {
      value = Math.Clamp(value, _MinZoom, _MaxZoom);
      if (field == value)
        return;

      field = value;
      this.ZoomChanged?.Invoke(this, EventArgs.Empty);
      this.EnsureCaretVisible();
      this.Invalidate();
    }
  } = 100;

  /// <summary>Raised when <see cref="ZoomPercent"/> changes.</summary>
  public event EventHandler? ZoomChanged;

  /// <summary>The font the text and the gutter are drawn in: <see cref="Control.Font"/> scaled by <see cref="ZoomPercent"/>.</summary>
  private Font TextFont {
    get {
      var font = this.Font;
      return this.ZoomPercent == 100 ? font : new Font(font.Family, font.SizeInPoints * this.ZoomPercent / 100f, font.Style);
    }
  }

  /// <summary>Drops the cached character width and line height when the text font changed.</summary>
  private void RefreshMetrics() {
    var font = this.TextFont;
    if (font == _metricsFont)
      return;

    _metricsFont = font;
    _charWidth = _lineHeight = null;
  }

  /// <summary>Remembers the line-break style of text about to be split into lines.</summary>
  private void DetectLineEnding(string? text) {
    var crlf = text?.IndexOf("\r\n", StringComparison.Ordinal) ?? -1;
    var cr = text?.IndexOf('\r') ?? -1;
    _lineEnding = crlf >= 0 && crlf == cr ? "CRLF" : cr >= 0 ? "CR" : "LF";
  }

  // --- Zoom input ------------------------------------------------------------------------------

  /// <summary>Ctrl+Plus/Minus step the zoom, Ctrl+0 resets it; <see langword="true"/> when the key was one of them.</summary>
  private bool HandleZoomKeys(KeyEventArgs e) {
    if (!e.Control || e.Alt || e.Shift && e.KeyCode is not (Keys.Oemplus or Keys.Add))
      return false;

    switch (e.KeyCode) {
      case Keys.Oemplus or Keys.Add: this.ZoomPercent += _ZoomStep; return true;
      case Keys.OemMinus or Keys.Subtract: this.ZoomPercent -= _ZoomStep; return true;
      case Keys.D0 or Keys.NumPad0: this.ZoomPercent = 100; return true;
      default: return false;
    }
  }

  // --- Word wrap -------------------------------------------------------------------------------

  /// <summary>The pixel width rows wrap at.</summary>
  private int WrapWidth {
    get {
      var charWidth = this.CharWidth;
      if (this.WordWrapColumn > 0)
        return this.WordWrapColumn * charWidth;

      return Math.Max(8 * charWidth, this.Width - this.TextLeft - this.MinimapWidth - charWidth);
    }
  }

  /// <summary>The columns where a line's wrapped rows start (after the first), ascending; empty without word wrap.</summary>
  private int[] WrapBreaks(int line) {
    if (!this.WordWrap)
      return [];

    var text = _lines[line];
    if (text.Length == 0)
      return [];

    var width = this.WrapWidth;
    var wraps = _wraps ??= new();
    if (wraps.TryGetValue(text, out var entry) && entry.Width == width)
      return entry.Breaks;

    var breaks = ComputeWrapBreaks(text, width);
    if (entry is null)
      wraps.AddOrUpdate(text, new WrapEntry(width, breaks));
    else {
      entry.Width = width;
      entry.Breaks = breaks;
    }

    return breaks;
  }

  /// <summary>Greedy breaks: each row takes as many columns as fit, then backs up to just after its last
  /// space (trailing spaces stay on the row); a row without a space breaks mid-word.</summary>
  private int[] ComputeWrapBreaks(string text, int width) {
    if (this.ColumnX(text, 0, text.Length, 0) <= width)
      return [];

    var breaks = new List<int>();
    var start = 0;
    while (start < text.Length) {
      if (this.ColumnX(text, start, text.Length, 0) <= width)
        break;

      // The most columns from start that fit (at least one).
      int lo = start + 1, hi = text.Length;
      while (lo < hi) {
        var mid = (lo + hi + 1) / 2;
        if (this.ColumnX(text, start, mid, 0) <= width)
          lo = mid;
        else
          hi = mid - 1;
      }

      var end = lo;
      if (end < text.Length && text[end] != ' ') {
        var space = text.LastIndexOf(' ', end - 1, end - start);
        if (space > start)
          end = space + 1;
      }

      while (end < text.Length && text[end] == ' ')
        ++end;

      if (end >= text.Length)
        break;

      breaks.Add(end);
      start = end;
    }

    return [.. breaks];
  }

  /// <summary>The column the row starting at <paramref name="row"/> ends at: the next wrap point, or the line's end.</summary>
  private int SegmentEnd(Row row) {
    foreach (var b in this.WrapBreaks(row.Line))
      if (b > row.Col)
        return b;

    return _lines[row.Line].Length;
  }

  /// <summary>Whether a row is its line's last (it ends at the line's end).</summary>
  private bool IsLastSegment(Row row) => this.SegmentEnd(row) >= _lines[row.Line].Length;

  // --- Rows ------------------------------------------------------------------------------------

  /// <summary>The top row; with word wrap snapped to a row start, since an edit may have moved the line's wrap points.</summary>
  private Row TopRow => this.WordWrap ? this.RowAt(_topLine, _topCol) : new(_topLine, 0);

  private void SetTop(Row row) {
    _topLine = row.Line;
    _topCol = row.Col;
  }

  /// <summary>The row a line/column position shows on.</summary>
  private Row RowAt(int line, int col) {
    if (!this.WordWrap)
      return new(this.RowOf(line), 0);

    var start = 0;
    foreach (var b in this.WrapBreaks(line))
      if (b <= col)
        start = b;
      else
        break;

    return new(line, start);
  }

  /// <summary>The row after <paramref name="row"/> (its line may be the line count).</summary>
  private Row NextRow(Row row) {
    if (!this.WordWrap)
      return new(this.NextRowLine(row.Line), 0);

    var end = this.SegmentEnd(row);
    return end < _lines[row.Line].Length ? new(row.Line, end) : new(row.Line + 1, 0);
  }

  /// <summary>The row before <paramref name="row"/>, or itself when it is the first.</summary>
  private Row PreviousRow(Row row) {
    if (row.Line == 0 && row.Col == 0)
      return row;

    if (!this.WordWrap)
      return new(this.RowOf(row.Line - 1), 0);

    if (row.Col > 0) {
      var start = 0;
      foreach (var b in this.WrapBreaks(row.Line))
        if (b < row.Col)
          start = b;

      return new(row.Line, start);
    }

    var breaks = this.WrapBreaks(row.Line - 1);
    return new(row.Line - 1, breaks.Length > 0 ? breaks[^1] : 0);
  }

  /// <summary>The row <paramref name="count"/> rows after (or, negative, before) <paramref name="row"/>, clamped to the first and last rows.</summary>
  private Row AdvanceRows(Row row, int count) {
    if (!this.WordWrap)
      return new(this.AdvanceRows(row.Line, count), 0);

    for (; count > 0; --count) {
      var next = this.NextRow(row);
      if (next.Line >= _lines.Count)
        break;

      row = next;
    }

    for (; count < 0 && (row.Line > 0 || row.Col > 0); ++count)
      row = this.PreviousRow(row);

    return row;
  }

  /// <summary>The rows from <paramref name="from"/> to <paramref name="to"/> (negative when it lies above), counting at most <paramref name="limit"/>.</summary>
  private int RowsBetween(Row from, Row to, int limit = int.MaxValue) {
    if (!this.WordWrap)
      return this.RowsBetween(from.Line, to.Line, limit);

    var count = 0;
    if (Before(from, to) || from == to) {
      for (var row = from; Before(row, to) && count < limit; row = this.NextRow(row))
        ++count;
    } else
      for (var row = from; Before(to, row) && count > -limit; row = this.PreviousRow(row))
        --count;

    return count;

    static bool Before(Row a, Row b) => a.Line < b.Line || (a.Line == b.Line && a.Col < b.Col);
  }

  /// <summary>The line just past the last line shown in <paramref name="rows"/> rows from <paramref name="top"/>.</summary>
  private int LastLineOfRows(Row top, int rows) {
    if (!this.WordWrap)
      return this.LastLineOfRows(top.Line, rows);

    var row = top;
    var last = top.Line;
    for (var r = 0; r < rows && row.Line < _lines.Count; ++r) {
      last = row.Line;
      row = this.NextRow(row);
    }

    return Math.Min(last + 1, _lines.Count);
  }

  /// <summary>The row under client y, or <see langword="null"/> below the last row.</summary>
  private Row? RowAtY(int y) {
    if (y < 0)
      return null;

    var row = this.TopRow;
    for (var r = y / this.LineHeight; r > 0; --r) {
      row = this.NextRow(row);
      if (row.Line >= _lines.Count)
        return null;
    }

    return row;
  }

  /// <summary>The line of the row under client y, or -1 below the last row.</summary>
  private int RowLineAt(int y) => this.RowAtY(y)?.Line ?? -1;

  /// <summary>The highest column a caret on a row may take: a wrapped row's last column is the next
  /// row's first, so a caret there would show on the next row.</summary>
  private int RowMaxCol(Row row) {
    var end = this.SegmentEnd(row);
    return end >= _lines[row.Line].Length ? end : Math.Max(row.Col, end - 1);
  }

  /// <summary>The position at client x on a row: the nearest character boundary (<paramref name="nearest"/>)
  /// or the cell containing x; a point on a folded section's placeholder yields the section.</summary>
  private bool PositionInRow(Row row, int x, bool nearest, out int line, out int col, out FoldingSection? placeholder) {
    if (!this.WordWrap)
      return this.PositionInRow(row.Line, x, nearest, out line, out col, out placeholder);

    placeholder = null;
    line = row.Line;
    var text = _lines[line];
    var left = this.TextLeft;
    var max = this.RowMaxCol(row);
    var prev = left;
    for (var i = row.Col + 1; i <= max; ++i) {
      var w = this.ColumnX(text, row.Col, i, left);
      if (w > x || (nearest && w >= x)) {
        if (!nearest) {
          col = i - 1;
          return x >= left;
        }

        col = x - prev < w - x ? i - 1 : i;
        return true;
      }

      prev = w;
    }

    col = max;
    return nearest;
  }

  /// <summary>The last position of a row.</summary>
  private (int Line, int Col) RowEnd(Row row) => this.WordWrap ? (row.Line, this.RowMaxCol(row)) : this.RowEnd(row.Line);

  // --- Painting --------------------------------------------------------------------------------

  /// <summary>Paints a wrapped row: the columns from its start to the next wrap point.</summary>
  private Row PaintWrappedRow(IGraphics g, ITheme theme, Row row, int y, int textLeft, int charWidth, int lineHeight, bool markers) {
    var line = row.Line;
    var from = row.Col;
    var to = this.SegmentEnd(row);
    var lineStart = markers || _asyncState is not null ? this.OffsetOf(line, 0) : 0;
    var last = to >= _lines[line].Length;
    if (markers)
      this.PaintMarkers(g, line, lineStart, from, to, textLeft, y, lineHeight, background: true);

    this.PaintSelection(g, theme, line, from, to, textLeft, y, charWidth, lineHeight, rowEnd: last);
    if (_caretState is not null)
      this.PaintSecondarySelections(g, theme, line, from, to, textLeft, y, charWidth, lineHeight, rowEnd: last);

    this.PaintBracketHighlight(g, theme, line, from, to, textLeft, y, lineHeight);
    if (_asyncState is null || !this.PaintSemanticLine(g, line, lineStart, from, to, textLeft, y, charWidth, lineHeight))
      this.PaintLine(g, line, from, to, textLeft, y, charWidth, lineHeight);

    if (markers)
      this.PaintMarkers(g, line, lineStart, from, to, textLeft, y, lineHeight, background: false);

    this.PaintViewAids(g, theme, line, from, to, textLeft, y, lineHeight, rowEnd: last);
    return last ? new(line + 1, 0) : new(line, to);
  }

  /// <summary>Whitespace marks, the line-ending box and indent guides over one piece of a row.</summary>
  private void PaintViewAids(IGraphics g, ITheme theme, int line, int from, int to, int x0, int y, int lineHeight, bool rowEnd) {
    var text = _lines[line];
    var faint = Blend(theme.DisabledText, this.BackColor, 0.6);
    if (this.IndentGuides && from == 0)
      this.PaintIndentGuides(g, faint, line, x0, y, lineHeight);

    if (this.ShowWhitespace)
      for (var i = from; i < to; ++i) {
        var c = text[i];
        if (c is not (' ' or '\t'))
          continue;

        var left = this.ColumnX(text, from, i, x0);
        var right = this.ColumnX(text, from, i + 1, x0);
        var mid = y + (lineHeight / 2);
        if (c == ' ') {
          var dot = Math.Max(1, lineHeight / 8);
          g.FillRectangle(faint, new Rectangle(((left + right) / 2) - (dot / 2), mid - (dot / 2), dot, dot));
          continue;
        }

        // A tab: an arrow across its width.
        var pad = Math.Max(1, (right - left) / 8);
        var head = Math.Max(2, lineHeight / 5);
        g.DrawLine(faint, left + pad, mid, right - pad, mid);
        g.DrawLine(faint, right - pad - head, mid - head, right - pad, mid);
        g.DrawLine(faint, right - pad - head, mid + head, right - pad, mid);
      }

    if (this.ShowLineEndings && rowEnd && to >= text.Length && line < _lines.Count - 1) {
      var x = this.ColumnX(text, from, text.Length, x0) + this.LogicalToDevice(2);
      var width = this.MeasureWidth(_lineEnding) + this.LogicalToDevice(4);
      var box = new Rectangle(x, y + 2, width, Math.Max(4, lineHeight - 4));
      g.DrawRectangle(faint, box);
      g.DrawText(_lineEnding, this.TextFont, faint, box, ContentAlignment.MiddleCenter);
    }
  }

  /// <summary>A guide at every indent level inside the line's leading whitespace (a blank line takes the
  /// deeper indent of the nearest non-blank lines above and below it).</summary>
  private void PaintIndentGuides(IGraphics g, Color color, int line, int x0, int y, int lineHeight) {
    var columns = this.IndentColumns(line);
    if (columns < 0) {
      int above = -1, below = -1;
      for (var l = line - 1; l >= 0 && l >= line - 200 && above < 0; --l)
        above = this.IndentColumns(l);
      for (var l = line + 1; l < _lines.Count && l <= line + 200 && below < 0; ++l)
        below = this.IndentColumns(l);

      columns = Math.Max(above, below);
    }

    var step = this.TabWidth;
    var charWidth = this.CharWidth;
    for (var c = step; c < columns; c += step)
      g.DrawLine(color, x0 + (c * charWidth), y, x0 + (c * charWidth), y + lineHeight - 1);
  }

  /// <summary>The visual columns of a line's leading whitespace (tabs to the next stop), or -1 for a blank line.</summary>
  private int IndentColumns(int line) {
    var text = _lines[line];
    var columns = 0;
    foreach (var c in text) {
      if (c == ' ')
        ++columns;
      else if (c == '\t')
        columns += this.TabWidth - (columns % this.TabWidth);
      else
        return columns;
    }

    return -1;
  }

  /// <summary>The column rulers, behind the text.</summary>
  private void PaintColumnRulers(IGraphics g, ITheme theme, int textLeft) {
    if (_rulers.Length == 0)
      return;

    var color = Blend(theme.Border, this.BackColor, 0.7);
    var right = this.Width - this.MinimapWidth;
    foreach (var column in _rulers) {
      var x = textLeft + (column * this.CharWidth);
      if (x < right)
        g.DrawLine(color, x, 0, x, this.Height);
    }
  }

  /// <summary>The gutter mark of a wrapped row: a small hook pointing into the text.</summary>
  private static void PaintWrapGlyph(IGraphics g, Color color, Rectangle cell) {
    var size = Math.Max(4, cell.Height / 3);
    var right = cell.Right - 2;
    var top = cell.Y + ((cell.Height - size) / 2);
    g.DrawLine(color, right - size, top, right - size, top + size);
    g.DrawLine(color, right - size, top + size, right, top + size);
    g.DrawLine(color, right - (size / 2), top + (size / 2), right, top + size);
  }
}
