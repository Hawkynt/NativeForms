namespace Hawkynt.NativeForms;

/// <summary>Rows were removed from a <see cref="DataGridView"/> (<see cref="DataGridView.RowsRemoved"/>).</summary>
public sealed class DataGridViewRowsRemovedEventArgs(int rowIndex, int rowCount) : EventArgs {
  /// <summary>The index the first removed row had.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>How many rows were removed.</summary>
  public int RowCount { get; } = rowCount;
}
