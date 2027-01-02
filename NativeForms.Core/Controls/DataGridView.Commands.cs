using System.Collections;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// WinForms' edit, selection count, sizing and sort calls that work on the current cell or the whole grid (#715):
// BeginEdit(bool), EndEdit, CommitEdit(context), RefreshEdit, AreAllCellsSelected, GetCellCount, the AutoResize…
// overloads and Sort(IComparer). Each reuses the grid's own edit, measure and sort paths.
public partial class DataGridView {
  /// <summary>Puts the current cell into edit mode, as <see cref="BeginEdit(int, int)"/> does for it, then selects the
  /// editor's whole text or puts the caret at its end.</summary>
  /// <returns>Whether the cell edits.</returns>
  public bool BeginEdit(bool selectAll) {
    var rowIndex = this.CurrentCellRowIndex;
    if (rowIndex < 0 || !this.BeginEdit(rowIndex, _currentColumnIndex))
      return false;

    (this.EditingControl as IDataGridViewEditingControl)?.PrepareEditingControlForEdit(selectAll);
    return true;
  }

  /// <summary>Stores the active edit and leaves edit mode: <see cref="CommitEdit()"/> under its WinForms name.</summary>
  /// <returns><see langword="false"/> when validation keeps the cell in edit mode.</returns>
  public bool EndEdit() => this.CommitEditCore(leave: true);

  /// <summary>Stores the active edit and leaves edit mode; the context is not needed, as an error goes to
  /// <see cref="DataError"/> either way.</summary>
  public bool EndEdit(DataGridViewDataErrorContexts context) => this.CommitEditCore(leave: true);

  /// <summary>Stores the active edit, as WinForms' <c>CommitEdit</c> does, and keeps the cell in edit mode:
  /// <see cref="CellValueChanged"/> follows and <see cref="IsCurrentCellDirty"/> turns false.</summary>
  /// <returns><see langword="false"/> when validation refuses the value.</returns>
  public bool CommitEdit(DataGridViewDataErrorContexts context) => this.CommitEditCore(leave: false);

  /// <summary>Puts the cell's stored value back into the active editor, dropping what was typed; the cell stays in edit
  /// mode.</summary>
  /// <returns><see langword="true"/>.</returns>
  public bool RefreshEdit() {
    if (!this.IsEditing)
      return true;

    var column = _columns[_editColumnIndex];
    var item = this.GetRowItem(_editRowIndex);
    switch (column.Kind) {
      case DataGridViewColumnKind.Text or DataGridViewColumnKind.MaskedText when _textEditor is { } text:
        text.Text = item is null ? string.Empty : this.GetEditText(column, item);
        break;
      case DataGridViewColumnKind.NumericUpDown when _numericEditor is { } numeric && item is not null:
        numeric.Value = column.NumberSelector!(item);
        break;
      case DataGridViewColumnKind.TimePicker when _timeEditor is { } time && item is not null:
        time.Value = column.TimeSelector!(item);
        break;
      case DataGridViewColumnKind.DomainUpDown when _domainEditor is { } domain && _editChoices is { } choices:
        domain.SelectedIndex = this.ChoiceIndexOf(column, choices, item);
        break;
      case DataGridViewColumnKind.ComboBox when _pipeline?.ComboEditor is { } combo && _editChoices is { } comboChoices:
        combo.SelectedIndex = this.ChoiceIndexOf(column, comboChoices, item);
        break;
    }

    this.ResetEditDirty();
    (this.EditingControl as IDataGridViewEditingControl)?.PrepareEditingControlForEdit(selectAll: true);
    this.Invalidate();
    return true;
  }

  /// <summary>Whether every cell is selected; <paramref name="includeInvisibleCells"/> counts the cells of hidden rows
  /// and columns too. <see langword="false"/> for a grid without cells.</summary>
  public bool AreAllCellsSelected(bool includeInvisibleCells) {
    var any = false;
    var rows = this.RowSourceCount;
    for (var row = 0; row < rows; ++row) {
      if (!includeInvisibleCells && !this.IsRowShown(row))
        continue;

      for (var column = 0; column < _columns.Count; ++column) {
        if (!includeInvisibleCells && !_columns[column].Visible)
          continue;
        if (!this.IsCellSelected(column, row))
          return false;
        any = true;
      }
    }

    return any;
  }

  /// <summary>How many cells have every state of <paramref name="includeFilter"/>; <see cref="DataGridViewElementStates.None"/>
  /// counts them all.</summary>
  /// <exception cref="ArgumentException">The filter holds <see cref="DataGridViewElementStates.ResizableSet"/>, which a
  /// cell never has.</exception>
  public int GetCellCount(DataGridViewElementStates includeFilter) {
    const DataGridViewElementStates known = DataGridViewElementStates.Displayed | DataGridViewElementStates.Frozen | DataGridViewElementStates.ReadOnly
        | DataGridViewElementStates.Resizable | DataGridViewElementStates.Selected | DataGridViewElementStates.Visible;
    if ((includeFilter & ~known) != 0)
      throw new ArgumentException("A cell has no such state.", nameof(includeFilter));

    var rows = this.DisplayRowCount;
    if (includeFilter == DataGridViewElementStates.None)
      return rows * _columns.Count;

    var count = 0;
    for (var row = 0; row < rows; ++row) {
      var view = new DataGridViewRow(this, row);
      for (var columnIndex = 0; columnIndex < _columns.Count; ++columnIndex)
        if (this.CellHasStates(view, columnIndex, includeFilter))
          ++count;
    }

    return count;
  }

  /// <summary>Sizes every visible column to its contents, as <see cref="AutoResizeColumn(int)"/> does one.</summary>
  public void AutoResizeColumns() => this.AutoResizeColumns(DataGridViewAutoSizeColumnMode.AllCells);

  /// <summary>Sizes every visible column once by <paramref name="autoSizeColumnsMode"/>; <see cref="DataGridViewAutoSizeColumnMode.None"/>
  /// leaves them.</summary>
  /// <exception cref="ArgumentException">The mode is <see cref="DataGridViewAutoSizeColumnMode.Fill"/>, which is no
  /// one-shot size.</exception>
  public void AutoResizeColumns(DataGridViewAutoSizeColumnMode autoSizeColumnsMode) {
    if (autoSizeColumnsMode == DataGridViewAutoSizeColumnMode.Fill)
      throw new ArgumentException("Fill is no one-shot size.", nameof(autoSizeColumnsMode));
    if (autoSizeColumnsMode == DataGridViewAutoSizeColumnMode.None)
      return;

    for (var i = 0; i < _columns.Count; ++i)
      if (_columns[i].Visible)
        this.AutoResizeColumn(i);
  }

  /// <summary>Sizes every visible column once; rows keep their heights either way, so <paramref name="fixedHeight"/>
  /// changes nothing.</summary>
  protected void AutoResizeColumns(DataGridViewAutoSizeColumnMode autoSizeColumnsMode, bool fixedHeight) => this.AutoResizeColumns(autoSizeColumnsMode);

  /// <summary>Sizes every row to its contents, as <see cref="AutoResizeRow(int)"/> does one.</summary>
  public void AutoResizeRows() => this.AutoResizeRows(0, this.RowSourceCount, DataGridViewAutoSizeRowMode.AllCells, fixedWidth: true);

  /// <summary>Sizes every row once by <paramref name="autoSizeRowsMode"/>.</summary>
  /// <exception cref="ArgumentException">The mode is <see cref="DataGridViewAutoSizeRowsMode.None"/>.</exception>
  public void AutoResizeRows(DataGridViewAutoSizeRowsMode autoSizeRowsMode) {
    if (autoSizeRowsMode == DataGridViewAutoSizeRowsMode.None)
      throw new ArgumentException("None sizes nothing.", nameof(autoSizeRowsMode));

    this.AutoResizeRows();
  }

  /// <summary>Sizes every row once; columns keep their widths either way, so <paramref name="fixedWidth"/> changes
  /// nothing.</summary>
  protected void AutoResizeRows(DataGridViewAutoSizeRowsMode autoSizeRowsMode, bool fixedWidth) => this.AutoResizeRows(autoSizeRowsMode);

  /// <summary>Sizes <paramref name="rowsCount"/> rows from <paramref name="rowIndexStart"/> once:
  /// <see cref="DataGridViewAutoSizeRowMode.RowHeader"/> to the one line a row header shows, the cell modes to the
  /// tallest wrapped cell.</summary>
  protected void AutoResizeRows(int rowIndexStart, int rowsCount, DataGridViewAutoSizeRowMode autoSizeRowMode, bool fixedWidth) {
    ArgumentOutOfRangeException.ThrowIfNegative(rowIndexStart);
    ArgumentOutOfRangeException.ThrowIfNegative(rowsCount);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(rowIndexStart + rowsCount, this.RowSourceCount, nameof(rowsCount));
    for (var row = rowIndexStart; row < rowIndexStart + rowsCount; ++row)
      if (autoSizeRowMode == DataGridViewAutoSizeRowMode.RowHeader)
        new DataGridViewRow(this, row).Height = this.RowHeight;
      else
        this.AutoResizeRow(row);
  }

  /// <summary>Sizes the column header row once to its tallest caption, wrapped to its column when the header style
  /// wraps. Does nothing before the grid is realized.</summary>
  public void AutoResizeColumnHeadersHeight() => this.SizeColumnHeaders(-1);

  /// <summary>Sizes the column header row once; the row and column headers keep their widths either way.</summary>
  protected void AutoResizeColumnHeadersHeight(bool fixedRowHeadersWidth, bool fixedColumnsWidth) => this.SizeColumnHeaders(-1);

  /// <summary>Grows the column header row once to fit one column's caption.</summary>
  public void AutoResizeColumnHeadersHeight(int columnIndex) {
    this.CheckColumnIndex(columnIndex, allowHeader: false);
    this.SizeColumnHeaders(columnIndex);
  }

  /// <summary>Grows the column header row once to fit one column's caption; the headers keep their widths.</summary>
  protected void AutoResizeColumnHeadersHeight(int columnIndex, bool fixedRowHeadersWidth, bool fixedColumnWidth) => this.AutoResizeColumnHeadersHeight(columnIndex);

  /// <summary>Orders the rows by <paramref name="comparer"/>, which compares two <see cref="DataGridViewRow"/>s; ties
  /// keep the items' order. The order holds, rows added later sorted in, until a column sorts. <see cref="Items"/>
  /// is not reordered.</summary>
  /// <exception cref="InvalidOperationException">The grid is virtual, so its rows are sorted at the source.</exception>
  public void Sort(IComparer comparer) {
    ArgumentNullException.ThrowIfNull(comparer);
    if (this.VirtualMode)
      throw new InvalidOperationException("A virtual grid's rows are sorted at the source.");

    this.Sort(null, SortOrder.None);
    this.Pipeline.RowComparer = comparer;
    _sortDirty = true;
    this.EnsureSortMap();
    if (this.GetHandler(_sortedEvent) is not null)
      this.OnSorted(EventArgs.Empty);
    this.Invalidate();
  }

  /// <summary>Orders the display→model map by a row comparer, ties in model order.</summary>
  private void RebuildSortMap(IComparer comparer, int count) {
    var map = _sortMap is { } existing && existing.Length == count ? existing : new int[count];
    for (var i = 0; i < count; ++i)
      map[i] = i;

    Array.Sort(map, (a, b) => {
      var result = comparer.Compare(new DataGridViewRow(this, a), new DataGridViewRow(this, b));
      return result != 0 ? result : a - b;
    });
    _sortMap = map;
    _sortDirty = false;
    this.OnRowOrderChanged();
  }

  /// <summary>The current cell's row, or -1.</summary>
  private int CurrentCellRowIndex => _selectedRowIndex;

  /// <summary>The edit holds the stored value again: not dirty, nor its editing control.</summary>
  private void ResetEditDirty() {
    if (this.EditingControl is IDataGridViewEditingControl editing)
      editing.EditingControlValueChanged = false;
    this.NotifyCurrentCellDirty(false);
  }

  /// <summary>The index of the choice holding the cell's value, or -1.</summary>
  private int ChoiceIndexOf(DataGridViewColumn column, IReadOnlyList<object?> choices, object? item) {
    var current = item is null ? null : this.CellValue(column, item);
    for (var i = 0; i < choices.Count; ++i)
      if (Equals(column.ChoiceValue(choices[i]), current))
        return i;

    return -1;
  }

  /// <summary>Whether a row shows: not hidden by its setting or the hiding selector.</summary>
  private bool IsRowShown(int rowIndex) => !this.TryGetRowItem(rowIndex, out var item) || !this.IsRowHidden(item);

  /// <summary>Whether a cell has every state of the filter.</summary>
  private bool CellHasStates(DataGridViewRow row, int columnIndex, DataGridViewElementStates filter) {
    var column = _columns[columnIndex];
    var rowIndex = row.Index;
    if ((filter & DataGridViewElementStates.Visible) != 0 && !(column.Visible && row.Visible))
      return false;
    if ((filter & DataGridViewElementStates.Frozen) != 0 && !(column.Frozen || row.Frozen))
      return false;
    if ((filter & DataGridViewElementStates.Selected) != 0 && !this.IsCellSelected(columnIndex, rowIndex))
      return false;
    if ((filter & DataGridViewElementStates.ReadOnly) != 0 && !new DataGridViewCell(this, columnIndex, rowIndex).ReadOnly)
      return false;
    if ((filter & DataGridViewElementStates.Resizable) != 0 && column.Resizable != DataGridViewTriState.True && row.Resizable != DataGridViewTriState.True)
      return false;
    if ((filter & DataGridViewElementStates.Displayed) != 0 && this.GetCellBounds(rowIndex, columnIndex).IsEmpty)
      return false;

    return true;
  }

  /// <summary>Sets <see cref="ColumnHeaderHeight"/> once to what the captions need: all of them, or (growing only)
  /// one column's.</summary>
  private void SizeColumnHeaders(int columnIndex) {
    if (this.Backend is not { } backend)
      return;

    var height = this.MeasuredHeaderHeight(backend, null, columnIndex);
    if (columnIndex < 0 || height > this.ColumnHeaderHeight)
      this.ColumnHeaderHeight = height;
  }
}

/// <summary>Which cells of a row size it, for the protected <see cref="DataGridView"/> row sizing.</summary>
public enum DataGridViewAutoSizeRowMode {
  /// <summary>The row header only.</summary>
  RowHeader = 1,

  /// <summary>The cells, not the row header.</summary>
  AllCellsExceptHeader = 2,

  /// <summary>The cells and the row header.</summary>
  AllCells = 3,
}
