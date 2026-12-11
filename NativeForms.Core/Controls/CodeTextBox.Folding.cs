using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

// Code folding and the row model: a row starts at a visible line and, across folded sections, can end
// on a later line. Every position <-> pixel mapping, caret movement and scroll goes through rows, so
// folded lines are skipped everywhere while line numbers stay the real ones.
public partial class CodeTextBox {
  /// <summary>How long the editor waits after an edit before asking for folding ranges again, in milliseconds.</summary>
  private const int _FoldingDelay = 250;

  /// <summary>Horizontal padding inside a folded section's placeholder box, in 96-dpi pixels.</summary>
  private const int _PlaceholderPad = 3;

  /// <summary>The lines of folded text a placeholder's tooltip shows at most.</summary>
  private const int _PlaceholderTipLines = 12;

  private static readonly string[] _ControlKeywords = [
    "if", "else", "for", "foreach", "while", "do", "switch", "try", "catch", "finally", "using", "lock",
    "case", "default", "fixed", "checked", "unchecked", "unsafe", "return", "new", "=", "=>",
  ];

  /// <summary>Everything folding needs, created when folding is switched on.</summary>
  private sealed class FoldState {
    public readonly TextSegmentCollection<FoldingSection> Sections = new();
    public readonly List<FoldingSection> Scratch = [];
    public Timer? Timer;
    public CancellationTokenSource? Request;
    public bool Initial = true;              // the next update applies IsCollapsedByDefault
    public bool ChordPending;                // Ctrl+M was pressed; the next key completes the chord
    public FoldingSection? HoverScope;       // the section whose glyph the pointer is over
  }

  private FoldState? _foldState;

  /// <summary>
  /// Whether code folding is on: a fold margin with expand/collapse glyphs right of the line numbers,
  /// sections from <see cref="FoldingRangesSource"/>, <see cref="FoldingProvider"/> or the built-in
  /// <see cref="FoldingStrategy"/>, Ctrl+M,M (toggle at the caret), Ctrl+M,O (collapse to definitions)
  /// and Ctrl+M,L (expand all, or collapse all when nothing is folded). Defaults to <see langword="false"/>.
  /// </summary>
  public bool ShowFolding {
    get => _foldState is not null;
    set {
      if (this.ShowFolding == value)
        return;

      if (value) {
        _foldState = new();
        this.UpdateFoldings();
      } else {
        var state = _foldState!;
        Cancel(ref state.Request);
        state.Timer?.Dispose();
        foreach (var section in state.Sections)
          section._box = null;

        state.Sections.Clear();
        _foldState = null;
        _topLine = Math.Clamp(_topLine, 0, _lines.Count - 1);
      }

      this.Invalidate();
    }
  }

  /// <summary>How sections are found when neither provider is set. Defaults to <see cref="CodeFoldingStrategy.Braces"/>.</summary>
  public CodeFoldingStrategy FoldingStrategy {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateFoldings();
    }
  } = CodeFoldingStrategy.Braces;

  /// <summary>A synchronous folding provider: the foldable ranges of a snapshot. Wins over <see cref="FoldingStrategy"/>.</summary>
  public Func<TextSnapshot, IReadOnlyList<FoldingRange>>? FoldingProvider {
    get => field;
    set {
      field = value;
      this.UpdateFoldings();
    }
  }

  /// <summary>An asynchronous folding provider, asked (debounced) after edits under a token an edit
  /// cancels; ranges for an older text are discarded. Wins over <see cref="FoldingProvider"/>.</summary>
  public Func<FoldingRangesRequest, CancellationToken, ValueTask<IReadOnlyList<FoldingRange>>>? FoldingRangesSource {
    get => field;
    set {
      field = value;
      this.UpdateFoldings();
    }
  }

  /// <summary>The folding sections, in start order.</summary>
  public IReadOnlyCollection<FoldingSection> Foldings => (IReadOnlyCollection<FoldingSection>?)_foldState?.Sections ?? [];

  /// <summary>The innermost folding section starting on <paramref name="line"/>, or <see langword="null"/>.</summary>
  public FoldingSection? GetFoldingAt(int line) {
    if (_foldState is not { } state || line < 0 || line >= _lines.Count)
      return null;

    var lineStart = this.OffsetOf(line, 0);
    var lineEnd = lineStart + _lines[line].Length;
    FoldingSection? outermost = null;
    for (var section = state.Sections.FindFirstSegmentWithStartAfter(lineStart); section is not null && section.StartOffset <= lineEnd; section = state.Sections.GetNextSegment(section))
      if (outermost is null || section.EndOffset > outermost.EndOffset)
        outermost = section;

    return outermost;
  }

  /// <summary>Asks the folding provider (or the fallback) for sections now, keeping the folded state of
  /// sections that survive.</summary>
  public void UpdateFoldings() {
    if (_foldState is not { } state)
      return;

    state.Timer?.Stop();
    if (this.FoldingRangesSource is { } source) {
      var token = Renew(ref state.Request).Token;
      var request = new FoldingRangesRequest(this.CurrentSnapshot);
      this.Await(Invoke(source, request, token), token, ranges => {
        if (request.Snapshot.Version == _version)
          this.ApplyFoldings(ranges);
        else
          this.ScheduleFoldings();
      });
      return;
    }

    this.ApplyFoldings(this.FoldingProvider is { } provider ? provider(this.CurrentSnapshot) : this.FallbackFoldings());
  }

  /// <summary>The text was replaced: drops every section and asks for new ones, applying their
  /// collapsed-by-default flags again.</summary>
  private void ReloadFoldings() {
    if (_foldState is not { } state)
      return;

    foreach (var section in state.Sections)
      section._box = null;

    state.Sections.Clear();
    state.HoverScope = null;
    state.Initial = true;
    this.UpdateFoldings();
  }

  /// <summary>Folds or unfolds the outermost section starting on <paramref name="line"/>; <see langword="false"/> when there is none.</summary>
  public bool ToggleFolding(int line) {
    if (this.GetFoldingAt(line) is not { } section)
      return false;

    section.IsFolded = !section.IsFolded;
    return true;
  }

  /// <summary>Folds every section.</summary>
  public void FoldAll() => this.SetAllFolded(true);

  /// <summary>Unfolds every section.</summary>
  public void UnfoldAll() => this.SetAllFolded(false);

  /// <summary>Folds the definition sections (method and type bodies) and unfolds the rest — Ctrl+M,O.</summary>
  public void CollapseToDefinitions() {
    if (_foldState is not { } state)
      return;

    foreach (var section in state.Sections)
      section.IsFolded = section.IsDefinition;
  }

  private void SetAllFolded(bool folded) {
    if (_foldState is not { } state)
      return;

    foreach (var section in state.Sections)
      section.IsFolded = folded;
  }

  /// <summary>Folds or unfolds the innermost section around the caret — Ctrl+M,M.</summary>
  private void ToggleFoldingAtCaret() {
    if (_foldState is not { } state)
      return;

    var caret = this.OffsetOf(_caretLine, _caretCol);
    FoldingSection? innermost = null;
    foreach (var section in state.Sections.FindSegmentsContaining(caret))
      if (innermost is null || section.StartOffset >= innermost.StartOffset)
        innermost = section;

    innermost ??= this.GetFoldingAt(_caretLine);
    if (innermost is not null)
      innermost.IsFolded = !innermost.IsFolded;
  }

  /// <summary>A section was folded or unfolded: keeps the caret and the top of the view out of hidden text.</summary>
  internal void OnFoldingChanged(FoldingSection section) {
    if (section.IsFolded) {
      var caret = this.OffsetOf(_caretLine, _caretCol);
      if (caret > section.StartOffset && caret < section.EndOffset) {
        (_caretLine, _caretCol) = this.PositionOf(section.StartOffset);
        this.ClearSelection();
      }

      _topLine = this.RowOf(_topLine);
    }

    this.Invalidate();
  }

  // --- Providers -------------------------------------------------------------------------------

  private void ScheduleFoldings() {
    if (_foldState is not { } state || this.Backend is not { } backend)
      return;

    var timer = state.Timer;
    if (timer is null) {
      state.Timer = timer = new Timer(backend) { Interval = _FoldingDelay };
      timer.Tick += (_, _) => this.UpdateFoldings();
    }

    timer.Stop();
    timer.Start();
  }

  /// <summary>
  /// Merges fresh ranges into the sections: a section whose start and end match a range survives with
  /// its folded state; the others go and the new ranges become sections (folded when collapsed by
  /// default, on the first update after <see cref="Text"/> was set). Converted in spirit from
  /// AvalonEdit's <c>FoldingManager.UpdateFoldings</c> (MIT).
  /// </summary>
  private void ApplyFoldings(IReadOnlyList<FoldingRange>? ranges) {
    if (_foldState is not { } state)
      return;

    var total = this.TextLength;
    var sorted = new List<FoldingRange>();
    foreach (var range in ranges ?? [])
      if (range.StartOffset >= 0 && range.EndOffset > range.StartOffset && range.EndOffset <= total)
        sorted.Add(range);

    sorted.Sort(static (a, b) => a.StartOffset != b.StartOffset ? a.StartOffset.CompareTo(b.StartOffset) : b.EndOffset.CompareTo(a.EndOffset));

    var old = new Dictionary<(int, int), FoldingSection>();
    foreach (var section in state.Sections)
      old.TryAdd((section.StartOffset, section.EndOffset), section);

    var keep = new HashSet<FoldingSection>();
    var added = new List<FoldingSection>();
    foreach (var range in sorted) {
      var text = range.CollapsedText ?? "...";
      if (old.TryGetValue((range.StartOffset, range.EndOffset), out var existing) && keep.Add(existing)) {
        existing.CollapsedText = text;
        existing.IsDefinition = range.IsDefinition;
        continue;
      }

      var section = new FoldingSection(range.StartOffset, range.EndOffset - range.StartOffset, text, range.IsDefinition);
      added.Add(section);
      if (state.Initial && range.IsCollapsedByDefault)
        section.IsFolded = true; // not attached yet: no repaint per section
    }

    var doomed = new List<FoldingSection>();
    foreach (var section in state.Sections)
      if (!keep.Contains(section))
        doomed.Add(section);

    foreach (var section in doomed) {
      state.Sections.Remove(section);
      section._box = null;
    }

    foreach (var section in added) {
      state.Sections.Add(section);
      section._box = this;
    }

    state.Initial = false;
    _topLine = this.RowOf(Math.Clamp(_topLine, 0, _lines.Count - 1));
    this.SnapCaretOutOfFolds(forward: false);
    this.Invalidate();
  }

  /// <summary>The built-in sections of <see cref="FoldingStrategy"/>.</summary>
  private List<FoldingRange> FallbackFoldings() => this.FoldingStrategy switch {
    CodeFoldingStrategy.Braces => this.BraceFoldings(),
    CodeFoldingStrategy.Indentation => this.IndentationFoldings(),
    _ => [],
  };

  /// <summary>
  /// Every <c>{ … }</c> spanning lines, skipping braces inside the tokenizer's string and comment spans.
  /// A brace alone on its line folds from the end of the line above (Allman style), so the header stays
  /// visible beside the placeholder. A block is a definition when its header is not a statement and it
  /// holds no other definition — method bodies, and types without members.
  /// </summary>
  private List<FoldingRange> BraceFoldings() {
    var result = new List<FoldingRange>();
    var open = new Stack<(int Offset, int Line, int Index)>();
    var hasInnerDefinition = new List<bool>();
    var offset = 0;
    for (var line = 0; line < _lines.Count; offset += _lines[line].Length + 1, ++line) {
      var text = _lines[line];
      var tokens = this.TokensFor(line);
      var tokenIndex = 0;
      for (var col = 0; col < text.Length; ++col) {
        var c = text[col];
        if (c is not ('{' or '}'))
          continue;

        if (tokens is not null) {
          while (tokenIndex < tokens.Count && tokens[tokenIndex].Start + tokens[tokenIndex].Length <= col)
            ++tokenIndex;

          if (tokenIndex < tokens.Count && tokens[tokenIndex].Start <= col && tokens[tokenIndex].Kind is CodeTokenKind.String or CodeTokenKind.Comment)
            continue;
        }

        if (c == '{') {
          open.Push((offset + col, line, hasInnerDefinition.Count));
          hasInnerDefinition.Add(false);
          continue;
        }

        if (open.Count == 0)
          continue;

        var (start, startLine, index) = open.Pop();
        var inner = hasInnerDefinition[index];
        hasInnerDefinition.RemoveAt(index);
        if (startLine == line)
          continue;

        // An opening brace alone on its line folds from the end of the header line above it.
        var foldStart = start;
        var headerLine = startLine;
        if (startLine > 0 && LeadingWhitespace(_lines[startLine]).Length == start - this.OffsetOf(startLine, 0) && _lines[startLine - 1].Trim().Length > 0) {
          headerLine = startLine - 1;
          foldStart = this.OffsetOf(headerLine, _lines[headerLine].TrimEnd().Length);
        }

        var definition = !inner && !IsStatementHeader(_lines[headerLine], foldStart - this.OffsetOf(headerLine, 0));
        if (definition || inner)
          for (var i = 0; i < hasInnerDefinition.Count; ++i)
            hasInnerDefinition[i] = true;

        result.Add(new FoldingRange(foldStart, offset + col + 1, foldStart == start ? "{...}" : "...", IsDefinition: definition));
      }
    }

    return result;
  }

  /// <summary>Whether the text before a block on its header line makes it a statement block rather than a definition.</summary>
  private static bool IsStatementHeader(string line, int braceColumn) {
    var header = line[..Math.Clamp(braceColumn, 0, line.Length)].Trim();
    if (header.Length == 0 || header.EndsWith('=') || header.EndsWith("=>", StringComparison.Ordinal) || header.EndsWith(','))
      return true;

    foreach (var keyword in _ControlKeywords)
      if (header.StartsWith(keyword, StringComparison.Ordinal) && (header.Length == keyword.Length || !IsWordChar(header[keyword.Length])))
        return true;

    // "} else {", "} catch (…) {"
    return header.StartsWith('}');
  }

  /// <summary>Every run of non-blank lines indented deeper than the line before it, folded from the end
  /// of that header line to the end of the run's last non-blank line.</summary>
  private List<FoldingRange> IndentationFoldings() {
    var result = new List<FoldingRange>();
    var open = new Stack<(int Indent, int Line)>();
    var lastNonBlank = -1;
    for (var line = 0; line <= _lines.Count; ++line) {
      var blank = line < _lines.Count && _lines[line].Trim().Length == 0;
      if (blank)
        continue;

      var indent = line < _lines.Count ? IndentWidth(_lines[line], this.TabWidth) : -1;
      while (open.Count > 0 && open.Peek().Indent >= indent) {
        var header = open.Pop().Line;
        if (lastNonBlank > header)
          result.Add(new FoldingRange(this.OffsetOf(header, _lines[header].Length), this.OffsetOf(lastNonBlank, _lines[lastNonBlank].Length)));
      }

      if (line < _lines.Count) {
        open.Push((indent, line));
        lastNonBlank = line;
      }
    }

    return result;
  }

  private static int IndentWidth(string line, int tabWidth) {
    var width = 0;
    foreach (var c in line)
      if (c == ' ')
        ++width;
      else if (c == '\t')
        width += tabWidth - (width % tabWidth);
      else
        break;

    return width;
  }

  // --- Edits -----------------------------------------------------------------------------------

  /// <summary>Before an edit of <paramref name="removed"/> characters at <paramref name="offset"/>: a
  /// section whose start the edit destroys goes (its text shows again), a folded one the edit reaches
  /// into unfolds; then the sections move with the edit and fresh ranges are asked for.</summary>
  private void UpdateFoldingsForEdit(int offset, int removed, int inserted) {
    if (_foldState is not { } state)
      return;

    var hits = state.Scratch;
    hits.Clear();
    state.Sections.FindOverlappingSegments(offset, removed, hits);
    foreach (var section in hits) {
      var start = section.StartOffset;
      if (removed > 0 && start >= offset && start < offset + removed) {
        state.Sections.Remove(section);
        section._box = null;
      } else if (section.IsFolded && offset + removed > start && offset < section.EndOffset)
        section.IsFolded = false;
    }

    hits.Clear();
    state.Sections.UpdateOffsets(offset, removed, inserted);
    this.ScheduleFoldings();
  }

  // --- Rows ------------------------------------------------------------------------------------

  /// <summary>The folded section a row continues through after <paramref name="from"/> on a line ending at
  /// <paramref name="lineEnd"/>: the first folded start in between, the widest of those starting there.</summary>
  private FoldingSection? FoldedSectionOnLine(int from, int lineEnd) {
    if (_foldState is not { Sections.Count: > 0 } state)
      return null;

    FoldingSection? best = null;
    for (var section = state.Sections.FindFirstSegmentWithStartAfter(from); section is not null && section.StartOffset <= lineEnd; section = state.Sections.GetNextSegment(section)) {
      if (best is not null && section.StartOffset > best.StartOffset)
        break;

      if (section.IsFolded && (best is null || section.EndOffset > best.EndOffset))
        best = section;
    }

    return best;
  }

  /// <summary>The outermost folded section hiding <paramref name="offset"/> (starting before it and ending at or after it).</summary>
  private FoldingSection? HidingSection(int offset) {
    if (_foldState is not { Sections.Count: > 0 } state)
      return null;

    var hits = state.Scratch;
    hits.Clear();
    state.Sections.FindOverlappingSegments(offset, 0, hits);
    FoldingSection? outermost = null;
    foreach (var section in hits)
      if (section.IsFolded && section.StartOffset < offset && (outermost is null || section.StartOffset < outermost.StartOffset))
        outermost = section;

    hits.Clear();
    return outermost;
  }

  /// <summary>The line the row holding <paramref name="line"/> starts at — the line itself unless folded text hides its start.</summary>
  private int RowOf(int line) {
    if (_foldState is not { Sections.Count: > 0 })
      return line;

    while (line > 0 && this.HidingSection(this.OffsetOf(line, 0)) is { } section)
      line = this.PositionOf(section.StartOffset).Line;

    return line;
  }

  /// <summary>The line the row after the one starting at <paramref name="line"/> starts at (may be the line count).</summary>
  private int NextRowLine(int line) {
    if (_foldState is not { Sections.Count: > 0 })
      return line + 1;

    var col = 0;
    while (true) {
      var lineStart = this.OffsetOf(line, 0);
      if (this.FoldedSectionOnLine(lineStart + col, lineStart + _lines[line].Length) is not { } fold)
        return line + 1;

      (line, col) = this.PositionOf(fold.EndOffset);
    }
  }

  /// <summary>The start line of the row <paramref name="count"/> rows after (or, negative, before) the row
  /// starting at <paramref name="row"/>, clamped to the first and last rows.</summary>
  private int AdvanceRows(int row, int count) {
    for (; count > 0; --count) {
      var next = this.NextRowLine(row);
      if (next >= _lines.Count)
        break;

      row = next;
    }

    for (; count < 0 && row > 0; ++count)
      row = this.RowOf(row - 1);

    return row;
  }

  /// <summary>The number of rows from the row starting at <paramref name="from"/> to the one starting at
  /// <paramref name="to"/> (negative when it lies above), counting at most <paramref name="limit"/>.</summary>
  private int RowsBetween(int from, int to, int limit = int.MaxValue) {
    if (_foldState is not { Sections.Count: > 0 })
      return Math.Clamp(to - from, -limit, limit);

    var count = 0;
    if (to >= from) {
      for (var row = from; row < to && count < limit; row = this.NextRowLine(row))
        ++count;
    } else
      for (var row = from; row > to && count > -limit; row = this.RowOf(row - 1))
        --count;

    return count;
  }

  /// <summary>The line just past the last row of <paramref name="rows"/> rows from <paramref name="top"/>.</summary>
  private int LastLineOfRows(int top, int rows) {
    var line = top;
    for (var r = 0; r < rows && line < _lines.Count; ++r)
      line = this.NextRowLine(line);

    return Math.Min(line, _lines.Count);
  }

  /// <summary>The row start line under client y, or -1 below the last row.</summary>
  private int RowLineAt(int y) {
    if (y < 0)
      return -1;

    var row = _topLine;
    for (var r = y / this.LineHeight; r > 0; --r) {
      row = this.NextRowLine(row);
      if (row >= _lines.Count)
        return -1;
    }

    return row;
  }

  /// <summary>The client top-left of a line/column position: the row it shows on, and its x across any
  /// placeholders before it on that row.</summary>
  private Point PixelOf(int line, int col) {
    var row = this.RowOf(line);
    var y = this.RowsBetween(_topLine, row, limit: 100_000) * this.LineHeight;
    var x = this.TextLeft;
    var pieceLine = row;
    var pieceCol = 0;
    while (true) {
      var text = _lines[pieceLine];
      var lineStart = this.OffsetOf(pieceLine, 0);
      var fold = this.FoldedSectionOnLine(lineStart + pieceCol, lineStart + text.Length);
      var to = fold is null ? text.Length : fold.StartOffset - lineStart;
      if (pieceLine == line && col >= pieceCol && col <= to)
        return new Point(this.ColumnX(text, pieceCol, col, x), y);

      if (fold is null)
        return new Point(this.ColumnX(text, pieceCol, Math.Min(col, text.Length), x), y);

      x = this.ColumnX(text, pieceCol, to, x) + this.PlaceholderWidth(fold);
      (pieceLine, pieceCol) = this.PositionOf(fold.EndOffset);
    }
  }

  /// <summary>
  /// The position at client x on the row starting at <paramref name="row"/>: the nearest character
  /// boundary (<paramref name="nearest"/>) or the cell containing x (else <see langword="false"/> past the
  /// end). A point on a placeholder yields the folded section and its start.
  /// </summary>
  private bool PositionInRow(int row, int x, bool nearest, out int line, out int col, out FoldingSection? placeholder) {
    placeholder = null;
    line = row;
    col = 0;
    var left = this.TextLeft;
    while (true) {
      var text = _lines[line];
      var lineStart = this.OffsetOf(line, 0);
      var fold = this.FoldedSectionOnLine(lineStart + col, lineStart + text.Length);
      var to = fold is null ? text.Length : fold.StartOffset - lineStart;

      // Walk the piece's columns, accumulating measured widths.
      var prev = left;
      for (var i = col + 1; i <= to; ++i) {
        var w = this.ColumnX(text, col, i, left);
        if (w > x || (nearest && w >= x)) {
          if (!nearest) {
            col = i - 1;
            return x >= this.TextLeft;
          }

          col = x - prev < w - x ? i - 1 : i;
          return true;
        }

        prev = w;
      }

      if (fold is null) {
        col = to;
        return nearest;
      }

      var placeholderLeft = this.ColumnX(text, col, to, left);
      var placeholderRight = placeholderLeft + this.PlaceholderWidth(fold);
      if (x < placeholderRight) {
        placeholder = fold;
        col = to;
        return nearest || x >= placeholderLeft;
      }

      left = placeholderRight;
      (line, col) = this.PositionOf(fold.EndOffset);
    }
  }

  /// <summary>The last line/column of the row starting at <paramref name="row"/>.</summary>
  private (int Line, int Col) RowEnd(int row) {
    var line = row;
    var col = 0;
    while (true) {
      var lineStart = this.OffsetOf(line, 0);
      if (this.FoldedSectionOnLine(lineStart + col, lineStart + _lines[line].Length) is not { } fold)
        return (line, _lines[line].Length);

      (line, col) = this.PositionOf(fold.EndOffset);
    }
  }

  /// <summary>Moves the caret out of folded text: to the section's end going forward, else to its start.</summary>
  private void SnapCaretOutOfFolds(bool forward) {
    if (_foldState is not { Sections.Count: > 0 })
      return;

    var offset = this.OffsetOf(_caretLine, _caretCol);
    if (this.HidingSection(offset) is not { } section || offset >= section.EndOffset)
      return;

    (_caretLine, _caretCol) = this.PositionOf(forward ? section.EndOffset : section.StartOffset);
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <summary>The fold margin's width: one line height when folding is on, else 0.</summary>
  private int FoldMarginWidth => this.ShowFolding ? this.LineHeight : 0;

  private int PlaceholderWidth(FoldingSection fold) => this.MeasureWidth(fold.CollapsedText) + (2 * this.LogicalToDevice(_PlaceholderPad));

  /// <summary>Draws a folded section's boxed placeholder at <paramref name="x"/> and returns its width.</summary>
  private int PaintFoldPlaceholder(IGraphics g, ITheme theme, FoldingSection fold, int x, int y, int lineHeight) {
    var width = this.PlaceholderWidth(fold);
    var box = new Rectangle(x, y + 1, width, lineHeight - 2);
    var (selectionStart, selectionEnd) = (this.SelectionStart, this.SelectionStart + this.SelectionLength);
    if (this.HasSelection && selectionStart <= fold.StartOffset && selectionEnd >= fold.EndOffset)
      g.FillRectangle(theme.SelectionBackground, box);

    g.DrawRectangle(theme.DisabledText, box);
    g.DrawText(fold.CollapsedText, this.Font, theme.DisabledText, new Rectangle(x + this.LogicalToDevice(_PlaceholderPad), y, width, lineHeight), ContentAlignment.MiddleLeft);
    return width;
  }

  /// <summary>Draws the expand/collapse glyph of the outermost section starting on a row's line.</summary>
  private void PaintFoldGlyph(IGraphics g, ITheme theme, int row, int lineStart, int y, int marginLeft, int lineHeight) {
    if (_foldState is not { Sections.Count: > 0 } state)
      return;

    var lineEnd = lineStart + _lines[row].Length;
    FoldingSection? section = null;
    for (var s = state.Sections.FindFirstSegmentWithStartAfter(lineStart); s is not null && s.StartOffset <= lineEnd; s = state.Sections.GetNextSegment(s))
      if (section is null || s.EndOffset > section.EndOffset)
        section = s;

    if (section is null)
      return;

    var size = Math.Max(7, (lineHeight / 2) | 1);
    var box = new Rectangle(marginLeft + ((lineHeight - size) / 2), y + ((lineHeight - size) / 2), size, size);
    var hot = ReferenceEquals(state.HoverScope, section);
    g.FillRectangle(this.BackColor, box);
    g.DrawRectangle(hot ? theme.ControlText : theme.DisabledText, box);
    var mid = box.Top + (size / 2);
    g.DrawLine(theme.ControlText, box.Left + 2, mid, box.Right - 2, mid);
    if (section.IsFolded) {
      var center = box.Left + (size / 2);
      g.DrawLine(theme.ControlText, center, box.Top + 2, center, box.Bottom - 2);
    }
  }

  /// <summary>Draws the scope line of the section whose glyph the pointer is over: from under the glyph
  /// down the fold margin to the section's last row.</summary>
  private void PaintFoldScope(IGraphics g, ITheme theme, int marginLeft, int lineHeight) {
    if (_foldState is not { HoverScope: { IsFolded: false, Owner: not null } section })
      return;

    var startRow = this.RowsBetween(_topLine, this.RowOf(this.PositionOf(section.StartOffset).Line), limit: 100_000);
    var endRow = this.RowsBetween(_topLine, this.RowOf(this.PositionOf(section.EndOffset).Line), limit: 100_000);
    var x = marginLeft + (lineHeight / 2);
    var top = Math.Max(0, (startRow * lineHeight) + (lineHeight * 3 / 4));
    var bottom = Math.Min(this.Height, (endRow * lineHeight) + (lineHeight / 2));
    if (bottom <= top)
      return;

    g.DrawLine(theme.Accent, x, top, x, bottom);
    g.DrawLine(theme.Accent, x, bottom, x + (lineHeight / 3), bottom);
  }

  // --- Input -----------------------------------------------------------------------------------

  /// <summary>A press in the fold margin toggles the row's section; <see langword="true"/> when it was there.</summary>
  private bool HandleFoldMarginPress(MouseEventArgs e) {
    if (!this.ShowFolding)
      return false;

    var left = this.MarkerMarginWidth + this.LineNumbersWidth;
    if (e.X < left || e.X >= left + this.FoldMarginWidth)
      return false;

    if (e.Button == MouseButtons.Left && this.RowLineAt(e.Y) is >= 0 and var row)
      this.ToggleFolding(row);

    return true;
  }

  /// <summary>Tracks which section's glyph the pointer is over, for the scope line.</summary>
  private void TrackFoldHover(Point point) {
    if (_foldState is not { } state)
      return;

    FoldingSection? scope = null;
    var left = this.MarkerMarginWidth + this.LineNumbersWidth;
    if (point.X >= left && point.X < left + this.FoldMarginWidth && this.RowLineAt(point.Y) is >= 0 and var row)
      scope = this.GetFoldingAt(row);

    if (ReferenceEquals(scope, state.HoverScope))
      return;

    state.HoverScope = scope;
    this.Invalidate();
  }

  /// <summary>Handles the Ctrl+M chords; <see langword="true"/> when the key was part of one.</summary>
  private bool HandleFoldingChord(KeyEventArgs e) {
    if (_foldState is not { } state)
      return false;

    if (state.ChordPending) {
      state.ChordPending = false;
      switch (e.KeyCode) {
        case Keys.M: this.ToggleFoldingAtCaret(); return true;
        case Keys.O: this.CollapseToDefinitions(); return true;
        case Keys.L:
          var anyFolded = false;
          foreach (var section in state.Sections)
            anyFolded |= section.IsFolded;

          this.SetAllFolded(!anyFolded);
          return true;
        case Keys.ControlKey: state.ChordPending = true; return true;
      }

      return false;
    }

    if (e.KeyCode == Keys.M && e.Control && !e.Shift && !e.Alt) {
      state.ChordPending = true;
      return true;
    }

    return false;
  }

  /// <summary>The folded text of the placeholder under the pointer, for its tooltip.</summary>
  private string? PlaceholderTip(FoldingSection fold) {
    var (startLine, startCol) = this.PositionOf(fold.StartOffset);
    var (endLine, endCol) = this.PositionOf(fold.EndOffset);
    if (endLine - startLine >= _PlaceholderTipLines) {
      endLine = startLine + _PlaceholderTipLines - 1;
      endCol = _lines[endLine].Length;
      return this.GetRange(startLine, startCol, endLine, endCol) + "\n" + TextTrim.Ellipsis;
    }

    return this.GetRange(startLine, startCol, endLine, endCol);
  }

  private void DisposeFoldState() {
    if (_foldState is not { } state)
      return;

    Cancel(ref state.Request);
    state.Timer?.Dispose();
    state.Timer = null;
  }
}
