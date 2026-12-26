namespace Hawkynt.NativeForms;

/// <summary>A row's <see cref="DataGridViewRow.Frozen"/>, <see cref="DataGridViewRow.ReadOnly"/>,
/// <see cref="DataGridViewRow.Resizable"/> or <see cref="DataGridViewRow.Visible"/> changed, or its selection
/// (<see cref="DataGridView.RowStateChanged"/>).</summary>
public sealed class DataGridViewRowStateChangedEventArgs(DataGridViewRow row, DataGridViewElementStates stateChanged) : EventArgs {
  /// <summary>The row.</summary>
  public DataGridViewRow Row { get; } = row ?? throw new ArgumentNullException(nameof(row));

  /// <summary>The state that changed.</summary>
  public DataGridViewElementStates StateChanged { get; } = stateChanged;
}
