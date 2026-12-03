namespace Hawkynt.NativeForms;

/// <summary>
/// A mouse press on a <see cref="DataGridView"/> cell (<see cref="DataGridView.ColumnHeaderMouseClick"/>):
/// the cell, the point inside it and the button. A header cell has a <see cref="RowIndex"/> of -1.
/// </summary>
public sealed class DataGridViewCellMouseEventArgs(int columnIndex, int rowIndex, int x, int y, MouseButtons button, KeyModifiers modifiers) : EventArgs {
  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>, or -1 for the column header.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The x-coordinate relative to the cell's left edge.</summary>
  public int X { get; } = x;

  /// <summary>The y-coordinate relative to the cell's top edge.</summary>
  public int Y { get; } = y;

  /// <summary>The button that was pressed.</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>The keyboard modifiers held during the press.</summary>
  public KeyModifiers Modifiers { get; } = modifiers;
}
