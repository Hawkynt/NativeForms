using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Offers one cell of a <see cref="TableLayoutPanel"/> to <see cref="TableLayoutPanel.CellPaint"/>: the
/// graphics of the paint, the cell's bounds and where it sits in the grid. The members of
/// <c>System.Windows.Forms.TableLayoutCellPaintEventArgs</c>, with the toolkit's <see cref="IGraphics"/> to
/// draw on.
/// </summary>
/// <remarks>The table rebinds one instance for every cell and frame, so keep the values, not the instance.</remarks>
public sealed class TableLayoutCellPaintEventArgs : EventArgs {
  /// <summary>Rebinds the reused instance. Callers never construct one.</summary>
  internal void Rebind(IGraphics graphics, Rectangle clipRectangle, Rectangle cellBounds, int column, int row) {
    this.Graphics = graphics;
    this.ClipRectangle = clipRectangle;
    this.CellBounds = cellBounds;
    this.Column = column;
    this.Row = row;
  }

  /// <summary>The surface to draw on, clipped to the area the grid lies in.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The region the paint repaints.</summary>
  public Rectangle ClipRectangle { get; private set; }

  /// <summary>The cell's rectangle in the table's client coordinates, inside the grid lines.</summary>
  public Rectangle CellBounds { get; private set; }

  /// <summary>The cell's zero-based column.</summary>
  public int Column { get; private set; }

  /// <summary>The cell's zero-based row.</summary>
  public int Row { get; private set; }
}
