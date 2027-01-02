using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A press on a column header's filter funnel (<see cref="DataGridView.FilterButtonClick"/>). Setting
/// <see cref="Cancel"/> keeps the built-in filter menu closed, so a handler can open its own UI at
/// <see cref="HeaderBounds"/> and apply the result through <see cref="DataGridView.SetColumnFilter"/>.
/// </summary>
public sealed class DataGridViewFilterButtonClickEventArgs(DataGridViewColumn column, int columnIndex, Rectangle headerBounds) : EventArgs {
  /// <summary>The column whose funnel was pressed.</summary>
  public DataGridViewColumn Column { get; } = column;

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The column's header cell in the grid's client coordinates — where a replacement menu anchors.</summary>
  public Rectangle HeaderBounds { get; } = headerBounds;

  /// <summary>Set by a handler to keep the built-in filter menu from opening.</summary>
  public bool Cancel { get; set; }
}
