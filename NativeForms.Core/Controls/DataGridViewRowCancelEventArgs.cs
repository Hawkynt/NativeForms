namespace Hawkynt.NativeForms;

/// <summary>
/// A row about to be deleted by the user (<see cref="DataGridView.UserDeletingRow"/>); setting
/// <see cref="Cancel"/> keeps it.
/// </summary>
public sealed class DataGridViewRowCancelEventArgs(int rowIndex, object? item) : EventArgs {
  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The row item.</summary>
  public object? Item { get; } = item;

  /// <summary>Set by a handler to keep the row.</summary>
  public bool Cancel { get; set; }
}
