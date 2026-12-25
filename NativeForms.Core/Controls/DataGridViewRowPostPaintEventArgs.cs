using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A painted row (<see cref="DataGridView.RowPostPaint"/>), its cells and its header done: a handler draws over it on
/// <see cref="Graphics"/>, or has the grid paint parts of it again through the <c>Paint…</c> methods. One instance serves
/// every row of a paint, so keep nothing of it past the handler. Row indices refer to <see cref="DataGridView.Items"/>.
/// </summary>
public sealed class DataGridViewRowPostPaintEventArgs : EventArgs {
  internal DataGridViewRowPostPaintEventArgs(DataGridView grid) => this.Grid = grid;

  internal DataGridView Grid { get; }

  /// <summary>Where to draw.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The area being painted: the grid's rows.</summary>
  public Rectangle ClipBounds { get; private set; }

  /// <summary>The row's bounds, its header included.</summary>
  public Rectangle RowBounds { get; private set; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The row's state: displayed and visible, and selected or frozen where it is.</summary>
  public DataGridViewElementStates State { get; private set; }

  /// <summary>The row's error text, empty for none.</summary>
  public string ErrorText => this.Grid.GetRowErrorText(this.RowIndex);

  /// <summary>The row level of the style chain over the grid's default style.</summary>
  public DataGridViewCellStyle InheritedRowStyle { get; private set; }

  /// <summary>Whether the row is the first one shown.</summary>
  public bool IsFirstDisplayedRow { get; private set; }

  /// <summary>Whether the row is the last one shown.</summary>
  public bool IsLastVisibleRow { get; private set; }

  /// <summary>The parts the grid painted.</summary>
  public DataGridViewPaintParts PaintParts { get; private set; }

  /// <summary>Paints the given parts of the row's cells.</summary>
  public void PaintCells(Rectangle clipBounds, DataGridViewPaintParts paintParts) => this.Grid.PaintRowParts(this.Graphics, this.Row, clipBounds, paintParts);

  /// <summary>Paints the background of the row's cells; with <paramref name="cellsPaintSelectionBackground"/> a selected row's in the selection colour.</summary>
  public void PaintCellsBackground(Rectangle clipBounds, bool cellsPaintSelectionBackground)
      => this.PaintCells(clipBounds, cellsPaintSelectionBackground ? DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground : DataGridViewPaintParts.Background);

  /// <summary>Paints the content of the row's cells.</summary>
  public void PaintCellsContent(Rectangle clipBounds) => this.PaintCells(clipBounds, DataGridViewPaintParts.ContentBackground | DataGridViewPaintParts.ContentForeground);

  /// <summary>Paints the row's header cell.</summary>
  public void PaintHeader(bool paintSelectionBackground) => this.Grid.PaintRowHeaderPart(this.Graphics, this.Row);

  /// <summary>Paints the row's header cell.</summary>
  public void PaintHeader(DataGridViewPaintParts paintParts) {
    if (paintParts != DataGridViewPaintParts.None)
      this.Grid.PaintRowHeaderPart(this.Graphics, this.Row);
  }

  /// <summary>Draws the focus ring around the current cell when it is in this row.</summary>
  public void DrawFocus(Rectangle bounds, bool cellsPaintSelectionBackground) => this.Grid.PaintRowFocus(this.Graphics, this.Row);

  // The row to paint again.
  internal DataGridView.RowPaint Row;

  /// <summary>Readies the instance for another row; the paint path reuses one rather than allocate per row.</summary>
  internal void Reset(IGraphics graphics, Rectangle clip, in DataGridView.RowPaint row, DataGridViewElementStates state, bool first, bool last, DataGridViewPaintParts parts) {
    this.Graphics = graphics;
    this.ClipBounds = clip;
    this.Row = row;
    this.RowBounds = row.Bounds;
    this.RowIndex = row.ModelIndex;
    this.State = state;
    this.InheritedRowStyle = row.RowLevel.InheritFrom(this.Grid.DefaultCellStyle);
    this.IsFirstDisplayedRow = first;
    this.IsLastVisibleRow = last;
    this.PaintParts = parts;
  }
}
