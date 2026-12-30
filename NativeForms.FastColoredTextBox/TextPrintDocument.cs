namespace FastColoredTextBoxNS;

/// <summary>
/// Prints a range of an editor's text: its styles, wrapped at the page's margins, with the line numbers, the header and
/// the footer of the settings.
/// </summary>
internal sealed class TextPrintDocument : PrintDocument {
  /// <summary>One printed row: the chars [From, To) of a line; First is set on the row that starts the line.</summary>
  private readonly record struct Row(int Line, int From, int To, bool First);

  private readonly FastColoredTextBox tb;
  private readonly Range range;
  private readonly PrintDialogSettings settings;
  private readonly List<Row> rows = new List<Row>();
  private int rowsPerPage;
  private int page;
  private float charWidth;
  private int rowHeight;
  private int textIndent;

  public TextPrintDocument(FastColoredTextBox tb, Range range, PrintDialogSettings settings) {
    this.tb = tb;
    this.range = range.Clone();
    this.range.Normalize();
    this.settings = settings;
    DocumentName = string.IsNullOrEmpty(settings.Title) ? "Document" : settings.Title;
  }

  private int PageCount => Math.Max(1, (rows.Count + rowsPerPage - 1) / rowsPerPage);

  protected override void OnBeginPrint(PrintEventArgs e) {
    rows.Clear();
    page = 0;
    base.OnBeginPrint(e);
  }

  protected override void OnPrintPage(PrintPageEventArgs e) {
    if (page == 0)
      BuildRows(e);

    var last = Math.Min(rows.Count, (page + 1) * rowsPerPage);
    for (int i = page * rowsPerPage, y = e.MarginBounds.Top; i < last; i++, y += rowHeight)
      PrintRow(e.Graphics, rows[i], e.MarginBounds.Left, y);

    page++;
    PrintBand(e, settings.Header, Math.Max(0, e.MarginBounds.Top - 2 * rowHeight));
    PrintBand(e, settings.Footer, e.MarginBounds.Bottom + rowHeight);
    e.HasMorePages = page < PageCount;
    base.OnPrintPage(e);
  }

  /// <summary>Breaks the range into rows as wide as the margins allow; a row ends after its last blank when it has one.</summary>
  private void BuildRows(PrintPageEventArgs e) {
    const int sample = 64;
    var size = e.Graphics.MeasureText(new string('M', sample), tb.Font);
    charWidth = Math.Max(1f, (float)size.Width / sample);
    rowHeight = Math.Max(1, size.Height + tb.LineInterval);
    rowsPerPage = Math.Max(1, e.MarginBounds.Height / rowHeight);
    var digits = ((long)range.End.iLine + tb.LineNumberStartValue).ToString(CultureInfo.InvariantCulture).Length;
    textIndent = settings.IncludeLineNumbers ? (int)Math.Ceiling((digits + 2) * charWidth) : 0;
    var columns = Math.Max(1, (int)((e.MarginBounds.Width - textIndent) / charWidth));

    var column = range.ColumnSelectionMode;
    for (int iLine = range.Start.iLine; iLine <= range.End.iLine; iLine++) {
      var line = tb[iLine];
      var from = column || iLine == range.Start.iLine ? Math.Min(range.Start.iChar, column ? range.End.iChar : int.MaxValue) : 0;
      var to = column ? Math.Max(range.Start.iChar, range.End.iChar) : iLine == range.End.iLine ? range.End.iChar : line.Count;
      to = Math.Min(to, line.Count);
      from = Math.Min(from, to);
      var first = true;
      do {
        var end = Math.Min(to, from + columns);
        if (end < to)
          for (var i = end; i > from + columns / 2; i--)
            if (line[i - 1].c == ' ') {
              end = i;
              break;
            }

        rows.Add(new Row(iLine, from, end, first));
        first = false;
        from = end;
      } while (from < to);
    }
  }

  private void PrintRow(IGraphics g, Row row, int left, int y) {
    if (settings.IncludeLineNumbers && row.First)
      Text(g, LineNumber(row.Line), tb.Font, tb.LineNumberColor, left, y);

    var line = tb[row.Line];
    for (int from = row.From, to; from < row.To; from = to) {
      var style = line[from].style;
      for (to = from + 1; to < row.To && line[to].style == style; to++) { }

      PrintRun(g, line, style, from, to, left + textIndent + (from - row.From) * charWidth, y);
    }
  }

  private string LineNumber(int iLine) {
    var number = iLine + (int)tb.LineNumberStartValue;
    return tb.LineNumberFormatting?.FromLineNumberToString(number) ?? number.ToString(CultureInfo.InvariantCulture);
  }

  /// <summary>Draws the chars of one style index as the exportable styles in it say: the first text style gives the font and the colour.</summary>
  private void PrintRun(IGraphics g, Line line, StyleIndex index, int from, int to, float x, int y) {
    TextStyle textStyle = null;
    var box = new Rectangle((int)Math.Round(x), y, (int)Math.Ceiling((to - from) * charWidth), rowHeight);
    for (var i = 0; i < tb.Styles.Length; i++) {
      if (((int)index & (1 << i)) == 0 || tb.Styles[i] is not { IsExportable: true } style)
        continue;

      var isText = style is TextStyle;
      if (isText && textStyle != null)
        continue;

      textStyle ??= style as TextStyle;
      var back = isText ? textStyle.BackgroundBrush : (style as MarkerStyle)?.BackgroundBrush;
      if (back is SolidBrush { Color.A: > 0 } solid)
        g.FillRectangle(solid.Color, box);
    }

    textStyle ??= tb.DefaultStyle;
    var text = new StringBuilder(to - from);
    for (var i = from; i < to; i++)
      text.Append(line[i].c);

    var color = (textStyle.ForeBrush as SolidBrush)?.Color ?? tb.ForeColor;
    Text(g, text.ToString(), tb.GetStyledFont(textStyle.FontStyle), color, box.X, y);
  }

  private static void Text(IGraphics g, string text, Font font, Color color, int x, int y) {
    if (string.IsNullOrWhiteSpace(text) && (font.Style & (FontStyle.Underline | FontStyle.Strikeout)) == 0)
      return;
    var size = g.MeasureText(text, font);
    g.DrawText(text, font, color, new Rectangle(x, y, size.Width, size.Height), ContentAlignment.TopLeft);
  }

  /// <summary>Draws a header or footer: its codes replaced, and split at &amp;b into the left, the centre and the right part.</summary>
  private void PrintBand(PrintPageEventArgs e, string template, int y) {
    if (string.IsNullOrEmpty(template))
      return;

    var parts = Expand(template, settings.Title ?? "", page, PageCount, DateTime.Now);
    for (var i = 0; i < parts.Count; i++) {
      if (parts[i].Length == 0)
        continue;

      var size = e.Graphics.MeasureText(parts[i], tb.Font);
      var x = i == 0 ? e.MarginBounds.Left
        : i == parts.Count - 1 ? e.MarginBounds.Right - size.Width
        : e.MarginBounds.Left + (e.MarginBounds.Width - size.Width) / 2;
      Text(e.Graphics, parts[i], tb.Font, Color.Black, x, y);
    }
  }

  /// <summary>
  /// Replaces the codes of a header or footer: &amp;w title, &amp;d and &amp;D the short and the long date, &amp;t and &amp;T
  /// the time and the 24-hour time, &amp;p the page, &amp;P the number of pages, &amp;&amp; an ampersand. Each &amp;b starts a new part.
  /// </summary>
  internal static List<string> Expand(string template, string title, int page, int pages, DateTime now) {
    var parts = new List<string>();
    var text = new StringBuilder();
    for (var i = 0; i < template.Length; i++) {
      if (template[i] != '&' || i + 1 == template.Length) {
        text.Append(template[i]);
        continue;
      }

      switch (template[++i]) {
        case 'w': text.Append(title); break;
        case 'd': text.Append(now.ToShortDateString()); break;
        case 'D': text.Append(now.ToLongDateString()); break;
        case 't': text.Append(now.ToLongTimeString()); break;
        case 'T': text.Append(now.ToString("HH:mm:ss", CultureInfo.CurrentCulture)); break;
        case 'p': text.Append(page); break;
        case 'P': text.Append(pages); break;
        case '&': text.Append('&'); break;
        case 'b' when parts.Count < 2:
          parts.Add(text.ToString());
          text.Clear();
          break;
        case 'b': break;
        default: text.Append('&').Append(template[i]); break;
      }
    }

    parts.Add(text.ToString());
    return parts;
  }
}
