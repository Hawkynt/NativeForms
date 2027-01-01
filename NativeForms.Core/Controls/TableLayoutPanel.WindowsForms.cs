using System.Drawing;

namespace Hawkynt.NativeForms;

// The cells as Windows Forms lays them out: placement, track sizes and the place inside a cell are converted from
// dotnet/winforms' Layout/TableLayout.cs (see THIRD-PARTY-NOTICE.dotnet-winforms.txt), over the panel's reused buffers.
// tests/table-cells measures the original; TableLayoutWinFormsCellsTests holds this against it.
public partial class TableLayoutPanel {
  /// <summary>One track while its size is worked out, without the grid line beside it.</summary>
  private struct Strip {
    public int Min;
    public int Max;

    /// <summary>Whether a child starts in the track.</summary>
    public bool IsStart;
  }

  private Strip[] _columnStrips = [];
  private Strip[] _rowStrips = [];

  /// <summary>The pinned children in the order of their cells, while they are placed; then all children in the order they size the tracks.</summary>
  private int[] _order = [];

  /// <summary>What <see cref="Sort"/> compares, per child index.</summary>
  private long[] _sortKeys = [];

  private bool IsWindowsForms => this.CellLayout == TableLayoutPanelCellLayout.WindowsForms;

  /// <inheritdoc/>
  private protected override bool GivesWindowsFormsMargins => this.IsWindowsForms || base.GivesWindowsFormsMargins;

  private int CellBorder => this.CellBorderStyle == TableLayoutPanelCellBorderStyle.Single ? 1 : 0;

  /// <summary>Lays the children out as Windows Forms does.</summary>
  private void LayoutWindowsForms(int children, Rectangle display, Point scroll) {
    var border = this.CellBorder;
    var space = new Size(Math.Max(display.Width - border, 1), Math.Max(display.Height - border, 1));
    this.PlaceWindowsForms(children, out var columns, out var rows);
    var used = this.SizeTracks(children, columns, rows, border, space, measuring: false);

    // The last track takes what is left, without exceeding its MaximumSize when bounded.
    if (columns > 0 && space.Width > used.Width) {
      var extra = space.Width - used.Width;
      if (this.StyleAt(horizontal: true, columns - 1) is { MaximumSize: > 0 } lastColumn)
        extra = Math.Min(extra, Math.Max(0, lastColumn.EffectiveMaximum - _columnStrips[columns - 1].Min));
      _columnStrips[columns - 1].Min += extra;
    }

    if (rows > 0 && space.Height > used.Height) {
      var extra = space.Height - used.Height;
      if (this.StyleAt(horizontal: false, rows - 1) is { MaximumSize: > 0 } lastRow)
        extra = Math.Min(extra, Math.Max(0, lastRow.EffectiveMaximum - _rowStrips[rows - 1].Min));
      _rowStrips[rows - 1].Min += extra;
    }

    _layoutColumns = columns;
    _layoutRows = rows;
    this.EnsureCapacity(columns, rows, children);
    Settle(_columnStrips, _columnWidths, _columnOffsets, columns, display.X, border);
    Settle(_rowStrips, _rowHeights, _rowOffsets, rows, display.Y, border);

    for (var i = 0; i < children; ++i) {
      ref readonly var placement = ref _placements[i];
      if (placement.Column < 0)
        continue;

      var child = this.Controls[i];
      var margin = child.Margin;
      var cell = new Rectangle(
          _columnOffsets[placement.Column] + scroll.X + margin.Left,
          _rowOffsets[placement.Row] + scroll.Y + margin.Top,
          Math.Max(1, SpanExtent(_columnWidths, placement.Column, Math.Min(placement.ColumnSpan, columns - placement.Column), border) - margin.Horizontal),
          Math.Max(1, SpanExtent(_rowHeights, placement.Row, Math.Min(placement.RowSpan, rows - placement.Row), border) - margin.Vertical));
      this.Arrange(child, AlignInCell(MeasureChild(child, placement.Preferred, cell.Size), cell, InCellAnchor(child)));
    }

    static void Settle(Strip[] strips, int[] sizes, int[] offsets, int count, int start, int border) {
      var position = start + border;
      for (var i = 0; i < count; ++i) {
        sizes[i] = strips[i].Min;
        offsets[i] = position;
        position += sizes[i] + border;
      }
    }
  }

  /// <summary>Gives a child its bounds and keeps what the layout gave it, so its own size is not taken from that later.</summary>
  private void Arrange(Control child, Rectangle bounds) {
    var slot = this.GetSlot(child);
    slot.Arranged = bounds.Size;
    _slots[child] = slot;
    child.Bounds = bounds;
  }

  /// <inheritdoc/>
  /// <remarks>With the cells of Windows Forms the fixed tracks scale too, as there; the last one from the size it was laid out at.</remarks>
  protected override void ScaleControl(SizeF factor) {
    base.ScaleControl(factor);
    if (!this.IsWindowsForms)
      return;

    foreach (var child in this.Controls)
      if (_slots.TryGetValue(child, out var slot)) {
        slot.Preferred = Scaled(slot.Preferred);
        slot.Arranged = Scaled(slot.Arranged);
        _slots[child] = slot;
      }

    for (var i = 0; i < this.ColumnStyles.Count; ++i) {
      var column = this.ColumnStyles[i];
      if (column.SizeType == SizeType.Absolute)
        column.Width = ScaleLength(i == _layoutColumns - 1 && _columnWidths[i] > 0 ? _columnWidths[i] + this.CellBorder : (int)column.Width, factor.Width);
      if (column.MinimumSize > 0)
        column.MinimumSize = ScaleLength(column.MinimumSize, factor.Width);
      if (column.MaximumSize > 0)
        column.MaximumSize = ScaleLength(column.MaximumSize, factor.Width);
    }

    for (var i = 0; i < this.RowStyles.Count; ++i) {
      var row = this.RowStyles[i];
      if (row.SizeType == SizeType.Absolute)
        row.Height = ScaleLength(i == _layoutRows - 1 && _rowHeights[i] > 0 ? _rowHeights[i] + this.CellBorder : (int)row.Height, factor.Height);
      if (row.MinimumSize > 0)
        row.MinimumSize = ScaleLength(row.MinimumSize, factor.Height);
      if (row.MaximumSize > 0)
        row.MaximumSize = ScaleLength(row.MaximumSize, factor.Height);
    }

    Size Scaled(Size size) => new(ScaleLength(size.Width, factor.Width), ScaleLength(size.Height, factor.Height));
  }

  /// <summary>The extent of the grid for <see cref="GetPreferredSizeCore"/>, grid lines included.</summary>
  private Size MeasureWindowsForms(Size proposed) {
    var children = this.Controls.Count;
    var border = this.CellBorder;
    this.PlaceWindowsForms(children, out var columns, out var rows);

    // Zero means without a limit.
    proposed = new(proposed.Width > 0 ? proposed.Width : int.MaxValue, proposed.Height > 0 ? proposed.Height : int.MaxValue);
    var space = new Size(Math.Max(proposed.Width - border, 1), Math.Max(proposed.Height - border, 1));
    var used = this.SizeTracks(children, columns, rows, border, space, measuring: true, proposed);
    return new(used.Width + border, used.Height + border);
  }

  /// <summary>A docked child is an anchored one that keeps its size on the free axis; without either it sits top left.</summary>
  private static AnchorStyles InCellAnchor(Control child) => child.Dock switch {
    DockStyle.Top => AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
    DockStyle.Bottom => AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
    DockStyle.Left => AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom,
    DockStyle.Right => AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom,
    DockStyle.Fill => AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
    _ => child.Anchor,
  };

  private static Rectangle AlignInCell(Size size, Rectangle cell, AnchorStyles anchor) {
    const AnchorStyles horizontal = AnchorStyles.Left | AnchorStyles.Right;
    const AnchorStyles vertical = AnchorStyles.Top | AnchorStyles.Bottom;
    var width = (anchor & horizontal) == horizontal ? cell.Width : Math.Min(size.Width, cell.Width);
    var height = (anchor & vertical) == vertical ? cell.Height : Math.Min(size.Height, cell.Height);
    var x = (anchor & AnchorStyles.Right) != 0 ? cell.Right - width : (anchor & horizontal) == 0 ? cell.X + (cell.Width - width) / 2 : cell.X;
    var y = (anchor & AnchorStyles.Bottom) != 0 ? cell.Bottom - height : (anchor & vertical) == 0 ? cell.Y + (cell.Height - height) / 2 : cell.Y;
    return new(x, y, width, height);
  }

  /// <summary>The size a child wants for the given limits (0 for none): its preferred one when it is auto-sized, else its own.</summary>
  private static Size MeasureChild(Control child, Size own, Size proposed)
      => IsAutoSizedByParent(child) ? AutoSizedSizeOf(child, own, proposed) : own;

  #region Placement

  /// <summary>
  /// Assigns the cells: a child pinned to a column and a row keeps them unless an earlier one took them, the others flow
  /// around in their order. Hidden children take part in nothing.
  /// </summary>
  private void PlaceWindowsForms(int children, out int columns, out int rows) {
    var (columnCount, rowCount) = (this.ColumnCount, this.RowCount);
    if (_placements.Length < children)
      _placements = new Slot[children];
    if (_order.Length < children) {
      _order = new int[children];
      _sortKeys = new long[children];
    }

    var (cells, widest, tallest, pinned) = (0L, 0, 0, 0);
    var hasSharing = false;
    for (var i = 0; i < children; ++i) {
      if (!this.TakesPart(i))
        continue;

      if (this.SharesItsCell(i, children)) {
        hasSharing = true;
        continue;
      }

      var slot = this.GetSlot(this.Controls[i]);
      cells += (long)slot.ColumnSpan * slot.RowSpan;
      if (slot.Column < 0 || slot.Row < 0)
        continue;

      widest = Math.Max(widest, slot.Column + slot.ColumnSpan);
      tallest = Math.Max(tallest, slot.Row + slot.RowSpan);

      _sortKeys[i] = ((long)slot.Row << 32) | (uint)slot.Column;
      _order[pinned++] = i;
    }

    this.Sort(0, pinned - 1);
    switch (this.GrowStyle) {
      case TableLayoutPanelGrowStyle.FixedSize:
        if (cells > (long)columnCount * rowCount)
          throw new ArgumentException($"The table has no room for its controls: its GrowStyle is FixedSize and they take {cells} cells of {columnCount} × {rowCount}.");
        if (widest > columnCount || tallest > rowCount)
          throw new ArgumentException($"A control lies outside the table: its GrowStyle is FixedSize and it has {columnCount} × {rowCount} cells.");

        columns = Math.Max(1, columnCount);
        rows = Math.Max(1, rowCount);
        _ = this.TryPlace(children, pinned, columns, rows, out _, out _);
        break;
      case TableLayoutPanelGrowStyle.AddColumns when rowCount > 0:
        var tried = Math.Max(Math.Max((int)Math.Ceiling((float)cells / rowCount), widest), 1);
        while (!this.TryPlace(children, pinned, tried, rowCount, out columns, out _))
          ++tried;

        columns = Math.Max(columnCount, columns);
        rows = rowCount;
        break;
      case TableLayoutPanelGrowStyle.AddRows when columnCount > 0:
        _ = this.TryPlace(children, pinned, columnCount, int.MaxValue, out _, out rows);
        columns = columnCount;
        rows = Math.Max(rowCount, rows);
        break;
      default:
        // Neither count says where to break the flow: one below the other.
        var stacked = Math.Max(widest, 1);
        _ = this.TryPlace(children, pinned, stacked, int.MaxValue, out columns, out rows);
        if (this.GrowStyle == TableLayoutPanelGrowStyle.AddRows) {
          columns = stacked;
          rows = Math.Max(rowCount, rows);
        } else
          columns = Math.Max(columnCount, columns);
        break;
    }

    if (hasSharing)
      this.PlaceSharing(children, columns, rows);
  }

  private bool TakesPart(int index) => this.Controls[index] is { IsLayoutExempt: false, IsVisibleLocal: true };

  /// <summary>Places the children on a grid of these limits; <see langword="false"/> when the rows do not suffice.</summary>
  private bool TryPlace(int children, int pinnedCount, int maxColumns, int maxRows, out int columns, out int rows) {
    (columns, rows) = (0, 0);
    Array.Clear(_occupied);
    for (var i = 0; i < children; ++i) {
      _placements[i] = this.GetSlot(this.Controls[i]);
      _placements[i].Column = -1;
      _placements[i].Row = -1;
    }

    var (row, column) = (0, 0);
    var nextPinned = 0;
    var next = this.NextFlowing(-1, children);
    while (nextPinned < pinnedCount || next < children) {
      int stop;
      var (flowRow, flowColumn, flowStop) = (row, column, column);
      if (next < children) {
        flowStop = this.Advance(maxColumns, _placements[next].ColumnSpan, ref flowRow, ref flowColumn);
        if (flowRow >= maxRows)
          return false;
      }

      var pinned = nextPinned < pinnedCount ? _order[nextPinned] : -1;
      var asked = pinned < 0 ? default : this.GetSlot(this.Controls[pinned]);
      int placed;
      if (next < children && (pinned < 0 || !(asked.Row < flowRow || asked.Row == flowRow && asked.Column < flowStop) && !this.IsTaken(asked, row))) {
        placed = next;
        (row, column, stop) = (flowRow, flowColumn, flowStop);
        next = this.NextFlowing(next, children);
      } else {
        if (column >= maxColumns) {
          column = 0;
          ++row;
        }

        var (atRow, atColumn) = (Math.Min(asked.Row, maxRows - 1), Math.Min(asked.Column, maxColumns - 1));
        if (row > atRow)
          atColumn = column;
        else if (row == atRow)
          atColumn = Math.Max(atColumn, column);

        atRow = Math.Max(atRow, row);
        this.Advance(maxColumns, asked.ColumnSpan, ref atRow, ref atColumn);
        if (atRow >= maxRows)
          return false;

        placed = pinned;
        (row, column, stop) = (atRow, atColumn, Math.Min(atColumn + asked.ColumnSpan, maxColumns));
        ++nextPinned;
      }

      ref var placement = ref _placements[placed];
      (placement.Row, placement.Column) = (row, column);
      var bottom = (int)Math.Min((long)row + placement.RowSpan, maxRows);
      this.Take(maxColumns, row, bottom, column, stop);
      rows = Math.Max(rows, bottom);
      columns = Math.Max(columns, stop);
      column = stop;
    }

    return true;
  }

  /// <summary>The next child that is not pinned to a cell. One pinned along a single axis flows, as in Windows Forms.</summary>
  private int NextFlowing(int index, int children) {
    while (++index < children)
      if (this.TakesPart(index) && this.GetSlot(this.Controls[index]) is { } slot && (slot.Column < 0 || slot.Row < 0))
        return index;

    return children;
  }

  /// <summary>Moves on to the first cell the span fits into and returns the column it ends before.</summary>
  private int Advance(int maxColumns, int span, ref int row, ref int column) {
    while (true) {
      var stop = column + span;
      if (stop > maxColumns) {
        if (column != 0) {
          column = 0;
          ++row;
        }

        stop = Math.Min(span, maxColumns);
      }

      var free = column;
      while (free < stop && !this.IsTaken(maxColumns, row, free))
        ++free;
      if (free >= stop)
        return stop;

      column = free + 1;
      while (column < maxColumns && this.IsTaken(maxColumns, row, column))
        ++column;
    }
  }

  private int _takenColumns;

  private bool IsTaken(int columns, int row, int column)
      => column < columns && ((long)row * columns) + column is var cell && cell < _occupied.Length && _occupied[cell];

  /// <summary>Whether a pinned child overlaps one already placed, or its row has passed.</summary>
  private bool IsTaken(in Slot asked, int row) {
    if (asked.Row < row)
      return true;

    for (var r = asked.Row; r < asked.Row + asked.RowSpan; ++r)
      for (var c = asked.Column; c < asked.Column + asked.ColumnSpan; ++c)
        if (this.IsTaken(_takenColumns, r, c))
          return true;

    return false;
  }

  private void Take(int columns, int top, int bottom, int left, int right) {
    _takenColumns = columns;
    if ((long)bottom * columns > _occupied.Length)
      Array.Resize(ref _occupied, Math.Max(bottom * columns, _occupied.Length * 2));

    for (var row = top; row < bottom; ++row)
      _occupied.AsSpan((row * columns) + left, right - left).Fill(true);
  }

  #endregion

  #region Track sizes

  private SizeType KindOf(bool horizontal, int track)
      => horizontal ? track < this.ColumnStyles.Count ? this.ColumnStyles[track].SizeType : SizeType.AutoSize
          : track < this.RowStyles.Count ? this.RowStyles[track].SizeType : SizeType.AutoSize;

  private bool IsAbsolute(bool horizontal, int track) => this.KindOf(horizontal, track) == SizeType.Absolute;

  private float StyledSize(bool horizontal, int track) => horizontal ? this.ColumnStyles[track].Size : this.RowStyles[track].Size;

  /// <summary>Sizes both axes into the strips and returns the space they use, one grid line per track included.</summary>
  private Size SizeTracks(int children, int columns, int rows, int border, Size space, bool measuring, Size proposed = default) {
    this.Initialize(horizontal: true, ref _columnStrips, columns);
    this.Initialize(horizontal: false, ref _rowStrips, rows);
    if (measuring && this.ColumnCount == 1 && columns > 0 && this.IsAbsolute(horizontal: true, 0)) {
      // A table of a single fixed column measures as wide as it is offered.
      var offered = Math.Min(proposed.Width, Math.Max(this.DisplayRectangle.Width - (border * 2), 1));
      _columnStrips[0].Min = _columnStrips[0].Max = Math.Max(_columnStrips[0].Min, offered);
    }

    var (taking, widestSpan, tallestSpan) = (0, 1, 1);
    for (var i = 0; i < children; ++i) {
      ref readonly var placement = ref _placements[i];
      if (placement.Column < 0)
        continue;

      _columnStrips[placement.Column].IsStart = true;
      _rowStrips[placement.Row].IsStart = true;
      _order[taking++] = i;
      widestSpan = Math.Max(widestSpan, placement.ColumnSpan);
      tallestSpan = Math.Max(tallestSpan, placement.RowSpan);
    }

    var width = this.SizeColumns(taking, columns, widestSpan > 1, border, space.Width, measuring && !this.HonorsWidth(proposed.Width), measuring);
    var spare = Math.Max(0, space.Width - width);
    var height = this.SizeRows(taking, columns, rows, tallestSpan > 1, border, space.Height, spare, measuring && !this.HonorsHeight(proposed.Height), measuring);
    return new(width, height);
  }

  /// <summary>A docked or stretched table measures itself for the width it is offered rather than without a limit.</summary>
  private bool HonorsWidth(int proposed)
      => proposed < short.MaxValue && this.Parent is { } and not (TableLayoutPanel or FlowLayoutPanel)
          && (this.Dock is DockStyle.Top or DockStyle.Bottom or DockStyle.Fill
            || (this.Anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right));

  /// <summary>As <see cref="HonorsWidth"/>, for the height.</summary>
  private bool HonorsHeight(int proposed)
      => proposed < short.MaxValue && this.Parent is { } and not (TableLayoutPanel or FlowLayoutPanel)
          && (this.Dock is DockStyle.Left or DockStyle.Right or DockStyle.Fill
            || (this.Anchor & (AnchorStyles.Top | AnchorStyles.Bottom)) == (AnchorStyles.Top | AnchorStyles.Bottom));

  /// <summary>
  /// Orders the children by their keys with the quicksort Windows Forms keeps for this: it is not stable, and what it does
  /// to equal ones decides which of two children pinned to the same cell gets it.
  /// </summary>
  private void Sort(int left, int right) {
    var (order, keys) = (_order, _sortKeys);
    while (left < right) {
      var (i, j) = (left, right);
      var middle = i + ((j - i) >> 1);
      SwapIfGreater(i, middle);
      SwapIfGreater(i, j);
      SwapIfGreater(middle, j);
      var pivot = keys[order[middle]];
      do {
        while (keys[order[i]] < pivot)
          ++i;
        while (pivot < keys[order[j]])
          --j;
        if (i > j)
          break;

        (order[i], order[j]) = (order[j], order[i]);
        ++i;
        --j;
      } while (i <= j);

      if (j - left <= right - i) {
        this.Sort(left, j);
        left = i;
      } else {
        this.Sort(i, right);
        right = j;
      }
    }

    void SwapIfGreater(int a, int b) {
      if (keys[order[a]] > keys[order[b]])
        (order[a], order[b]) = (order[b], order[a]);
    }
  }

  private void SortBySpan(int taking, bool horizontal) {
    for (var i = 0; i < taking; ++i)
      _sortKeys[_order[i]] = horizontal ? _placements[_order[i]].ColumnSpan : _placements[_order[i]].RowSpan;
    this.Sort(0, taking - 1);
  }

  private void Initialize(bool horizontal, ref Strip[] strips, int count) {
    if (strips.Length < count)
      strips = new Strip[count];
    for (var i = 0; i < count; ++i) {
      var size = 0;
      if (this.IsAbsolute(horizontal, i)) {
        size = (int)Math.Round((double)this.StyledSize(horizontal, i));
        if (this.StyleAt(horizontal, i) is { HasBounds: true } style)
          size = style.Clamp(size);
      }

      strips[i] = new() { Min = size, Max = size };
    }
  }

  private int SizeColumns(int taking, int columns, bool spans, int border, int space, bool unlimited, bool measuring) {
    // The narrow spans first: a wide child only adds what the tracks under it still lack.
    if (spans)
      this.SortBySpan(taking, horizontal: true);
    for (var i = 0; i < taking; ++i) {
      ref readonly var placement = ref _placements[_order[i]];
      var span = placement.ColumnSpan;
      if (span == 1 && this.IsAbsolute(horizontal: true, placement.Column))
        continue;

      var child = this.Controls[_order[i]];
      int min, max;
      if (span == 1 && placement.RowSpan == 1 && this.IsAbsolute(horizontal: false, placement.Row))
        min = max = MeasureChild(child, placement.Preferred, new(0, (int)this.StyledSize(horizontal: false, placement.Row))).Width;
      else {
        min = MeasureChild(child, placement.Preferred, new(1, 0)).Width;
        max = MeasureChild(child, placement.Preferred, Size.Empty).Width;
      }

      var stop = (int)Math.Min((long)placement.Column + span, columns);
      this.Distribute(horizontal: true, _columnStrips, columns, placement.Column, stop, min + child.Margin.Horizontal, border, max: false);
      this.Distribute(horizontal: true, _columnStrips, columns, placement.Column, stop, max + child.Margin.Horizontal, border, max: true);
    }

    var width = this.DistributeStyles(horizontal: true, _columnStrips, columns, space, border, unlimited, measuring);
    if (!unlimited || width <= space || space <= 1)
      return width;

    // Wider than offered: the percent columns give up what they can.
    var (percent, held) = (0f, 0);
    for (var i = 0; i < columns; ++i)
      if (this.KindOf(horizontal: true, i) == SizeType.Percent) {
        percent += this.StyledSize(horizontal: true, i);
        held += _columnStrips[i].Min + border;
      }

    var given = Math.Min(width - space, held);
    if (percent > 0)
      for (var i = 0; i < columns; ++i)
        if (this.KindOf(horizontal: true, i) == SizeType.Percent)
          _columnStrips[i].Min -= (int)(this.StyledSize(horizontal: true, i) / percent * given);

    return width - given;
  }

  private int SizeRows(int taking, int columns, int rows, bool spans, int border, int space, int spareWidth, bool unlimited, bool measuring) {
    var percentColumns = 0;
    for (var i = 0; i < this.ColumnStyles.Count; ++i)
      if (this.ColumnStyles[i].SizeType == SizeType.Percent)
        ++percentColumns;

    if (spans)
      this.SortBySpan(taking, horizontal: false);
    for (var i = 0; i < taking; ++i) {
      ref readonly var placement = ref _placements[_order[i]];
      if (placement.RowSpan == 1 && this.IsAbsolute(horizontal: false, placement.Row))
        continue;

      var width = 0;
      for (var c = placement.Column; c < Math.Min((long)placement.Column + placement.ColumnSpan, columns); ++c)
        width += _columnStrips[c].Min + border;
      if (!unlimited && (long)placement.Column + placement.ColumnSpan >= this.ColumnCount && percentColumns <= 1)
        width += spareWidth;

      var child = this.Controls[_order[i]];
      var margin = child.Margin;
      var height = MeasureChild(child, placement.Preferred, new(width - margin.Horizontal, 0)).Height + margin.Vertical;
      var stop = (int)Math.Min((long)placement.Row + placement.RowSpan, rows);
      this.Distribute(horizontal: false, _rowStrips, rows, placement.Row, stop, height, border, max: false);
      this.Distribute(horizontal: false, _rowStrips, rows, placement.Row, stop, height, border, max: true);
    }

    return this.DistributeStyles(horizontal: false, _rowStrips, rows, space, border, unlimited, measuring);
  }

  /// <summary>Makes the tracks from <paramref name="start"/> to <paramref name="stop"/> hold <paramref name="wanted"/> pixels together.</summary>
  private void Distribute(bool horizontal, Strip[] strips, int count, int start, int stop, int wanted, int border, bool max) {
    var (held, empty) = (0, 0);
    for (var i = start; i < stop; ++i) {
      var size = max ? strips[i].Max : strips[i].Min;
      if (size == 0 && !this.IsAbsolute(horizontal, i))
        ++empty;
      held += size;
    }

    var missing = Math.Max(0, wanted - (border * (stop - start - 1))) - held;
    if (missing <= 0)
      return;

    if (empty > 0) {
      // The empty tracks share it, the last one with the rounding.
      var share = missing / empty;
      var seen = 0;
      for (var i = start; i < stop; ++i)
        if ((max ? strips[i].Max : strips[i].Min) == 0 && !this.IsAbsolute(horizontal, i))
          Grow(ref strips[i], ++seen == empty ? missing - (share * (empty - 1)) : share);
      return;
    }

    // The last percent track takes it, else the last one that is not fixed.
    for (var i = stop - 1; i >= start; --i)
      if (this.KindOf(horizontal, i) == SizeType.Percent) {
        stop = i + 1;
        break;
      }

    for (var i = stop - 1; i >= start; --i) {
      if (this.IsAbsolute(horizontal, i))
        continue;

      if (i != count - 1 && !strips[i + 1].IsStart && !this.IsAbsolute(horizontal, i + 1))
        // No child starts in the track after it, which can lend its space.
        Grow(ref strips[i + 1], -Math.Min(max ? strips[i + 1].Max : strips[i + 1].Min, missing));
      Grow(ref strips[i], missing);
      return;
    }

    void Grow(ref Strip strip, int by) {
      if (max)
        strip.Max += by;
      else
        strip.Min += by;
    }
  }

  /// <summary>Hands the space the children leave to the percent tracks, then to the auto-sized ones that can use it.</summary>
  private int DistributeStyles(bool horizontal, Strip[] strips, int count, int space, int border, bool unlimited, bool measuring) {
    var hasBounds = this.AxisHasBounds(horizontal, count);
    var hasShared = this.AxisHasSharedGroups(horizontal, count);
    if (hasBounds) {
      for (var i = 0; i < count; ++i)
        if (this.KindOf(horizontal, i) == SizeType.AutoSize && this.StyleAt(horizontal, i) is { HasBounds: true } style) {
          strips[i].Min = style.Clamp(strips[i].Min);
          strips[i].Max = style.Clamp(strips[i].Max);
        }
    }

    if (hasShared) {
      Span<int> natural = count <= 64 ? stackalloc int[count] : new int[count];
      for (var i = 0; i < count; ++i)
        natural[i] = strips[i].Min;
      if (!measuring)
        this.RecordNaturalSharedSizes(horizontal, count, natural);

      for (var i = 0; i < count; ++i)
        if (this.KindOf(horizontal, i) == SizeType.AutoSize && this.StyleAt(horizontal, i) is { SharedSizeGroup: { } group } style) {
          var shared = style.Clamp(this.SharedGroupMax(group, natural[i]));
          strips[i].Min = shared;
          strips[i].Max = Math.Max(shared, strips[i].Max);
          if (!measuring)
            this.RecordAppliedSharedSize(horizontal, count, i, shared);
        }
    }

    var (percent, percentHeld, otherHeld) = (0f, 0f, 0f);
    var used = 0;
    var styled = horizontal ? this.ColumnStyles.Count : this.RowStyles.Count;
    for (var i = 0; i < count; ++i) {
      if (this.KindOf(horizontal, i) == SizeType.Percent) {
        percent += this.StyledSize(horizontal, i);
        percentHeld += strips[i].Min;
      } else if (i < styled)
        otherHeld += strips[i].Min;

      used += strips[i].Min + border;
    }

    var remaining = space - used;
    if (percent > 0 && !unlimited) {
      if (!hasBounds) {
        if (percentHeld > space - otherHeld)
          percentHeld = Math.Max(0, space - otherHeld);
        if (remaining > 0)
          percentHeld += remaining;
        else if (remaining < 0)
          percentHeld = space - otherHeld - (count * border);

        for (var i = 0; i < count; ++i) {
          if (this.KindOf(horizontal, i) != SizeType.Percent)
            continue;

          var size = (int)(this.StyledSize(horizontal, i) * percentHeld / percent);
          used += size - strips[i].Min;
          strips[i].Min = size;
        }
      } else {
        Span<int> target = count <= 64 ? stackalloc int[count] : new int[count];
        Span<float> weights = count <= 64 ? stackalloc float[count] : new float[count];
        Span<int> mins = count <= 64 ? stackalloc int[count] : new int[count];
        Span<int> maxs = count <= 64 ? stackalloc int[count] : new int[count];
        var fixedUsed = 0;
        for (var i = 0; i < count; ++i)
          if (this.KindOf(horizontal, i) == SizeType.Percent) {
            weights[i] = this.StyledSize(horizontal, i);
            var style = this.StyleAt(horizontal, i)!;
            mins[i] = style.MinimumSize;
            maxs[i] = style.EffectiveMaximum;
          } else
            fixedUsed += strips[i].Min;

        var pool = Math.Max(0, space - fixedUsed - (count * border));
        DistributePercentConstrained(target, weights, mins, maxs, pool);
        for (var i = 0; i < count; ++i) {
          if (weights[i] <= 0)
            continue;

          used += target[i] - strips[i].Min;
          strips[i].Min = target[i];
        }
      }
    } else if (percent > 0) {
      // Without a limit the largest child sets the scale of every percent track.
      var widest = 0;
      for (var i = 0; i < count; ++i) {
        if (this.KindOf(horizontal, i) != SizeType.Percent)
          continue;

        var minSize = hasBounds && this.StyleAt(horizontal, i) is { HasBounds: true } style ? style.Clamp(strips[i].Min) : strips[i].Min;
        var held = minSize + border;
        if (this.StyledSize(horizontal, i) is var share and > 0)
          widest = Math.Max(widest, (int)Math.Round(held * percent / share));
        used -= strips[i].Min + border;
      }

      used += widest;
    }

    remaining = space - used;
    for (var i = 0; i < count && remaining > 0; ++i) {
      if (this.KindOf(horizontal, i) != SizeType.AutoSize || Math.Min(strips[i].Max - strips[i].Min, remaining) is not (> 0 and var more))
        continue;

      if (hasBounds && this.StyleAt(horizontal, i) is { MaximumSize: > 0 } style)
        more = Math.Min(more, Math.Max(0, style.EffectiveMaximum - strips[i].Min));
      if (more <= 0)
        continue;

      used += more;
      remaining -= more;
      strips[i].Min += more;
    }

    return used;
  }

  #endregion
}
