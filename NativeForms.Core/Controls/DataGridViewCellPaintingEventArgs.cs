using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A cell about to be painted (<see cref="DataGridView.CellPainting"/>): a data cell, a column header cell
/// (<see cref="RowIndex"/> -1) or a row header cell (<see cref="ColumnIndex"/> -1). A handler may draw on
/// <see cref="Graphics"/>, have the grid paint parts of the cell through <see cref="PaintBackground"/>,
/// <see cref="PaintContent"/> and <see cref="Paint"/>, and set <see cref="Handled"/> to leave the cell as it drew it;
/// otherwise the grid paints the cell after the handler, with the <see cref="CellStyle"/> the handler left. One
/// instance serves every cell of a paint, so keep nothing of it past the handler. Row indices refer to
/// <see cref="DataGridView.Items"/> (the model order).
/// </summary>
public sealed class DataGridViewCellPaintingEventArgs : EventArgs {
  private DataGridViewCellStyle _cellStyle;

  internal DataGridViewCellPaintingEventArgs(DataGridView grid) => this.Grid = grid;

  internal DataGridView Grid { get; }

  /// <summary>Where to draw.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The area being painted: the cell's bounds.</summary>
  public Rectangle ClipBounds { get; private set; }

  /// <summary>The cell's bounds in the grid.</summary>
  public Rectangle CellBounds { get; private set; }

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>, -1 for a row header cell.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>, -1 for a column header cell.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The cell's state: displayed and visible, and selected, frozen or read-only where it is.</summary>
  public DataGridViewElementStates State { get; private set; }

  /// <summary>The cell's value: the one its column selects, a column header's text, nothing for a row header.</summary>
  public object? Value => this.Grid.PaintingValue(this, formatted: false);

  /// <summary>The value as the cell shows it.</summary>
  public object? FormattedValue => this.Grid.PaintingValue(this, formatted: true);

  /// <summary>The cell's error text, empty for none.</summary>
  public string ErrorText => this.RowIndex >= 0 && this.ColumnIndex >= 0 ? this.Grid.GetCellErrorText(this.RowIndex, this.ColumnIndex) : "";

  /// <summary>
  /// The style the cell paints with, after <see cref="DataGridView.CellFormatting"/>. Returned by reference, so
  /// <c>e.CellStyle.ForeColor = c</c> changes it in place, the way the reference-typed WinForms style does.
  /// </summary>
  public ref DataGridViewCellStyle CellStyle => ref _cellStyle;

  /// <summary>The parts the grid paints when the handler leaves the cell to it: all of them.</summary>
  public DataGridViewPaintParts PaintParts { get; private set; }

  /// <summary>Whether the handler painted the cell, so the grid leaves it.</summary>
  public bool Handled { get; set; }

  /// <summary>Paints the given parts of the cell, clipped to <paramref name="clipBounds"/>. A header cell paints whole for any part.</summary>
  public void Paint(Rectangle clipBounds, DataGridViewPaintParts paintParts) => this.Grid.PaintCellParts(this, clipBounds, paintParts, always: true);

  /// <summary>Paints the cell's background; with <paramref name="cellsPaintSelectionBackground"/> a selected cell's in the selection colour.</summary>
  public void PaintBackground(Rectangle clipBounds, bool cellsPaintSelectionBackground)
      => this.Paint(clipBounds, cellsPaintSelectionBackground ? DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground : DataGridViewPaintParts.Background);

  /// <summary>Paints the cell's content without its background.</summary>
  public void PaintContent(Rectangle clipBounds) => this.Paint(clipBounds, DataGridViewPaintParts.ContentBackground | DataGridViewPaintParts.ContentForeground);

  // What the grid needs to paint the cell again: the column, the row item, the cell's own style and the row's.
  internal DataGridViewColumn? Column;
  internal object? Item;
  internal DataGridViewCellStyle OwnStyle;
  internal DataGridViewCellStyle RowLevel;
  internal Color RowFill;
  internal bool CellSelected;

  /// <summary>Readies the instance for another cell; the paint path reuses one rather than allocate per cell.</summary>
  internal void Reset(IGraphics graphics, Rectangle clip, Rectangle bounds, int columnIndex, int rowIndex, DataGridViewElementStates state, in DataGridViewCellStyle style) {
    this.Graphics = graphics;
    this.ClipBounds = clip;
    this.CellBounds = bounds;
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
    this.State = state;
    _cellStyle = style;
    this.PaintParts = DataGridViewPaintParts.All;
    this.Handled = false;
  }
}
