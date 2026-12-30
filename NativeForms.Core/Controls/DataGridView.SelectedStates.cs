namespace Hawkynt.NativeForms;

// The Selected state in the state-changed events (#715): once someone listens to RowStateChanged, ColumnStateChanged
// or CellStateChanged, the grid keeps a snapshot of the selection and, on each selection change, reports every row,
// column and cell that left or joined it — deselected first, as WinForms does — before SelectionChanged. A grid nobody
// listens to that way keeps nothing.
public partial class DataGridView {
  private bool ReportsSelectedStates
      => this.GetHandler(_rowStateChangedEvent) is not null || this.GetHandler(_columnStateChangedEvent) is not null
         || this.GetHandler(_cellStateChangedEvent) is not null;

  /// <summary>Takes the first snapshot of the selection, when the first state-changed handler subscribes.</summary>
  private void StartReportingSelection() {
    if (this.ReportsSelectedStates)
      return;

    var state = this.RowSettings;
    state.ReportedRows = this.SelectedRowIndexes();
    state.ReportedColumns = this.SelectedColumnObjects();
    state.ReportedCells = this.OwnSelectedCellKeys();
  }

  /// <summary>Reports what the selection change deselected and selected, then keeps the new selection.</summary>
  private void ReportSelectedStates() {
    if (_rowState is not { ReportedRows: { } reportedRows } state || !this.ReportsSelectedStates)
      return;

    var rows = this.SelectedRowIndexes();
    var columns = this.SelectedColumnObjects();
    var cells = this.OwnSelectedCellKeys();
    var count = this.RowSourceCount;
    if (this.GetHandler(_rowStateChangedEvent) is not null) {
      foreach (var row in reportedRows)
        if (row < count && Array.IndexOf(rows, row) < 0)
          this.ReportRowStateChanged(row, DataGridViewElementStates.Selected);
      foreach (var row in rows)
        if (Array.IndexOf(reportedRows, row) < 0)
          this.ReportRowStateChanged(row, DataGridViewElementStates.Selected);
    }

    if (this.GetHandler(_columnStateChangedEvent) is not null && state.ReportedColumns is { } reportedColumns) {
      foreach (var column in reportedColumns)
        if (ReferenceEquals(column.DataGridView, this) && Array.IndexOf(columns, column) < 0)
          this.OnColumnStateChanged(column, DataGridViewElementStates.Selected);
      foreach (var column in columns)
        if (Array.IndexOf(reportedColumns, column) < 0)
          this.OnColumnStateChanged(column, DataGridViewElementStates.Selected);
    }

    if (this.GetHandler(_cellStateChangedEvent) is EventHandler<DataGridViewCellStateChangedEventArgs> handler && state.ReportedCells is { } reportedCells) {
      foreach (var key in reportedCells)
        if (Array.IndexOf(cells, key) < 0 && CellOf(key) is var (column, row) && row < count && column < _columns.Count)
          handler(this, new(DataGridViewCell.For(this, column, row), DataGridViewElementStates.Selected));
      foreach (var key in cells)
        if (Array.IndexOf(reportedCells, key) < 0 && CellOf(key) is var (column, row))
          handler(this, new(DataGridViewCell.For(this, column, row), DataGridViewElementStates.Selected));
    }

    (state.ReportedRows, state.ReportedColumns, state.ReportedCells) = (rows, columns, cells);
  }

  private static (int Column, int Row) CellOf(long key) => ((int)(uint)key, (int)(key >> 32));

  private bool IsColumnSelectedAsWhole(int columnIndex)
      => this.SelectionMode is DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect
         && this.CellSelection is { } selection && selection.Columns.Contains(columnIndex);

  /// <summary>The cells selected on their own, not through a selected row or column.</summary>
  private long[] OwnSelectedCellKeys() {
    if (this.SelectionMode is DataGridViewSelectionMode.FullRowSelect or DataGridViewSelectionMode.FullColumnSelect)
      return [];

    var keys = this.SelectedCellKeys();
    var own = new List<long>(keys.Length);
    foreach (var key in keys) {
      var (column, row) = CellOf(key);
      if (!this.IsRowSelectedAsWhole(row) && !this.IsColumnSelectedAsWhole(column))
        own.Add(key);
    }

    return [.. own];
  }
}
