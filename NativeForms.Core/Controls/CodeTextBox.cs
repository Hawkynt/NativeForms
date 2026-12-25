using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A multiline plain-text code surface: a line-number gutter, a current-line highlight, tab/indent
/// handling, a pluggable delegate <see cref="Tokenizer"/> that colours keyword / string / comment /
/// number spans per line, and an optional <see cref="CompletionProvider"/> autocomplete drop-down. The
/// caret and selection are managed by the control (it owner-draws the text, so colouring stays
/// native-themed). The editing centrepiece an IDE builds on — richer than <see cref="RichTextBox"/>'s flat
/// RTF for source code.
/// </summary>
public partial class CodeTextBox : OwnerDrawnControl {
  private const int _GutterPad = 6;
  private const int _TextPad = 4;
  private const int _MaxCompletionRows = 8;     // rows visible at once; longer lists scroll
  private const int _MaxCompletionItems = 200;  // items a list holds

  // Completion popup geometry in 96-dpi logical pixels, scaled through LogicalToDevice where used.
  private const int _CompletionPad = 4;           // left/right inset of a row's content
  private const int _CompletionDetailGap = 16;    // between an item's text and its detail
  private const int _CompletionMinWidth = 120;
  private const int _CompletionMinWidthWithDocs = 240; // room for the documentation strip to wrap into
  private const int _CompletionMaxWidth = 480;
  private const int _CompletionMaxDocLines = 4;

  private readonly List<string> _lines = [""];
  private int _caretLine, _caretCol;
  private int _anchorLine, _anchorCol;   // selection origin; equals the caret when there is no selection
  private int _topLine;                  // first visible line
  private int? _charWidth, _lineHeight;

  // The autocomplete drop-down: a grabbing popup whose keys are routed back into the editor.
  // Each row carries what painting needs, measured and wrapped when the list is (re)built so a repaint
  // neither measures nor allocates.
  private readonly record struct CompletionRow(CodeCompletionItem Item, int TextWidth, int DetailWidth, List<string>? Documentation);
  private IPopupPeer? _completionPopup;
  private readonly List<CompletionRow> _completions = [];
  private int _completionHover = -1;
  private int _completionTop;   // the first visible row of a list longer than _MaxCompletionRows
  private bool _completionShown;
  private int _completionWordStart;
  private Size _completionSize;
  private bool _completionGlyphs;   // some row has a kind other than Text, or an image
  private int _completionDocLines;  // height of the documentation strip in lines; 0 = no strip

  // Undo/redo history, created on the first edit. A step is one Replace: the text it removed and
  // inserted at an offset, plus the selection before it so undo can put that back. A batch (a command
  // over several carets, ApplyEdits) is one step holding its parts in Group and the carets before it.
  private readonly record struct EditStep(int Offset, string Removed, string Inserted, int AnchorBefore, int CaretBefore, bool Typing, EditStep[]? Group = null, CaretSelection[]? CaretsBefore = null);
  private List<EditStep>? _undo, _redo;
  private bool _typingRun; // the last edit was a typed character and the caret has not moved since
  private Keys _chordKey;   // a Ctrl/Alt chord OnKeyDown handled, whose character OnKeyPress drops

  // The StatefulTokenizer state entering each line, valid for the prefix held; an edit truncates it
  // after the edited line, since a line's entry state depends only on the lines above it.
  private List<int>? _lineStates;

  /// <summary>The tab stop width in spaces. Tab inserts this many spaces. Defaults to 4.</summary>
  public int TabWidth {
    get => field;
    set => field = Math.Clamp(value, 1, 16);
  } = 4;

  /// <summary>
  /// Whether the user cannot change the text. Typing, deleting, Enter, Tab, cutting, pasting, undo and
  /// redo, replacing from the find bar, code actions and completion are refused; moving the caret,
  /// selecting, copying, finding, folding and zooming still work. Setting <see cref="Text"/> from code
  /// is not affected. Defaults to <see langword="false"/>.
  /// </summary>
  public bool ReadOnly {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value)
        this.HideCompletion();

      this.Invalidate();
    }
  }

  /// <summary>Whether the line-number gutter is drawn. Defaults to <see langword="true"/>.</summary>
  public bool ShowLineNumbers {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  } = true;

  /// <summary>Whether the caret's line is tinted. Defaults to <see langword="true"/>.</summary>
  public bool HighlightCurrentLine {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  } = true;

  /// <summary>Splits a line into coloured spans, or <see langword="null"/> for uncoloured text. Called
  /// per visible line each paint — keep it cheap.</summary>
  public Func<string, IReadOnlyList<CodeToken>>? Tokenizer {
    get => field;
    set { field = value; this.Invalidate(); }
  }

  /// <summary>
  /// A tokenizer that carries state across lines — inside a multi-line comment or string, say. It gets
  /// a line and the state entering it (0 for the first line) and returns the line's spans and the state
  /// entering the next line. The states are cached per line and recomputed from an edited line down, so
  /// a repaint tokenizes only the visible lines. Takes precedence over <see cref="Tokenizer"/>.
  /// </summary>
  public Func<string, int, (IReadOnlyList<CodeToken> Tokens, int EndState)>? StatefulTokenizer {
    get => field;
    set {
      field = value;
      _lineStates?.Clear();
      this.Invalidate();
    }
  }

  /// <summary>Produces completion candidates for the identifier prefix before the caret, or
  /// <see langword="null"/> for no autocomplete. Invoked on Ctrl+Space and as an identifier is typed;
  /// picking a candidate replaces the current word. Return an empty list to close the drop-down. Each
  /// string becomes a <see cref="CodeCompletionKind.Text"/> item; <see cref="RichCompletionProvider"/>
  /// takes precedence when both are set.</summary>
  public Func<string, IReadOnlyList<string>>? CompletionProvider { get; set; }

  /// <summary>Produces rich completion items (kind glyph, detail, documentation, insert text) for the
  /// identifier prefix before the caret, or <see langword="null"/> to fall back to
  /// <see cref="CompletionProvider"/>. Invoked like it; <see langword="null"/> entries are skipped.</summary>
  public Func<string, IReadOnlyList<CodeCompletionItem>>? RichCompletionProvider { get; set; }

  /// <summary>Whether the completion drop-down is open — for headless tests.</summary>
  internal bool CompletionShownForTest => _completionShown;

  /// <summary>The texts of the current completion candidates — for headless tests.</summary>
  internal IReadOnlyList<string> CompletionsForTest => _completions.ConvertAll(r => r.Item.Text);

  /// <summary>The current completion items — for headless tests.</summary>
  internal IReadOnlyList<CodeCompletionItem> CompletionItemsForTest => _completions.ConvertAll(r => r.Item);

  /// <summary>The selected completion row, -1 when none — for headless tests.</summary>
  internal int CompletionSelectionForTest => _completionHover;

  /// <summary>The first visible row of a scrolling completion list — for headless tests.</summary>
  internal int CompletionTopForTest => _completionTop;

  /// <summary>The whole document. Getting joins the lines with '\n'; setting splits on newlines and
  /// resets the caret to the start.</summary>
  public override string Text {
    get => string.Join('\n', _lines);
    set {
      var oldLength = this.TracksOffsets ? this.TextLength : 0;
      this.DetectLineEnding(value);
      _lines.Clear();
      foreach (var line in Normalize(value).Split('\n'))
        _lines.Add(line);

      if (_lines.Count == 0)
        _lines.Add(string.Empty);

      _caretLine = _caretCol = _anchorLine = _anchorCol = _topLine = _topCol = 0;
      this.DropSecondaryCarets();
      this.MinimapLinesChanged(0, _lines.Count - 1);
      this.UpdateMarkers(0, oldLength, this.TextLength);
      this.OnVersionChanged();
      this.ReloadFoldings();
      this.ClearUndo();
      _lineStates?.Clear();
      this.Invalidate();
      this.OnTextChanged(EventArgs.Empty);
    }
  }

  /// <summary>The document lines.</summary>
  public IReadOnlyList<string> Lines => _lines;

  /// <summary>The caret line index (zero-based).</summary>
  public int CaretLine => _caretLine;

  /// <summary>The caret column index (zero-based).</summary>
  public int CaretColumn => _caretCol;

  /// <summary>The character offset of the selection's lower end (the caret's offset when nothing is
  /// selected). Offsets count a line break as one character, matching <see cref="Text"/>. Setting it
  /// keeps <see cref="SelectionLength"/>, clamped to the document.</summary>
  public int SelectionStart {
    get {
      var (startLine, startCol, _, _) = this.OrderedSelection();
      return this.OffsetOf(startLine, startCol);
    }
    set => this.Select(value, this.SelectionLength);
  }

  /// <summary>The number of selected characters, a line break counting as one. Setting it keeps
  /// <see cref="SelectionStart"/>.</summary>
  public int SelectionLength {
    get {
      var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
      return this.OffsetOf(endLine, endCol) - this.OffsetOf(startLine, startCol);
    }
    set => this.Select(this.SelectionStart, value);
  }

  /// <summary>The selected text, lines joined with '\n'. Assigning replaces the selection (or inserts at
  /// the caret when nothing is selected), leaves the caret after the new text and raises
  /// <see cref="Control.TextChanged"/>.</summary>
  public string SelectedText {
    get {
      var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
      return this.GetRange(startLine, startCol, endLine, endCol);
    }
    set {
      this.DropSecondaryCarets();
      this.ReplaceSelection(Normalize(value));
    }
  }

  /// <summary>Selects <paramref name="length"/> characters from offset <paramref name="start"/>; both
  /// are clamped to the document. The caret moves to the selection's end. Does not scroll — call
  /// <see cref="ScrollToCaret"/> for that.</summary>
  public void Select(int start, int length) {
    _typingRun = false;
    this.DropSecondaryCarets();
    var total = this.TextLength;
    start = Math.Clamp(start, 0, total);
    var end = start + Math.Clamp(length, 0, total - start);
    (_anchorLine, _anchorCol) = this.PositionOf(start);
    (_caretLine, _caretCol) = this.PositionOf(end);
    this.Invalidate();
  }

  /// <summary>Selects the whole document.</summary>
  public void SelectAll() {
    _typingRun = false;
    this.DropSecondaryCarets();
    _anchorLine = _anchorCol = 0;
    _caretLine = _lines.Count - 1;
    _caretCol = _lines[_caretLine].Length;
    this.Invalidate();
  }

  /// <summary>Scrolls the view so the caret's line is visible.</summary>
  public void ScrollToCaret() {
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>The offset of the first character on <paramref name="lineNumber"/>, or -1 when the line
  /// does not exist.</summary>
  public int GetFirstCharIndexFromLine(int lineNumber)
      => lineNumber < 0 || lineNumber >= _lines.Count ? -1 : this.OffsetOf(lineNumber, 0);

  /// <summary>The zero-based line holding the character at <paramref name="index"/>, clamped to the document.</summary>
  public int GetLineFromCharIndex(int index) => this.PositionOf(index).Line;

  /// <summary>The client-coordinate top-left of the character cell at <paramref name="index"/> (clamped
  /// to the document), following the gutter and the vertical scroll; a line above the view yields a
  /// negative Y. Pass it to <see cref="Control.PointToScreen"/> to place a popup.</summary>
  public Point GetPositionFromCharIndex(int index) {
    var (line, col) = this.PositionOf(index);
    return this.PixelOf(line, col);
  }

  /// <summary>The caret as a one-pixel-wide, line-high rectangle in client coordinates — its
  /// <see cref="Rectangle.Bottom"/> is where a completion or parameter-info popup goes.</summary>
  public Rectangle CaretBounds => new(this.PixelOf(_caretLine, _caretCol), new Size(1, this.LineHeight));

  /// <summary>Copies the selection to the clipboard; does nothing when nothing is selected. With
  /// several carets, their selections are copied one per line.</summary>
  public void Copy() {
    if (this.MultiCaret)
      this.Backend?.SetClipboardText(this.SelectedTextOfCarets());
    else if (this.HasSelection)
      this.Backend?.SetClipboardText(this.SelectedText);
  }

  /// <summary>Moves the selection to the clipboard; does nothing when nothing is selected. With several
  /// carets, their selections are cut one per line.</summary>
  public void Cut() {
    if (this.ReadOnly)
      return;

    if (this.MultiCaret && this.Backend is { } multi) {
      multi.SetClipboardText(this.SelectedTextOfCarets());
      this.EditCarets(static c => new CaretEdit(c.Start, c.End, string.Empty, 0));
      return;
    }

    if (!this.HasSelection || this.Backend is not { } backend)
      return;

    backend.SetClipboardText(this.SelectedText);
    this.ReplaceSelection(string.Empty);
  }

  /// <summary>Replaces the selection with the clipboard text (line breaks normalized to '\n'); does
  /// nothing when the clipboard holds no text. With several carets, a text of as many lines as there are
  /// carets gives each caret its own line; any other text is pasted at every caret.</summary>
  public void Paste() {
    if (this.ReadOnly)
      return;

    if (this.Backend?.GetClipboardText() is not { Length: > 0 } text)
      return;

    if (this.MultiCaret)
      this.PasteAtCarets(Normalize(text));
    else
      this.ReplaceSelection(Normalize(text));
  }

  /// <summary>Replaces the selection with <paramref name="text"/> (line breaks normalized to '\n') as one undoable
  /// edit — <see cref="Paste()"/> without the clipboard. It is the program's own write, so it works in a
  /// <see cref="ReadOnly"/> editor too, as WinForms' <c>Paste(string)</c> does; null or empty deletes the
  /// selection. With several carets, the text goes in at each of them.</summary>
  public void Paste(string? text) {
    text = Normalize(text ?? string.Empty);
    if (this.MultiCaret)
      this.PasteAtCarets(text);
    else
      this.ReplaceSelection(text);
  }

  /// <summary>Collapses the selection to a caret at its start, leaving the text alone — what
  /// <c>SelectionLength = 0</c> does.</summary>
  public void DeselectAll() => this.SelectionLength = 0;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <summary>Tab indents and Enter inserts a line, so both are claimed from the form's dialog-key
  /// routing (Tab navigation, AcceptButton) and delivered to the editor instead; so is Escape while
  /// there are several carets (to collapse them) or the find bar is open (to close it).</summary>
  protected override bool IsInputKey(Keys keyData)
      => (keyData & Keys.KeyCode) is Keys.Tab or Keys.Enter
          || ((keyData & Keys.KeyCode) == Keys.Escape && (this.MultiCaret || this.FindBarVisible || this.SignatureHelpVisible || this.LinkedEditActive))
          || base.IsInputKey(keyData);

  private bool HasSelection => _anchorLine != _caretLine || _anchorCol != _caretCol;

  /// <summary>The width of a character in the text font: measured by the backend, or by the graphics an
  /// unrealized editor last painted on (<see cref="MeasureMetricsWith"/>); an uncached estimate before either.</summary>
  private int CharWidth {
    get {
      this.RefreshMetrics();
      if (_charWidth is { } width)
        return width;

      return this.Backend is { } backend ? (_charWidth = Math.Max(1, backend.MeasureText("0", _metricsFont).Width)).Value : 7;
    }
  }

  /// <summary>The height of a row in the text font, measured like <see cref="CharWidth"/>.</summary>
  private int LineHeight {
    get {
      this.RefreshMetrics();
      if (_lineHeight is { } height)
        return height;

      return this.Backend is { } backend ? (_lineHeight = Math.Max(1, backend.MeasureText("Ag", _metricsFont).Height)).Value : 16;
    }
  }

  /// <summary>
  /// Without a backend — an unrealized editor drawn off-screen, as the designer renders a form — measures
  /// the text font with the graphics it paints on, so rows and wraps follow the font instead of the fixed
  /// estimates. Wraps measured with the estimates are dropped.
  /// </summary>
  private void MeasureMetricsWith(IGraphics g) {
    this.RefreshMetrics();
    if (this.Backend is not null || (_charWidth is not null && _lineHeight is not null))
      return;

    _charWidth = Math.Max(1, g.MeasureText("0", _metricsFont).Width);
    _lineHeight = Math.Max(1, g.MeasureText("Ag", _metricsFont).Height);
    _wraps = null;
  }

  /// <summary>The pixel width of a text run in the current font — measured, not a monospace estimate, so
  /// the caret and coloured spans line up under a proportional font too.</summary>
  private int MeasureWidth(string text)
      => text.Length == 0 ? 0 : this.Backend?.MeasureText(text, this.TextFont).Width ?? (text.Length * this.CharWidth);
  private int VisibleLines => Math.Max(1, this.Height / this.LineHeight);
  private int LineNumbersWidth => this.ShowLineNumbers ? (Math.Max(2, _lines.Count.ToString().Length) * this.CharWidth) + (2 * _GutterPad) : 0;
  private int GutterWidth => this.MarkerMarginWidth + this.LineNumbersWidth + this.FoldMarginWidth;
  private int TextLeft => this.GutterWidth + _TextPad;

  private Color ColorFor(CodeTokenKind kind) => kind switch {
    CodeTokenKind.Keyword => Color.FromArgb(0xFF, 0x00, 0x00, 0xFF),
    CodeTokenKind.String => Color.FromArgb(0xFF, 0xA3, 0x15, 0x15),
    CodeTokenKind.Comment => Color.FromArgb(0xFF, 0x00, 0x80, 0x00),
    CodeTokenKind.Number => Color.FromArgb(0xFF, 0x09, 0x86, 0x58),
    CodeTokenKind.Type => Color.FromArgb(0xFF, 0x26, 0x7F, 0x99),
    _ => this.ForeColor,
  };

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() {
    base.OnBoundsChanged();
    this.Invalidate();
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    this.TrackCodeActionSpan();
    var g = e.Graphics;
    this.MeasureMetricsWith(g);
    var theme = this.Theme;
    var lineHeight = this.LineHeight;
    var charWidth = this.CharWidth;
    var textLeft = this.TextLeft;
    var gutterWidth = this.GutterWidth;
    var rows = this.VisibleLines + 1;

    g.FillRectangle(this.BackColor, new Rectangle(0, 0, this.Width, this.Height));

    // The rows on screen: each starts at a visible line and, across folded sections, may end on a later one.
    var top = this.TopRow;
    var last = this.LastLineOfRows(top, rows);
    var markers = _markerState is not null;
    this.CollectVisibleMarkers(_topLine, last);
    if (this.SemanticRangesSource is not null)
      this.EnsureSemanticCoverage(this.OffsetOf(_topLine, 0), this.OffsetOf(last - 1, _lines[last - 1].Length));

    this.PaintColumnRulers(g, theme, textLeft);
    var caretRow = this.RowAt(_caretLine, _caretCol);
    var row = top;
    for (var r = 0; r < rows && row.Line < _lines.Count; ++r) {
      var y = r * lineHeight;
      if (this.HighlightCurrentLine && this.Focused && (this.WordWrap ? row.Line == _caretLine : row == caretRow))
        g.FillRectangle(Blend(theme.Accent, this.BackColor, 0.08), new Rectangle(textLeft - _TextPad, y, this.Width - textLeft, lineHeight));

      row = this.PaintRow(g, theme, row, y, textLeft, charWidth, lineHeight, markers);
    }

    this.PaintLinkedRanges(g, theme, lineHeight);

    // The gutter is drawn last so it overlays the current-line tint and never scrolls text under it.
    if (gutterWidth > 0) {
      var marginWidth = this.MarkerMarginWidth;
      var numbersWidth = this.LineNumbersWidth;
      g.FillRectangle(theme.HeaderBackground, new Rectangle(0, 0, gutterWidth, this.Height));
      g.DrawLine(theme.Border, gutterWidth, 0, gutterWidth, this.Height);
      row = top;
      var textFont = this.TextFont;
      for (var r = 0; r < rows && row.Line < _lines.Count; ++r) {
        var y = r * lineHeight;
        var line = row.Line;
        if (row.Col > 0) {
          // A wrapped row: a hook instead of the number, nothing else.
          PaintWrapGlyph(g, theme.DisabledText, new Rectangle(marginWidth, y, Math.Max(lineHeight, numbersWidth) - _GutterPad, lineHeight));
          row = this.NextRow(row);
          continue;
        }

        var lineStart = marginWidth > 0 || _foldState is not null ? this.OffsetOf(line, 0) : 0;
        if (marginWidth > 0) {
          this.PaintGutterMarkers(g, line, lineStart, y, marginWidth, lineHeight);
          this.PaintLightbulb(g, line, y, marginWidth, lineHeight);
        }

        if (this.ShowLineNumbers) {
          var color = line == caretRow.Line ? theme.ControlText : theme.DisabledText;
          g.DrawText((line + 1).ToString(), textFont, color, new Rectangle(marginWidth, y, numbersWidth - _GutterPad, lineHeight), ContentAlignment.MiddleRight);
        }

        if (this.ShowFolding && !this.WordWrap)
          this.PaintFoldGlyph(g, theme, line, lineStart, y, marginWidth + numbersWidth, lineHeight);

        row = this.NextRow(row);
      }

      if (this.ShowFolding)
        this.PaintFoldScope(g, theme, marginWidth + numbersWidth, lineHeight);
    }

    if (this.Focused && !this.HasSelection)
      this.PaintCaret(g, theme, lineHeight);

    if (this.Focused && _caretState is not null)
      this.PaintSecondaryCarets(g, theme, lineHeight);

    this.PaintMinimap(g, theme);
    this.PaintFindBar(g, theme);

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));
  }

  /// <summary>Paints <paramref name="row"/>: each text piece's background markers, selection, text, line
  /// markers and view aids, and a boxed placeholder for each folded section in it (a wrapped row is one
  /// piece of its line). Returns the row after it.</summary>
  private Row PaintRow(IGraphics g, ITheme theme, Row row, int y, int textLeft, int charWidth, int lineHeight, bool markers) {
    if (this.WordWrap)
      return this.PaintWrappedRow(g, theme, row, y, textLeft, charWidth, lineHeight, markers);

    var line = row.Line;
    var col = 0;
    var x = textLeft;
    while (true) {
      var text = _lines[line];
      var lineStart = markers || _asyncState is not null || _foldState is not null ? this.OffsetOf(line, 0) : 0;
      var fold = this.FoldedSectionOnLine(lineStart + col, lineStart + text.Length);
      var to = fold is null ? text.Length : fold.StartOffset - lineStart;
      if (markers)
        this.PaintMarkers(g, line, lineStart, col, to, x, y, lineHeight, background: true);

      this.PaintSelection(g, theme, line, col, to, x, y, charWidth, lineHeight, rowEnd: fold is null);
      if (_caretState is not null)
        this.PaintSecondarySelections(g, theme, line, col, to, x, y, charWidth, lineHeight, rowEnd: fold is null);

      this.PaintBracketHighlight(g, theme, line, col, to, x, y, lineHeight);

      if (_asyncState is null || !this.PaintSemanticLine(g, line, lineStart, col, to, x, y, charWidth, lineHeight))
        this.PaintLine(g, line, col, to, x, y, charWidth, lineHeight);

      if (markers)
        this.PaintMarkers(g, line, lineStart, col, to, x, y, lineHeight, background: false);

      this.PaintViewAids(g, theme, line, col, to, x, y, lineHeight, rowEnd: fold is null);
      if (fold is null)
        return new(line + 1, 0);

      x = this.ColumnX(text, col, to, x);
      x += this.PaintFoldPlaceholder(g, theme, fold, x, y, lineHeight);
      (line, col) = this.PositionOf(fold.EndOffset);
    }
  }

  /// <summary>The spans of one line: from <see cref="StatefulTokenizer"/> fed the cached state entering
  /// the line (filling the cache up to it first), else from <see cref="Tokenizer"/>.</summary>
  private IReadOnlyList<CodeToken>? TokensFor(int lineIndex) {
    if (this.StatefulTokenizer is not { } tokenizer)
      return this.Tokenizer?.Invoke(_lines[lineIndex]);

    var states = _lineStates ??= [];
    if (states.Count == 0)
      states.Add(0);

    while (states.Count <= lineIndex) {
      var known = states.Count - 1;
      states.Add(tokenizer(_lines[known], states[known]).EndState);
    }

    var (tokens, endState) = tokenizer(_lines[lineIndex], states[lineIndex]);
    if (states.Count == lineIndex + 1)
      states.Add(endState);

    return tokens;
  }

  /// <summary>The x of column <paramref name="col"/> in a piece of a line that starts at column
  /// <paramref name="from"/> drawn from <paramref name="x0"/>.</summary>
  /// <remarks>A tab advances to the next multiple of <see cref="TabWidth"/> character widths from <paramref name="x0"/>.</remarks>
  private int ColumnX(string text, int from, int col, int x0) {
    if (col <= from)
      return x0;

    var tab = text.IndexOf('\t', from, col - from);
    if (tab < 0)
      return x0 + this.MeasureWidth(text[from..col]);

    var stop = Math.Max(1, this.TabWidth * this.CharWidth);
    var x = x0;
    var i = from;
    while (true) {
      var end = tab < 0 ? col : tab;
      if (end > i)
        x += this.MeasureWidth(text[i..end]);

      if (tab < 0)
        return x;

      x = x0 + ((((x - x0) / stop) + 1) * stop);
      i = tab + 1;
      tab = i < col ? text.IndexOf('\t', i, col - i) : -1;
      if (i >= col)
        return x;
    }
  }

  /// <summary>Draws the columns [<paramref name="from"/>, <paramref name="to"/>) of a line from <paramref name="x0"/>.</summary>
  private void PaintLine(IGraphics g, int lineIndex, int from, int to, int x0, int y, int charWidth, int lineHeight) {
    var text = _lines[lineIndex];
    if (to <= from)
      return;

    var tokens = this.TokensFor(lineIndex);
    if (tokens is null || tokens.Count == 0) {
      if (from == 0 && to == text.Length && !text.Contains('\t'))
        g.DrawText(text, this.TextFont, this.ForeColor, new Rectangle(x0, y, this.Width - x0, lineHeight), ContentAlignment.MiddleLeft);
      else
        this.DrawSpan(g, text, from, to - from, this.ForeColor, x0, from, y, charWidth, lineHeight);

      return;
    }

    // Draw each token span at its column; gaps between spans fall back to the foreground colour.
    var col = from;
    foreach (var token in tokens) {
      var start = Math.Clamp(token.Start, 0, text.Length);
      var end = start + Math.Clamp(token.Length, 0, text.Length - start);
      if (end <= from)
        continue;

      if (start >= to)
        break;

      start = Math.Max(start, from);
      end = Math.Min(end, to);
      if (start > col)
        this.DrawSpan(g, text, col, start - col, this.ForeColor, x0, from, y, charWidth, lineHeight);

      this.DrawSpan(g, text, start, end - start, token.Color.IsEmpty ? this.ColorFor(token.Kind) : token.Color, x0, from, y, charWidth, lineHeight);
      col = Math.Max(col, end);
    }

    if (col < to)
      this.DrawSpan(g, text, col, to - col, this.ForeColor, x0, from, y, charWidth, lineHeight);
  }

  private void DrawSpan(IGraphics g, string text, int start, int length, Color color, int x0, int from, int y, int charWidth, int lineHeight) {
    if (length <= 0)
      return;

    var font = this.TextFont;
    var end = start + length;
    while (start < end) {
      // Tabs are not drawn: the text after one starts at the tab stop.
      var tab = text.IndexOf('\t', start, end - start);
      var stop = tab < 0 ? end : tab;
      if (stop > start) {
        var slice = text.Substring(start, stop - start);
        var x = this.ColumnX(text, from, start, x0);
        g.DrawText(slice, font, color, new Rectangle(x, y, this.MeasureWidth(slice) + charWidth, lineHeight), ContentAlignment.MiddleLeft);
      }

      start = stop + 1;
    }
  }

  /// <summary>Fills the selected part of the columns [<paramref name="from"/>, <paramref name="to"/>) of a
  /// line; at the end of a row a selected line break shows as a trailing sliver.</summary>
  private void PaintSelection(IGraphics g, ITheme theme, int lineIndex, int from, int to, int x0, int y, int charWidth, int lineHeight, bool rowEnd) {
    if (!this.HasSelection)
      return;

    var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
    if (lineIndex < startLine || lineIndex > endLine)
      return;

    var line = _lines[lineIndex];
    var selFrom = Math.Max(from, lineIndex == startLine ? startCol : 0);
    var selTo = Math.Min(to, lineIndex == endLine ? endCol : line.Length);
    var newline = rowEnd && lineIndex != endLine;
    if (selTo < selFrom)
      return;

    var x = this.ColumnX(line, from, selFrom, x0);
    var width = this.ColumnX(line, from, selTo, x0) - x;
    if (newline)
      width += charWidth; // a trailing sliver hints the wrapped newline is part of the selection
    g.FillRectangle(theme.SelectionBackground, new Rectangle(x, y, Math.Max(charWidth / 2, width), lineHeight));
  }

  private void PaintCaret(IGraphics g, ITheme theme, int lineHeight) {
    var caret = this.PixelOf(_caretLine, _caretCol);
    if (caret.Y < 0 || caret.Y >= this.Height)
      return;

    var x = caret.X + this.PrimaryVirtualX;
    g.DrawLine(theme.ControlText, x, caret.Y + 1, x, caret.Y + lineHeight - 1);
  }

  // --- Selection helpers -----------------------------------------------------------------------

  private (int StartLine, int StartCol, int EndLine, int EndCol) OrderedSelection() {
    if (_anchorLine < _caretLine || (_anchorLine == _caretLine && _anchorCol <= _caretCol))
      return (_anchorLine, _anchorCol, _caretLine, _caretCol);

    return (_caretLine, _caretCol, _anchorLine, _anchorCol);
  }

  private void ClearSelection() => (_anchorLine, _anchorCol) = (_caretLine, _caretCol);

  private static string Normalize(string? text) => (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');

  /// <summary>The document length in characters, a line break counting as one.</summary>
  private int TextLength {
    get {
      var total = _lines.Count - 1;
      foreach (var line in _lines)
        total += line.Length;

      return total;
    }
  }

  /// <summary>The document offset of a line/column position.</summary>
  private int OffsetOf(int line, int col) {
    var offset = col;
    for (var i = 0; i < line; ++i)
      offset += _lines[i].Length + 1;

    return offset;
  }

  /// <summary>The line/column position of a document offset, clamped to the document.</summary>
  private (int Line, int Col) PositionOf(int offset) {
    offset = Math.Max(0, offset);
    for (var i = 0; i < _lines.Count; ++i) {
      if (offset <= _lines[i].Length)
        return (i, offset);

      offset -= _lines[i].Length + 1;
    }

    var last = _lines.Count - 1;
    return (last, _lines[last].Length);
  }

  /// <summary>The text between two ordered positions, lines joined with '\n'.</summary>
  private string GetRange(int startLine, int startCol, int endLine, int endCol) {
    if (startLine == endLine)
      return _lines[startLine][startCol..endCol];

    var builder = new System.Text.StringBuilder(_lines[startLine], startCol, _lines[startLine].Length - startCol, 64);
    for (var i = startLine + 1; i < endLine; ++i)
      builder.Append('\n').Append(_lines[i]);

    return builder.Append('\n').Append(_lines[endLine], 0, endCol).ToString();
  }

  /// <summary>Replaces the selection, or inserts at the caret when nothing is selected.</summary>
  private void ReplaceSelection(string text, bool typing = false) {
    var (startLine, startCol, endLine, endCol) = this.OrderedSelection();
    this.Replace(startLine, startCol, endLine, endCol, text, typing);
  }

  /// <summary>Pushes an edit onto the undo history, discarding the redo branch. A typed character
  /// directly after the previous typed run extends that step, so a word undoes at once.</summary>
  private void Record(int offset, string removed, string inserted, bool typing) {
    if (_batch is { } batch) {
      batch.Add(new(offset, removed, inserted, 0, 0, false));
      return;
    }

    _redo?.Clear();
    var undo = _undo ??= [];
    if (typing && _typingRun && removed.Length == 0 && undo.Count > 0
        && undo[^1] is { Typing: true } last && last.Offset + last.Inserted.Length == offset) {
      undo[^1] = last with { Inserted = last.Inserted + inserted };
      return;
    }

    undo.Add(new(offset, removed, inserted, this.OffsetOf(_anchorLine, _anchorCol), this.OffsetOf(_caretLine, _caretCol), typing));
  }

  /// <summary>Whether there is an edit to undo.</summary>
  public bool CanUndo => _undo is { Count: > 0 };

  /// <summary>Whether there is an undone edit to redo.</summary>
  public bool CanRedo => _redo is { Count: > 0 };

  /// <summary>Reverts the last edit and restores the selection it replaced. Consecutive typing is one
  /// step. No-op when there is nothing to undo.</summary>
  public void Undo() {
    if (this.ReadOnly)
      return;

    if (_undo is not { Count: > 0 } undo)
      return;

    var step = undo[^1];
    undo.RemoveAt(undo.Count - 1);
    (_redo ??= []).Add(step);
    this.DropSecondaryCarets();
    if (step.Group is { } group) {
      this.ApplyGroup(group, undo: true);
      this.SetCarets(step.CaretsBefore!);
      this.ScrollToCaret();
      return;
    }

    var (startLine, startCol) = this.PositionOf(step.Offset);
    var (endLine, endCol) = this.PositionOf(step.Offset + step.Inserted.Length);
    this.Replace(startLine, startCol, endLine, endCol, step.Removed, record: false);
    (_anchorLine, _anchorCol) = this.PositionOf(step.AnchorBefore);
    (_caretLine, _caretCol) = this.PositionOf(step.CaretBefore);
    this.ScrollToCaret();
  }

  /// <summary>Re-applies the last undone edit, leaving the caret after it. No-op when there is nothing to redo.</summary>
  public void Redo() {
    if (this.ReadOnly)
      return;

    if (_redo is not { Count: > 0 } redo)
      return;

    var step = redo[^1];
    redo.RemoveAt(redo.Count - 1);
    _undo!.Add(step);
    this.DropSecondaryCarets();
    if (step.Group is { } group) {
      this.ApplyGroup(group, undo: false);
      this.ScrollToCaret();
      return;
    }

    var (startLine, startCol) = this.PositionOf(step.Offset);
    var (endLine, endCol) = this.PositionOf(step.Offset + step.Removed.Length);
    this.Replace(startLine, startCol, endLine, endCol, step.Inserted, record: false);
  }

  /// <summary>Forgets the undo and redo history.</summary>
  public void ClearUndo() {
    _undo?.Clear();
    _redo?.Clear();
    _typingRun = false;
  }

  /// <summary>
  /// The single edit primitive every change goes through: replaces the text between two ordered
  /// positions with <paramref name="text"/> (which may span lines), leaves the caret collapsed after the
  /// new text, scrolls it into view, repaints and raises <see cref="Control.TextChanged"/>.
  /// </summary>
  private void Replace(int startLine, int startCol, int endLine, int endCol, string text, bool typing = false, bool record = true) {
    var tracks = this.TracksOffsets;
    var offset = record || tracks ? this.OffsetOf(startLine, startCol) : 0;
    var removedLength = tracks ? this.OffsetOf(endLine, endCol) - offset : 0;
    if (record)
      this.Record(offset, this.GetRange(startLine, startCol, endLine, endCol), text, typing);

    if (_lineStates is { } states && states.Count > startLine + 1)
      states.RemoveRange(startLine + 1, states.Count - startLine - 1);

    var head = _lines[startLine][..startCol];
    var tail = _lines[endLine][endCol..];
    _lines.RemoveRange(startLine, endLine - startLine + 1);

    var line = startLine;
    var prefix = head;
    var segmentStart = 0;
    for (var i = text.IndexOf('\n'); i >= 0; i = text.IndexOf('\n', segmentStart)) {
      _lines.Insert(line++, prefix + text[segmentStart..i]);
      prefix = string.Empty;
      segmentStart = i + 1;
    }

    var lastSegment = prefix + text[segmentStart..];
    _lines.Insert(line, lastSegment + tail);
    this.MinimapLinesChanged(startLine, line);
    this.UpdateMarkers(offset, removedLength, text.Length);
    this.UpdateFoldingsForEdit(offset, removedLength, text.Length);
    this.OnVersionChanged();
    _caretLine = _anchorLine = line;
    _caretCol = _anchorCol = lastSegment.Length;
    _typingRun = typing;
    this.EnsureCaretVisible();
    this.Invalidate();
    if (_batchDepth > 0)
      _batchChanged = true;
    else
      this.OnTextChanged(EventArgs.Empty);
  }

  // --- Input -----------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (this.HandleFindBarPress(e) || this.HandleMinimapPress(e))
      return;

    this.Focus();
    this.EndHover(left: false);
    if (this.HandleLightbulbPress(e) || this.HandleMarginPress(e) || this.HandleFoldMarginPress(e) || this.HandleCaretMouseDown(e) || e.Button != MouseButtons.Left)
      return;

    if (this.CaretFromPoint(e.X, e.Y, out _caretLine, out _caretCol) is { } placeholder)
      placeholder.IsFolded = false; // a click on a placeholder unfolds it

    _typingRun = false;
    this.ClearSelection();
    this.Invalidate();
    this.UpdateSignatureHelp();
    this.CheckLinkedCaret();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (this.HandleMinimapDrag(e) || this.HandleCaretMouseMove(e))
      return;

    if ((e.Button & MouseButtons.Left) == 0) {
      this.TrackHover(e.Location);
      this.TrackFoldHover(e.Location);
      return;
    }

    this.CaretFromPoint(e.X, e.Y, out _caretLine, out _caretCol);
    this.Invalidate();
  }

  /// <summary>Moves a line/column to the character boundary nearest a client point, on the row under it
  /// (clamped to the first and last rows); returns the folded section when the point is on its placeholder.</summary>
  private FoldingSection? CaretFromPoint(int x, int y, out int line, out int col) {
    var row = this.AdvanceRows(this.TopRow, (int)Math.Floor(y / (double)this.LineHeight));
    this.PositionInRow(row, x, nearest: true, out line, out col, out var placeholder);
    return placeholder;
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    this.EndHover(left: false);
    if ((e.Modifiers & KeyModifiers.Control) != 0) {
      this.ZoomPercent += e.Delta > 0 ? _ZoomStep : -_ZoomStep;
      return;
    }

    var lastLine = _lines.Count - 1;
    var maxTop = this.AdvanceRows(this.RowAt(lastLine, _lines[lastLine].Length), 1 - this.VisibleLines);
    var top = this.AdvanceRows(this.TopRow, e.Delta > 0 ? -3 : 3);
    this.SetTop(this.RowsBetween(maxTop, top, 1) > 0 ? maxTop : top);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    this.EndCaretDrag();
    this.EndMinimapDrag();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) => this.EndHover(left: true);

  /// <inheritdoc/>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    // GTK reports the character of a Ctrl/Alt chord too (Ctrl+F also types 'f'); the chord's key
    // was handled in OnKeyDown, so its character is not text.
    var chord = _chordKey;
    _chordKey = Keys.None;
    if (chord != Keys.None && (char.ToUpperInvariant(e.KeyChar) == (char)chord || (!char.IsLetterOrDigit(e.KeyChar) && !char.IsWhiteSpace(e.KeyChar) && chord is not (>= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9)))) {
      e.Handled = true;
      return;
    }

    if (char.IsControl(e.KeyChar))
      return;

    if (this.ReadOnly) {
      e.Handled = true;
      return;
    }

    if (this.CommitCompletionWith(e.KeyChar)) {
      e.Handled = true;
      return;
    }

    if (this.HandleLinkedChar(e.KeyChar)) {
      e.Handled = true;
      return;
    }

    if (this.MultiCaret) {
      this.TypeAtCarets(e.KeyChar.ToString());
      e.Handled = true;
      return;
    }

    if (this.HandleAutoClose(e.KeyChar)) {
      e.Handled = true;
      this.MaybeAutoComplete(e.KeyChar);
      this.SignatureHelpAfterTyping(e.KeyChar);
      return;
    }

    this.InsertText(e.KeyChar.ToString(), typing: true);
    this.OutdentClosingBracket();
    e.Handled = true;
    this.MaybeAutoComplete(e.KeyChar);
    this.SignatureHelpAfterTyping(e.KeyChar);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    _chordKey = Keys.None;
    this.HandleKeyDown(e);
    // A letter or digit is text only through OnKeyPress, so a handled one was a command; so was any
    // other handled key held with Ctrl or Alt (but not both: Ctrl+Alt is AltGr, whose character is text).
    if (e.Handled && (e.KeyCode is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 || e.Control != e.Alt))
      _chordKey = e.KeyCode;
  }

  private void HandleKeyDown(KeyEventArgs e) {
    this.EndHover(left: false);
    if (this.HandleFoldingChord(e)) {
      e.Handled = true;
      this.EnsureCaretVisible();
      this.Invalidate();
      return;
    }

    if (this.ReadOnly && IsEditingKey(e)) {
      e.Handled = true;
      return;
    }

    if (this.HandleZoomKeys(e) || this.HandleQuickInfoChord(e) || this.HandleSignatureKeys(e) || this.HandleLinkedKeys(e)) {
      e.Handled = true;
      return;
    }

    if (this.HandleCaretKeys(e) || this.HandleFindKeys(e)) {
      e.Handled = true;
      this.EnsureCaretVisible();
      this.Invalidate();
      return;
    }

    this.EndRectangle(); // Alt+Shift+arrows after any other key start a new rectangle
    switch (e.KeyCode) {
      case Keys.Left: this.MoveCaret(0, -1, e.Shift); break;
      case Keys.Right: this.MoveCaret(0, 1, e.Shift); break;
      case Keys.Up: this.MoveCaret(-1, 0, e.Shift); break;
      case Keys.Down: this.MoveCaret(1, 0, e.Shift); break;
      case Keys.Home: {
        var start = this.RowAt(_caretLine, _caretCol);
        this.MoveCaretTo(start.Line, start.Col, e.Shift);
        break;
      }
      case Keys.End: {
        var (endLine, endCol) = this.RowEnd(this.RowAt(_caretLine, _caretCol));
        this.MoveCaretTo(endLine, endCol, e.Shift);
        break;
      }
      case Keys.PageUp: this.MoveCaret(-this.VisibleLines, 0, e.Shift); break;
      case Keys.PageDown: this.MoveCaret(this.VisibleLines, 0, e.Shift); break;
      case Keys.A when e.Control: this.SelectAll(); break;
      case Keys.Z when e.Control && e.Shift: this.Redo(); break;
      case Keys.Z when e.Control: this.Undo(); break;
      case Keys.Y when e.Control: this.Redo(); break;
      case Keys.C when e.Control: this.Copy(); break;
      case Keys.Insert when e.Control: this.Copy(); break;
      case Keys.X when e.Control: this.Cut(); break;
      case Keys.Delete when e.Shift: this.Cut(); break;
      case Keys.V when e.Control: this.Paste(); break;
      case Keys.Insert when e.Shift: this.Paste(); break;
      case Keys.Space when e.Control && e.Shift: this.ShowSignatureHelp(); e.Handled = true; return;
      case Keys.Space when e.Control: this.ShowCompletion(); e.Handled = true; return;
      case Keys.OemCloseBrackets when e.Control && !e.Alt: this.JumpToMatchingBracket(e.Shift); break;
      case Keys.OemPeriod when e.Control && !e.Alt && !e.Shift: this.ShowCodeActions(); e.Handled = true; return;
      case Keys.Enter when e.Alt && !e.Control && !e.Shift: this.ShowCodeActions(); e.Handled = true; return;
      case Keys.Enter: this.InsertNewLine(); break;
      case Keys.Tab: this.InsertText(new string(' ', this.TabWidth)); break;
      case Keys.Back: this.Backspace(); break;
      case Keys.Delete: this.DeleteForward(); break;
      default: return;
    }

    e.Handled = true;
    this.EnsureCaretVisible();
    this.Invalidate();
    this.UpdateSignatureHelp();
    this.CheckLinkedCaret();
  }

  /// <summary>Whether a key would change the text: what <see cref="ReadOnly"/> refuses.</summary>
  private static bool IsEditingKey(KeyEventArgs e) => e.KeyCode switch {
    Keys.Back or Keys.Delete or Keys.Tab => true,
    Keys.Enter => true,
    Keys.Insert => e.Shift,
    Keys.X or Keys.V or Keys.Y or Keys.Z => e.Control,
    Keys.Space => e.Control && !e.Shift,
    Keys.OemPeriod => e.Control,
    _ => false,
  };

  // --- Autocomplete drop-down ------------------------------------------------------------------

  private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

  private int WordStart() {
    var line = _lines[_caretLine];
    var i = _caretCol;
    while (i > 0 && IsWordChar(line[i - 1]))
      --i;

    return i;
  }

  /// <summary>Auto-opens (or refilters) the completion list as an identifier — or, for
  /// <see cref="CompletionSource"/>, a <see cref="CompletionTriggerCharacters"/> character — is typed.</summary>
  private void MaybeAutoComplete(char typed) {
    if (this.CompletionProvider is null && this.RichCompletionProvider is null && this.CompletionSource is null)
      return;

    if (_caretCol > 0 && IsWordChar(_lines[_caretLine][_caretCol - 1]))
      this.ShowCompletion(CompletionTriggerKind.Typing, typed);
    else if (typed != '\0' && this.CompletionSource is not null && this.CompletionTriggerCharacters.Contains(typed))
      this.ShowCompletion(CompletionTriggerKind.TriggerCharacter, typed);
    else
      this.HideCompletion();
  }

  /// <summary>Opens or refilters the completion list for the identifier before the caret — at once from
  /// the synchronous providers, or when <see cref="CompletionSource"/> answers.</summary>
  public void ShowCompletion() => this.ShowCompletion(CompletionTriggerKind.Invoked, '\0');

  private void ShowCompletion(CompletionTriggerKind kind, char trigger) {
    if (this.ReadOnly)
      return;

    if (this.CompletionSource is { } source) {
      if (this.Backend is not null)
        this.RequestCompletion(source, kind, trigger);

      return;
    }

    if (this.CompletionProvider is null && this.RichCompletionProvider is null)
      return;

    _completionWordStart = this.WordStart();
    var prefix = _lines[_caretLine][_completionWordStart.._caretCol];

    _completions.Clear();
    if (this.RichCompletionProvider is { } rich) {
      foreach (var item in rich(prefix) ?? [])
        if (item is not null && this.AddCompletion(item))
          break;
    } else if (this.CompletionProvider is { } plain)
      foreach (var text in plain(prefix) ?? [])
        if (text is not null && this.AddCompletion(new CodeCompletionItem(text)))
          break;

    this.PresentCompletion();
  }

  /// <summary>Shows, refilters or — when empty — closes the drop-down over the rows in <see cref="_completions"/>.</summary>
  private void PresentCompletion() {
    if (this.Backend is not { } backend)
      return;

    if (_completions.Count == 0) {
      this.HideCompletion();
      return;
    }

    if (_completionHover >= _completions.Count || _completionHover < 0)
      _completionHover = 0;
    this.ScrollCompletionTo(_completionHover);

    var size = this.LayoutCompletion();
    var popup = _completionPopup ??= this.CreateCompletionPopup(backend);
    if (_completionShown) {
      if (size != _completionSize) {
        _completionSize = size;
        popup.Resize(size);
      }

      popup.InvalidateAll();
      return;
    }

    _completionSize = size;
    var wordTopLeft = this.PixelOf(_caretLine, _completionWordStart);
    popup.ShowAt(this.PointToScreen(wordTopLeft with { Y = wordTopLeft.Y + this.LineHeight }), size);
    popup.InvalidateAll();
    _completionShown = true;
  }

  /// <summary>Appends a candidate with its measurements; <see langword="true"/> once the list is full.</summary>
  private bool AddCompletion(CodeCompletionItem item) {
    _completions.Add(new CompletionRow(item, this.MeasureWidth(item.Text), this.MeasureWidth(item.Detail ?? string.Empty), null));
    return _completions.Count >= _MaxCompletionItems;
  }

  /// <summary>
  /// Sizes the popup to its rows: wide enough for the widest text plus its detail (and the glyph column when
  /// any row has a kind or an image), clamped to the logical minimum and maximum, then scaled to the DPI,
  /// and as tall as <see cref="_MaxCompletionRows"/> rows at most (a longer list scrolls). Wraps each row's
  /// documentation to that width and makes the strip under the list as tall as the longest wrap, capped at
  /// <see cref="_CompletionMaxDocLines"/> lines, so moving the selection never resizes the popup; a list
  /// that scrolls takes the cap and wraps a row's documentation when it is shown. An empty list yields
  /// the minimum width and no height.
  /// </summary>
  internal Size LayoutCompletion() {
    var lineHeight = this.LineHeight;
    var pad = this.LogicalToDevice(_CompletionPad);
    var gap = this.LogicalToDevice(_CompletionDetailGap);

    var glyphs = false;
    var docs = false;
    var content = 0;
    foreach (var row in _completions) {
      glyphs |= row.Item.Kind != CodeCompletionKind.Text || row.Item.Image is not null;
      docs |= !string.IsNullOrEmpty(row.Item.Documentation);
      content = Math.Max(content, row.TextWidth + (row.DetailWidth > 0 ? gap + row.DetailWidth : 0));
    }

    var min = this.LogicalToDevice(docs ? _CompletionMinWidthWithDocs : _CompletionMinWidth);
    var max = this.LogicalToDevice(_CompletionMaxWidth);
    var width = Math.Clamp(pad + (glyphs ? lineHeight + (pad / 2) : 0) + content + pad, min, max);

    var docLines = 0;
    var scrolls = _completions.Count > _MaxCompletionRows;
    if (docs && scrolls)
      docLines = _CompletionMaxDocLines;
    else if (docs)
      for (var i = 0; i < _completions.Count; ++i)
        if (this.WrapCompletionDocumentation(i, width) is { } lines)
          docLines = Math.Max(docLines, lines.Count);

    _completionGlyphs = glyphs;
    _completionDocLines = docLines;
    var visible = Math.Min(_completions.Count, _MaxCompletionRows);
    var height = (visible * lineHeight) + (docLines > 0 ? (docLines * lineHeight) + (2 * pad) + 1 : 0);
    return new Size(width, height);
  }

  /// <summary>A row's documentation wrapped to the popup's width (and kept with the row), capped at
  /// <see cref="_CompletionMaxDocLines"/> lines; <see langword="null"/> when it has none.</summary>
  private List<string>? WrapCompletionDocumentation(int index, int width) {
    var row = _completions[index];
    if (row.Documentation is { } wrapped)
      return wrapped;
    if (string.IsNullOrEmpty(row.Item.Documentation))
      return null;

    var pad = this.LogicalToDevice(_CompletionPad);
    var lines = TextWrapper.Wrap(row.Item.Documentation, width - (2 * pad), this.MeasureWidth, breakLongWords: true);
    if (lines.Count > _CompletionMaxDocLines) {
      lines.RemoveRange(_CompletionMaxDocLines, lines.Count - _CompletionMaxDocLines);
      lines[^1] += TextTrim.Ellipsis; // drawn ellipsized, so the cut always shows
    }

    _completions[index] = row with { Documentation = lines };
    return lines;
  }

  /// <summary>Scrolls a list longer than the popup so the row at <paramref name="index"/> is visible.</summary>
  private void ScrollCompletionTo(int index) {
    var last = Math.Max(0, _completions.Count - _MaxCompletionRows);
    if (index < _completionTop)
      _completionTop = index;
    else if (index >= _completionTop + _MaxCompletionRows)
      _completionTop = index - _MaxCompletionRows + 1;
    _completionTop = Math.Clamp(_completionTop, 0, last);
  }

  /// <summary>Moves the selection to <paramref name="index"/> (clamped) and scrolls it into view.</summary>
  private void SelectCompletion(int index) {
    if (_completions.Count == 0)
      return;

    _completionHover = Math.Clamp(index, 0, _completions.Count - 1);
    this.ScrollCompletionTo(_completionHover);
    _completionPopup?.InvalidateAll();
  }

  private void HideCompletion() {
    this.CancelCompletionRequest();
    _completionHover = -1;
    _completionTop = 0;
    if (!_completionShown)
      return;

    _completionShown = false;
    _completionPopup?.Hide();
    this.Focus();
  }

  private IPopupPeer CreateCompletionPopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.OnCompletionPaint(e.Graphics);
    popup.MouseMove += (_, e) => this.OnCompletionMouseMove(e);
    popup.MouseDown += (_, e) => this.OnCompletionMouseDown(e);
    popup.MouseWheel += (_, e) => this.OnCompletionMouseWheel(e);
    popup.KeyDown += (_, e) => this.OnCompletionKeyDown(e);
    popup.KeyPress += (_, e) => this.OnCompletionKeyPress(e);
    popup.Dismissed += (_, _) => { _completionShown = false; _completionHover = -1; };
    return popup;
  }

  private void OnCompletionPaint(IGraphics g) {
    var theme = this.Theme;
    var font = this.Font;
    var lineHeight = this.LineHeight;
    var pad = this.LogicalToDevice(_CompletionPad);
    var gap = this.LogicalToDevice(_CompletionDetailGap);
    var width = _completionSize.Width;
    var rows = Math.Min(_completions.Count, _MaxCompletionRows);
    var scrolls = _completions.Count > rows;
    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, _completionSize.Height));
    for (var r = 0; r < rows && _completionTop + r < _completions.Count; ++r) {
      var i = _completionTop + r;
      var row = _completions[i];
      var item = row.Item;
      var selected = i == _completionHover;
      var bounds = new Rectangle(0, r * lineHeight, width, lineHeight);
      if (selected)
        GlyphRenderer.FillSelection(g, theme, bounds);

      var x = pad;
      if (_completionGlyphs) {
        var cell = new Rectangle(x, bounds.Y, lineHeight, lineHeight);
        if (item.Image is { } image) {
          var inset = Math.Max(1, lineHeight / 8);
          IconPlacement.Draw(g, image, Rectangle.Inflate(cell, -inset, -inset));
        } else
          CompletionGlyphs.Paint(g, theme, item.Kind, cell, selected);

        x += lineHeight + (pad / 2);
      }

      // The text keeps its full width when it can; the detail takes what is left, right-aligned.
      var right = width - pad - (scrolls ? pad : 0);
      var textWidth = Math.Min(row.TextWidth, Math.Max(0, right - x));
      var textColor = selected ? theme.SelectionText : theme.ControlText;
      g.DrawText(item.Text, font, textColor, new Rectangle(x, bounds.Y, textWidth, lineHeight), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
      if (row.DetailWidth > 0) {
        var detailLeft = x + textWidth + gap;
        if (detailLeft < right)
          g.DrawText(item.Detail!, font, selected ? theme.SelectionText : theme.DisabledText,
              new Rectangle(detailLeft, bounds.Y, right - detailLeft, lineHeight), ContentAlignment.MiddleRight, TextTrimming.Ellipsis);
      }
    }

    if (scrolls) {
      // A thumb at the right edge shows where the visible rows are in the list.
      var track = rows * lineHeight;
      var thumb = Math.Max(lineHeight / 2, track * rows / _completions.Count);
      var thumbTop = (track - thumb) * _completionTop / Math.Max(1, _completions.Count - rows);
      g.FillRectangle(theme.Border, new Rectangle(width - pad, thumbTop + 1, Math.Max(2, pad - 2), Math.Max(1, thumb - 2)));
    }

    if (_completionDocLines > 0) {
      var top = rows * lineHeight;
      g.DrawLine(theme.Border, 0, top, width, top);
      if (_completionHover >= 0 && _completionHover < _completions.Count && this.WrapCompletionDocumentation(_completionHover, width) is { } doc)
        for (var i = 0; i < doc.Count; ++i)
          g.DrawText(doc[i], font, theme.ControlText,
              new Rectangle(pad, top + 1 + pad + (i * lineHeight), width - (2 * pad), lineHeight), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, _completionSize.Height - 1));
  }

  private void OnCompletionMouseMove(MouseEventArgs e) {
    var row = e.Y / this.LineHeight;
    var hover = _completionTop + row;
    if (hover == _completionHover || row < 0 || row >= _MaxCompletionRows || hover >= _completions.Count)
      return;

    _completionHover = hover;
    _completionPopup?.InvalidateAll();
  }

  private void OnCompletionMouseDown(MouseEventArgs e) {
    var row = e.Y / this.LineHeight;
    if (row >= 0 && row < _MaxCompletionRows)
      this.AcceptCompletion(_completionTop + row);
  }

  private void OnCompletionMouseWheel(MouseEventArgs e) {
    var last = Math.Max(0, _completions.Count - _MaxCompletionRows);
    var top = Math.Clamp(_completionTop - (Math.Sign(e.Delta) * 3), 0, last);
    if (top == _completionTop)
      return;

    _completionTop = top;
    _completionPopup?.InvalidateAll();
  }

  private void OnCompletionKeyDown(KeyEventArgs e) {
    var count = _completions.Count;
    switch (e.KeyCode) {
      case Keys.Down: this.SelectCompletion(_completionHover + 1 >= count ? 0 : _completionHover + 1); e.Handled = true; break;
      case Keys.Up: this.SelectCompletion(_completionHover <= 0 ? count - 1 : _completionHover - 1); e.Handled = true; break;
      case Keys.PageDown: this.SelectCompletion(_completionHover + _MaxCompletionRows); e.Handled = true; break;
      case Keys.PageUp: this.SelectCompletion(_completionHover - _MaxCompletionRows); e.Handled = true; break;
      case Keys.Enter or Keys.Tab: this.AcceptCompletion(_completionHover); e.Handled = true; break;
      case Keys.Escape: this.HideCompletion(); e.Handled = true; break;
      case Keys.Back:
        this.HideCompletion();
        this.Backspace();
        this.EnsureCaretVisible();
        this.Invalidate();
        this.MaybeAutoComplete('\0');
        e.Handled = true;
        break;
    }
  }

  private void OnCompletionKeyPress(KeyPressEventArgs e) {
    if (char.IsControl(e.KeyChar) || this.CommitCompletionWith(e.KeyChar))
      return;

    this.InsertText(e.KeyChar.ToString(), typing: true);
    this.MaybeAutoComplete(e.KeyChar); // refilter against the extended prefix
  }

  /// <summary>Accepts the selected completion when <paramref name="c"/> is one of its commit characters, then
  /// types <paramref name="c"/> as if the list had been closed.</summary>
  private bool CommitCompletionWith(char c) {
    if (!_completionShown || _completionHover < 0 || _completionHover >= _completions.Count
        || _completions[_completionHover].Item.CommitCharacters is not { } commit || !commit.Contains(c))
      return false;

    this.AcceptCompletion(_completionHover, c);
    return true;
  }

  /// <summary>Replaces the current word with the completion at <paramref name="index"/>: what its
  /// <see cref="CodeCompletionItem.GetChange"/> answers, else its <see cref="CodeCompletionItem.InsertText"/>
  /// when set, else its text; then types the commit character, if any.</summary>
  private void AcceptCompletion(int index, char commitCharacter = '\0') {
    if (index < 0 || index >= _completions.Count)
      return;

    var item = _completions[index].Item;
    this.HideCompletion();
    if (item.GetChange is { } getChange) {
      var request = new CodeCompletionCommitRequest(this.CurrentSnapshot, this.OffsetOf(_caretLine, _completionWordStart), this.OffsetOf(_caretLine, _caretCol), commitCharacter);
      var token = Renew(ref this.Async_.Completion).Token;
      this.Await(ChangeOrNull(getChange, request, token), token, change => this.ApplyCompletionChange(item, request, change));
      return;
    }

    this.Replace(_caretLine, _completionWordStart, _caretLine, _caretCol, Normalize(item.InsertText ?? item.Text));
    this.TypeCommitCharacter(commitCharacter);
  }

  /// <summary>A change provider's answer, with a failure turned into <see langword="null"/> (the fallback insert).</summary>
  private static async ValueTask<CodeCompletionChange?> ChangeOrNull(Func<CodeCompletionCommitRequest, CancellationToken, ValueTask<CodeCompletionChange?>> getChange, CodeCompletionCommitRequest request, CancellationToken token) {
    try {
      return await getChange(request, token).ConfigureAwait(false);
    } catch (Exception) when (!token.IsCancellationRequested) {
      return null;
    }
  }

  /// <summary>Applies an accepted item's change as one undo step — only to the text it was computed for.</summary>
  private void ApplyCompletionChange(CodeCompletionItem item, CodeCompletionCommitRequest request, CodeCompletionChange? change) {
    if (request.Snapshot.Version != _version)
      return;

    if (change is null || change.Edits.Count == 0) {
      var (line, start) = this.PositionOf(request.WordStart);
      var (endLine, end) = this.PositionOf(request.CaretOffset);
      this.Replace(line, start, endLine, end, Normalize(item.InsertText ?? item.Text));
      this.TypeCommitCharacter(request.CommitCharacter);
      return;
    }

    this.ApplyEdits(change.Edits);
    if (change.CaretOffset is { } caret)
      this.Select(Math.Clamp(caret, 0, this.TextLength), 0);
    if (!change.IncludesCommitCharacter)
      this.TypeCommitCharacter(request.CommitCharacter);
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>Types a commit character the way a key press would; <c>'\0'</c> types nothing.</summary>
  private void TypeCommitCharacter(char c) {
    if (c != '\0')
      this.OnKeyPress(new KeyPressEventArgs(c));
  }

  /// <summary>Moves the caret <paramref name="dLine"/> rows (keeping its x) or <paramref name="dCol"/>
  /// characters (wrapping at line ends and stepping over folded text).</summary>
  private void MoveCaret(int dLine, int dCol, bool select) {
    _typingRun = false;
    if (dLine != 0) {
      var x = this.PixelOf(_caretLine, _caretCol).X;
      var row = this.AdvanceRows(this.RowAt(_caretLine, _caretCol), dLine);
      this.PositionInRow(row, x, nearest: true, out _caretLine, out _caretCol, out _);
    } else if (dCol != 0) {
      _caretCol += dCol;
      if (_caretCol < 0) {
        if (_caretLine > 0) {
          --_caretLine;
          _caretCol = _lines[_caretLine].Length;
        } else
          _caretCol = 0;
      } else if (_caretCol > _lines[_caretLine].Length) {
        if (_caretLine < _lines.Count - 1) {
          ++_caretLine;
          _caretCol = 0;
        } else
          _caretCol = _lines[_caretLine].Length;
      }

      this.SnapCaretOutOfFolds(forward: dCol > 0);
    }

    if (!select)
      this.ClearSelection();
  }

  private void MoveCaretTo(int line, int col, bool select) {
    _typingRun = false;
    _caretLine = Math.Clamp(line, 0, _lines.Count - 1);
    _caretCol = Math.Clamp(col, 0, _lines[_caretLine].Length);
    if (!select)
      this.ClearSelection();
  }

  private void InsertText(string text, bool typing = false) => this.ReplaceSelection(text, typing);

  /// <summary>Splits the line at the caret (replacing any selection), carrying the leading indent of the
  /// joined line over to the new one — one level deeper after an opening bracket (see <see cref="SmartIndent"/>).</summary>
  private void InsertNewLine() => this.SmartNewLine();

  private void Backspace() {
    if (this.BackspaceEmptyPair())
      return;

    if (this.HasSelection)
      this.ReplaceSelection(string.Empty);
    else if (_caretCol > 0)
      this.Replace(_caretLine, _caretCol - 1, _caretLine, _caretCol, string.Empty);
    else if (_caretLine > 0)
      this.Replace(_caretLine - 1, _lines[_caretLine - 1].Length, _caretLine, 0, string.Empty);
  }

  private void DeleteForward() {
    if (this.HasSelection)
      this.ReplaceSelection(string.Empty);
    else if (_caretCol < _lines[_caretLine].Length)
      this.Replace(_caretLine, _caretCol, _caretLine, _caretCol + 1, string.Empty);
    else if (_caretLine < _lines.Count - 1)
      this.Replace(_caretLine, _caretCol, _caretLine + 1, 0, string.Empty);
  }

  private void EnsureCaretVisible() {
    var row = this.RowAt(_caretLine, _caretCol);
    _topLine = Math.Clamp(_topLine, 0, _lines.Count - 1);
    this.SetTop(this.RowAt(_topLine, _topCol));
    var visible = this.VisibleLines;
    var offset = this.RowsBetween(this.TopRow, row, visible + 1);
    if (offset < 0)
      this.SetTop(row);
    else if (offset >= visible)
      this.SetTop(this.AdvanceRows(row, 1 - visible));
  }

  private static string LeadingWhitespace(string line) {
    var i = 0;
    while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
      ++i;

    return line[..i];
  }

  private static Color Blend(Color a, Color b, double t)
      => Color.FromArgb(255,
          (int)Math.Round((a.R * t) + (b.R * (1 - t))),
          (int)Math.Round((a.G * t) + (b.G * (1 - t))),
          (int)Math.Round((a.B * t) + (b.B * (1 - t))));
}
