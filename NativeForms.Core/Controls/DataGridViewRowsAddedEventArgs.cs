namespace Hawkynt.NativeForms;

/// <summary>Rows were added to a <see cref="DataGridView"/> (<see cref="DataGridView.RowsAdded"/>).</summary>
public sealed class DataGridViewRowsAddedEventArgs(int rowIndex, int rowCount) : EventArgs {
  /// <summary>The index of the first added row.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>How many rows were added.</summary>
  public int RowCount { get; } = rowCount;
}
