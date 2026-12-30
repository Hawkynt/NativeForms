using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The Details header: display order, resizing by the dividers, reordering by drag, header icons, the
// header style and the grid lines. Columns keep their model order in Columns (the sub-items follow
// it); only the presentation goes through the display order.
public partial class ListView {
  /// <summary>How far either side of a header divider the resize grip reaches.</summary>
  private const int _DividerGrip = 3;

  /// <summary>
  /// Whether Details view draws lines between the rows and the columns, as WinForms' <c>GridLines</c>:
  /// across the whole client area, also below the last item, in the theme's grid-line colour. Defaults to
  /// <see langword="false"/>.
  /// </summary>
  public bool GridLines {
    get => _options?.GridLines ?? false;
    set {
      if (this.GridLines == value)
        return;

      this.Opt.GridLines = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// How the Details header row is shown: <see cref="ColumnHeaderStyle.Clickable"/> (the default) raises
  /// <see cref="ColumnClick"/> and sorts on clicks, <see cref="ColumnHeaderStyle.Nonclickable"/> shows the
  /// row but ignores clicks (resizing and reordering still work), <see cref="ColumnHeaderStyle.None"/>
  /// hides it, the same as turning <see cref="ShowColumnHeaders"/> off.
  /// </summary>
  public ColumnHeaderStyle HeaderStyle {
    get => _options?.HeaderStyle ?? ColumnHeaderStyle.Clickable;
    set {
      if (this.HeaderStyle == value)
        return;

      this.Opt.HeaderStyle = value;
      _flatDirty = true;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>Whether the column header row is shown (Details view only): <see cref="HeaderStyle"/> is not
  /// <see cref="ColumnHeaderStyle.None"/>. Turning it on again restores a clickable header. Defaults to <see langword="true"/>.</summary>
  public bool ShowColumnHeaders {
    get => this.HeaderStyle != ColumnHeaderStyle.None;
    set {
      if (this.ShowColumnHeaders == value)
        return;

      this.HeaderStyle = value ? ColumnHeaderStyle.Clickable : ColumnHeaderStyle.None;
    }
  }

  /// <summary>
  /// Whether dragging a Details header moves its column, as WinForms' <c>AllowColumnReorder</c>: a press
  /// that travels a few pixels becomes a drag, an accent marker shows where the column would land, and the
  /// release raises <see cref="ColumnReordered"/> (cancellable) before <see cref="ColumnHeader.DisplayIndex"/>
  /// changes. <see cref="Columns"/> and the sub-items keep their order. While it is on, a header click
  /// raises <see cref="ColumnClick"/> on release, so a drag is never a click. Defaults to <see langword="false"/>.
  /// </summary>
  public bool AllowColumnReorder {
    get => _options?.AllowColumnReorder ?? false;
    set {
      if (this.AllowColumnReorder == value)
        return;

      this.Opt.AllowColumnReorder = value;
    }
  }

  /// <summary>Raised when a header drag drops a column at another display position, before it moves;
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> keeps the old order. See <see cref="AllowColumnReorder"/>.</summary>
  public event EventHandler<ColumnReorderedEventArgs>? ColumnReordered {
    add => this.Opt.ColumnReordered += value;
    remove {
      if (_options is { } options)
        options.ColumnReordered -= value;
    }
  }

  /// <summary>Raised while a header divider is dragged, before the column takes the new width; the handler
  /// can change <see cref="ColumnWidthChangingEventArgs.NewWidth"/> or cancel.</summary>
  public event EventHandler<ColumnWidthChangingEventArgs>? ColumnWidthChanging {
    add => this.Opt.ColumnWidthChanging += value;
    remove {
      if (_options is { } options)
        options.ColumnWidthChanging -= value;
    }
  }

  /// <summary>Raised after a column's <see cref="ColumnHeader.Width"/> changed, by a divider drag or in code.</summary>
  public event EventHandler<ColumnWidthChangedEventArgs>? ColumnWidthChanged {
    add => this.Opt.ColumnWidthChanged += value;
    remove {
      if (_options is { } options)
        options.ColumnWidthChanged -= value;
    }
  }

  /// <summary>Raises <see cref="ColumnReordered"/>.</summary>
  protected virtual void OnColumnReordered(ColumnReorderedEventArgs e) => _options?.ColumnReordered?.Invoke(this, e);

  /// <summary>Raises <see cref="ColumnWidthChanging"/>.</summary>
  protected virtual void OnColumnWidthChanging(ColumnWidthChangingEventArgs e) => _options?.ColumnWidthChanging?.Invoke(this, e);

  /// <summary>Raises <see cref="ColumnWidthChanged"/>.</summary>
  protected virtual void OnColumnWidthChanged(ColumnWidthChangedEventArgs e) => _options?.ColumnWidthChanged?.Invoke(this, e);

  // --- Display order ----------------------------------------------------------------------------

  /// <summary>The model index of the column shown at the given display position.</summary>
  private int ColumnAtDisplay(int displayIndex) => _options?.ColumnOrder is { } order ? order[displayIndex] : displayIndex;

  /// <summary>Called by <see cref="ColumnHeader.DisplayIndex"/>: where an attached column is shown.</summary>
  internal int GetDisplayIndex(ColumnHeader column) {
    var model = this.Columns.IndexOf(column);
    if (model < 0) {
      column.Owner = null; // removed since; it answers for itself again
      return column.RequestedDisplayIndex < 0 ? 0 : column.RequestedDisplayIndex;
    }

    return _options?.ColumnOrder is { } order ? Array.IndexOf(order, model) : model;
  }

  /// <summary>Called by <see cref="ColumnHeader.DisplayIndex"/>: shows an attached column at another
  /// position, shifting the ones in between.</summary>
  internal void SetDisplayIndex(ColumnHeader column, int displayIndex) {
    var model = this.Columns.IndexOf(column);
    if (model < 0) {
      column.Owner = null;
      column.RequestedDisplayIndex = displayIndex;
      return;
    }

    var count = this.Columns.Count;
    ArgumentOutOfRangeException.ThrowIfNegative(displayIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(displayIndex, count);

    var order = this.EnsureColumnOrder();
    var from = Array.IndexOf(order, model);
    if (from == displayIndex)
      return;

    if (from < displayIndex)
      Array.Copy(order, from + 1, order, from, displayIndex - from);
    else
      Array.Copy(order, displayIndex, order, displayIndex + 1, from - displayIndex);

    order[displayIndex] = model;
    for (var d = 0; d < count; ++d)
      this.Columns[order[d]].RequestedDisplayIndex = d;

    this.EndEdit(cancel: false); // the label editor sits over column 0, wherever it went
    this.Invalidate();
  }

  /// <summary>The display order as an array, materialized from the model order the first time it is needed.</summary>
  private int[] EnsureColumnOrder() {
    var options = this.Opt;
    var count = this.Columns.Count;
    if (options.ColumnOrder is { } order && order.Length == count)
      return order;

    options.ColumnOrder = order = new int[count];
    for (var i = 0; i < count; ++i)
      order[i] = i;

    return order;
  }

  /// <summary>
  /// Re-derives the display order after the column collection changed: attaches the columns, then sorts
  /// them by the display position each asked for (its model position when it asked for none), stably. While
  /// no column asks for one the order stays the model order and nothing is allocated.
  /// </summary>
  private void RebuildColumnOrder() {
    var columns = this.Columns;
    var count = columns.Count;
    var requested = false;
    for (var i = 0; i < count; ++i) {
      var column = columns[i];
      column.Owner = this;
      requested |= column.RequestedDisplayIndex >= 0;
    }

    if (!requested) {
      if (_options is { } options)
        options.ColumnOrder = null;

      return;
    }

    var order = this.EnsureColumnOrder();
    for (var i = 0; i < count; ++i)
      order[i] = i;

    for (var i = 1; i < count; ++i) {
      var value = order[i];
      var j = i - 1;
      while (j >= 0 && CompareDisplayKeys(columns, order[j], value) > 0) {
        order[j + 1] = order[j];
        --j;
      }

      order[j + 1] = value;
    }

    // The asked-for positions stay as they were: columns added one by one (AddRange, a designer's
    // InitializeComponent) each bring theirs, and normalizing after the first would lose the rest.
  }

  private static int CompareDisplayKeys(ObservableList<ColumnHeader> columns, int left, int right) {
    var leftKey = columns[left].RequestedDisplayIndex is var l and >= 0 ? l : left;
    var rightKey = columns[right].RequestedDisplayIndex is var r and >= 0 ? r : right;
    return leftKey != rightKey ? leftKey - rightKey : left - right;
  }

  /// <summary>Called by an attached column after its width changed.</summary>
  internal void OnColumnWidthChanged(ColumnHeader column) {
    var index = this.Columns.IndexOf(column);
    if (index < 0) {
      column.Owner = null;
      return;
    }

    this.OnColumnWidthChanged(new ColumnWidthChangedEventArgs(index));
  }

  /// <summary>
  /// The cell of item <paramref name="itemIndex"/> under column <paramref name="subItemIndex"/> in the Details view, as
  /// WinForms' sub-item rectangle: the whole row for cell 0, the column's span of the row for the others. Empty in
  /// the other views and for a cell without a column.
  /// </summary>
  internal Rectangle GetSubItemBounds(int itemIndex, int subItemIndex) {
    if (this.View != ListViewView.Details || itemIndex >= this.RowSourceCount)
      return Rectangle.Empty;

    var row = this.GetItemBounds(itemIndex);
    if (subItemIndex == 0 || row.IsEmpty)
      return row;

    return subItemIndex < this.Columns.Count
        ? new(row.X + this.ColumnLeft(subItemIndex), row.Y, this.Columns[subItemIndex].Width, row.Height)
        : Rectangle.Empty;
  }

  /// <summary>The left edge of a column (by model index) in the current display order.</summary>
  private int ColumnLeft(int model) {
    var left = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      if (c == model)
        return left;

      left += this.Columns[c].Width;
    }

    return left;
  }

  /// <summary>The column (model index) whose header spans the given x, or -1; <paramref name="left"/> is its left edge.</summary>
  private int HitTestHeader(int x, out int left) {
    left = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var width = this.Columns[c].Width;
      if (x >= left && x < left + width)
        return c;

      left += width;
    }

    return -1;
  }

  /// <summary>The column (model index) whose trailing divider is under the given x, or -1. Where dividers
  /// coincide (a zero-width column) the last one wins, so a collapsed column can be pulled open again.</summary>
  private int HitTestDivider(int x) {
    var found = -1;
    var right = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      right += this.Columns[c].Width;
      if (x >= right - _DividerGrip && x <= right + _DividerGrip)
        found = c;
    }

    return found;
  }

  /// <summary>The insertion slot (0 … column count) a reorder drag at the given x points at.</summary>
  private int DropSlotAt(int x) {
    var left = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var width = this.Columns[this.ColumnAtDisplay(d)].Width;
      if (x < left + (width / 2))
        return d;

      left += width;
    }

    return this.Columns.Count;
  }

  // --- Header input ------------------------------------------------------------------------------

  /// <summary>A press in the header band: a divider starts a resize, a header a click (or, with
  /// <see cref="AllowColumnReorder"/>, a click-or-drag decided on release).</summary>
  private void HeaderMouseDown(MouseEventArgs e) {
    var divider = this.HitTestDivider(e.X);
    if (divider >= 0) {
      var options = this.Opt;
      options.ResizeColumn = divider;
      options.ResizeStartX = e.X;
      options.ResizeStartWidth = this.Columns[divider].Width;
      return;
    }

    var column = this.HitTestHeader(e.X, out _);
    if (column < 0)
      return;

    if (this.AllowColumnReorder) {
      var options = this.Opt;
      options.PressedColumn = column;
      options.PressX = e.X;
      options.Reordering = false;
      return;
    }

    this.HandleHeaderClick(column);
  }

  /// <summary>Follows a header gesture in flight; <see langword="false"/> when there is none.</summary>
  private bool HeaderMouseMove(MouseEventArgs e) {
    if (_options is not { } options)
      return this.TrackDividerCursor(e);

    if (options.ResizeColumn >= 0) {
      this.ResizeColumnTo(options.ResizeColumn, Math.Max(0, options.ResizeStartWidth + (e.X - options.ResizeStartX)));
      return true;
    }

    if (options.PressedColumn >= 0) {
      if (!options.Reordering && Math.Abs(e.X - options.PressX) < _DragThreshold)
        return true;

      options.Reordering = true;
      var slot = this.DropSlotAt(e.X);
      if (slot != options.DropDisplayIndex) {
        options.DropDisplayIndex = slot;
        this.Invalidate();
      }

      return true;
    }

    return this.TrackDividerCursor(e);
  }

  /// <summary>Shows the resize cursor while the pointer is over a header divider.</summary>
  private bool TrackDividerCursor(MouseEventArgs e) {
    var over = this.HeaderHeight > 0 && e.Y >= 0 && e.Y < this.HeaderHeight && this.HitTestDivider(e.X) >= 0;
    if (over == (_options?.DividerCursor ?? false))
      return false;

    this.Opt.DividerCursor = over;
    this.SetRegionCursor(over ? Cursors.SizeWE : null);
    return false;
  }

  /// <summary>Ends a header gesture; <see langword="false"/> when there was none.</summary>
  private bool HeaderMouseUp() {
    if (_options is not { } options)
      return false;

    if (options.ResizeColumn >= 0) {
      options.ResizeColumn = -1;
      return true;
    }

    var column = options.PressedColumn;
    if (column < 0)
      return false;

    options.PressedColumn = -1;
    if (!options.Reordering) {
      if (column < this.Columns.Count)
        this.HandleHeaderClick(column);

      return true;
    }

    options.Reordering = false;
    var slot = options.DropDisplayIndex;
    options.DropDisplayIndex = -1;
    this.Invalidate();
    if (column >= this.Columns.Count || slot < 0)
      return true;

    var header = this.Columns[column];
    var from = this.GetDisplayIndex(header);
    var to = slot > from ? slot - 1 : slot;
    if (to == from)
      return true;

    var args = new ColumnReorderedEventArgs(from, to, header);
    this.OnColumnReordered(args);
    if (!args.Cancel)
      this.SetDisplayIndex(header, to);

    return true;
  }

  /// <summary>Asks <see cref="ColumnWidthChanging"/> about a divider drag's width, then applies what it settled on.</summary>
  private void ResizeColumnTo(int column, int width) {
    if (column >= this.Columns.Count)
      return;

    var header = this.Columns[column];
    if (width == header.Width)
      return;

    var args = new ColumnWidthChangingEventArgs(column, width);
    this.OnColumnWidthChanging(args);
    if (!args.Cancel)
      header.Width = Math.Max(0, args.NewWidth); // raises ColumnWidthChanged and repaints
  }

  // --- Header painting ---------------------------------------------------------------------------

  /// <summary>Paints the header band in display order: each cell's face, icon and caption, the sort arrow,
  /// the bottom rule and, during a reorder drag, the drop marker.</summary>
  private void PaintHeader(IGraphics g, ITheme theme, int width, int headerHeight) {
    g.FillRectangle(theme.HeaderBackground, new Rectangle(0, 0, width, headerHeight));

    var x = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var column = this.Columns[c];
      var bounds = new Rectangle(x, 0, column.Width, headerHeight);
      if (!this.OwnerDraw || !this.OwnerDrawHeader(g, theme, c, column, bounds))
        this.PaintHeaderCell(g, theme, c, column, bounds);
      x += column.Width;
    }

    this.PaintSortArrow(g, theme, headerHeight);
    g.DrawLine(theme.Border, 0, headerHeight - 1, width, headerHeight - 1);

    if (_options is { Reordering: true, DropDisplayIndex: >= 0 } options) {
      var markerX = 0;
      for (var d = 0; d < options.DropDisplayIndex && d < this.Columns.Count; ++d)
        markerX += this.Columns[this.ColumnAtDisplay(d)].Width;

      g.FillRectangle(theme.Accent, new Rectangle(Math.Max(0, markerX - 1), 0, 2, headerHeight));
    }
  }

  /// <summary>The default face of one header cell: the shared header face and caption, with the column's
  /// icon from <see cref="SmallImageList"/> before the caption when it has one.</summary>
  private void PaintHeaderCell(IGraphics g, ITheme theme, int columnIndex, ColumnHeader column, Rectangle bounds) {
    var list = this.SmallImageList;
    var image = list is null ? -1 : ImageList.ResolveIndex(list, column.ImageIndex, column.ImageKey);
    if (list is null || image < 0 || image >= list.Count || this.Backend is not { } backend) {
      GlyphRenderer.DrawHeaderCell(g, theme, bounds, column.Text, column.TextAlign, _CellPad, separator: true);
      return;
    }

    GlyphRenderer.DrawHeaderCell(g, theme, bounds, string.Empty, column.TextAlign, _CellPad, separator: true);
    var size = list.ImageSize;
    var iconHeight = Math.Min(size.Height, Math.Max(0, bounds.Height - 4));
    var iconWidth = size.Height == 0 ? 0 : size.Width * iconHeight / size.Height;
    var box = new Rectangle(bounds.X + _CellPad + 2, bounds.Y + ((bounds.Height - iconHeight) / 2), iconWidth, iconHeight);
    g.PushClip(bounds);
    list.Draw(g, backend, theme, image, box, this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
    var left = box.Right + _IconGap;
    var textRect = new Rectangle(left, bounds.Y, Math.Max(0, bounds.Right - left - _CellPad), bounds.Height);
    g.DrawText(TextTrim.ToWidth(g, column.Text, theme.DefaultFont, textRect.Width), theme.DefaultFont, theme.HeaderText, textRect, column.TextAlign);
    g.PopClip();
  }

  /// <summary>Draws <see cref="GridLines"/> over the item area: a rule under every row slot down to the
  /// bottom, and one after every column.</summary>
  private void PaintGridLines(IGraphics g, ITheme theme, int top, int firstFreeY, int width, int height) {
    var color = theme.GridLine;
    var rowHeight = this.ItemHeight;
    for (var y = firstFreeY + rowHeight - 1; y < height; y += rowHeight)
      g.DrawLine(color, 0, y, width, y);

    var x = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      x += this.Columns[this.ColumnAtDisplay(d)].Width;
      if (x >= width)
        break;

      g.DrawLine(color, x - 1, top, x - 1, height);
    }
  }
}
