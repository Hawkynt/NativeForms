namespace Hawkynt.NativeForms;

/// <summary>
/// A row a <see cref="DataGridView"/> event refers to (<see cref="DataGridView.UserAddedRow"/>,
/// <see cref="DataGridView.UserDeletedRow"/>, <see cref="DataGridView.DefaultValuesNeeded"/>): its index into
/// <see cref="DataGridView.Items"/> and its item — the WinForms row object's place.
/// </summary>
public sealed class DataGridViewRowEventArgs(int rowIndex, object? item) : EventArgs {
  /// <summary>The row's index into <see cref="DataGridView.Items"/>, at the time of the event.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The row item.</summary>
  public object? Item { get; } = item;
}
