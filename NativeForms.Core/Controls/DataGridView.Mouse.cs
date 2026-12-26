using System.Drawing;

namespace Hawkynt.NativeForms;

// The cell mouse events of WinForms' DataGridView (#450): CellMouseDown/Up/Click/DoubleClick/Move/Enter/Leave over every
// cell, the header cells included (a column header has row -1, a row header column -1), the row and column header
// clicks and double clicks, CellContentDoubleClick, and the divider double clicks that size a column or a row to its
// contents. The pointer state lives in a part made on the first press or the first tracked move.
public partial class DataGridView {
  private static readonly object _cellMouseDownEvent = new();
  private static readonly object _cellMouseUpEvent = new();
  private static readonly object _cellMouseClickEvent = new();
  private static readonly object _cellMouseDoubleClickEvent = new();
  private static readonly object _cellMouseMoveEvent = new();
  private static readonly object _cellMouseEnterEvent = new();
  private static readonly object _cellMouseLeaveEvent = new();
  private static readonly object _rowHeaderMouseClickEvent = new();
  private static readonly object _rowHeaderMouseDoubleClickEvent = new();
  private static readonly object _columnHeaderMouseDoubleClickEvent = new();
  private static readonly object _cellContentDoubleClickEvent = new();
  private static readonly object _columnDividerDoubleClickEvent = new();
  private static readonly object _rowDividerDoubleClickEvent = new();

  private sealed class MouseState {
    // The cell the last press went to, and how many clicks it counted.
    public int DownColumn = int.MinValue, DownRow = int.MinValue, DownClicks;

    // The last press, for telling a double click: what it hit (0 cell, 1 column divider, 2 row divider), where, when.
    public int LastKind = -1, LastA, LastB;
    public long LastTime;

    // Whether the last press went to a header cell's click zone: its release over the same header is a header click.
    public bool HeaderClick;

    // Whether the last press went to a data cell, with what its click needs on the release.
    public bool ClickArmed, ClickDouble;
    public int ClickX, ClickHeight;

    // The cell the pointer is over, for CellMouseEnter/CellMouseLeave; int.MinValue for none.
    public int OverColumn = int.MinValue, OverRow = int.MinValue;
  }

  private MouseState? _mouse;

  private MouseState Mouse => _mouse ??= new();

  /// <summary>A mouse button went down over a cell, a header cell included.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? CellMouseDown {
    add => this.AddHandler(_cellMouseDownEvent, value);
    remove => this.RemoveHandler(_cellMouseDownEvent, value);
  }

  /// <summary>A mouse button came up over a cell.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? CellMouseUp {
    add => this.AddHandler(_cellMouseUpEvent, value);
    remove => this.RemoveHandler(_cellMouseUpEvent, value);
  }

  /// <summary>A cell was clicked with any button: pressed and released over the same cell.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? CellMouseClick {
    add => this.AddHandler(_cellMouseClickEvent, value);
    remove => this.RemoveHandler(_cellMouseClickEvent, value);
  }

  /// <summary>A cell was double-clicked with any button.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? CellMouseDoubleClick {
    add => this.AddHandler(_cellMouseDoubleClickEvent, value);
    remove => this.RemoveHandler(_cellMouseDoubleClickEvent, value);
  }

  /// <summary>The pointer moved over a cell.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? CellMouseMove {
    add => this.AddHandler(_cellMouseMoveEvent, value);
    remove => this.RemoveHandler(_cellMouseMoveEvent, value);
  }

  /// <summary>The pointer entered a cell.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellMouseEnter {
    add => this.AddHandler(_cellMouseEnterEvent, value);
    remove => this.RemoveHandler(_cellMouseEnterEvent, value);
  }

  /// <summary>The pointer left a cell.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellMouseLeave {
    add => this.AddHandler(_cellMouseLeaveEvent, value);
    remove => this.RemoveHandler(_cellMouseLeaveEvent, value);
  }

  /// <summary>A row header was clicked.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? RowHeaderMouseClick {
    add => this.AddHandler(_rowHeaderMouseClickEvent, value);
    remove => this.RemoveHandler(_rowHeaderMouseClickEvent, value);
  }

  /// <summary>A row header was double-clicked.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? RowHeaderMouseDoubleClick {
    add => this.AddHandler(_rowHeaderMouseDoubleClickEvent, value);
    remove => this.RemoveHandler(_rowHeaderMouseDoubleClickEvent, value);
  }

  /// <summary>A column header was double-clicked.</summary>
  public event EventHandler<DataGridViewCellMouseEventArgs>? ColumnHeaderMouseDoubleClick {
    add => this.AddHandler(_columnHeaderMouseDoubleClickEvent, value);
    remove => this.RemoveHandler(_columnHeaderMouseDoubleClickEvent, value);
  }

  /// <summary>The content of a cell (a check box, a button, a link, an icon) was double-clicked.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellContentDoubleClick {
    add => this.AddHandler(_cellContentDoubleClickEvent, value);
    remove => this.RemoveHandler(_cellContentDoubleClickEvent, value);
  }

  /// <summary>The divider right of a resizable column header was double-clicked; unless handled, the column sizes to its contents.</summary>
  public event EventHandler<DataGridViewColumnDividerDoubleClickEventArgs>? ColumnDividerDoubleClick {
    add => this.AddHandler(_columnDividerDoubleClickEvent, value);
    remove => this.RemoveHandler(_columnDividerDoubleClickEvent, value);
  }

  /// <summary>The divider below a resizable row header was double-clicked; unless handled, the row sizes to its contents.</summary>
  public event EventHandler<DataGridViewRowDividerDoubleClickEventArgs>? RowDividerDoubleClick {
    add => this.AddHandler(_rowDividerDoubleClickEvent, value);
    remove => this.RemoveHandler(_rowDividerDoubleClickEvent, value);
  }

  /// <summary>Raises <see cref="CellMouseDown"/>.</summary>
  protected virtual void OnCellMouseDown(DataGridViewCellMouseEventArgs e) => this.Raise(_cellMouseDownEvent, e);

  /// <summary>Raises <see cref="CellMouseUp"/>.</summary>
  protected virtual void OnCellMouseUp(DataGridViewCellMouseEventArgs e) => this.Raise(_cellMouseUpEvent, e);

  /// <summary>Raises <see cref="CellMouseClick"/>, then <see cref="RowHeaderMouseClick"/> for a row header.</summary>
  protected virtual void OnCellMouseClick(DataGridViewCellMouseEventArgs e) {
    this.Raise(_cellMouseClickEvent, e);
    if (e.ColumnIndex == -1 && e.RowIndex >= 0)
      this.OnRowHeaderMouseClick(e);
  }

  /// <summary>Raises <see cref="CellMouseDoubleClick"/>, then <see cref="RowHeaderMouseDoubleClick"/> or <see cref="ColumnHeaderMouseDoubleClick"/> for a header.</summary>
  protected virtual void OnCellMouseDoubleClick(DataGridViewCellMouseEventArgs e) {
    this.Raise(_cellMouseDoubleClickEvent, e);
    if (e.ColumnIndex == -1 && e.RowIndex >= 0)
      this.OnRowHeaderMouseDoubleClick(e);
    else if (e.RowIndex == -1 && e.ColumnIndex >= 0)
      this.OnColumnHeaderMouseDoubleClick(e);
  }

  /// <summary>Raises <see cref="CellMouseMove"/>.</summary>
  protected virtual void OnCellMouseMove(DataGridViewCellMouseEventArgs e) => this.Raise(_cellMouseMoveEvent, e);

  /// <summary>Raises <see cref="CellMouseEnter"/>.</summary>
  protected virtual void OnCellMouseEnter(DataGridViewCellEventArgs e)
      => (this.GetHandler(_cellMouseEnterEvent) as EventHandler<DataGridViewCellEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CellMouseLeave"/>.</summary>
  protected virtual void OnCellMouseLeave(DataGridViewCellEventArgs e)
      => (this.GetHandler(_cellMouseLeaveEvent) as EventHandler<DataGridViewCellEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowHeaderMouseClick"/>.</summary>
  protected virtual void OnRowHeaderMouseClick(DataGridViewCellMouseEventArgs e) => this.Raise(_rowHeaderMouseClickEvent, e);

  /// <summary>Raises <see cref="RowHeaderMouseDoubleClick"/>.</summary>
  protected virtual void OnRowHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs e) => this.Raise(_rowHeaderMouseDoubleClickEvent, e);

  /// <summary>Raises <see cref="ColumnHeaderMouseDoubleClick"/>.</summary>
  protected virtual void OnColumnHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs e) => this.Raise(_columnHeaderMouseDoubleClickEvent, e);

  /// <summary>Raises <see cref="CellContentDoubleClick"/>.</summary>
  protected virtual void OnCellContentDoubleClick(DataGridViewCellEventArgs e)
      => (this.GetHandler(_cellContentDoubleClickEvent) as EventHandler<DataGridViewCellEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="ColumnDividerDoubleClick"/>; unless a handler set <see cref="DataGridViewColumnDividerDoubleClickEventArgs.Handled"/>, sizes the column to its contents.</summary>
  protected virtual void OnColumnDividerDoubleClick(DataGridViewColumnDividerDoubleClickEventArgs e) {
    (this.GetHandler(_columnDividerDoubleClickEvent) as EventHandler<DataGridViewColumnDividerDoubleClickEventArgs>)?.Invoke(this, e);
    if (!e.Handled && e.Button == MouseButtons.Left)
      this.AutoResizeColumn(e.ColumnIndex);
  }

  /// <summary>Raises <see cref="RowDividerDoubleClick"/>; unless a handler set <see cref="DataGridViewRowDividerDoubleClickEventArgs.Handled"/>, sizes the row to its contents.</summary>
  protected virtual void OnRowDividerDoubleClick(DataGridViewRowDividerDoubleClickEventArgs e) {
    (this.GetHandler(_rowDividerDoubleClickEvent) as EventHandler<DataGridViewRowDividerDoubleClickEventArgs>)?.Invoke(this, e);
    if (!e.Handled && e.Button == MouseButtons.Left)
      this.AutoResizeRow(e.RowIndex);
  }

  private void Raise(object key, DataGridViewCellMouseEventArgs e)
      => (this.GetHandler(key) as EventHandler<DataGridViewCellMouseEventArgs>)?.Invoke(this, e);

  /// <summary>A cell's content was clicked: <see cref="CellContentClick"/>, and <see cref="CellContentDoubleClick"/> on a double click.</summary>
  private void ContentClicked(int rowIndex, int columnIndex, bool isDouble) {
    this.OnCellContentClick(new(rowIndex, columnIndex));
    if (isDouble)
      this.OnCellContentDoubleClick(new(rowIndex, columnIndex));
  }

  /// <summary>
  /// The cell at a point, the headers included: the row is -1 on the column header row, the column -1 on the row
  /// headers (both for the corner). <see langword="false"/> over a scroll bar or past the last row or column.
  /// </summary>
  private bool CellAt(Point point, out int columnIndex, out int rowIndex, out Rectangle bounds) {
    columnIndex = rowIndex = -1;
    bounds = Rectangle.Empty;
    this.UpdateScrollBarVisibility();
    if ((_verticalScrollBarVisible && this.VerticalScrollBarBounds.Contains(point)) || (_horizontalScrollBarVisible && this.HorizontalScrollBarBounds.Contains(point)))
      return false;

    int top, height;
    if (point.Y < this.HeaderHeight)
      (top, height) = (0, this.HeaderHeight);
    else if ((rowIndex = this.HitTestRow(point.Y, out top, out height)) < 0)
      return false;

    int left, width;
    if (point.X < this.ContentLeft)
      (left, width) = (0, this.ContentLeft);
    else if ((columnIndex = this.HitTestColumn(point.X, out left)) < 0)
      return false;
    else
      width = _columns[columnIndex].Width;

    bounds = new(left, top, width, height);
    return true;
  }

  /// <summary>Whether a press repeats the last one, at the same target and within the double-click time; records it.</summary>
  private bool IsSecondPress(int kind, int a, int b) {
    var mouse = this.Mouse;
    var now = Environment.TickCount64;
    var repeat = mouse.LastKind == kind && mouse.LastA == a && mouse.LastB == b && now - mouse.LastTime <= this.Theme.DoubleClickTime;
    mouse.LastKind = kind;
    mouse.LastA = a;
    mouse.LastB = b;
    mouse.LastTime = repeat ? 0 : now; // a third press starts over
    return repeat;
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (_mouse is { } last)
      last.HeaderClick = last.ClickArmed = false;

    // A press on a divider resizes (and a second one sizes to the contents); it is no press on a cell.
    if (e.Button == MouseButtons.Left && this.OnDivider(e) is var divider and not 0) {
      if (divider == 1)
        this.MouseDownCore(e);
      if (_mouse is { } away)
        away.DownColumn = away.DownRow = int.MinValue;
      return;
    }

    var hit = this.CellAt(e.Location, out var columnIndex, out var rowIndex, out var bounds);
    var clicks = hit && this.IsSecondPress(0, columnIndex, rowIndex) ? 2 : 1;
    this.MouseDownCore(e);

    // A press that grabbed an edge resizes; it is no press on a cell.
    if (!hit || _resizeColumnIndex >= 0 || _rowState?.ResizeItem is not null || (_styles?.HeaderDrag ?? 0) != 0) {
      if (_mouse is { } idle)
        idle.DownColumn = idle.DownRow = int.MinValue;
      return;
    }

    var mouse = this.Mouse;
    mouse.DownColumn = columnIndex;
    mouse.DownRow = rowIndex;
    mouse.DownClicks = clicks;
    this.OnCellMouseDown(new(columnIndex, rowIndex, e.X - bounds.X, e.Y - bounds.Y, e.Button, e.Modifiers, clicks));
  }

  /// <summary>
  /// Whether a left press lands on a resizable column's header divider or a row's header divider: 0 for neither, 1 for a
  /// first press (which starts the resize), 2 for a second one, the divider double click, which sizes the column or row
  /// to its contents unless handled.
  /// </summary>
  private int OnDivider(MouseEventArgs e) {
    if (e.Y < this.HeaderHeight && this.HitTestColumnDivider(e.X) is var divider and >= 0 && this.CanUserResizeColumn(_columns[divider])) {
      if (!this.IsSecondPress(1, divider, 0))
        return 1;

      this.OnColumnDividerDoubleClick(new(divider, e.Button, e.Modifiers));
      return 2;
    }

    if (this.HitTestRowDivider(e.X, e.Y, out _) is { } item && this.Items.IndexOf(item) is var row and >= 0) {
      if (!this.IsSecondPress(2, row, 0))
        return 1;

      this.OnRowDividerDoubleClick(new(row, e.Button, e.Modifiers));
      return 2;
    }

    return 0;
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    this.MouseUpCore(e);
    if (!this.CellAt(e.Location, out var columnIndex, out var rowIndex, out var bounds))
      return;

    var args = new DataGridViewCellMouseEventArgs(columnIndex, rowIndex, e.X - bounds.X, e.Y - bounds.Y, e.Button, e.Modifiers, _mouse?.DownClicks ?? 1);
    this.OnCellMouseUp(args);
    if (_mouse is not { } mouse || mouse.DownColumn != columnIndex || mouse.DownRow != rowIndex)
      return;

    mouse.DownColumn = mouse.DownRow = int.MinValue;
    var headerClick = mouse.HeaderClick && rowIndex == -1 && columnIndex >= 0;
    var cellClick = mouse.ClickArmed && rowIndex >= 0 && columnIndex >= 0;
    mouse.HeaderClick = mouse.ClickArmed = false;
    if (cellClick)
      this.CellClicked(rowIndex, columnIndex, mouse.ClickX, mouse.ClickHeight, mouse.ClickDouble);
    this.OnCellMouseClick(args);
    if (headerClick)
      this.ColumnHeaderClicked(args);
    if (args.Clicks == 2)
      this.OnCellMouseDoubleClick(args);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    this.MouseMoveCore(e);

    // Tracking costs a hit test per move, so it runs only while someone listens.
    if (this.GetHandler(_cellMouseMoveEvent) is null && this.GetHandler(_cellMouseEnterEvent) is null && this.GetHandler(_cellMouseLeaveEvent) is null)
      return;

    if (!this.CellAt(e.Location, out var columnIndex, out var rowIndex, out var bounds)) {
      this.LeaveMouseCell();
      return;
    }

    var mouse = this.Mouse;
    if (mouse.OverColumn != columnIndex || mouse.OverRow != rowIndex) {
      this.LeaveMouseCell();
      mouse.OverColumn = columnIndex;
      mouse.OverRow = rowIndex;
      this.OnCellMouseEnter(new(rowIndex, columnIndex));
    }

    this.OnCellMouseMove(new(columnIndex, rowIndex, e.X - bounds.X, e.Y - bounds.Y, e.Button, e.Modifiers, 0));
  }

  /// <summary>The pointer left the cell it was over: <see cref="CellMouseLeave"/>.</summary>
  private void LeaveMouseCell() {
    if (_mouse is not { OverColumn: not int.MinValue } mouse)
      return;

    var (column, row) = (mouse.OverColumn, mouse.OverRow);
    mouse.OverColumn = mouse.OverRow = int.MinValue;
    this.OnCellMouseLeave(new(row, column));
  }

  /// <summary>
  /// Sizes a column to its contents, as WinForms' <c>AutoResizeColumn</c> with <c>AllCells</c>: the widest of its header
  /// text and every row's cell text, plus the cell padding. Does nothing before the grid is realized.
  /// </summary>
  /// <param name="columnIndex">The column's index into <see cref="Columns"/>.</param>
  public void AutoResizeColumn(int columnIndex) {
    ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(columnIndex, _columns.Count);
    if (this.Backend is not { } backend)
      return;

    var column = _columns[columnIndex];
    var font = this.Font;
    var widest = backend.MeasureText(column.HeaderText, font).Width + _SortArrowZoneWidth;
    var count = this.RowSourceCount;
    for (var row = 0; row < count; ++row) {
      if (!this.TryGetRowItem(row, out var item))
        break;
      if (this.IsRowHidden(item))
        continue;

      var width = backend.MeasureText(this.GetDisplayText(column, item, row), font).Width;
      if (column.ImageSelector?.Invoke(item) is not null)
        width += this.GetRowHeightFor(item, row) - 4 + _IconGap;
      widest = Math.Max(widest, width);
    }

    column.Width = Math.Max(Math.Max(_MinColumnWidth, column.MinimumWidth), widest + (_CellPadding * 2));
    this.Invalidate();
  }

  /// <summary>
  /// Sizes a row to its contents, as WinForms' <c>AutoResizeRow</c> with <c>AllCells</c>: the tallest of its wrapped text
  /// cells, at least <see cref="RowHeight"/>; the row keeps that height as its own. Does nothing before the grid is realized.
  /// </summary>
  /// <param name="rowIndex">The row's index into <see cref="Items"/>.</param>
  public void AutoResizeRow(int rowIndex) {
    ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(rowIndex, this.RowSourceCount);
    if (this.Backend is not { } backend || !this.TryGetRowItem(rowIndex, out var item) || item is null)
      return;

    var extras = this.RowExtrasFor(item);
    var height = this.ContentRowHeight(item, rowIndex, backend);
    if (extras.Height == height)
      return;

    extras.Height = height;
    this.OnRowLayoutChanged();
    this.ReportRowHeightChanged(rowIndex);
  }
}
