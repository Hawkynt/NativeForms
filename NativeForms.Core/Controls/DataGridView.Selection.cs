using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Selection modes and clipboard copy (#449). The row selection the grid always had is FullRowSelect; the
// cell, column and header modes keep their selected cells, rows and columns in one lazily made part, so a
// grid that stays in FullRowSelect pays nothing for them.
public partial class DataGridView {
  /// <summary>The selection mode, the copy mode and the cell-level selection, made on first use.</summary>
  private sealed class SelectionState {
    public DataGridViewSelectionMode Mode = DataGridViewSelectionMode.RowHeaderSelect;
    public DataGridViewClipboardCopyMode CopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;

    // Individually selected cells as sorted CellKey values, rows selected through their header and whole
    // columns, all by model index; AllCells stands for every cell after SelectAll in CellSelect.
    public readonly List<long> Cells = [];
    public readonly List<int> Rows = [];
    public readonly List<int> Columns = [];
    public bool AllCells;

    // The column end of the anchor a Shift gesture extends from; the row end is the grid's row anchor.
    public int AnchorColumn = -1;

    // The order the rows, columns and cells joined the selection, oldest first, which the Selected… collections
    // read back newest first as WinForms does; made when first needed.
    public List<int>? RowOrder;
    public List<int>? ColumnOrder;
    public List<long>? CellOrder;

    public void ClearOrder() {
      this.RowOrder?.Clear();
      this.ColumnOrder?.Clear();
      this.CellOrder?.Clear();
    }

    public bool IsEmpty => !this.AllCells && this.Cells.Count == 0 && this.Rows.Count == 0 && this.Columns.Count == 0;

    public void Clear() {
      this.Cells.Clear();
      this.Rows.Clear();
      this.Columns.Clear();
      this.AllCells = false;
    }
  }

  private SelectionState? _selection;

  /// <summary>
  /// What a press selects: single cells, or cells with whole rows through their headers
  /// (<see cref="DataGridViewSelectionMode.RowHeaderSelect"/>, the default, as in WinForms), whole rows, whole
  /// columns, or cells with columns through their headers. A selected row highlights across its columns, a
  /// selected cell on its own. Changing it clears the selection down to the current cell.
  /// </summary>
  public DataGridViewSelectionMode SelectionMode {
    get => _selection?.Mode ?? DataGridViewSelectionMode.RowHeaderSelect;
    set {
      if (value == this.SelectionMode)
        return;

      var state = _selection ??= new();
      state.Mode = value;
      state.Clear();
      if (_multiSelection is { } multi) {
        multi.Clear();
        if (_selectedRowIndex >= 0)
          multi.Add(_selectedRowIndex);
      }

      _anchorRowIndex = _selectedRowIndex;
      this.CollapseToCurrentCell(_selectedRowIndex);
      this.Invalidate();
      if (_selectedRowIndex >= 0)
        this.OnSelectionChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// Whether Ctrl+C copies the selection, and when the column header texts lead it. Defaults to
  /// <see cref="DataGridViewClipboardCopyMode.EnableWithAutoHeaderText"/>.
  /// </summary>
  public DataGridViewClipboardCopyMode ClipboardCopyMode {
    get => _selection?.CopyMode ?? DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
    set {
      if (value != this.ClipboardCopyMode)
        (_selection ??= new()).CopyMode = value;
    }
  }

  /// <summary>Whether the cell at <paramref name="columnIndex"/> (into <see cref="Columns"/>) and
  /// <paramref name="rowIndex"/> (into <see cref="Items"/>) is selected, through its row, its column or
  /// itself.</summary>
  public bool IsCellSelected(int columnIndex, int rowIndex) {
    if (rowIndex < 0 || rowIndex >= this.RowSourceCount || columnIndex < 0 || columnIndex >= _columns.Count)
      return false;

    return this.CellSelection is { } state
        ? IsSelectedIn(state, columnIndex, rowIndex)
        : this.IsRowSelected(rowIndex);
  }

  /// <summary>The selected cells as (column, row) model indices, row by row and left to right in model order.</summary>
  public IEnumerable<Point> SelectedCellAddresses {
    get {
      var rows = this.RowSourceCount;
      var columns = _columns.Count;
      if (this.CellSelection is not { } state) {
        for (var row = 0; row < rows; ++row)
          if (this.IsRowSelected(row))
            for (var column = 0; column < columns; ++column)
              yield return new(column, row);

        yield break;
      }

      if (state.AllCells || state.Columns.Count > 0 || state.Rows.Count > 0) {
        for (var row = 0; row < rows; ++row)
          for (var column = 0; column < columns; ++column)
            if (IsSelectedIn(state, column, row))
              yield return new(column, row);

        yield break;
      }

      for (var i = 0; i < state.Cells.Count; ++i) {
        var key = state.Cells[i];
        var row = (int)(key >> 32);
        var column = (int)(uint)key;
        if (row < rows && column < columns)
          yield return new(column, row);
      }
    }
  }

  /// <summary>Selects every row, column or cell the <see cref="SelectionMode"/> selects in. Does nothing
  /// without <see cref="MultiSelect"/>; Ctrl+A calls it.</summary>
  public void SelectAll() {
    if (!this.MultiSelect)
      return;

    var count = this.RowSourceCount;
    if (this.CellSelection is { } state) {
      state.Clear();
      switch (state.Mode) {
        case DataGridViewSelectionMode.RowHeaderSelect:
          for (var row = 0; row < count; ++row)
            if (this.IsRowNavigable(row))
              state.Rows.Add(row);
          break;
        case DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect:
          for (var column = 0; column < _columns.Count; ++column)
            state.Columns.Add(column);
          break;
        default:
          state.AllCells = true;
          break;
      }
    } else {
      var multi = _multiSelection ??= [];
      multi.Clear();
      for (var row = 0; row < count; ++row)
        if (this.IsRowNavigable(row))
          multi.Add(row);
    }

    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
  }

  /// <summary>Deselects everything. The current cell stays where it is, except in a single-row
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/> grid, whose selected row is its current row.</summary>
  public void ClearSelection() {
    if (this.CellSelection is { } state) {
      if (state.IsEmpty)
        return;

      state.Clear();
    } else if (this.MultiSelect && _multiSelection is { } multi) {
      if (multi.Count == 0)
        return;

      multi.Clear();
    } else {
      if (_selectedRowIndex < 0 || !this.ValidateRowChange())
        return;

      _selectedRowIndex = -1;
      _anchorRowIndex = -1;
    }

    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
  }

  /// <summary>Whether a press selects cells, columns or header bands instead of whole rows.</summary>
  private bool IsCellSelectionMode => this.SelectionMode != DataGridViewSelectionMode.FullRowSelect;

  /// <summary>The cell-level selection while a cell mode is on, made on first use; <see langword="null"/> in
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/>, whose selection is the rows.</summary>
  private SelectionState? CellSelection => this.IsCellSelectionMode ? _selection ??= new() : null;

  /// <summary>Whether a column header press selects its column instead of sorting.</summary>
  private bool SelectsColumnsFromHeader
      => this.SelectionMode is DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect;

  private static long CellKey(int columnIndex, int rowIndex) => ((long)rowIndex << 32) | (uint)columnIndex;

  private static bool IsSelectedIn(SelectionState state, int columnIndex, int rowIndex)
      => state.AllCells
         || state.Rows.BinarySearch(rowIndex) >= 0
         || state.Columns.BinarySearch(columnIndex) >= 0
         || state.Cells.BinarySearch(CellKey(columnIndex, rowIndex)) >= 0;

  /// <summary>In a cell mode, makes the cell at <paramref name="rowIndex"/> and the current column the whole
  /// selection (its column in <see cref="DataGridViewSelectionMode.FullColumnSelect"/>) and the anchor;
  /// <see langword="true"/> when that changed the selection.</summary>
  private bool CollapseToCurrentCell(int rowIndex) {
    if (this.CellSelection is not { } state)
      return false;

    var column = _columns.Count == 0 ? -1 : Math.Min(_currentColumnIndex, _columns.Count - 1);
    var has = rowIndex >= 0 && rowIndex < this.RowSourceCount && column >= 0;
    var wholeColumn = state.Mode == DataGridViewSelectionMode.FullColumnSelect;
    state.AnchorColumn = column;
    var same = !has
        ? state.IsEmpty
        : !state.AllCells && state.Rows.Count == 0 && (wholeColumn
            ? state.Cells.Count == 0 && state.Columns is [var only] && only == column
            : state.Columns.Count == 0 && state.Cells is [var key] && key == CellKey(column, rowIndex));
    if (same)
      return false;

    state.Clear();
    if (has) {
      if (wholeColumn)
        state.Columns.Add(column);
      else
        state.Cells.Add(CellKey(column, rowIndex));
    }

    return true;
  }

  /// <summary>
  /// Applies a press on a cell, or on a row header (<paramref name="columnIndex"/> -1), in a cell mode: a
  /// plain press selects that cell (its column in FullColumnSelect, its row from a header in
  /// RowHeaderSelect), Ctrl toggles it and Shift selects the range from the anchor, both with
  /// <see cref="MultiSelect"/>. A press that moves the current row validates the leave first.
  /// </summary>
  private void SelectCellWithModifiers(int rowIndex, int columnIndex, KeyModifiers modifiers) {
    var state = this.CellSelection!;
    if (rowIndex != _selectedRowIndex && !this.ValidateRowChange())
      return;

    var toggle = this.MultiSelect && (modifiers & KeyModifiers.Control) != 0;
    var extend = this.MultiSelect && (modifiers & KeyModifiers.Shift) != 0 && _anchorRowIndex >= 0 && _anchorRowIndex < this.RowSourceCount;
    if (columnIndex < 0) {
      if (state.Mode == DataGridViewSelectionMode.RowHeaderSelect) {
        this.SelectRowBand(state, rowIndex, toggle, extend);
        if (!extend)
          _anchorRowIndex = rowIndex;
        this.ApplyMultiSelection(rowIndex);
        return;
      }

      if (state.Mode == DataGridViewSelectionMode.FullColumnSelect) {
        this.ApplyMultiSelection(rowIndex); // the header press only moves the current row
        return;
      }

      // CellSelect and ColumnHeaderSelect have no row bands: the header stands for the row's first cell.
      this.EnsureDisplayMap();
      if (_displayMap is not [var first, ..])
        return;

      columnIndex = first;
    }

    extend &= state.AnchorColumn >= 0 && state.AnchorColumn < _columns.Count;
    if (state.Mode == DataGridViewSelectionMode.FullColumnSelect)
      this.SelectColumnBand(state, columnIndex, toggle, extend);
    else if (toggle) {
      this.MaterializeAllCells(state);
      var key = CellKey(columnIndex, rowIndex);
      var position = state.Cells.BinarySearch(key);
      if (position >= 0)
        state.Cells.RemoveAt(position);
      else
        state.Cells.Insert(~position, key);
    } else if (extend)
      this.SelectCellRectangle(state, _anchorRowIndex, state.AnchorColumn, rowIndex, columnIndex);
    else {
      state.Clear();
      state.Cells.Add(CellKey(columnIndex, rowIndex));
    }

    if (!extend) {
      _anchorRowIndex = rowIndex;
      state.AnchorColumn = columnIndex;
    }

    _currentColumnIndex = columnIndex; // reported with the row by the selection change
    this.ApplyMultiSelection(rowIndex);
  }

  /// <summary>Applies a column header press in FullColumnSelect or ColumnHeaderSelect: the column is selected
  /// as a cell press on it would in FullColumnSelect, and becomes the current column.</summary>
  private void SelectColumnFromHeader(int columnIndex, KeyModifiers modifiers) {
    var state = this.CellSelection!;
    var toggle = this.MultiSelect && (modifiers & KeyModifiers.Control) != 0;
    var extend = this.MultiSelect && (modifiers & KeyModifiers.Shift) != 0 && state.AnchorColumn >= 0 && state.AnchorColumn < _columns.Count;
    this.SelectColumnBand(state, columnIndex, toggle, extend);
    if (!extend)
      state.AnchorColumn = columnIndex;

    _currentColumnIndex = columnIndex;
    if (_selectedRowIndex >= 0)
      this.ApplyMultiSelection(_selectedRowIndex);
    else {
      this.Invalidate();
      this.OnSelectionChanged(EventArgs.Empty);
    }
  }

  private void SelectRowBand(SelectionState state, int rowIndex, bool toggle, bool extend) {
    if (toggle) {
      this.MaterializeAllCells(state);
      var position = state.Rows.BinarySearch(rowIndex);
      if (position >= 0)
        state.Rows.RemoveAt(position);
      else
        state.Rows.Insert(~position, rowIndex);
      return;
    }

    state.Clear();
    if (!extend) {
      state.Rows.Add(rowIndex);
      return;
    }

    this.EnsureSortMap();
    var from = this.ToDisplayIndex(_anchorRowIndex);
    var to = this.ToDisplayIndex(rowIndex);
    if (from < 0)
      from = to;
    if (from > to)
      (from, to) = (to, from);

    for (var display = from; display <= to; ++display) {
      var modelIndex = this.ToModelIndex(display);
      if (this.IsRowNavigable(modelIndex))
        state.Rows.Add(modelIndex);
    }

    state.Rows.Sort();
  }

  private void SelectColumnBand(SelectionState state, int columnIndex, bool toggle, bool extend) {
    if (toggle) {
      var position = state.Columns.BinarySearch(columnIndex);
      if (position >= 0)
        state.Columns.RemoveAt(position);
      else
        state.Columns.Insert(~position, columnIndex);
      return;
    }

    state.Clear();
    if (!extend) {
      state.Columns.Add(columnIndex);
      return;
    }

    this.EnsureDisplayMap();
    var map = _displayMap!;
    var from = Array.IndexOf(map, state.AnchorColumn);
    var to = Array.IndexOf(map, columnIndex);
    if (from > to)
      (from, to) = (to, from);

    for (var display = from; display <= to; ++display)
      state.Columns.Add(map[display]);

    state.Columns.Sort();
  }

  /// <summary>Replaces the selection with the cells of the display-order rectangle between two cells,
  /// skipping hidden, unselectable and merged rows.</summary>
  private void SelectCellRectangle(SelectionState state, int fromRow, int fromColumn, int toRow, int toColumn) {
    this.EnsureSortMap();
    this.EnsureDisplayMap();
    var map = _displayMap!;
    var rowStart = this.ToDisplayIndex(fromRow);
    var rowEnd = this.ToDisplayIndex(toRow);
    if (rowStart < 0)
      rowStart = rowEnd;
    if (rowStart > rowEnd)
      (rowStart, rowEnd) = (rowEnd, rowStart);

    var columnStart = Array.IndexOf(map, fromColumn);
    var columnEnd = Array.IndexOf(map, toColumn);
    if (columnStart > columnEnd)
      (columnStart, columnEnd) = (columnEnd, columnStart);

    state.Clear();
    for (var display = rowStart; display <= rowEnd; ++display) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.IsRowNavigable(modelIndex))
        continue;

      for (var d = columnStart; d <= columnEnd; ++d)
        state.Cells.Add(CellKey(map[d], modelIndex));
    }

    state.Cells.Sort();
  }

  /// <summary>Turns the every-cell flag SelectAll leaves into the cells themselves, so one can be toggled off.</summary>
  private void MaterializeAllCells(SelectionState state) {
    if (!state.AllCells)
      return;

    state.AllCells = false;
    var count = this.RowSourceCount;
    for (var row = 0; row < count; ++row)
      if (this.IsRowNavigable(row))
        for (var column = 0; column < _columns.Count; ++column)
          state.Cells.Add(CellKey(column, row));
  }

  /// <summary>Drops the cells and rows past the end once items went.</summary>
  private void TrimCellSelection(int rowCount) {
    if (_selection is not { } state)
      return;

    while (state.Rows.Count > 0 && state.Rows[^1] >= rowCount)
      state.Rows.RemoveAt(state.Rows.Count - 1);

    var limit = CellKey(0, rowCount);
    while (state.Cells.Count > 0 && state.Cells[^1] >= limit)
      state.Cells.RemoveAt(state.Cells.Count - 1);
  }

  /// <summary>The rows selected through their headers, which stand for the selected rows in a cell mode.</summary>
  private List<int>? HeaderSelectedRows => this.CellSelection?.Rows;

  /// <summary>Left/Right in a cell mode: moves the current cell along the display order, selecting it, or
  /// with Shift (and <see cref="MultiSelect"/>) the rectangle from the anchor to it.</summary>
  private bool MoveCurrentColumn(int steps, bool extend) {
    if (this.CellSelection is not { } state || _columns.Count == 0)
      return false;

    this.EnsureDisplayMap();
    var map = _displayMap!;
    var current = Array.IndexOf(map, Math.Min(_currentColumnIndex, _columns.Count - 1));
    var target = Math.Clamp(current + steps, 0, map.Length - 1);
    if (target == current)
      return true;

    _currentColumnIndex = map[target];
    this.EnsureColumnVisible(map[target]);
    if (_selectedRowIndex >= 0 && _selectedRowIndex < this.RowSourceCount) {
      if (extend && this.MultiSelect && _anchorRowIndex >= 0 && state.AnchorColumn >= 0 && state.Mode != DataGridViewSelectionMode.FullColumnSelect)
        this.SelectCellRectangle(state, _anchorRowIndex, state.AnchorColumn, _selectedRowIndex, _currentColumnIndex);
      else {
        _anchorRowIndex = _selectedRowIndex;
        this.CollapseToCurrentCell(_selectedRowIndex);
      }
    }

    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
    return true;
  }

  /// <summary>Scrolls horizontally so a scrolling column is fully on show; frozen columns always are.</summary>
  private void EnsureColumnVisible(int columnIndex) {
    var column = _columns[columnIndex];
    if (column.Frozen)
      return;

    var map = _displayMap!;
    var left = 0;
    for (var d = 0; d < map.Length && map[d] != columnIndex; ++d)
      if (!_columns[map[d]].Frozen)
        left += _columns[map[d]].Width;

    var scrollEdge = this.ContentLeft + this.FrozenWidth;
    var viewport = this.Width - (this.IsVerticalScrollBarVisible ? this.Theme.ScrollBarSize : 0) - scrollEdge;
    if (viewport <= 0)
      return;

    var offset = this.HorizontalOffset;
    if (left < offset)
      this.HorizontalOffset = left;
    else if (left + column.Width > offset + viewport)
      this.HorizontalOffset = left + column.Width - viewport;
  }

  /// <summary>Paints a cell that is selected on its own while its row is not, in the selection colours.</summary>
  private void PaintSelectedCell(IGraphics g, ITheme theme, DataGridViewColumn column, object? item, int modelIndex, Rectangle bounds,
      in DataGridViewCellStyle rowLevel) {
    var fill = this.PaintRowBackground(g, theme, bounds, rowLevel, this.DefaultCellStyle, selected: true, default, default);
    this.PaintCell(g, theme, column, item, modelIndex, bounds, selected: true, rowLevel, fill);
  }

  // --- Clipboard ---------------------------------------------------------------------------------

  /// <summary>
  /// The selection as clipboard text: tab-separated cells in display column order, one line per row in display
  /// order, lines joined with CR LF, each cell formatted through the usual display selectors. Whole rows
  /// (FullRowSelect) copy every column and merged rows their full-row text; selected columns copy every row;
  /// cells copy the rectangle around them, with the unselected cells inside it empty. The column header texts
  /// lead as <see cref="ClipboardCopyMode"/> says, and so do the row header cells, which copy empty, as in WinForms.
  /// Empty without a selection; Ctrl+C puts exactly this on the
  /// system clipboard through the backend.
  /// </summary>
  /// <exception cref="NotSupportedException"><see cref="ClipboardCopyMode"/> is
  /// <see cref="DataGridViewClipboardCopyMode.Disable"/>.</exception>
  public string GetClipboardContent() {
    var copyMode = this.ClipboardCopyMode;
    if (copyMode == DataGridViewClipboardCopyMode.Disable)
      throw new NotSupportedException("Copying to the clipboard is disabled by ClipboardCopyMode.");

    this.EnsureSortMap();
    this.EnsureDisplayMap();
    var always = copyMode == DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
    var auto = copyMode == DataGridViewClipboardCopyMode.EnableWithAutoHeaderText;
    return this.CellSelection is { } state
        ? this.CellClipboardContent(state, always, auto)
        : this.RowClipboardContent(always, auto);
  }

  private string RowClipboardContent(bool always, bool auto) {
    var rowHeaders = this.ShowRowHeaders && (always || auto); // WinForms: full rows always bring their header cell
    var builder = new StringBuilder();
    var map = _displayMap!;
    var count = this.RowSourceCount;
    var first = true;
    var everyRow = true;
    for (var display = 0; display < count; ++display) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.IsRowSelected(modelIndex)) {
        everyRow &= !this.IsRowNavigable(modelIndex);
        continue;
      }

      if (!first)
        builder.Append("\r\n");
      first = false;
      var item = this.GetRowItem(modelIndex);
      if (rowHeaders)
        builder.Append(this.RowHeaderText(item)).Append('\t'); // the row header cell's value, if it has one

      if (this.MergedTextOf(item) is { } mergedText) {
        builder.Append(mergedText);
        continue;
      }

      for (var d = 0; d < map.Length; ++d) {
        if (d > 0)
          builder.Append('\t');
        builder.Append(this.GetDisplayText(_columns[map[d]], item, modelIndex));
      }
    }

    if (first)
      return string.Empty;

    if (this.ShowColumnHeaders && (always || (auto && everyRow)))
      this.InsertHeaderLine(builder, 0, map.Length - 1, rowHeaders);

    return builder.ToString();
  }

  private string CellClipboardContent(SelectionState state, bool always, bool auto) {
    var map = _displayMap!;
    var count = this.RowSourceCount;
    if (map.Length == 0 || count == 0 || state.IsEmpty)
      return string.Empty;

    // The rectangle around the selection, in display order: a selected column spans every row, a selected
    // row every column.
    int rowStart = int.MaxValue, rowEnd = -1, columnStart = int.MaxValue, columnEnd = -1;
    if (state.AllCells || state.Columns.Count > 0) {
      rowStart = 0;
      rowEnd = count - 1;
    }

    if (state.AllCells || state.Rows.Count > 0) {
      columnStart = 0;
      columnEnd = map.Length - 1;
    }

    if (!state.AllCells) {
      foreach (var column in state.Columns)
        Widen(Array.IndexOf(map, column), ref columnStart, ref columnEnd);

      foreach (var row in state.Rows)
        if (row < count)
          Widen(this.ToDisplayIndex(row), ref rowStart, ref rowEnd);

      foreach (var key in state.Cells) {
        var row = (int)(key >> 32);
        if (row >= count)
          continue;

        Widen(this.ToDisplayIndex(row), ref rowStart, ref rowEnd);
        Widen(Array.IndexOf(map, (int)(uint)key), ref columnStart, ref columnEnd);
      }
    }

    if (rowEnd < 0 || columnEnd < 0)
      return string.Empty;

    // WinForms: a cell mode brings the row header cells when asked to always, and RowHeaderSelect also when a row
    // is selected as a whole.
    var rowHeaders = this.ShowRowHeaders
        && (always || (auto && state.Mode == DataGridViewSelectionMode.RowHeaderSelect && (state.AllCells || state.Rows.Count > 0)));
    var builder = new StringBuilder();
    var first = true;
    for (var display = rowStart; display <= rowEnd; ++display) {
      var modelIndex = this.ToModelIndex(display);
      var item = this.GetRowItem(modelIndex);
      if (this.IsRowHidden(item) || this.MergedTextOf(item) is not null)
        continue;

      if (!first)
        builder.Append("\r\n");
      first = false;
      if (rowHeaders)
        builder.Append(this.RowHeaderText(item)).Append('\t'); // the row header cell's value, if it has one

      for (var d = columnStart; d <= columnEnd; ++d) {
        if (d > columnStart)
          builder.Append('\t');
        if (IsSelectedIn(state, map[d], modelIndex))
          builder.Append(this.GetDisplayText(_columns[map[d]], item, modelIndex));
      }
    }

    if (first)
      return string.Empty;

    var headers = always || (auto && state.Mode switch {
      DataGridViewSelectionMode.FullColumnSelect => true,
      DataGridViewSelectionMode.ColumnHeaderSelect => state.Columns.Count > 0,
      _ => false,
    });
    if (this.ShowColumnHeaders && headers)
      this.InsertHeaderLine(builder, columnStart, columnEnd, rowHeaders);

    return builder.ToString();

    static void Widen(int value, ref int start, ref int end) {
      if (value < 0)
        return;
      if (value < start)
        start = value;
      if (value > end)
        end = value;
    }
  }

  /// <summary>Puts the header texts of the display columns from <paramref name="start"/> to
  /// <paramref name="end"/> in front of the copied lines, after the empty top-left header cell when the lines carry
  /// <paramref name="rowHeaders"/>.</summary>
  private void InsertHeaderLine(StringBuilder builder, int start, int end, bool rowHeaders) {
    var map = _displayMap!;
    var header = new StringBuilder();
    if (rowHeaders)
      header.Append('\t');

    for (var d = start; d <= end; ++d) {
      if (d > start)
        header.Append('\t');
      header.Append(_columns[map[d]].HeaderText);
    }

    header.Append("\r\n");
    builder.Insert(0, header.ToString());
  }
}
