using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Room a derived grid takes below the cells of a row (#1136): the compatibility package's DataGrid shows its links to
// related rows there. Every walk over the rows steps by the whole height, while the cells, their editors, their headers
// and the row's own height leave the strip out.
public partial class DataGridView {
  /// <summary>Whether a row has a strip below its cells now; the rows are then measured one by one for scrolling.</summary>
  private protected virtual bool HasRowStrips => false;

  /// <summary>The height a derived grid takes below the cells of a row.</summary>
  private protected virtual int RowStripHeight(object? item) => 0;

  /// <summary>The height of the strip below a row that is asked for by its index.</summary>
  private int RowStripHeightAt(int modelIndex) => this.HasRowStrips ? this.RowStripHeight(this.RowItemOrNull(modelIndex)) : 0;

  /// <summary>Paints what a derived grid adds to a row's header cell.</summary>
  private protected virtual void PaintRowHeaderExtra(IGraphics g, Rectangle cell, object? item) { }

  /// <summary>Paints the strip below a row's cells, from the grid's left edge to its last column.</summary>
  private protected virtual void PaintRowStrip(IGraphics g, Rectangle strip, object? item, int modelIndex) { }

  /// <summary>A row's height without its strip: that of its cells.</summary>
  private int CellsHeightFor(object? item, int modelIndex) => this.GetRowHeightFor(item, modelIndex) - this.RowStripHeight(item);

  /// <summary>The row whose strip lies at a height of the grid and where the strip starts, or -1.</summary>
  private protected int HitTestRowStrip(int y, out object? item, out int stripTop) {
    item = null;
    stripTop = 0;
    if (!this.HasRowStrips || y < this.HeaderHeight || this.HitTestRow(y, out var top, out var cells) is not (>= 0 and var row) || row >= this.RowSourceCount || y < top + cells)
      return -1;

    item = this.GetRowItem(row);
    stripTop = top + cells;
    return row;
  }

  private void PaintRowStrips(IGraphics g, int header, int height, int count, int rowsRight) {
    var y = header;
    var display = this.FirstWalkRow;
    while (y < height && display < count) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.TryGetRowItem(modelIndex, out var item))
        break;
      display = this.NextWalkRow(display);
      if (this.IsRowHidden(item))
        continue;

      y += this.GetRowHeightFor(item, modelIndex);
      if (this.RowStripHeight(item) is > 0 and var strip)
        this.PaintRowStrip(g, new(0, y - strip, rowsRight, strip), item, modelIndex);
    }
  }
}
