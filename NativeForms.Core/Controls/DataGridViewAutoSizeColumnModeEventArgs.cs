namespace Hawkynt.NativeForms;

/// <summary>A column's <see cref="DataGridViewColumn.AutoSizeMode"/> changed (<see cref="DataGridView.AutoSizeColumnModeChanged"/>).</summary>
public sealed class DataGridViewAutoSizeColumnModeEventArgs(DataGridViewColumn column, DataGridViewAutoSizeColumnMode previousMode) : EventArgs {
  /// <summary>The column.</summary>
  public DataGridViewColumn Column { get; } = column ?? throw new ArgumentNullException(nameof(column));

  /// <summary>The mode the column had before.</summary>
  public DataGridViewAutoSizeColumnMode PreviousMode { get; } = previousMode;
}
