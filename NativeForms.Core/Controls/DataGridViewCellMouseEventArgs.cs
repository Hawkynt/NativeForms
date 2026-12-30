namespace Hawkynt.NativeForms;

/// <summary>
/// A mouse action on a <see cref="DataGridView"/> cell (<see cref="DataGridView.CellMouseDown"/>,
/// <see cref="DataGridView.ColumnHeaderMouseClick"/>, …): the cell, the point inside it, the button and the clicks. A
/// column header cell has a <see cref="RowIndex"/> of -1, a row header cell a <see cref="ColumnIndex"/> of -1.
/// </summary>
public sealed class DataGridViewCellMouseEventArgs(int columnIndex, int rowIndex, int x, int y, MouseButtons button, KeyModifiers modifiers, int clicks = 1) : EventArgs {
  /// <summary>The column's index into <see cref="DataGridView.Columns"/>, or -1 for the row header.</summary>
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

  /// <summary>How many times the button was pressed: 1, or 2 for a double click.</summary>
  public int Clicks { get; } = clicks;

  /// <summary>The point relative to the cell's top-left corner.</summary>
  public System.Drawing.Point Location => new(this.X, this.Y);
}
