namespace Hawkynt.NativeForms;

// The …Changed events of a column's and a row's own settings (#450). The column raises its events from its setters; a
// row is a view over its item, so the grid raises the row events where it keeps the row's settings. Every one sits in
// the control's event list, so a grid that listens to none of them pays nothing.
public partial class DataGridView {
  private static readonly object _autoSizeColumnModeChangedEvent = new();
  private static readonly object _columnContextMenuStripChangedEvent = new();
  private static readonly object _columnDataPropertyNameChangedEvent = new();
  private static readonly object _columnDefaultCellStyleChangedEvent = new();
  private static readonly object _columnMinimumWidthChangedEvent = new();
  private static readonly object _columnSortModeChangedEvent = new();
  private static readonly object _columnStateChangedEvent = new();
  private static readonly object _columnToolTipTextChangedEvent = new();
  private static readonly object _rowDefaultCellStyleChangedEvent = new();
  private static readonly object _rowErrorTextChangedEvent = new();
  private static readonly object _rowHeightChangedEvent = new();
  private static readonly object _rowStateChangedEvent = new();

  /// <summary>A column's <see cref="DataGridViewColumn.AutoSizeMode"/> changed.</summary>
  public event EventHandler<DataGridViewAutoSizeColumnModeEventArgs>? AutoSizeColumnModeChanged {
    add => this.AddHandler(_autoSizeColumnModeChangedEvent, value);
    remove => this.RemoveHandler(_autoSizeColumnModeChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.ContextMenuStrip"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnContextMenuStripChanged {
    add => this.AddHandler(_columnContextMenuStripChangedEvent, value);
    remove => this.RemoveHandler(_columnContextMenuStripChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.DataPropertyName"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnDataPropertyNameChanged {
    add => this.AddHandler(_columnDataPropertyNameChangedEvent, value);
    remove => this.RemoveHandler(_columnDataPropertyNameChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.DefaultCellStyle"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnDefaultCellStyleChanged {
    add => this.AddHandler(_columnDefaultCellStyleChangedEvent, value);
    remove => this.RemoveHandler(_columnDefaultCellStyleChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.MinimumWidth"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnMinimumWidthChanged {
    add => this.AddHandler(_columnMinimumWidthChangedEvent, value);
    remove => this.RemoveHandler(_columnMinimumWidthChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.SortMode"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnSortModeChanged {
    add => this.AddHandler(_columnSortModeChangedEvent, value);
    remove => this.RemoveHandler(_columnSortModeChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.Frozen"/>, <see cref="DataGridViewColumn.ReadOnly"/>,
  /// <see cref="DataGridViewColumn.Resizable"/> or <see cref="DataGridViewColumn.Visible"/> changed, or it joined or left the selection.</summary>
  public event EventHandler<DataGridViewColumnStateChangedEventArgs>? ColumnStateChanged {
    add {
      this.StartReportingSelection();
      this.AddHandler(_columnStateChangedEvent, value);
    }
    remove => this.RemoveHandler(_columnStateChangedEvent, value);
  }

  /// <summary>A column's <see cref="DataGridViewColumn.ToolTipText"/> changed.</summary>
  public event EventHandler<DataGridViewColumnEventArgs>? ColumnToolTipTextChanged {
    add => this.AddHandler(_columnToolTipTextChangedEvent, value);
    remove => this.RemoveHandler(_columnToolTipTextChangedEvent, value);
  }

  /// <summary>A row's <see cref="DataGridViewRow.DefaultCellStyle"/> changed.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowDefaultCellStyleChanged {
    add => this.AddHandler(_rowDefaultCellStyleChangedEvent, value);
    remove => this.RemoveHandler(_rowDefaultCellStyleChangedEvent, value);
  }

  /// <summary>A row's <see cref="DataGridViewRow.ErrorText"/> changed.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowErrorTextChanged {
    add => this.AddHandler(_rowErrorTextChangedEvent, value);
    remove => this.RemoveHandler(_rowErrorTextChangedEvent, value);
  }

  /// <summary>A row's <see cref="DataGridViewRow.Height"/> changed: set, dragged or sized to its contents.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowHeightChanged {
    add => this.AddHandler(_rowHeightChangedEvent, value);
    remove => this.RemoveHandler(_rowHeightChangedEvent, value);
  }

  /// <summary>A row's <see cref="DataGridViewRow.Frozen"/>, <see cref="DataGridViewRow.ReadOnly"/>,
  /// <see cref="DataGridViewRow.Resizable"/> or <see cref="DataGridViewRow.Visible"/> changed; freezing or thawing a
  /// row raises it for every row whose state changed with it, and so does a selection change for every row it selected or
  /// deselected.</summary>
  public event EventHandler<DataGridViewRowStateChangedEventArgs>? RowStateChanged {
    add {
      this.StartReportingSelection();
      this.AddHandler(_rowStateChangedEvent, value);
    }
    remove => this.RemoveHandler(_rowStateChangedEvent, value);
  }

  // Raised from the column's setters.
  internal void OnColumnContextMenuStripChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnContextMenuStripChangedEvent, column);
  internal void OnColumnDataPropertyNameChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnDataPropertyNameChangedEvent, column);
  internal void OnColumnDefaultCellStyleChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnDefaultCellStyleChangedEvent, column);
  internal void OnColumnMinimumWidthChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnMinimumWidthChangedEvent, column);
  internal void OnColumnSortModeChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnSortModeChangedEvent, column);
  internal void OnColumnToolTipTextChanged(DataGridViewColumn column) => this.RaiseColumnEvent(_columnToolTipTextChangedEvent, column);

  internal void OnAutoSizeColumnModeChanged(DataGridViewColumn column, DataGridViewAutoSizeColumnMode previousMode) {
    if (this.GetHandler(_autoSizeColumnModeChangedEvent) is EventHandler<DataGridViewAutoSizeColumnModeEventArgs> handler)
      handler(this, new(column, previousMode));
  }

  internal void OnColumnStateChanged(DataGridViewColumn column, DataGridViewElementStates stateChanged) {
    if (this.GetHandler(_columnStateChangedEvent) is EventHandler<DataGridViewColumnStateChangedEventArgs> handler)
      handler(this, new(column, stateChanged));
  }

  private void ReportRowDefaultCellStyleChanged(int rowIndex) => this.RaiseRowEvent(_rowDefaultCellStyleChangedEvent, rowIndex);
  private void ReportRowErrorTextChanged(int rowIndex) => this.RaiseRowEvent(_rowErrorTextChangedEvent, rowIndex);
  private void ReportRowHeightChanged(int rowIndex) => this.RaiseRowEvent(_rowHeightChangedEvent, rowIndex);

  private void RaiseRowEvent(object key, int rowIndex) {
    if (rowIndex >= 0 && this.GetHandler(key) is EventHandler<DataGridViewRowEventArgs> handler)
      handler(this, new(this, rowIndex, this.RowItemOrNull(rowIndex)));
  }

  private void ReportRowStateChanged(int rowIndex, DataGridViewElementStates stateChanged) {
    if (rowIndex >= 0 && this.GetHandler(_rowStateChangedEvent) is EventHandler<DataGridViewRowStateChangedEventArgs> handler)
      handler(this, new(new(this, rowIndex), stateChanged));
  }

  /// <summary>Raises <see cref="RowStateChanged"/> for the rows between two frozen-row counts, in display order.</summary>
  private void ReportFrozenRowsChanged(int before, int after) {
    if (before == after || this.GetHandler(_rowStateChangedEvent) is null)
      return;

    for (int display = Math.Min(before, after), end = Math.Max(before, after); display < end; ++display)
      this.ReportRowStateChanged(this.ToModelIndex(display), DataGridViewElementStates.Frozen);
  }
}
