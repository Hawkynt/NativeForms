namespace Hawkynt.NativeForms;

/// <summary>A row is right-clicked and its cell has no menu (<see cref="DataGridView.RowContextMenuStripNeeded"/>): set
/// <see cref="ContextMenuStrip"/> to the menu the row opens.</summary>
public sealed class DataGridViewRowContextMenuStripNeededEventArgs(int rowIndex) : EventArgs {
  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The menu the row opens; <see langword="null"/> falls back to the column's and the grid's.</summary>
  public ContextMenuStrip? ContextMenuStrip { get; set; }
}
