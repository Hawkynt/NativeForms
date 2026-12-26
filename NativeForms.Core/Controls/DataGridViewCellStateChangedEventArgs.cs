namespace Hawkynt.NativeForms;

/// <summary>A cell's own <see cref="DataGridViewCell.ReadOnly"/> or its selection changed (<see cref="DataGridView.CellStateChanged"/>).</summary>
public sealed class DataGridViewCellStateChangedEventArgs(DataGridViewCell cell, DataGridViewElementStates stateChanged) : EventArgs {
  /// <summary>The cell.</summary>
  public DataGridViewCell Cell { get; } = cell ?? throw new ArgumentNullException(nameof(cell));

  /// <summary>The state that changed.</summary>
  public DataGridViewElementStates StateChanged { get; } = stateChanged;
}
