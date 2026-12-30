namespace Hawkynt.NativeForms;

// A row's own minimum height, and the virtual and bound grids' row height and dirty-state events (#715). A virtual or
// bound grid asks RowHeightInfoNeeded for each row's height, as WinForms does while AutoSizeRowsMode is None, and
// pushes a new height through RowHeightInfoPushed; a handled push leaves the height with the handler. The events sit in
// the control's event list and their arguments are reused, so a grid that listens to none of them pays nothing.
public partial class DataGridView {
  /// <summary>The least <see cref="DataGridViewRow.MinimumHeight"/> WinForms takes.</summary>
  internal const int MinimumRowThickness = 2;

  private static readonly object _rowMinimumHeightChangedEvent = new();
  private static readonly object _rowHeightInfoNeededEvent = new();
  private static readonly object _rowHeightInfoPushedEvent = new();
  private static readonly object _rowDirtyStateNeededEvent = new();

  /// <summary>A row's <see cref="DataGridViewRow.MinimumHeight"/> changed.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowMinimumHeightChanged {
    add => this.AddHandler(_rowMinimumHeightChangedEvent, value);
    remove => this.RemoveHandler(_rowMinimumHeightChangedEvent, value);
  }

  /// <summary>A <see cref="VirtualMode"/> or bound grid needs a row's height while <see cref="AutoSizeRowsMode"/> is
  /// <see cref="DataGridViewAutoSizeRowsMode.None"/>; set <see cref="DataGridViewRowHeightInfoNeededEventArgs.Height"/>.
  /// Raised whenever the row is laid out or painted, so keep it cheap.</summary>
  public event EventHandler<DataGridViewRowHeightInfoNeededEventArgs>? RowHeightInfoNeeded {
    add => this.AddHandler(_rowHeightInfoNeededEvent, value);
    remove => this.RemoveHandler(_rowHeightInfoNeededEvent, value);
  }

  /// <summary>A row of a <see cref="VirtualMode"/> or bound grid took a new height or minimum height, set or dragged.</summary>
  public event EventHandler<DataGridViewRowHeightInfoPushedEventArgs>? RowHeightInfoPushed {
    add => this.AddHandler(_rowHeightInfoPushedEvent, value);
    remove => this.RemoveHandler(_rowHeightInfoPushedEvent, value);
  }

  /// <summary>A <see cref="VirtualMode"/> grid asks whether the current row has uncommitted changes
  /// (<see cref="IsCurrentRowDirty"/>); <see cref="QuestionEventArgs.Response"/> starts as what the grid knows.</summary>
  public event EventHandler<QuestionEventArgs>? RowDirtyStateNeeded {
    add => this.AddHandler(_rowDirtyStateNeededEvent, value);
    remove => this.RemoveHandler(_rowDirtyStateNeededEvent, value);
  }

  /// <summary>Whether the current row has changes not yet committed: an edited cell, or a value stored since the row
  /// became current. A <see cref="VirtualMode"/> grid asks <see cref="RowDirtyStateNeeded"/>.</summary>
  public bool IsCurrentRowDirty {
    get {
      var known = this.IsCurrentCellDirty
          || (_rowState?.DirtyItem is { } dirty && ReferenceEquals(dirty, this.RowItemOrNull(_selectedRowIndex)));
      if (!this.VirtualMode || this.GetHandler(_rowDirtyStateNeededEvent) is not EventHandler<QuestionEventArgs> handler)
        return known;

      var e = new QuestionEventArgs(known);
      handler(this, e);
      return e.Response;
    }
  }

  /// <summary>Remembers that a value of the current row was stored, so the row reads dirty until it is left.</summary>
  private void MarkRowDirty(int rowIndex) {
    if (rowIndex == _selectedRowIndex && this.RowItemOrNull(rowIndex) is { } item)
      this.RowSettings.DirtyItem = item;
  }

  /// <summary>The current row is left: whatever it stored is committed.</summary>
  private void ClearRowDirty() {
    if (_rowState is { } state)
      state.DirtyItem = null;
  }

  /// <summary>Whether the grid asks and tells its row heights through the events: virtual or bound, as in WinForms.</summary>
  private bool ExchangesRowHeightInfo => this.VirtualMode || this.DataSource is not null;

  /// <summary>A row's smallest height: its own <see cref="DataGridViewRow.MinimumHeight"/>, else the grid's 4 pixels.</summary>
  private int OwnMinimumRowHeight(object? item)
      => this.TryGetRowExtras(item, out var extras) && extras.MinimumHeight >= 0 ? extras.MinimumHeight : _MinRowHeight;

  /// <summary>The height a row gets from <see cref="RowHeightInfoNeeded"/>, starting from the one the grid would give it.</summary>
  private int RowHeightThroughEvent(int modelIndex, int height, object? item) {
    if (!this.ExchangesRowHeightInfo || this.AutoSizeRowsMode != DataGridViewAutoSizeRowsMode.None
        || this.GetHandler(_rowHeightInfoNeededEvent) is not EventHandler<DataGridViewRowHeightInfoNeededEventArgs> handler)
      return height;

    var e = this.Pipeline.RowHeightInfo ??= new();
    e.Reset(modelIndex, height, this.OwnMinimumRowHeight(item));
    handler(this, e);
    return e.Height;
  }

  /// <summary>Tells <see cref="RowHeightInfoPushed"/> a row's new height; <see langword="true"/> when a handler keeps it,
  /// so the grid stores nothing.</summary>
  private bool PushRowHeight(int rowIndex, int height, int minimumHeight) {
    if (!this.ExchangesRowHeightInfo || this.GetHandler(_rowHeightInfoPushedEvent) is not EventHandler<DataGridViewRowHeightInfoPushedEventArgs> handler)
      return false;

    var e = new DataGridViewRowHeightInfoPushedEventArgs(rowIndex, height, minimumHeight);
    handler(this, e);
    return e.Handled;
  }

  internal int GetRowViewMinimumHeight(int rowIndex) {
    var item = this.RowItemOrNull(rowIndex);
    var minimum = this.OwnMinimumRowHeight(item);
    if (!this.ExchangesRowHeightInfo || this.AutoSizeRowsMode != DataGridViewAutoSizeRowsMode.None
        || this.GetHandler(_rowHeightInfoNeededEvent) is not EventHandler<DataGridViewRowHeightInfoNeededEventArgs> handler)
      return minimum;

    var e = this.Pipeline.RowHeightInfo ??= new();
    e.Reset(rowIndex, this.GetRowViewHeight(rowIndex), minimum);
    handler(this, e);
    return e.MinimumHeight;
  }

  internal void SetRowViewMinimumHeight(int rowIndex, int minimumHeight) {
    ArgumentOutOfRangeException.ThrowIfLessThan(minimumHeight, MinimumRowThickness, nameof(minimumHeight));
    if (minimumHeight == this.GetRowViewMinimumHeight(rowIndex))
      return;

    var height = Math.Max(minimumHeight, this.GetRowViewHeight(rowIndex));
    if (this.PushRowHeight(rowIndex, height, minimumHeight)) {
      this.OnRowLayoutChanged();
      this.RaiseRowEvent(_rowMinimumHeightChangedEvent, rowIndex);
      return;
    }

    var extras = this.RowExtrasAt(rowIndex);
    var grows = extras.Height >= 0 ? extras.Height < minimumHeight : this.GetRowViewHeight(rowIndex) < minimumHeight;
    extras.MinimumHeight = minimumHeight;
    this.RowSettings.AnyMinimumHeight = true;
    if (grows)
      extras.Height = minimumHeight;

    this.OnRowLayoutChanged();
    this.RaiseRowEvent(_rowMinimumHeightChangedEvent, rowIndex);
    if (grows)
      this.ReportRowHeightChanged(rowIndex);
  }
}
