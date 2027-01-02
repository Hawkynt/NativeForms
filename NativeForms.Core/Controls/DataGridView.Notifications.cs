using System.ComponentModel;
using System.Drawing;

namespace Hawkynt.NativeForms;

// The grid's notification events of WinForms (#450): the current cell's Enter/Leave pairs, the context menu and the tooltip
// a handler gives a cell, Scroll, and the …Changed events of the grid's and the columns' settings. Every one sits in the
// control's event list, so a grid that listens to none of them pays nothing.
public partial class DataGridView {
  private static readonly object _cellEnterEvent = new();
  private static readonly object _cellLeaveEvent = new();
  private static readonly object _rowEnterEvent = new();
  private static readonly object _rowLeaveEvent = new();
  private static readonly object _cellToolTipTextNeededEvent = new();
  private static readonly object _cellContextMenuStripNeededEvent = new();
  private static readonly object _rowContextMenuStripNeededEvent = new();
  private static readonly object _scrollEvent = new();
  private static readonly object _allowUserToAddRowsChangedEvent = new();
  private static readonly object _allowUserToDeleteRowsChangedEvent = new();
  private static readonly object _allowUserToOrderColumnsChangedEvent = new();
  private static readonly object _allowUserToResizeColumnsChangedEvent = new();
  private static readonly object _allowUserToResizeRowsChangedEvent = new();
  private static readonly object _autoSizeColumnsModeChangedEvent = new();
  private static readonly object _autoSizeRowsModeChangedEvent = new();
  private static readonly object _dataSourceChangedEvent = new();
  private static readonly object _editModeChangedEvent = new();
  private static readonly object _multiSelectChangedEvent = new();
  private static readonly object _readOnlyChangedEvent = new();
  private static readonly object _autoGenerateColumnsChangedEvent = new();
  private static readonly object _columnAddedEvent = new();
  private static readonly object _columnRemovedEvent = new();
  private static readonly object _columnWidthChangedEvent = new();
  private static readonly object _columnNameChangedEvent = new();
  private static readonly object _columnHeaderTextChangedEvent = new();
  private static readonly object _columnAlignmentChangedEvent = new();
  private static readonly object _columnsChangedEvent = new();
  private static readonly object _columnDisplayIndexChangedEvent = new();

  /// <summary>A cell became the current cell.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellEnter { add => this.AddHandler(_cellEnterEvent, value); remove => this.RemoveHandler(_cellEnterEvent, value); }

  /// <summary>The current cell is about to be another one.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellLeave { add => this.AddHandler(_cellLeaveEvent, value); remove => this.RemoveHandler(_cellLeaveEvent, value); }

  /// <summary>A row became the current row.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? RowEnter { add => this.AddHandler(_rowEnterEvent, value); remove => this.RemoveHandler(_rowEnterEvent, value); }

  /// <summary>The current row is about to be another one.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? RowLeave { add => this.AddHandler(_rowLeaveEvent, value); remove => this.RemoveHandler(_rowLeaveEvent, value); }

  /// <summary>A cell's tooltip is needed; set <see cref="DataGridViewCellToolTipTextNeededEventArgs.ToolTipText"/>.</summary>
  public event EventHandler<DataGridViewCellToolTipTextNeededEventArgs>? CellToolTipTextNeeded {
    add => this.AddHandler(_cellToolTipTextNeededEvent, value);
    remove => this.RemoveHandler(_cellToolTipTextNeededEvent, value);
  }

  /// <summary>A cell was right-clicked; set <see cref="DataGridViewCellContextMenuStripNeededEventArgs.ContextMenuStrip"/> to its menu.</summary>
  public event EventHandler<DataGridViewCellContextMenuStripNeededEventArgs>? CellContextMenuStripNeeded {
    add => this.AddHandler(_cellContextMenuStripNeededEvent, value);
    remove => this.RemoveHandler(_cellContextMenuStripNeededEvent, value);
  }

  /// <summary>A row was right-clicked on a cell without a menu; set <see cref="DataGridViewRowContextMenuStripNeededEventArgs.ContextMenuStrip"/>.</summary>
  public event EventHandler<DataGridViewRowContextMenuStripNeededEventArgs>? RowContextMenuStripNeeded {
    add => this.AddHandler(_rowContextMenuStripNeededEvent, value);
    remove => this.RemoveHandler(_rowContextMenuStripNeededEvent, value);
  }

  /// <summary>The rows scrolled (<see cref="ScrollOrientation.VerticalScroll"/>, in display rows) or the columns did
  /// (<see cref="ScrollOrientation.HorizontalScroll"/>, in pixels).</summary>
  public event EventHandler<ScrollEventArgs>? Scroll { add => this.AddHandler(_scrollEvent, value); remove => this.RemoveHandler(_scrollEvent, value); }

  /// <summary><see cref="AllowUserToAddRows"/> changed.</summary>
  public event EventHandler? AllowUserToAddRowsChanged { add => this.AddHandler(_allowUserToAddRowsChangedEvent, value); remove => this.RemoveHandler(_allowUserToAddRowsChangedEvent, value); }

  /// <summary><see cref="AllowUserToDeleteRows"/> changed.</summary>
  public event EventHandler? AllowUserToDeleteRowsChanged { add => this.AddHandler(_allowUserToDeleteRowsChangedEvent, value); remove => this.RemoveHandler(_allowUserToDeleteRowsChangedEvent, value); }

  /// <summary><see cref="AllowUserToOrderColumns"/> changed.</summary>
  public event EventHandler? AllowUserToOrderColumnsChanged { add => this.AddHandler(_allowUserToOrderColumnsChangedEvent, value); remove => this.RemoveHandler(_allowUserToOrderColumnsChangedEvent, value); }

  /// <summary><see cref="AllowUserToResizeColumns"/> changed.</summary>
  public event EventHandler? AllowUserToResizeColumnsChanged { add => this.AddHandler(_allowUserToResizeColumnsChangedEvent, value); remove => this.RemoveHandler(_allowUserToResizeColumnsChangedEvent, value); }

  /// <summary><see cref="AllowUserToResizeRows"/> changed.</summary>
  public event EventHandler? AllowUserToResizeRowsChanged { add => this.AddHandler(_allowUserToResizeRowsChangedEvent, value); remove => this.RemoveHandler(_allowUserToResizeRowsChangedEvent, value); }

  /// <summary><see cref="AutoSizeColumnsMode"/> changed.</summary>
  public event EventHandler? AutoSizeColumnsModeChanged { add => this.AddHandler(_autoSizeColumnsModeChangedEvent, value); remove => this.RemoveHandler(_autoSizeColumnsModeChangedEvent, value); }

  /// <summary><see cref="AutoSizeRowsMode"/> changed.</summary>
  public event EventHandler? AutoSizeRowsModeChanged { add => this.AddHandler(_autoSizeRowsModeChangedEvent, value); remove => this.RemoveHandler(_autoSizeRowsModeChangedEvent, value); }

  /// <summary><see cref="DataSource"/> was set to another source.</summary>
  public event EventHandler? DataSourceChanged { add => this.AddHandler(_dataSourceChangedEvent, value); remove => this.RemoveHandler(_dataSourceChangedEvent, value); }

  /// <summary><see cref="EditMode"/> changed.</summary>
  public event EventHandler? EditModeChanged { add => this.AddHandler(_editModeChangedEvent, value); remove => this.RemoveHandler(_editModeChangedEvent, value); }

  /// <summary><see cref="MultiSelect"/> changed.</summary>
  public event EventHandler? MultiSelectChanged { add => this.AddHandler(_multiSelectChangedEvent, value); remove => this.RemoveHandler(_multiSelectChangedEvent, value); }

  /// <summary><see cref="ReadOnly"/> changed.</summary>
  public event EventHandler? ReadOnlyChanged { add => this.AddHandler(_readOnlyChangedEvent, value); remove => this.RemoveHandler(_readOnlyChangedEvent, value); }

  /// <summary><see cref="AutoGenerateColumns"/> changed.</summary>
  public event EventHandler? AutoGenerateColumnsChanged { add => this.AddHandler(_autoGenerateColumnsChangedEvent, value); remove => this.RemoveHandler(_autoGenerateColumnsChangedEvent, value); }

  /// <summary>A column joined <see cref="Columns"/>.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnAdded { add => this.AddHandler(_columnAddedEvent, value); remove => this.RemoveHandler(_columnAddedEvent, value); }

  /// <summary>A column left <see cref="Columns"/>.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnRemoved { add => this.AddHandler(_columnRemovedEvent, value); remove => this.RemoveHandler(_columnRemovedEvent, value); }

  /// <summary>A column's <see cref="DataGridViewColumn.Width"/> changed: set, dragged or sized to its contents.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnWidthChanged { add => this.AddHandler(_columnWidthChangedEvent, value); remove => this.RemoveHandler(_columnWidthChangedEvent, value); }

  /// <summary>A column's <see cref="DataGridViewColumn.Name"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnNameChanged { add => this.AddHandler(_columnNameChangedEvent, value); remove => this.RemoveHandler(_columnNameChangedEvent, value); }

  /// <summary>A column's <see cref="DataGridViewColumn.HeaderText"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnHeaderTextChanged {
    add => this.AddHandler(_columnHeaderTextChangedEvent, value);
    remove => this.RemoveHandler(_columnHeaderTextChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.Alignment"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnAlignmentChanged {
    add => this.AddHandler(_columnAlignmentChangedEvent, value);
    remove => this.RemoveHandler(_columnAlignmentChangedEvent, value);
  }

  /// <summary><see cref="DataGridViewColumnCollection.CollectionChanged"/>, kept with the grid's events so the collection has no field for it.</summary>
  internal event CollectionChangeEventHandler? ColumnsChanged {
    add => this.AddHandler(_columnsChangedEvent, value);
    remove => this.RemoveHandler(_columnsChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.DisplayIndex"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnDisplayIndexChanged {
    add => this.AddHandler(_columnDisplayIndexChangedEvent, value);
    remove => this.RemoveHandler(_columnDisplayIndexChangedEvent, value);
  }

  /// <summary>Raises the <c>…Changed</c> event of a grid setting.</summary>
  private void RaiseChanged(object key) => this.RaiseEvent(key, EventArgs.Empty);

  // The column events, raised from the column and the collection.
  internal void OnColumnAdded(DataGridViewColumn column) => this.RaiseColumnEvent(_columnAddedEvent, column);
  internal void OnColumnRemoved(DataGridViewColumn column) => this.RaiseColumnEvent(_columnRemovedEvent, column);
  internal void OnColumnWidthChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnWidthChangedEvent, column);
  internal void OnColumnHeaderTextChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnHeaderTextChangedEvent, column);
  internal void OnColumnAlignmentChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnAlignmentChangedEvent, column);

  internal void OnColumnsChanged(CollectionChangeAction action, DataGridViewColumn? column) {
    if (this.GetHandler(_columnsChangedEvent) is CollectionChangeEventHandler handler)
      handler(_columns, new(action, column));
  }

  internal void OnColumnNameChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnNameChangedEvent, column);
  internal void OnColumnDisplayIndexChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnDisplayIndexChangedEvent, column);

  private void RaiseColumnEvent(object key, DataGridViewColumn column) {
    if (this.GetHandler(key) is EventHandler<DataGridViewColumnEventArgs> handler)
      handler(this, new(column));
  }

  /// <summary>Raises <see cref="Scroll"/> when a scroll position moved.</summary>
  private void ReportScroll(int oldValue, int newValue, ScrollOrientation orientation) {
    if (oldValue == newValue || this.GetHandler(_scrollEvent) is not EventHandler<ScrollEventArgs> handler)
      return;

    var type = Math.Abs(newValue - oldValue) == 1 && orientation == ScrollOrientation.VerticalScroll
        ? newValue > oldValue ? ScrollEventType.SmallIncrement : ScrollEventType.SmallDecrement
        : ScrollEventType.ThumbPosition;
    handler(this, new(type, oldValue, newValue, orientation));
  }

  /// <summary>Whether anyone listens to the current cell's moves.</summary>
  private bool ListensToCurrentCell
      => this.GetHandler(_currentCellChangedEvent) is not null || this.GetHandler(_cellEnterEvent) is not null || this.GetHandler(_cellLeaveEvent) is not null
         || this.GetHandler(_rowEnterEvent) is not null || this.GetHandler(_rowLeaveEvent) is not null;

  /// <summary>The current cell moved from one cell to another: CellLeave, RowLeave, RowEnter, CellEnter, in WinForms' order.</summary>
  private void ReportCellMove(Point from, Point to) {
    var rowChanges = from.Y != to.Y;
    if (from.X >= 0 && from.Y >= 0)
      this.RaiseCellEvent(_cellLeaveEvent, from);
    if (rowChanges && from.Y >= 0)
      this.RaiseCellEvent(_rowLeaveEvent, from);
    if (rowChanges && to.Y >= 0)
      this.RaiseCellEvent(_rowEnterEvent, to);
    if (to.X >= 0 && to.Y >= 0)
      this.RaiseCellEvent(_cellEnterEvent, to);
  }

  private void RaiseCellEvent(object key, Point cell) {
    if (this.GetHandler(key) is EventHandler<DataGridViewCellEventArgs> handler)
      handler(this, new(cell.Y, cell.X));
  }

  /// <summary>The tip a cell shows: its own, as <see cref="CellToolTipTextNeeded"/> leaves it.</summary>
  private string? ToolTipThroughEvent(int columnIndex, int rowIndex, string? own) {
    if (this.GetHandler(_cellToolTipTextNeededEvent) is not EventHandler<DataGridViewCellToolTipTextNeededEventArgs> handler)
      return own;

    var e = new DataGridViewCellToolTipTextNeededEventArgs(columnIndex, rowIndex, own ?? string.Empty);
    handler(this, e);
    return e.ToolTipText.Length > 0 ? e.ToolTipText : null;
  }

  /// <summary>
  /// The menu a right-click at a point opens: the cell's from <see cref="CellContextMenuStripNeeded"/>, else its row's
  /// from <see cref="RowContextMenuStripNeeded"/>, else its column's <see cref="DataGridViewColumn.ContextMenuStrip"/>,
  /// else the grid's own, as WinForms inherits them.
  /// </summary>
  private protected override ContextMenuStrip? ContextMenuAt(Point location) {
    if (!this.CellAt(location, out var columnIndex, out var rowIndex, out _))
      return this.ContextMenuStrip;

    var menu = rowIndex >= 0 && columnIndex >= 0 ? this.GetCellViewContextMenuStrip(columnIndex, rowIndex)
        : columnIndex >= 0 ? _columns[columnIndex].HeaderContextMenuStrip
        : rowIndex >= 0 ? this.GetRowHeaderContextMenuStrip(rowIndex)
        : null;
    if (this.GetHandler(_cellContextMenuStripNeededEvent) is EventHandler<DataGridViewCellContextMenuStripNeededEventArgs> cellHandler) {
      var e = new DataGridViewCellContextMenuStripNeededEventArgs(columnIndex, rowIndex) { ContextMenuStrip = menu };
      cellHandler(this, e);
      menu = e.ContextMenuStrip;
    }

    if (menu is null && rowIndex >= 0) {
      menu = this.GetRowViewContextMenuStrip(rowIndex);
      if (this.GetHandler(_rowContextMenuStripNeededEvent) is EventHandler<DataGridViewRowContextMenuStripNeededEventArgs> rowHandler) {
        var e = new DataGridViewRowContextMenuStripNeededEventArgs(rowIndex) { ContextMenuStrip = menu };
        rowHandler(this, e);
        menu = e.ContextMenuStrip;
      }
    }

    if (menu is null && columnIndex >= 0)
      menu = _columns[columnIndex].ContextMenuStrip;

    return menu ?? this.ContextMenuStrip;
  }
}
