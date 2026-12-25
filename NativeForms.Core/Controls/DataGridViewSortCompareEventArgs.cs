namespace Hawkynt.NativeForms;

/// <summary>
/// Asks a <see cref="DataGridView.SortCompare"/> handler to order two rows of the sorted column: set
/// <see cref="SortResult"/> (negative, zero or positive for ascending order) and
/// <see cref="System.ComponentModel.HandledEventArgs.Handled"/>; an unhandled comparison falls back to the
/// column's own. One instance serves a whole sort.
/// </summary>
public sealed class DataGridViewSortCompareEventArgs(DataGridViewColumn column, object? cellValue1, object? cellValue2, int rowIndex1, int rowIndex2)
    : System.ComponentModel.HandledEventArgs {
  /// <summary>The column being sorted by.</summary>
  public DataGridViewColumn Column { get; } = column;

  /// <summary>The first row's value in <see cref="Column"/>, through its <see cref="DataGridViewColumn.ValueSelector"/>.</summary>
  public object? CellValue1 { get; private set; } = cellValue1;

  /// <summary>The second row's value in <see cref="Column"/>.</summary>
  public object? CellValue2 { get; private set; } = cellValue2;

  /// <summary>The first row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex1 { get; private set; } = rowIndex1;

  /// <summary>The second row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex2 { get; private set; } = rowIndex2;

  /// <summary>How the first row orders against the second in ascending order; the grid reverses it for
  /// descending.</summary>
  public int SortResult { get; set; }

  /// <summary>Points the instance at the next pair the sort compares.</summary>
  internal void Reset(object? cellValue1, object? cellValue2, int rowIndex1, int rowIndex2) {
    this.CellValue1 = cellValue1;
    this.CellValue2 = cellValue2;
    this.RowIndex1 = rowIndex1;
    this.RowIndex2 = rowIndex2;
    this.SortResult = 0;
    this.Handled = false;
  }
}
