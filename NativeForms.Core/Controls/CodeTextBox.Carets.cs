using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Multiple carets, rectangular (column) selection and batched edits: every caret edits at once, and a
// command — or ApplyEdits — is one undo step.
public partial class CodeTextBox {
  /// <summary>The secondary carets and the rectangle, created on first use.</summary>
  private sealed class CaretState {
    public readonly List<CaretSelection> Secondary = [];
    public int PrimaryAnchorVirtual, PrimaryCaretVirtual;

    // A rectangular selection in (line, column) terms, columns counting into virtual space.
    public bool Rectangle;
    public int RectAnchorLine, RectAnchorColumn, RectCaretLine, RectCaretColumn;
    public bool RectDragging;
  }

  /// <summary>One caret's part of a command: replace [Start, End) with Text and put the caret
  /// CaretAfter characters after Start (plus VirtualAfter columns of virtual space).</summary>
  private readonly record struct CaretEdit(int Start, int End, string Text, int CaretAfter, int VirtualAfter = 0);

  private CaretState? _caretState;

  // An open batch: the steps recorded since BeginEdit, and the carets before it.
  private List<EditStep>? _batch;
  private int _batchDepth;
  private CaretSelection[]? _batchCarets;
  private bool _batchChanged;

  private CaretState Carets_ => _caretState ??= new();

  /// <summary>Whether more than one caret is active (or the caret sits in virtual space).</summary>
  private bool MultiCaret => _caretState is { } s && (s.Secondary.Count > 0 || s.PrimaryCaretVirtual > 0 || s.PrimaryAnchorVirtual > 0);

  /// <summary>The carets, the primary first, then the others in document order. Each has its own selection.</summary>
  public IReadOnlyList<CaretSelection> Carets {
    get {
      var result = new List<CaretSelection> { this.PrimarySelection };
      if (_caretState is { } state)
        result.AddRange(state.Secondary);

      return result;
    }
  }

  /// <summary>Replaces every caret: the first becomes the primary (the one that scrolls into view and
  /// that <see cref="SelectionStart"/> reports), the rest secondaries. Overlapping ones merge.</summary>
  /// <exception cref="ArgumentException">The list is empty.</exception>
  public void SetCarets(IReadOnlyList<CaretSelection> carets) {
    ArgumentNullException.ThrowIfNull(carets);
    if (carets.Count == 0)
      throw new ArgumentException("At least one caret is needed.", nameof(carets));

    var total = this.TextLength;
    var all = new CaretSelection[carets.Count];
    for (var i = 0; i < all.Length; ++i)
      all[i] = Clamp(carets[i], total);

    this.EndRectangle();
    this.SetAllCarets(all, 0);
    this.Invalidate();
  }

  /// <summary>Adds a caret at <paramref name="offset"/> (clamped); the existing carets stay.</summary>
  public void AddCaret(int offset) => this.AddSelection(new CaretSelection(offset));

  /// <summary>Adds a caret with a selection; it becomes the primary, the others stay.</summary>
  public void AddSelection(CaretSelection selection) {
    var carets = new List<CaretSelection> { Clamp(selection, this.TextLength) };
    carets.AddRange(this.Carets);
    this.SetCarets(carets);
  }

  /// <summary>Drops every caret but the primary — what Escape does.</summary>
  public void CollapseCarets() {
    if (_caretState is not { } state)
      return;

    state.Secondary.Clear();
    state.PrimaryAnchorVirtual = state.PrimaryCaretVirtual = 0;
    this.EndRectangle();
    this.Invalidate();
  }

  /// <summary>
  /// Selects the rectangle between two line/column corners: one caret per line, each selecting the
  /// columns between the corners. Columns may lie past a line's end (virtual space); typing or pasting
  /// there pads the line with spaces. The caret on <paramref name="caretLine"/> is the primary.
  /// </summary>
  public void SelectRectangle(int anchorLine, int anchorColumn, int caretLine, int caretColumn) {
    var state = this.Carets_;
    state.Rectangle = true;
    state.RectAnchorLine = Math.Clamp(anchorLine, 0, _lines.Count - 1);
    state.RectCaretLine = Math.Clamp(caretLine, 0, _lines.Count - 1);
    state.RectAnchorColumn = Math.Max(0, anchorColumn);
    state.RectCaretColumn = Math.Max(0, caretColumn);
    this.ApplyRectangle();
  }

  /// <summary>Applies several replacements as one edit and one undo step. Offsets refer to the text
  /// before the batch; the edits must not overlap. The caret ends after the last edit.</summary>
  /// <exception cref="ArgumentException">Two edits overlap or one lies outside the text.</exception>
  public void ApplyEdits(IReadOnlyList<TextEdit> edits) {
    ArgumentNullException.ThrowIfNull(edits);
    if (edits.Count == 0)
      return;

    var sorted = new List<TextEdit>(edits);
    sorted.Sort(static (a, b) => a.Offset.CompareTo(b.Offset));
    var total = this.TextLength;
    for (var i = 0; i < sorted.Count; ++i) {
      var edit = sorted[i];
      if (edit.Offset < 0 || edit.Length < 0 || edit.Offset + edit.Length > total)
        throw new ArgumentException("An edit lies outside the text.", nameof(edits));

      if (i > 0 && sorted[i - 1].Offset + sorted[i - 1].Length > edit.Offset)
        throw new ArgumentException("Edits overlap.", nameof(edits));
    }

    this.CollapseCarets();
    this.BeginEdit();
    var delta = 0;
    var caret = 0;
    foreach (var edit in sorted) {
      var text = Normalize(edit.NewText);
      var (startLine, startCol) = this.PositionOf(edit.Offset + delta);
      var (endLine, endCol) = this.PositionOf(edit.Offset + delta + edit.Length);
      this.Replace(startLine, startCol, endLine, endCol, text);
      caret = edit.Offset + delta + text.Length;
      delta += text.Length - edit.Length;
    }

    this.EndEdit();
    (_caretLine, _caretCol) = this.PositionOf(caret);
    this.ClearSelection();
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  // --- Batches ---------------------------------------------------------------------------------

  /// <summary>Opens a batch: the edits until the matching <see cref="EndEdit"/> are one undo step and
  /// raise <see cref="Control.TextChanged"/> once.</summary>
  private void BeginEdit() {
    if (_batchDepth++ > 0)
      return;

    _batch = [];
    _batchCarets = [.. this.Carets];
    _batchChanged = false;
  }

  private void EndEdit() {
    if (--_batchDepth > 0)
      return;

    var steps = _batch!;
    _batch = null;
    if (steps.Count > 0) {
      _redo?.Clear();
      (_undo ??= []).Add(new EditStep(steps[0].Offset, string.Empty, string.Empty, 0, 0, false, [.. steps], _batchCarets));
    }

    _batchCarets = null;
    if (_batchChanged)
      this.OnTextChanged(EventArgs.Empty);
  }

  /// <summary>Reverts (or re-applies) a batch's parts without recording them, raising
  /// <see cref="Control.TextChanged"/> once.</summary>
  private void ApplyGroup(EditStep[] group, bool undo) {
    this.BeginEdit();
    if (undo)
      for (var i = group.Length - 1; i >= 0; --i)
        this.ReplaceRange(group[i].Offset, group[i].Inserted.Length, group[i].Removed);
    else
      foreach (var step in group)
        this.ReplaceRange(step.Offset, step.Removed.Length, step.Inserted);

    this.EndEdit();
  }

  private void ReplaceRange(int offset, int length, string text) {
    var (startLine, startCol) = this.PositionOf(offset);
    var (endLine, endCol) = this.PositionOf(offset + length);
    this.Replace(startLine, startCol, endLine, endCol, text, record: false);
  }

  // --- Caret bookkeeping -----------------------------------------------------------------------

  private CaretSelection PrimarySelection
      => new(this.OffsetOf(_anchorLine, _anchorCol), this.OffsetOf(_caretLine, _caretCol), _caretState?.PrimaryAnchorVirtual ?? 0, _caretState?.PrimaryCaretVirtual ?? 0);

  private void SetPrimary(CaretSelection selection) {
    (_anchorLine, _anchorCol) = this.PositionOf(selection.Anchor);
    (_caretLine, _caretCol) = this.PositionOf(selection.Caret);
    if (_caretState is { } state) {
      state.PrimaryAnchorVirtual = selection.AnchorVirtual;
      state.PrimaryCaretVirtual = selection.CaretVirtual;
    } else if (selection.AnchorVirtual != 0 || selection.CaretVirtual != 0) {
      this.Carets_.PrimaryAnchorVirtual = selection.AnchorVirtual;
      this.Carets_.PrimaryCaretVirtual = selection.CaretVirtual;
    }
  }

  private static CaretSelection Clamp(CaretSelection c, int total)
      => c with { Anchor = Math.Clamp(c.Anchor, 0, total), Caret = Math.Clamp(c.Caret, 0, total), AnchorVirtual = Math.Max(0, c.AnchorVirtual), CaretVirtual = Math.Max(0, c.CaretVirtual) };

  /// <summary>The carets in document order and which of them is the primary.</summary>
  private List<CaretSelection> SortedCarets(out int primaryIndex) {
    var primary = this.PrimarySelection;
    var all = new List<CaretSelection> { primary };
    if (_caretState is { } state)
      all.AddRange(state.Secondary);

    all.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
    primaryIndex = all.IndexOf(primary);
    return all;
  }

  /// <summary>Sets every caret, merging those that coincide or whose selections overlap; the one at
  /// <paramref name="primaryIndex"/> (or what it merged into) stays the primary.</summary>
  private void SetAllCarets(IReadOnlyList<CaretSelection> carets, int primaryIndex) {
    var primary = carets[primaryIndex];
    var sorted = new List<CaretSelection>(carets);
    sorted.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));

    var merged = new List<CaretSelection>();
    var primaryMerged = primary;
    foreach (var c in sorted) {
      if (merged.Count > 0) {
        var last = merged[^1];
        var same = c.Start == last.Start && c.End == last.End && c.CaretVirtual == last.CaretVirtual && c.AnchorVirtual == last.AnchorVirtual;
        var overlap = c.Start < last.End || (c.IsEmpty && last.IsEmpty && same) || (c.Start == last.Start && (c.Length > 0 || last.Length > 0));
        if (same || overlap) {
          var union = last.Anchor <= last.Caret
              ? last with { Anchor = Math.Min(last.Start, c.Start), Caret = Math.Max(last.End, c.End) }
              : last with { Caret = Math.Min(last.Start, c.Start), Anchor = Math.Max(last.End, c.End) };
          if (last == primaryMerged || c == primaryMerged)
            primaryMerged = union;

          merged[^1] = union;
          continue;
        }
      }

      merged.Add(c);
    }

    this.SetPrimary(primaryMerged);
    if (merged.Count == 1 && primaryMerged.AnchorVirtual == 0 && primaryMerged.CaretVirtual == 0) {
      _caretState?.Secondary.Clear();
      return;
    }

    var state = this.Carets_;
    state.Secondary.Clear();
    var primaryTaken = false;
    foreach (var c in merged)
      if (!primaryTaken && c == primaryMerged)
        primaryTaken = true;
      else
        state.Secondary.Add(c);
  }

  /// <summary>Any single-caret action: drops the secondary carets and the rectangle.</summary>
  private void DropSecondaryCarets() {
    if (_caretState is not { } state)
      return;

    state.Secondary.Clear();
    state.PrimaryAnchorVirtual = state.PrimaryCaretVirtual = 0;
    state.Rectangle = state.RectDragging = false;
  }

  private void EndRectangle() {
    if (_caretState is { } state)
      state.Rectangle = state.RectDragging = false;
  }

  /// <summary>Turns the rectangle into one caret per line.</summary>
  private void ApplyRectangle() {
    var state = this.Carets_;
    var top = Math.Min(state.RectAnchorLine, state.RectCaretLine);
    var bottom = Math.Max(state.RectAnchorLine, state.RectCaretLine);
    var carets = new List<CaretSelection>();
    var primaryIndex = 0;
    for (var line = top; line <= bottom; ++line) {
      var length = _lines[line].Length;
      var anchor = this.OffsetOf(line, Math.Min(state.RectAnchorColumn, length));
      var caret = this.OffsetOf(line, Math.Min(state.RectCaretColumn, length));
      if (line == state.RectCaretLine)
        primaryIndex = carets.Count;

      carets.Add(new CaretSelection(anchor, caret, Math.Max(0, state.RectAnchorColumn - length), Math.Max(0, state.RectCaretColumn - length)));
    }

    this.SetAllCarets(carets, primaryIndex);
    state.Rectangle = true;
    _typingRun = false;
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>The column at client x on a line, counting past its end into virtual space by the average character width.</summary>
  private int ColumnAt(int line, int x) {
    var row = this.RowAt(line, 0);
    this.PositionInRow(row, x, nearest: true, out var hitLine, out var col, out _);
    if (hitLine != line || col < _lines[line].Length)
      return col;

    var endX = this.PixelOf(line, _lines[line].Length).X;
    return col + Math.Max(0, (int)Math.Round((x - endX) / (double)this.CharWidth));
  }

  // --- Commands --------------------------------------------------------------------------------

  /// <summary>Runs one command over every caret as one undo step: each caret's edit, in document order,
  /// computed on the text as the edits before it left it (the caret shifted to match); then the carets land where the edits put them and merge.</summary>
  private void EditCarets(Func<CaretSelection, CaretEdit> edit) {
    var all = this.SortedCarets(out var primaryIndex);
    var results = new CaretSelection[all.Count];
    var delta = 0;
    this.BeginEdit();
    for (var i = 0; i < all.Count; ++i) {
      var c = all[i];
      var e = edit(c with { Anchor = c.Anchor + delta, Caret = c.Caret + delta });
      var start = e.Start;
      var end = e.End;
      if (start != end || e.Text.Length > 0) {
        var (startLine, startCol) = this.PositionOf(start);
        var (endLine, endCol) = this.PositionOf(end);
        this.Replace(startLine, startCol, endLine, endCol, e.Text);
      }

      results[i] = new CaretSelection(start + e.CaretAfter, start + e.CaretAfter, e.VirtualAfter, e.VirtualAfter);
      delta += e.Text.Length - (e.End - e.Start);
    }

    this.EndEdit();
    this.EndRectangle();
    this.SetAllCarets(results, primaryIndex);
    _typingRun = false;
    this.EnsureCaretVisible();
    this.Invalidate();
  }

  /// <summary>Typing or pasting <paramref name="text"/> at every caret (replacing its selection; padding
  /// virtual space with spaces first).</summary>
  private void TypeAtCarets(string text) => this.EditCarets(c => {
    var pad = c.IsEmpty ? new string(' ', c.CaretVirtual) : string.Empty;
    return new CaretEdit(c.Start, c.End, pad + text, pad.Length + text.Length);
  });

  /// <summary>Pastes one clipboard line per caret when the counts match, else the whole text at each.</summary>
  private void PasteAtCarets(string text) {
    var parts = text.Split('\n');
    var count = (_caretState?.Secondary.Count ?? 0) + 1;
    if (parts.Length == count + 1 && parts[^1].Length == 0)
      Array.Resize(ref parts, count); // a trailing line break does not count as a line

    if (parts.Length != count) {
      this.TypeAtCarets(text);
      return;
    }

    var index = 0;
    this.EditCarets(c => {
      var part = parts[index++];
      var pad = c.IsEmpty ? new string(' ', c.CaretVirtual) : string.Empty;
      return new CaretEdit(c.Start, c.End, pad + part, pad.Length + part.Length);
    });
  }

  private void BackspaceAtCarets() => this.EditCarets(c => {
    if (!c.IsEmpty)
      return new CaretEdit(c.Start, c.End, string.Empty, 0);

    if (c.CaretVirtual > 0)
      return new CaretEdit(c.Start, c.Start, string.Empty, 0, c.CaretVirtual - 1);

    return c.Start > 0 ? new CaretEdit(c.Start - 1, c.Start, string.Empty, 0) : new CaretEdit(0, 0, string.Empty, 0);
  });

  private void DeleteAtCarets() => this.EditCarets(c => !c.IsEmpty ? new CaretEdit(c.Start, c.End, string.Empty, 0)
      : c.Start < this.TextLength && c.CaretVirtual == 0 ? new CaretEdit(c.Start, c.Start + 1, string.Empty, 0)
      : new CaretEdit(c.Start, c.Start, string.Empty, 0, c.CaretVirtual));

  private void NewLineAtCarets() => this.EditCarets(c => {
    var (line, col) = this.PositionOf(c.Start);
    var indent = LeadingWhitespace(_lines[line][..col]);
    var text = "\n" + indent;
    return new CaretEdit(c.Start, c.End, text, text.Length);
  });

  /// <summary>The selected texts in document order, one per line.</summary>
  private string SelectedTextOfCarets() {
    var all = this.SortedCarets(out _);
    var parts = new List<string>(all.Count);
    foreach (var c in all) {
      var (startLine, startCol) = this.PositionOf(c.Start);
      var (endLine, endCol) = this.PositionOf(c.End);
      parts.Add(this.GetRange(startLine, startCol, endLine, endCol));
    }

    return string.Join('\n', parts);
  }

  /// <summary>Moves every caret with the single-caret movement <paramref name="move"/>.</summary>
  private void MoveCarets(Action move) {
    var all = this.SortedCarets(out var primaryIndex);
    var results = new CaretSelection[all.Count];
    for (var i = 0; i < all.Count; ++i) {
      this.SetPrimaryPlain(all[i]);
      move();
      results[i] = new CaretSelection(this.OffsetOf(_anchorLine, _anchorCol), this.OffsetOf(_caretLine, _caretCol));
    }

    _caretState!.Secondary.Clear();
    _caretState.PrimaryAnchorVirtual = _caretState.PrimaryCaretVirtual = 0;
    this.EndRectangle();
    this.SetAllCarets(results, primaryIndex);
  }

  private void SetPrimaryPlain(CaretSelection c) {
    (_anchorLine, _anchorCol) = this.PositionOf(c.Anchor);
    (_caretLine, _caretCol) = this.PositionOf(c.Caret);
  }

  /// <summary>Adds a caret on the line above the topmost (or below the bottommost) caret, at its column.</summary>
  private void AddCaretVertically(int direction) {
    var all = this.SortedCarets(out _);
    var edge = direction < 0 ? all[0] : all[^1];
    var (line, col) = this.PositionOf(edge.Caret);
    var target = line + direction;
    if (target < 0 || target >= _lines.Count)
      return;

    var offset = this.OffsetOf(target, Math.Min(col + edge.CaretVirtual, _lines[target].Length));
    var carets = new List<CaretSelection>(this.Carets) { new(offset) };
    this.EndRectangle();
    this.SetAllCarets(carets, 0);
  }

  /// <summary>Alt+Shift+arrows: grows the rectangle (starting it at the caret) by one line or column.</summary>
  private void ExtendRectangle(int dLine, int dColumn) {
    var state = this.Carets_;
    if (!state.Rectangle) {
      state.RectAnchorLine = state.RectCaretLine = _caretLine;
      state.RectAnchorColumn = state.RectCaretColumn = _caretCol + state.PrimaryCaretVirtual;
    }

    state.RectCaretLine = Math.Clamp(state.RectCaretLine + dLine, 0, _lines.Count - 1);
    state.RectCaretColumn = Math.Max(0, state.RectCaretColumn + dColumn);
    this.ApplyRectangle();
  }

  /// <summary>
  /// The keys that act on every caret while there are several: typing keys, arrows, Home/End, Enter,
  /// Backspace/Delete, clipboard and Escape; plus Ctrl+Alt+Up/Down and Alt+Shift+arrows, which make
  /// several. <see langword="true"/> when handled.
  /// </summary>
  private bool HandleCaretKeys(KeyEventArgs e) {
    if (e.Control && e.Alt && e.KeyCode is Keys.Up or Keys.Down) {
      this.AddCaretVertically(e.KeyCode == Keys.Up ? -1 : 1);
      return true;
    }

    if (e.Alt && e.Shift && !e.Control) {
      switch (e.KeyCode) {
        case Keys.Up: this.ExtendRectangle(-1, 0); return true;
        case Keys.Down: this.ExtendRectangle(1, 0); return true;
        case Keys.Left: this.ExtendRectangle(0, -1); return true;
        case Keys.Right: this.ExtendRectangle(0, 1); return true;
      }
    }

    if (!this.MultiCaret)
      return false;

    switch (e.KeyCode) {
      case Keys.Escape: this.CollapseCarets(); return true;
      case Keys.Left: this.MoveCarets(() => this.MoveCaret(0, -1, e.Shift)); return true;
      case Keys.Right: this.MoveCarets(() => this.MoveCaret(0, 1, e.Shift)); return true;
      case Keys.Up when !e.Control: this.MoveCarets(() => this.MoveCaret(-1, 0, e.Shift)); return true;
      case Keys.Down when !e.Control: this.MoveCarets(() => this.MoveCaret(1, 0, e.Shift)); return true;
      case Keys.Home: this.MoveCarets(() => this.MoveCaretTo(_caretLine, 0, e.Shift)); return true;
      case Keys.End: this.MoveCarets(() => this.MoveCaretTo(_caretLine, _lines[_caretLine].Length, e.Shift)); return true;
      case Keys.Enter: this.NewLineAtCarets(); return true;
      case Keys.Tab: this.TypeAtCarets(new string(' ', this.TabWidth)); return true;
      case Keys.Back: this.BackspaceAtCarets(); return true;
      case Keys.Delete when !e.Shift: this.DeleteAtCarets(); return true;
      case Keys.PageUp or Keys.PageDown: this.DropSecondaryCarets(); return false;
    }

    return false;
  }

  /// <summary>Ctrl+click adds a caret, Alt+press starts a rectangular drag; <see langword="true"/> when handled.</summary>
  private bool HandleCaretMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return false;

    if (e.Control && !e.Alt) {
      this.CaretFromPoint(e.X, e.Y, out var line, out var col);
      var carets = new List<CaretSelection> { new(this.OffsetOf(line, col)) };
      carets.AddRange(this.Carets);
      this.EndRectangle();
      this.SetAllCarets(carets, 0);
      _typingRun = false;
      this.Invalidate();
      return true;
    }

    if (e.Alt) {
      this.CaretFromPoint(e.X, e.Y, out var line, out _);
      var state = this.Carets_;
      state.RectAnchorLine = state.RectCaretLine = line;
      state.RectAnchorColumn = state.RectCaretColumn = this.ColumnAt(line, e.X);
      state.RectDragging = true;
      this.ApplyRectangle();
      return true;
    }

    this.DropSecondaryCarets();
    return false;
  }

  /// <summary>An Alt+drag in progress follows the pointer; <see langword="true"/> when one is.</summary>
  private bool HandleCaretMouseMove(MouseEventArgs e) {
    if (_caretState is not { RectDragging: true } state)
      return false;

    this.CaretFromPoint(e.X, e.Y, out var line, out _);
    state.RectCaretLine = line;
    state.RectCaretColumn = this.ColumnAt(line, e.X);
    this.ApplyRectangle();
    state.RectDragging = true;
    return true;
  }

  private void EndCaretDrag() {
    if (_caretState is { } state)
      state.RectDragging = false;
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <summary>Fills the secondary carets' selections on a piece of a line, virtual space included.</summary>
  private void PaintSecondarySelections(IGraphics g, ITheme theme, int lineIndex, int from, int to, int x0, int y, int charWidth, int lineHeight, bool rowEnd) {
    if (_caretState is not { } state)
      return;

    foreach (var c in state.Secondary)
      this.PaintSelectionRange(g, theme, c, lineIndex, from, to, x0, y, charWidth, lineHeight, rowEnd);

    if (state.PrimaryAnchorVirtual > 0 || state.PrimaryCaretVirtual > 0)
      this.PaintSelectionRange(g, theme, this.PrimarySelection, lineIndex, from, to, x0, y, charWidth, lineHeight, rowEnd, virtualOnly: true);
  }

  /// <summary>Fills one caret's selection on a piece of a line; a selection reaching into virtual space
  /// (a rectangle over a short line) extends past the line's end by its virtual columns.</summary>
  private void PaintSelectionRange(IGraphics g, ITheme theme, CaretSelection c, int lineIndex, int from, int to, int x0, int y, int charWidth, int lineHeight, bool rowEnd, bool virtualOnly = false) {
    if (c.IsEmpty && c.AnchorVirtual == c.CaretVirtual)
      return;

    var (startLine, startCol) = this.PositionOf(c.Start);
    var (endLine, endCol) = this.PositionOf(c.End);
    if (lineIndex < startLine || lineIndex > endLine)
      return;

    var line = _lines[lineIndex];
    var startVirtual = c.Anchor <= c.Caret ? c.AnchorVirtual : c.CaretVirtual;
    var endVirtual = c.Anchor <= c.Caret ? c.CaretVirtual : c.AnchorVirtual;
    if (c.IsEmpty)
      (startVirtual, endVirtual) = (Math.Min(c.AnchorVirtual, c.CaretVirtual), Math.Max(c.AnchorVirtual, c.CaretVirtual));

    var selFrom = Math.Max(from, lineIndex == startLine ? startCol : 0);
    var selTo = Math.Min(to, lineIndex == endLine ? endCol : line.Length);
    if (selTo < selFrom)
      return;

    if (virtualOnly) {
      // The primary's real part is painted by PaintSelection; only the part past the line's end is left.
      if (!rowEnd || lineIndex != endLine)
        return;

      var endX = this.ColumnX(line, from, selTo, x0);
      var left = endX + (c.IsEmpty ? startVirtual * charWidth : 0);
      var width = endVirtual * charWidth - (left - endX);
      if (width > 0)
        g.FillRectangle(theme.SelectionBackground, new Rectangle(left, y, width, lineHeight));

      return;
    }

    var x = this.ColumnX(line, from, selFrom, x0) + (lineIndex == startLine && rowEnd ? startVirtual * charWidth : 0);
    var right = this.ColumnX(line, from, selTo, x0) + (lineIndex == endLine && rowEnd ? endVirtual * charWidth : 0);
    if (rowEnd && lineIndex != endLine)
      right += charWidth;

    if (right > x)
      g.FillRectangle(theme.SelectionBackground, new Rectangle(x, y, right - x, lineHeight));
  }

  /// <summary>Draws the secondary carets (and the primary's virtual offset).</summary>
  private void PaintSecondaryCarets(IGraphics g, ITheme theme, int lineHeight) {
    if (_caretState is not { } state)
      return;

    foreach (var c in state.Secondary) {
      var (line, col) = this.PositionOf(c.Caret);
      var p = this.PixelOf(line, col);
      var x = p.X + (c.CaretVirtual * this.CharWidth);
      if (p.Y >= 0 && p.Y < this.Height)
        g.DrawLine(theme.ControlText, x, p.Y + 1, x, p.Y + lineHeight - 1);
    }
  }

  /// <summary>The primary caret's extra x for virtual space.</summary>
  private int PrimaryVirtualX => (_caretState?.PrimaryCaretVirtual ?? 0) * this.CharWidth;
}
