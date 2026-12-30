namespace Hawkynt.NativeForms;

/// <summary>
/// A row a <see cref="DataGridView"/> event refers to (<see cref="DataGridView.UserAddedRow"/>,
/// <see cref="DataGridView.UserDeletedRow"/>, <see cref="DataGridView.DefaultValuesNeeded"/>): its index into
/// <see cref="DataGridView.Items"/> and its item — the WinForms row object's place.
/// </summary>
public sealed class DataGridViewRowEventArgs : EventArgs {
  private readonly DataGridView? _grid;
  private DataGridViewRow? _row;

  /// <summary>Arguments for the row at <paramref name="rowIndex"/> holding <paramref name="item"/>, of no grid.</summary>
  public DataGridViewRowEventArgs(int rowIndex, object? item) => (this.RowIndex, this.Item) = (rowIndex, item);

  /// <summary>Arguments for a row view, as WinForms' constructor of that shape.</summary>
  public DataGridViewRowEventArgs(DataGridViewRow dataGridViewRow) {
    ArgumentNullException.ThrowIfNull(dataGridViewRow);
    (_row, this.RowIndex, this.Item) = (dataGridViewRow, dataGridViewRow.Index, dataGridViewRow.DataBoundItem);
  }

  internal DataGridViewRowEventArgs(DataGridView grid, int rowIndex, object? item) : this(rowIndex, item) => _grid = grid;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>, at the time of the event.</summary>
  public int RowIndex { get; }

  /// <summary>The row item.</summary>
  public object? Item { get; }

  /// <summary>The row as a view, as WinForms' <c>Row</c>, made on first read; <see langword="null"/> for arguments made
  /// with an index and for a row already deleted (<see cref="DataGridView.UserDeletedRow"/>), whose <see cref="Item"/>
  /// remains.</summary>
  public DataGridViewRow? Row => _row ??= _grid is null ? null : new(_grid, this.RowIndex);
}
