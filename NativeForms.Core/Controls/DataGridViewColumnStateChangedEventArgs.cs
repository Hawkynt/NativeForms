namespace Hawkynt.NativeForms;

/// <summary>A column's <see cref="DataGridViewColumn.Frozen"/>, <see cref="DataGridViewColumn.ReadOnly"/>,
/// <see cref="DataGridViewColumn.Resizable"/> or <see cref="DataGridViewColumn.Visible"/> changed, or its selection
/// (<see cref="DataGridView.ColumnStateChanged"/>).</summary>
public sealed class DataGridViewColumnStateChangedEventArgs(DataGridViewColumn column, DataGridViewElementStates stateChanged) : EventArgs {
  /// <summary>The column.</summary>
  public DataGridViewColumn Column { get; } = column ?? throw new ArgumentNullException(nameof(column));

  /// <summary>The state that changed.</summary>
  public DataGridViewElementStates StateChanged { get; } = stateChanged;
}
