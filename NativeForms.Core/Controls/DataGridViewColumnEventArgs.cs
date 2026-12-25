namespace Hawkynt.NativeForms;

/// <summary>A column was added, removed or changed (<see cref="DataGridView.ColumnAdded"/> and its siblings).</summary>
public sealed class DataGridViewColumnEventArgs(DataGridViewColumn column) : EventArgs {
  /// <summary>The column.</summary>
  public DataGridViewColumn Column { get; } = column ?? throw new ArgumentNullException(nameof(column));
}
