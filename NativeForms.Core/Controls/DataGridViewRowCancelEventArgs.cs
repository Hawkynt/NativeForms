namespace Hawkynt.NativeForms;

/// <summary>
/// A row about to be deleted by the user (<see cref="DataGridView.UserDeletingRow"/>); setting
/// <see cref="Cancel"/> keeps it.
/// </summary>
public sealed class DataGridViewRowCancelEventArgs : EventArgs {
  /// <summary>Arguments for the row at <paramref name="rowIndex"/> holding <paramref name="item"/>, of no grid.</summary>
  public DataGridViewRowCancelEventArgs(int rowIndex, object? item) => (this.RowIndex, this.Item) = (rowIndex, item);

  /// <summary>Arguments for a row view, as WinForms' constructor of that shape.</summary>
  public DataGridViewRowCancelEventArgs(DataGridViewRow dataGridViewRow) {
    ArgumentNullException.ThrowIfNull(dataGridViewRow);
    (this.Row, this.RowIndex, this.Item) = (dataGridViewRow, dataGridViewRow.Index, dataGridViewRow.DataBoundItem);
  }

  internal DataGridViewRowCancelEventArgs(DataGridView grid, int rowIndex, object? item)
      : this(rowIndex, item) => this.Row = new(grid, rowIndex);

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; }

  /// <summary>The row item.</summary>
  public object? Item { get; }

  /// <summary>The row as a view, as WinForms' <c>Row</c>; <see langword="null"/> for arguments made with an index.</summary>
  public DataGridViewRow? Row { get; set; }

  /// <summary>Set by a handler to keep the row.</summary>
  public bool Cancel { get; set; }
}
