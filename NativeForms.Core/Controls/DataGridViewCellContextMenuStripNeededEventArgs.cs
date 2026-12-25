namespace Hawkynt.NativeForms;

/// <summary>A cell is right-clicked (<see cref="DataGridView.CellContextMenuStripNeeded"/>): set
/// <see cref="ContextMenuStrip"/> to the menu it opens. A column header cell has <see cref="RowIndex"/> -1, a row header
/// cell <see cref="ColumnIndex"/> -1.</summary>
public sealed class DataGridViewCellContextMenuStripNeededEventArgs(int columnIndex, int rowIndex) : EventArgs {
  /// <summary>The column's index into <see cref="DataGridView.Columns"/>, -1 for a row header cell.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>, -1 for a column header cell.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The menu the cell opens; <see langword="null"/> falls back to its row's, its column's and the grid's.</summary>
  public ContextMenuStrip? ContextMenuStrip { get; set; }
}
