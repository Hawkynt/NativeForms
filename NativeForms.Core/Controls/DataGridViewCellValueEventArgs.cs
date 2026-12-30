namespace Hawkynt.NativeForms;

/// <summary>
/// A cell value in <see cref="DataGridView.VirtualMode"/>: the grid asks for it through
/// <see cref="DataGridView.CellValueNeeded"/> (set <see cref="Value"/>) and hands an edited one out through
/// <see cref="DataGridView.CellValuePushed"/>. Row indices refer to the virtual rows.
/// </summary>
public sealed class DataGridViewCellValueEventArgs : EventArgs {
  /// <summary>Creates the arguments for one cell.</summary>
  /// <param name="columnIndex">The column's index into <see cref="DataGridView.Columns"/>.</param>
  /// <param name="rowIndex">The row's index.</param>
  public DataGridViewCellValueEventArgs(int columnIndex, int rowIndex) => this.Reset(columnIndex, rowIndex, null);

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The row's index.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The cell's value: the one to show for <see cref="DataGridView.CellValueNeeded"/>, the edited one for
  /// <see cref="DataGridView.CellValuePushed"/>.</summary>
  public object? Value { get; set; }

  /// <summary>Readies the instance for another cell; the paint path reuses one rather than allocate per cell.</summary>
  internal void Reset(int columnIndex, int rowIndex, object? value) {
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
    this.Value = value;
  }
}
