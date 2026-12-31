using System.Drawing;

namespace Hawkynt.NativeForms;

// WinForms' display geometry of a grid (#715): what HitTest finds at a point, the displayed rectangles of cells, rows and
// columns, how many of them show, the first scrolling row and column, and the invalidation and update calls that
// repaint them. All of it walks the same visible window the painter does; nothing is cached.
public partial class DataGridView {
  /// <summary>Where a point lies: the cell, header or scroll bar, with the row and column found there.</summary>
  public HitTestInfo HitTest(int x, int y) {
    this.UpdateScrollBarVisibility();
    if (_verticalScrollBarVisible && this.VerticalScrollBarBounds.Contains(x, y))
      return new(DataGridViewHitTestType.VerticalScrollBar, -1, -1, -1, -1);
    if (_horizontalScrollBarVisible && this.HorizontalScrollBarBounds.Contains(x, y))
      return new(DataGridViewHitTestType.HorizontalScrollBar, -1, -1, -1, -1);
    if (x < 0 || y < 0 || x >= this.Width || y >= this.Height)
      return HitTestInfo.Nowhere;

    var contentLeft = this.ContentLeft;
    if (y < this.HeaderHeight) {
      if (x < contentLeft)
        return new(DataGridViewHitTestType.TopLeftHeader, -1, -1, -1, -1);

      var headerColumn = this.HitTestColumn(x, out var headerLeft);
      return headerColumn < 0 ? HitTestInfo.Nowhere : new(DataGridViewHitTestType.ColumnHeader, -1, headerColumn, -1, headerLeft);
    }

    var row = this.HitTestRow(y, out var rowTop, out _);
    if (row < 0)
      return HitTestInfo.Nowhere;
    if (x < contentLeft)
      return new(DataGridViewHitTestType.RowHeader, row, -1, rowTop, -1);

    var column = this.HitTestColumn(x, out var cellLeft);
    return column < 0 ? HitTestInfo.Nowhere : new(DataGridViewHitTestType.Cell, row, column, rowTop, cellLeft);
  }

  /// <summary>
  /// The rectangle a cell shows in, a header cell for <paramref name="rowIndex"/> or <paramref name="columnIndex"/> -1
  /// (the top-left header for both); empty when it is scrolled out of view. <paramref name="cutOverflow"/> clips it to
  /// the part not under a scroll bar or the frozen columns.
  /// </summary>
  public Rectangle GetCellDisplayRectangle(int columnIndex, int rowIndex, bool cutOverflow) {
    this.CheckColumnIndex(columnIndex, allowHeader: true);
    this.CheckRowIndex(rowIndex, allowHeader: true);
    int top, height;
    if (rowIndex < 0) {
      top = 0;
      height = this.HeaderHeight;
    } else if (!this.TryGetRowTop(rowIndex, out top, out height))
      return Rectangle.Empty;

    int left, width;
    var frozen = true;
    if (columnIndex < 0) {
      left = 0;
      width = this.ContentLeft;
    } else if (!this.TryGetColumnLeft(columnIndex, out left, out width, out frozen))
      return Rectangle.Empty;

    var bounds = new Rectangle(left, top, width, height);
    return cutOverflow ? this.CutOverflow(bounds, frozen, rowIndex < 0) : bounds;
  }

  /// <summary>The rectangle a row shows in, from its header to its last displayed column; empty when it is scrolled
  /// out of view. <paramref name="cutOverflow"/> clips it to the part not under a scroll bar.</summary>
  public Rectangle GetRowDisplayRectangle(int rowIndex, bool cutOverflow) {
    this.CheckRowIndex(rowIndex, allowHeader: false);
    if (!this.TryGetRowTop(rowIndex, out var top, out var height))
      return Rectangle.Empty;

    var right = Math.Min(this.Width, this.ContentLeft + this.TotalColumnWidth - this.HorizontalOffset);
    var bounds = new Rectangle(0, top, Math.Max(0, right), height + this.RowStripHeightAt(rowIndex));
    return cutOverflow ? this.CutOverflow(bounds, frozen: true, header: false) : bounds;
  }

  /// <summary>The rectangle a column shows in, from its header to the bottom of the grid; empty when it is scrolled out
  /// of view. <paramref name="cutOverflow"/> clips it to the part not under a scroll bar or the frozen columns.</summary>
  public Rectangle GetColumnDisplayRectangle(int columnIndex, bool cutOverflow) {
    this.CheckColumnIndex(columnIndex, allowHeader: false);
    if (!this.TryGetColumnLeft(columnIndex, out var left, out var width, out var frozen))
      return Rectangle.Empty;

    var bounds = new Rectangle(left, 0, width, this.Height);
    return cutOverflow ? this.CutOverflow(bounds, frozen, header: false) : bounds;
  }

  /// <summary>How many rows show, frozen ones included; <paramref name="includePartialRow"/> counts the one the bottom
  /// edge cuts.</summary>
  public int DisplayedRowCount(bool includePartialRow) {
    this.EnsureSortMap();
    this.UpdateScrollBarVisibility();
    var bottom = this.DataBottom;
    var count = this.RowSourceCount;
    var y = this.HeaderHeight;
    var display = this.FirstWalkRow;
    var shown = 0;
    while (y < bottom && display < count) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.TryGetRowItem(modelIndex, out var item))
        break;
      display = this.NextWalkRow(display);
      if (this.IsRowHidden(item))
        continue;

      var h = this.GetRowHeightFor(item, modelIndex);
      if (y + h <= bottom || includePartialRow)
        ++shown;
      y += h;
    }

    if (display >= count && this.ShowsNewRow && y < bottom && (y + this.RowHeight <= bottom || includePartialRow))
      ++shown;

    return shown;
  }

  /// <summary>How many columns show, frozen ones included; <paramref name="includePartialColumns"/> counts those the
  /// right edge or the frozen columns cut.</summary>
  public int DisplayedColumnCount(bool includePartialColumns) {
    this.ApplyFillWidths();
    this.EnsureDisplayMap();
    this.UpdateScrollBarVisibility();
    var map = _displayMap!;
    var right = this.DataRight;
    var scrollEdge = this.ContentLeft + this.FrozenWidth;
    var x = this.ContentLeft;
    var passedFrozen = false;
    var shown = 0;
    for (var d = 0; d < map.Length; ++d) {
      var column = _columns[map[d]];
      if (!passedFrozen && !column.Frozen) {
        passedFrozen = true;
        x -= this.HorizontalOffset;
      }

      var start = column.Frozen ? x : Math.Max(x, scrollEdge);
      var end = x + column.Width;
      if (end > start && start < right && (includePartialColumns || (start == x && end <= right)))
        ++shown;
      x = end;
    }

    return shown;
  }

  /// <summary>The first row shown below the frozen rows, or -1; setting it scrolls that row to the top.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The row is not one of the grid's.</exception>
  /// <exception cref="InvalidOperationException">The row is frozen or hidden.</exception>
  public int FirstDisplayedScrollingRowIndex {
    get {
      this.EnsureSortMap();
      var count = this.RowSourceCount;
      for (var display = Math.Max(this.FrozenRowCount, _topRow); display < count; ++display) {
        var modelIndex = this.ToModelIndex(display);
        if (!this.TryGetRowItem(modelIndex, out var item))
          return -1;
        if (!this.IsRowHidden(item))
          return modelIndex;
      }

      return this.ShowsNewRow && count >= this.FrozenRowCount ? count : -1;
    }
    set {
      this.CheckRowIndex(value, allowHeader: false);
      this.EnsureSortMap();
      var display = this.ToDisplayIndex(value);
      if (display < this.FrozenRowCount)
        throw new InvalidOperationException("A frozen row cannot scroll.");
      if (value < this.RowSourceCount && this.IsRowHidden(this.GetRowItem(value)))
        throw new InvalidOperationException("A hidden row cannot be shown first.");

      this.TopRow = display;
    }
  }

  /// <summary>The first column shown right of the frozen columns, or -1; setting it scrolls that column to the left
  /// edge.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The column is not one of the grid's.</exception>
  /// <exception cref="InvalidOperationException">The column is frozen or hidden.</exception>
  public int FirstDisplayedScrollingColumnIndex {
    get {
      this.FirstScrollingColumn(out var columnIndex, out _);
      return columnIndex;
    }
    set {
      this.CheckColumnIndex(value, allowHeader: false);
      var column = _columns[value];
      if (column.Frozen || !column.Visible)
        throw new InvalidOperationException("A frozen or hidden column cannot be shown first.");

      this.EnsureDisplayMap();
      var offset = 0;
      foreach (var index in _displayMap!) {
        if (index == value)
          break;
        if (!_columns[index].Frozen)
          offset += _columns[index].Width;
      }

      this.HorizontalOffset = offset;
    }
  }

  /// <summary>How many pixels of <see cref="FirstDisplayedScrollingColumnIndex"/> are scrolled out of view.</summary>
  public int FirstDisplayedScrollingColumnHiddenWidth {
    get {
      this.FirstScrollingColumn(out _, out var hidden);
      return hidden;
    }
  }

  /// <summary>The horizontal scroll position in pixels: <see cref="HorizontalOffset"/> under its WinForms name.</summary>
  public int HorizontalScrollingOffset {
    get => this.HorizontalOffset;
    set => this.HorizontalOffset = value;
  }

  /// <summary>The vertical scroll position in pixels: the height of the rows scrolled out above the first one shown.</summary>
  public int VerticalScrollingOffset {
    get {
      this.EnsureSortMap();
      var offset = 0;
      for (var display = this.FrozenRowCount; display < _topRow && display < this.RowSourceCount; ++display) {
        var modelIndex = this.ToModelIndex(display);
        if (!this.TryGetRowItem(modelIndex, out var item))
          break;
        if (!this.IsRowHidden(item))
          offset += this.GetRowHeightFor(item, modelIndex);
      }

      return offset;
    }
  }

  /// <summary>The top-left cell shown, or <see langword="null"/>; setting it scrolls that cell's row and column into
  /// the first scrolling place (a frozen one stays where it is).</summary>
  public DataGridViewCell? FirstDisplayedCell {
    get {
      var row = this.FrozenRowCount > 0 ? this.FirstShownRow() : this.FirstDisplayedScrollingRowIndex;
      if (row < 0)
        return null;

      this.EnsureDisplayMap();
      foreach (var index in _displayMap!)
        if (_columns[index].Frozen)
          return DataGridViewCell.For(this, index, row);

      var column = this.FirstDisplayedScrollingColumnIndex;
      return column < 0 ? null : DataGridViewCell.For(this, column, row);
    }
    set {
      if (value is null)
        return;
      if (!ReferenceEquals(value.DataGridView, this))
        throw new ArgumentException("The cell belongs to another grid.", nameof(value));

      var column = _columns[value.ColumnIndex];
      if (!column.Frozen)
        this.FirstDisplayedScrollingColumnIndex = value.ColumnIndex;
      if (this.ToDisplayIndex(value.RowIndex) >= this.FrozenRowCount)
        this.FirstDisplayedScrollingRowIndex = value.RowIndex;
    }
  }

  /// <summary>Repaints one cell.</summary>
  public void InvalidateCell(int columnIndex, int rowIndex) {
    var bounds = this.GetCellDisplayRectangle(columnIndex, rowIndex, cutOverflow: false);
    if (columnIndex >= 0 && rowIndex >= 0)
      _columns[columnIndex].DisplayTextCache?.Clear(rowIndex);
    if (!bounds.IsEmpty)
      this.Invalidate(bounds);
  }

  /// <summary>Repaints one cell.</summary>
  public void InvalidateCell(DataGridViewCell dataGridViewCell) {
    ArgumentNullException.ThrowIfNull(dataGridViewCell);
    if (!ReferenceEquals(dataGridViewCell.DataGridView, this))
      throw new ArgumentException("The cell belongs to another grid.", nameof(dataGridViewCell));

    this.InvalidateCell(dataGridViewCell.ColumnIndex, dataGridViewCell.RowIndex);
  }

  /// <summary>Repaints one row, its cells read again.</summary>
  public void InvalidateRow(int rowIndex) {
    var bounds = this.GetRowDisplayRectangle(rowIndex, cutOverflow: false);
    this.InvalidateDisplayText(rowIndex);
    if (!bounds.IsEmpty)
      this.Invalidate(bounds);
  }

  /// <summary>Repaints one column, its cells read again.</summary>
  public void InvalidateColumn(int columnIndex) {
    var bounds = this.GetColumnDisplayRectangle(columnIndex, cutOverflow: false);
    _columns[columnIndex].DisplayTextCache = null;
    if (!bounds.IsEmpty)
      this.Invalidate(bounds);
  }

  /// <summary>Shows a cell's value again after it changed outside the grid: the cell is read and formatted anew.</summary>
  public void UpdateCellValue(int columnIndex, int rowIndex) {
    this.CheckColumnIndex(columnIndex, allowHeader: false);
    this.CheckRowIndex(rowIndex, allowHeader: false);
    this.InvalidateCell(columnIndex, rowIndex);
  }

  /// <summary>Shows a cell's error text again: <see cref="CellErrorTextNeeded"/> is asked at the next paint.</summary>
  public void UpdateCellErrorText(int columnIndex, int rowIndex) {
    this.CheckColumnIndex(columnIndex, allowHeader: true);
    this.CheckRowIndex(rowIndex, allowHeader: true);
    this.InvalidateCell(columnIndex, rowIndex);
  }

  /// <summary>Shows a row's error text again: <see cref="RowErrorTextNeeded"/> is asked at the next paint.</summary>
  public void UpdateRowErrorText(int rowIndex) => this.InvalidateRow(rowIndex);

  /// <summary>Shows the error texts of a range of rows again.</summary>
  public void UpdateRowErrorText(int rowIndexStart, int rowIndexEnd) {
    this.CheckRowIndex(rowIndexStart, allowHeader: false);
    this.CheckRowIndex(rowIndexEnd, allowHeader: false);
    if (rowIndexEnd < rowIndexStart)
      throw new ArgumentOutOfRangeException(nameof(rowIndexEnd), "The range ends before it starts.");

    for (var i = rowIndexStart; i <= rowIndexEnd; ++i)
      this.InvalidateRow(i);
  }

  /// <summary>Lays a row out again after its height info changed outside the grid
  /// (<see cref="RowHeightInfoNeeded"/> is asked anew); <paramref name="updateToEnd"/> lays out the rows below it too.</summary>
  public void UpdateRowHeightInfo(int rowIndex, bool updateToEnd) {
    this.CheckRowIndex(rowIndex, allowHeader: false);
    this.UpdateScrollBarVisibility();
    this.Invalidate();
  }

  /// <summary>The first row shown at all (frozen or scrolling), or -1.</summary>
  private int FirstShownRow() {
    this.EnsureSortMap();
    var count = this.RowSourceCount;
    for (var display = this.FirstWalkRow; display < count; display = this.NextWalkRow(display)) {
      var modelIndex = this.ToModelIndex(display);
      if (!this.TryGetRowItem(modelIndex, out var item))
        return -1;
      if (!this.IsRowHidden(item))
        return modelIndex;
    }

    return this.ShowsNewRow ? count : -1;
  }

  /// <summary>The first scrolling column that still shows a pixel, and how many of its pixels are scrolled away.</summary>
  private void FirstScrollingColumn(out int columnIndex, out int hiddenWidth) {
    this.EnsureDisplayMap();
    var offset = this.HorizontalOffset;
    foreach (var index in _displayMap!) {
      var column = _columns[index];
      if (column.Frozen)
        continue;
      if (offset < column.Width) {
        columnIndex = index;
        hiddenWidth = offset;
        return;
      }

      offset -= column.Width;
    }

    columnIndex = -1;
    hiddenWidth = 0;
  }

  /// <summary>Where a row starts and how high it is, while it lies in the visible window.</summary>
  private bool TryGetRowTop(int rowIndex, out int top, out int height) {
    if (_columns.Count == 0)
      return this.TryGetRowPlace(rowIndex, out top, out height);

    var bounds = this.GetCellBounds(rowIndex, this.FirstCellBoundsColumn());
    if (bounds.IsEmpty) {
      top = height = 0;
      return false;
    }

    top = bounds.Y;
    height = bounds.Height;
    return true;
  }

  /// <summary>A column whose cells <see cref="GetCellBounds"/> always places: a frozen one, else the first displayed.</summary>
  private int FirstCellBoundsColumn() {
    this.EnsureDisplayMap();
    var map = _displayMap!;
    foreach (var index in map)
      if (_columns[index].Frozen)
        return index;

    this.FirstScrollingColumn(out var first, out _);
    return first >= 0 ? first : map.Length > 0 ? map[0] : -1;
  }

  /// <summary>Where a column starts, how wide it is and whether it is frozen, while it lies in the visible window.</summary>
  private bool TryGetColumnLeft(int columnIndex, out int left, out int width, out bool frozen) {
    this.ApplyFillWidths();
    this.EnsureDisplayMap();
    var map = _displayMap!;
    var scrollEdge = this.ContentLeft + this.FrozenWidth;
    var x = this.ContentLeft;
    var passedFrozen = false;
    for (var d = 0; d < map.Length; ++d) {
      var column = _columns[map[d]];
      if (!passedFrozen && !column.Frozen) {
        passedFrozen = true;
        x -= this.HorizontalOffset;
      }

      if (map[d] == columnIndex) {
        left = x;
        width = column.Width;
        frozen = column.Frozen;
        return x < this.Width && (column.Frozen || x + column.Width > scrollEdge);
      }

      x += column.Width;
    }

    left = width = 0;
    frozen = false;
    return false;
  }

  /// <summary>The part of a displayed rectangle not under a scroll bar, nor (scrolling columns) under the frozen ones.</summary>
  private Rectangle CutOverflow(Rectangle bounds, bool frozen, bool header) {
    this.UpdateScrollBarVisibility();
    var left = frozen ? 0 : this.ContentLeft + this.FrozenWidth;
    var bottom = header ? this.HeaderHeight : this.DataBottom;
    var visible = Rectangle.FromLTRB(left, 0, this.DataRight, bottom);
    var cut = Rectangle.Intersect(bounds, visible);
    return cut.Width <= 0 || cut.Height <= 0 ? Rectangle.Empty : cut;
  }

  /// <summary>The bottom edge of the rows' area, above the horizontal scroll bar.</summary>
  private int DataBottom => this.Height - (_horizontalScrollBarVisible ? this.Theme.ScrollBarSize : 0);

  /// <summary>The right edge of the cells' area, left of the vertical scroll bar.</summary>
  private int DataRight => this.Width - (_verticalScrollBarVisible ? this.Theme.ScrollBarSize : 0);

  private void CheckRowIndex(int rowIndex, bool allowHeader) {
    if (rowIndex < (allowHeader ? -1 : 0) || rowIndex >= this.DisplayRowCount)
      throw new ArgumentOutOfRangeException(nameof(rowIndex), rowIndex, "The row is not one of the grid's.");
  }

  private void CheckColumnIndex(int columnIndex, bool allowHeader) {
    if (columnIndex < (allowHeader ? -1 : 0) || columnIndex >= _columns.Count)
      throw new ArgumentOutOfRangeException(nameof(columnIndex), columnIndex, "The column is not one of the grid's.");
  }

  /// <summary>What <see cref="HitTest"/> found at a point: the kind of place, and the row and column there (-1 where
  /// there is none) with the edges they start at.</summary>
  public sealed partial class HitTestInfo : IEquatable<HitTestInfo> {
    /// <summary>The result for a point on none of the grid's parts.</summary>
    public static readonly HitTestInfo Nowhere = new(DataGridViewHitTestType.None, -1, -1, -1, -1);

    internal HitTestInfo(DataGridViewHitTestType type, int rowIndex, int columnIndex, int rowY, int columnX) {
      this.Type = type;
      this.RowIndex = rowIndex;
      this.ColumnIndex = columnIndex;
      this.RowY = rowY;
      this.ColumnX = columnX;
    }

    /// <summary>The kind of place the point is on.</summary>
    public DataGridViewHitTestType Type { get; }

    /// <summary>The row there, or -1.</summary>
    public int RowIndex { get; }

    /// <summary>The column there, or -1.</summary>
    public int ColumnIndex { get; }

    /// <summary>The top edge of the row there, or -1.</summary>
    public int RowY { get; }

    /// <summary>The left edge of the column there, or -1.</summary>
    public int ColumnX { get; }

    /// <inheritdoc/>
    public bool Equals(HitTestInfo? other)
        => other is not null && this.Type == other.Type && this.RowIndex == other.RowIndex && this.ColumnIndex == other.ColumnIndex
           && this.RowY == other.RowY && this.ColumnX == other.ColumnX;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is HitTestInfo other && this.Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Type, this.RowIndex, this.ColumnIndex, this.RowY, this.ColumnX);

    /// <inheritdoc/>
    public override string ToString() => "HitTestInfo { Type=" + this.Type + ", RowIndex=" + this.RowIndex + ", ColumnIndex=" + this.ColumnIndex + " }";
  }
}

/// <summary>The kind of place <see cref="DataGridView.HitTest"/> finds a point on.</summary>
public enum DataGridViewHitTestType {
  /// <summary>None of the grid's parts.</summary>
  None = 0,

  /// <summary>A cell.</summary>
  Cell = 1,

  /// <summary>A column header.</summary>
  ColumnHeader = 2,

  /// <summary>A row header.</summary>
  RowHeader = 3,

  /// <summary>The header cell above the row headers, left of the column headers.</summary>
  TopLeftHeader = 4,

  /// <summary>The horizontal scroll bar.</summary>
  HorizontalScrollBar = 5,

  /// <summary>The vertical scroll bar.</summary>
  VerticalScrollBar = 6,
}
