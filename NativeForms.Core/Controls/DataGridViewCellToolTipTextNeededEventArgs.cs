namespace Hawkynt.NativeForms;

/// <summary>A cell's tooltip is needed (<see cref="DataGridView.CellToolTipTextNeeded"/>): <see cref="ToolTipText"/>
/// starts as the tip the cell has and is the one it shows. A column header cell has <see cref="RowIndex"/> -1.</summary>
public sealed class DataGridViewCellToolTipTextNeededEventArgs(int columnIndex, int rowIndex, string toolTipText) : EventArgs {
  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The row's index into <see cref="DataGridView.Items"/>, -1 for a column header cell.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The tip to show; empty for none.</summary>
  public string ToolTipText { get; set => field = value ?? string.Empty; } = toolTipText ?? string.Empty;
}
