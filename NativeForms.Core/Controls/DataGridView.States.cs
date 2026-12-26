using System.Drawing;

namespace Hawkynt.NativeForms;

// WinForms' element states of rows, columns and cells (#715): what DataGridViewRow.State, DataGridViewColumn.State and
// DataGridViewCell.InheritedState report, the collections' state queries (GetRowCount, GetFirstColumn, …) and the cell
// and column selection setters. Everything is read from the grid's own settings when asked; nothing is stored.
public partial class DataGridView {
  private const DataGridViewElementStates _KnownStates = DataGridViewElementStates.Displayed | DataGridViewElementStates.Frozen
      | DataGridViewElementStates.ReadOnly | DataGridViewElementStates.Resizable | DataGridViewElementStates.ResizableSet
      | DataGridViewElementStates.Selected | DataGridViewElementStates.Visible;

  /// <summary>A row's states: displayed, frozen, read only, resizable (and whether that is its own), selected, visible.</summary>
  internal DataGridViewElementStates RowStatesOf(int rowIndex) {
    var row = new DataGridViewRow(this, rowIndex);
    var states = DataGridViewElementStates.None;
    if (row.Visible)
      states |= DataGridViewElementStates.Visible;
    if (row.Frozen)
      states |= DataGridViewElementStates.Frozen;
    if (row.ReadOnly)
      states |= DataGridViewElementStates.ReadOnly;
    if (row.Resizable != DataGridViewTriState.NotSet)
      states |= DataGridViewElementStates.ResizableSet;
    if (row.Resizable == DataGridViewTriState.True || (row.Resizable == DataGridViewTriState.NotSet && this.AllowUserToResizeRows))
      states |= DataGridViewElementStates.Resizable;
    if (rowIndex < this.RowSourceCount && row.Selected)
      states |= DataGridViewElementStates.Selected;
    if (this.TryGetRowTop(rowIndex, out _, out _))
      states |= DataGridViewElementStates.Displayed;
    return states;
  }

  /// <summary>A column's states, as <see cref="RowStatesOf"/> gives a row's.</summary>
  internal DataGridViewElementStates ColumnStatesOf(int columnIndex) {
    var column = _columns[columnIndex];
    var states = DataGridViewElementStates.None;
    if (column.Visible)
      states |= DataGridViewElementStates.Visible;
    if (column.Frozen)
      states |= DataGridViewElementStates.Frozen;
    if (column.ReadOnly || this.ReadOnly)
      states |= DataGridViewElementStates.ReadOnly;
    if (column.Resizable != DataGridViewTriState.NotSet)
      states |= DataGridViewElementStates.ResizableSet;
    if (column.Resizable == DataGridViewTriState.True || (column.Resizable == DataGridViewTriState.NotSet && this.AllowUserToResizeColumns))
      states |= DataGridViewElementStates.Resizable;
    if (this.IsColumnSelectedAsWhole(columnIndex))
      states |= DataGridViewElementStates.Selected;
    if (column.Visible && this.TryGetColumnLeft(columnIndex, out _, out _, out _))
      states |= DataGridViewElementStates.Displayed;
    return states;
  }

  /// <summary>A cell's states: those of its row and column it shares (displayed, frozen, visible), read only, resizable
  /// and selected as WinForms' <c>InheritedState</c> combines them.</summary>
  internal DataGridViewElementStates CellStatesOf(int columnIndex, int rowIndex) {
    var row = this.RowStatesOf(rowIndex);
    var column = this.ColumnStatesOf(columnIndex);
    var states = row & column & (DataGridViewElementStates.Displayed | DataGridViewElementStates.Visible);
    states |= (row | column) & DataGridViewElementStates.Frozen;
    if (DataGridViewCell.For(this, columnIndex, rowIndex).ReadOnly)
      states |= DataGridViewElementStates.ReadOnly;
    if (((row | column) & DataGridViewElementStates.Resizable) != 0)
      states |= DataGridViewElementStates.Resizable;
    if (this.IsCellSelected(columnIndex, rowIndex))
      states |= DataGridViewElementStates.Selected;
    return states;
  }

  /// <summary>Whether a set of states has all of <paramref name="include"/> and none of <paramref name="exclude"/>.</summary>
  internal static bool HasStates(DataGridViewElementStates states, DataGridViewElementStates include, DataGridViewElementStates exclude) {
    if (((include | exclude) & ~_KnownStates) != 0)
      throw new ArgumentException("No element has such a state.", nameof(include));

    return (states & include) == include && (states & exclude) == 0;
  }

  /// <summary>Selects a whole column, or takes it out of the selection, in the column selection modes.</summary>
  /// <exception cref="InvalidOperationException">The selection mode does not select columns.</exception>
  internal void SetColumnSelected(int columnIndex, bool value) {
    if ((uint)columnIndex >= (uint)_columns.Count || value == this.IsColumnSelectedAsWhole(columnIndex))
      return;
    if (this.SelectionMode is not (DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect)) {
      if (value)
        throw new InvalidOperationException($"A column cannot be selected while SelectionMode is {this.SelectionMode}.");
      return;
    }

    var state = this.CellSelection!;
    if (value && !this.MultiSelect)
      state.Clear();
    Toggle(state.Columns, columnIndex, value);
    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
  }

  /// <summary>Selects one cell, or takes it out of the selection: its row in the row modes, its column in the column
  /// modes, the cell itself otherwise.</summary>
  internal void SetCellSelected(int columnIndex, int rowIndex, bool value) {
    if ((uint)rowIndex >= (uint)this.RowSourceCount || (uint)columnIndex >= (uint)_columns.Count || value == this.IsCellSelected(columnIndex, rowIndex))
      return;

    switch (this.SelectionMode) {
      case DataGridViewSelectionMode.FullRowSelect:
        this.SetRowSelected(rowIndex, value);
        return;
      case DataGridViewSelectionMode.FullColumnSelect:
        this.SetColumnSelected(columnIndex, value);
        return;
    }

    var state = this.CellSelection!;
    if (!value && (state.AllCells || state.Rows.BinarySearch(rowIndex) >= 0 || state.Columns.BinarySearch(columnIndex) >= 0))
      this.SpreadSelectionToCells(state);
    if (value && !this.MultiSelect)
      state.Clear();

    var key = CellKey(columnIndex, rowIndex);
    var position = state.Cells.BinarySearch(key);
    if (value && position < 0)
      state.Cells.Insert(~position, key);
    else if (!value && position >= 0)
      state.Cells.RemoveAt(position);

    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
  }

  /// <summary>Turns a selection held through all cells, rows or columns into the single cells it covers, so one of them
  /// can leave it.</summary>
  private void SpreadSelectionToCells(SelectionState state) {
    var rows = this.RowSourceCount;
    var keys = new List<long>();
    for (var row = 0; row < rows; ++row)
      for (var column = 0; column < _columns.Count; ++column)
        if (IsSelectedIn(state, column, row))
          keys.Add(CellKey(column, row));

    state.AllCells = false;
    state.Rows.Clear();
    state.Columns.Clear();
    state.Cells.Clear();
    state.Cells.AddRange(keys);
    state.Cells.Sort();
  }

  private static void Toggle(List<int> sorted, int index, bool value) {
    var position = sorted.BinarySearch(index);
    if (value && position < 0)
      sorted.Insert(~position, index);
    else if (!value && position >= 0)
      sorted.RemoveAt(position);
  }

  /// <summary>The size a cell's contents want: the widest of its text and the height of its row's contents.</summary>
  internal Size PreferredCellSize(int columnIndex, int rowIndex) {
    if (this.Backend is not { } backend)
      return new(-1, -1);

    var column = _columns[columnIndex];
    var text = rowIndex < this.RowSourceCount && this.TryGetRowItem(rowIndex, out var item) ? this.GetDisplayText(column, item, rowIndex) : string.Empty;
    var measured = backend.MeasureText(text, this.Font);
    return new(measured.Width + (_CellPadding * 2), Math.Max(this.RowHeight, measured.Height + (_CellPadding * 2)));
  }

  /// <summary>The bounds of the error glyph within a cell, relative to the cell; empty while the cell shows none.</summary>
  internal Rectangle CellErrorIconBounds(int columnIndex, int rowIndex) {
    if (!this.ShowCellErrors || DataGridViewCell.For(this, columnIndex, rowIndex).ErrorText.Length == 0)
      return Rectangle.Empty;

    var size = new Size(_columns[columnIndex].Width, this.GetRowViewHeight(rowIndex));
    const int glyph = 12;
    return new(Math.Max(0, size.Width - glyph - _CellPadding), Math.Max(0, (size.Height - glyph) / 2), glyph, glyph);
  }
}
