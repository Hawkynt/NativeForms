using System.Collections;
using ListChangedType = System.ComponentModel.ListChangedType;
using IListSource = System.ComponentModel.IListSource;
using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Row management (#449): the new-row placeholder, deleting and resizing rows, the row count, the row
// added/removed reports and the data member. The events live in the control's sparse event list and the
// settings in one lazily made part, so a grid that uses none of it pays nothing.
public partial class DataGridView {
  private static readonly object _defaultValuesNeededEvent = new();
  private static readonly object _userAddedRowEvent = new();
  private static readonly object _userDeletingRowEvent = new();
  private static readonly object _userDeletedRowEvent = new();
  private static readonly object _cancelRowEditEvent = new();
  private static readonly object _rowsAddedEvent = new();
  private static readonly object _rowsRemovedEvent = new();
  private static readonly object _dataBindingCompleteEvent = new();

  /// <summary>The row settings, the pending new row and the user's row heights, made on first use.</summary>
  private sealed class RowState {
    public bool DenyDelete;
    public bool DenyResize;
    public Func<object?>? NewItemFactory;

    // The item typing into the new row added, until a value of it is stored or the edit is cancelled.
    public object? PendingNewItem;

    // The settings given to the new row, which has no item yet to keep them with.
    public RowExtras? NewRowExtras;

    // The row count RowsAdded/RowsRemoved last reported from, so a reset can say what went.
    public int KnownRowCount;

    // Each row's own settings (its height, dragged or set, its visibility, style, …), by item, so they follow the
    // item through sorting and go with it when it is removed. The flags say whether any row holds such a setting,
    // so the paint and layout paths look nothing up until one does.
    public ConditionalWeakTable<object, RowExtras>? Extras;
    public bool AnyHidden;
    public bool AnyReadOnly;
    public bool AnyErrorText;
    public bool AnyStyle;
    public bool AnyResizable;
    public bool AnyCellSettings;
    public bool AnyMinimumHeight;
    public bool AnyHeaderValue;

    // The current row's item once a value of it was stored, until the row is left (IsCurrentRowDirty).
    public object? DirtyItem;

    // The selection last reported through RowStateChanged, ColumnStateChanged and CellStateChanged, kept from the first
    // subscription on, so a selection change reports what it selected and deselected.
    public int[]? ReportedRows;
    public DataGridViewColumn[]? ReportedColumns;
    public long[]? ReportedCells;
    public object? ResizeItem;
    public int ResizeIndex;
    public int ResizeStart;
    public int ResizeStartHeight;

    // The Rows view, made on first use.
    public DataGridViewRowCollection? Rows;

    // The binding source the rows follow, and how deep the grid is in a change of its own to that source's list.
    public BindingSource? Followed;

    // How many leading display rows are frozen under the column headers.
    public int FrozenRows;

    // The virtual rows of the cell-valued virtual mode made so far, by index.
    public Dictionary<int, VirtualRow>? VirtualRows;
    public int OwnChange;

    // AutoGenerateColumns turned off.
    public bool NoAutoColumns;
  }

  private RowState? _rowState;

  private RowState RowSettings => _rowState ??= new();

  /// <summary>The smallest height a user can drag a row to.</summary>
  private const int _MinRowHeight = 4;

  /// <summary>Whether the Delete key removes the selected rows from <see cref="Items"/>, raising
  /// <see cref="UserDeletingRow"/> (vetoable) and <see cref="UserDeletedRow"/>. Defaults to
  /// <see langword="true"/>; a <see cref="ReadOnly"/> or virtual grid deletes nothing.</summary>
  public bool AllowUserToDeleteRows {
    get => !(_rowState?.DenyDelete ?? false);
    set {
      if (value == this.AllowUserToDeleteRows)
        return;
      this.RowSettings.DenyDelete = !value;
      this.RaiseChanged(_allowUserToDeleteRowsChangedEvent);
    }
  }

  /// <summary>Whether dragging a row's bottom edge in the row headers resizes that row. Defaults to
  /// <see langword="true"/>; it needs <see cref="ShowRowHeaders"/> and does nothing in <see cref="VirtualMode"/>.</summary>
  public bool AllowUserToResizeRows {
    get => !(_rowState?.DenyResize ?? false);
    set {
      if (value == this.AllowUserToResizeRows)
        return;
      this.RowSettings.DenyResize = !value;
      this.RaiseChanged(_allowUserToResizeRowsChangedEvent);
    }
  }

  /// <summary>Makes the item typing into the new row adds; the reflection-free stand-in for WinForms creating it
  /// from the data source. <see langword="null"/> (the default) adds a row of one cell value per column
  /// (<c>object?[]</c>) to an unbound grid and nothing to a bound one.</summary>
  public Func<object?>? NewItemFactory {
    get => _rowState?.NewItemFactory;
    set {
      if (value != _rowState?.NewItemFactory)
        this.RowSettings.NewItemFactory = value;
    }
  }

  /// <summary>
  /// The number of data rows: the items, or <see cref="VirtualRowCount"/> in <see cref="VirtualMode"/>; the new
  /// row is not counted. Setting it in virtual mode sets <see cref="VirtualRowCount"/>; otherwise it removes
  /// items from the end or adds new ones from <see cref="NewItemFactory"/> — without one, unbound rows of
  /// one cell value per column (<c>object?[]</c>).
  /// </summary>
  public int RowCount {
    get => this.VirtualMode ? Math.Max(0, this.VirtualRowCount) : this.Items.Count;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (this.VirtualMode) {
        this.VirtualRowCount = value;
        return;
      }

      var items = this.Items;
      while (items.Count > value)
        items.RemoveAt(items.Count - 1);

      while (items.Count < value)
        items.Add(this.MakeUnboundItem());
    }
  }

  /// <summary>Raised when typing into the new row made its item, before it joins <see cref="Items"/>, so a
  /// handler can fill in the defaults.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? DefaultValuesNeeded {
    add => this.AddHandler(_defaultValuesNeededEvent, value);
    remove => this.RemoveHandler(_defaultValuesNeededEvent, value);
  }

  /// <summary>Raised after typing into the new row added an item and began editing it.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? UserAddedRow {
    add => this.AddHandler(_userAddedRowEvent, value);
    remove => this.RemoveHandler(_userAddedRowEvent, value);
  }

  /// <summary>Raised before the Delete key removes a row; set <see cref="DataGridViewRowCancelEventArgs.Cancel"/>
  /// to keep it.</summary>
  public event EventHandler<DataGridViewRowCancelEventArgs>? UserDeletingRow {
    add => this.AddHandler(_userDeletingRowEvent, value);
    remove => this.RemoveHandler(_userDeletingRowEvent, value);
  }

  /// <summary>Raised after the Delete key removed a row.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? UserDeletedRow {
    add => this.AddHandler(_userDeletedRowEvent, value);
    remove => this.RemoveHandler(_userDeletedRowEvent, value);
  }

  /// <summary>Raised after cancelling the first edit of a row the new row added removed that row again.</summary>
  public event EventHandler<QuestionEventArgs>? CancelRowEdit {
    add => this.AddHandler(_cancelRowEditEvent, value);
    remove => this.RemoveHandler(_cancelRowEditEvent, value);
  }

  /// <summary>Raised after rows were added: to <see cref="Items"/>, or by a larger <see cref="VirtualRowCount"/>.</summary>
  public event EventHandler<DataGridViewRowsAddedEventArgs>? RowsAdded {
    add {
      this.StartCountingRows();
      this.AddHandler(_rowsAddedEvent, value);
    }
    remove => this.RemoveHandler(_rowsAddedEvent, value);
  }

  /// <summary>Raised after rows were removed: from <see cref="Items"/>, or by a smaller <see cref="VirtualRowCount"/>.</summary>
  public event EventHandler<DataGridViewRowsRemovedEventArgs>? RowsRemoved {
    add {
      this.StartCountingRows();
      this.AddHandler(_rowsRemovedEvent, value);
    }
    remove => this.RemoveHandler(_rowsRemovedEvent, value);
  }

  /// <summary>Raised after the rows were filled from <see cref="DataSource"/> and <see cref="DataMember"/>.</summary>
  public event EventHandler<DataGridViewBindingCompleteEventArgs>? DataBindingComplete {
    add => this.AddHandler(_dataBindingCompleteEvent, value);
    remove => this.RemoveHandler(_dataBindingCompleteEvent, value);
  }

  /// <summary>Raises <see cref="DefaultValuesNeeded"/>.</summary>
  protected virtual void OnDefaultValuesNeeded(DataGridViewRowEventArgs e)
      => (this.GetHandler(_defaultValuesNeededEvent) as EventHandler<DataGridViewRowEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="UserAddedRow"/>.</summary>
  protected virtual void OnUserAddedRow(DataGridViewRowEventArgs e)
      => (this.GetHandler(_userAddedRowEvent) as EventHandler<DataGridViewRowEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="UserDeletingRow"/>.</summary>
  protected virtual void OnUserDeletingRow(DataGridViewRowCancelEventArgs e)
      => (this.GetHandler(_userDeletingRowEvent) as EventHandler<DataGridViewRowCancelEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="UserDeletedRow"/>.</summary>
  protected virtual void OnUserDeletedRow(DataGridViewRowEventArgs e)
      => (this.GetHandler(_userDeletedRowEvent) as EventHandler<DataGridViewRowEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CancelRowEdit"/>.</summary>
  protected virtual void OnCancelRowEdit(QuestionEventArgs e)
      => (this.GetHandler(_cancelRowEditEvent) as EventHandler<QuestionEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowsAdded"/>.</summary>
  protected virtual void OnRowsAdded(DataGridViewRowsAddedEventArgs e)
      => (this.GetHandler(_rowsAddedEvent) as EventHandler<DataGridViewRowsAddedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowsRemoved"/>.</summary>
  protected virtual void OnRowsRemoved(DataGridViewRowsRemovedEventArgs e)
      => (this.GetHandler(_rowsRemovedEvent) as EventHandler<DataGridViewRowsRemovedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="DataBindingComplete"/>.</summary>
  protected virtual void OnDataBindingComplete(DataGridViewBindingCompleteEventArgs e)
      => (this.GetHandler(_dataBindingCompleteEvent) as EventHandler<DataGridViewBindingCompleteEventArgs>)?.Invoke(this, e);

  /// <summary>Whether the Delete key removes rows.</summary>
  private bool CanUserDeleteRows => this.AllowUserToDeleteRows && !this.ReadOnly && !this.VirtualMode;

  /// <summary>Replaces the rows with the data source's (through <see cref="DataMember"/>) in one change, then
  /// reports <see cref="DataBindingComplete"/>.</summary>
  private void FillFromDataSource() {
    this.FollowSource(this.DataMember.Length == 0 ? this.DataSource as BindingSource : null);
    this.RefillRows(sourceChanged: true);
  }

  /// <summary>Follows the list of the binding source the grid is bound to, as WinForms' grid does, and stops following
  /// the one before.</summary>
  private void FollowSource(BindingSource? source) {
    var state = _rowState;
    if (ReferenceEquals(state?.Followed, source))
      return;

    state?.Followed?.ListChanged -= this.OnFollowedListChanged;
    if (source is null) {
      state!.Followed = null;
      return;
    }

    state = this.RowSettings;
    state.Followed = source;
    source.ListChanged += this.OnFollowedListChanged;
  }

  /// <summary>A change of the followed list: an item's change repaints it, anything else reads the rows again — unless
  /// the grid made the change itself.</summary>
  private void OnFollowedListChanged(object? sender, ListChangedEventArgs e) {
    if (_rowState is not { OwnChange: 0 })
      return;

    if (e.ChangeType == ListChangeType.Replaced) {
      this.InvalidateDisplayText();
      this.Invalidate();
      return;
    }

    this.RefillRows(sourceChanged: false);
  }

  /// <summary>Replaces the rows with the data source's in one change, after the columns <see cref="AutoGenerateColumns"/>
  /// makes for them, then reports <see cref="DataBindingComplete"/>.</summary>
  private void RefillRows(bool sourceChanged) {
    var rows = ResolveRows(this.DataSource, this.DataMember);
    if (this.DataSource is not null || sourceChanged)
      this.GenerateColumns(rows, sourceChanged);
    this.Items.ReplaceAll(rows is null ? [] : Enumerate(rows));
    if (this.GetHandler(_dataBindingCompleteEvent) is not null)
      this.OnDataBindingComplete(new(ListChangedType.Reset));

    static IEnumerable<object?> Enumerate(IEnumerable rows) {
      foreach (var row in rows)
        yield return row;
    }
  }

  /// <summary>The sequence of rows a data source and member stand for: with a member, the list a
  /// <see cref="BindingSource"/> over them resolves; otherwise a list source's list, any other sequence, or a
  /// single object as one row.</summary>
  private static IEnumerable? ResolveRows(object? source, string member) => source switch {
    null => null,
    _ when member.Length > 0 => new BindingSource(source, member),
    IListSource listSource => listSource.GetList(),
    string text => new object?[] { text },
    IEnumerable sequence => sequence,
    var single => new[] { single },
  };

  /// <summary>Starts the row count <see cref="RowsAdded"/> and <see cref="RowsRemoved"/> report from.</summary>
  private void StartCountingRows() {
    if (this.GetHandler(_rowsAddedEvent) is null && this.GetHandler(_rowsRemovedEvent) is null)
      this.RowSettings.KnownRowCount = this.Items.Count;
  }

  /// <summary>Turns a change of <see cref="Items"/> into <see cref="RowsAdded"/> and <see cref="RowsRemoved"/>.</summary>
  private void ReportRowsChanged(ListChangedEventArgs e) {
    if (_rowState is not { } state || (this.GetHandler(_rowsAddedEvent) is null && this.GetHandler(_rowsRemovedEvent) is null))
      return;

    var before = state.KnownRowCount;
    var now = this.Items.Count;
    state.KnownRowCount = now;
    if (this.VirtualMode)
      return; // the items are not the rows while virtual

    switch (e.ChangeType) {
      case ListChangeType.Added:
        this.OnRowsAdded(new(e.Index, 1));
        break;
      case ListChangeType.Removed:
        this.OnRowsRemoved(new(e.Index, 1));
        break;
      case ListChangeType.Reset:
        if (before > 0)
          this.OnRowsRemoved(new(0, before));
        if (now > 0)
          this.OnRowsAdded(new(0, now));
        break;
    }
  }

  /// <summary>Reports a change of <see cref="VirtualRowCount"/> as rows added at or removed from the end.</summary>
  private void ReportVirtualRowCountChanged(int before, int now) {
    before = Math.Max(0, before);
    now = Math.Max(0, now);
    if (now > before)
      this.OnRowsAdded(new(before, now - before));
    else if (now < before)
      this.OnRowsRemoved(new(now, before - now));
  }

  /// <summary>The item typing into the new row adds: the <see cref="NewItemFactory"/>'s, or one cell value
  /// per column for an unbound grid; <see langword="null"/> for a bound grid without a factory.</summary>
  private bool TryMakeNewRowItem(out object? item) {
    if (this.NewItemFactory is { } factory) {
      item = factory();
      return true;
    }

    item = this.DataSource is null ? new object?[_columns.Count] : null;
    return item is not null;
  }

  /// <summary>
  /// Turns the new row into a row: <see cref="TryMakeNewRowItem"/> makes the item, <see cref="DefaultValuesNeeded"/>
  /// fills it, it joins <see cref="Items"/> at the end and stays pending until a value of it is stored. Returns its
  /// index, or -1 when no item could be made.
  /// </summary>
  private int AddNewRowItem() {
    if (this.VirtualCells)
      return this.AddVirtualNewRow();

    if (!this.TryMakeNewRowItem(out var item))
      return -1;

    var index = this.Items.Count;
    if (this.GetHandler(_defaultValuesNeededEvent) is not null)
      this.OnDefaultValuesNeeded(new(this, index, item));

    this.RowSettings.PendingNewItem = item;
    this.HandNewRowSettingsTo(item!);
    this.Items.Add(item);
    return index;
  }

  /// <summary>
  /// Begins an edit in the new row: commits any other edit, makes the row's item (<see cref="AddNewRowItem"/>)
  /// and edits that cell of it, raising <see cref="UserAddedRow"/>. A cell that could not edit takes the
  /// added row away again.
  /// </summary>
  private bool BeginNewRowEdit(int columnIndex) {
    if (columnIndex < 0 || columnIndex >= _columns.Count)
      return false;

    var column = _columns[columnIndex];
    if (column.ReadOnly || !IsCellEditable(column))
      return false;

    if (this.IsEditing && !this.CommitEdit())
      return false;

    var rowIndex = this.AddNewRowItem();
    if (rowIndex < 0)
      return false;

    if (!this.BeginEdit(rowIndex, columnIndex)) {
      if (this.IsPendingNewRow(rowIndex)) {
        _rowState!.PendingNewItem = null;
        this.RemoveNewRowItem(rowIndex);
      }

      return false;
    }

    if (this.GetHandler(_userAddedRowEvent) is not null)
      this.OnUserAddedRow(new(this, rowIndex, this.GetRowItem(rowIndex)));

    return true;
  }

  /// <summary>A press on the new row: makes it current and, for a double-click or under
  /// <see cref="DataGridViewEditMode.EditOnEnter"/>, begins editing the cell under the pointer.</summary>
  private void PressNewRow(int x) {
    var rowIndex = this.RowSourceCount;
    this.SelectedRowIndex = rowIndex;
    if (_selectedRowIndex != rowIndex)
      return; // a row-validation veto kept the current row

    var columnIndex = this.HitTestColumn(x, out _);
    if (columnIndex < 0)
      return;

    var now = Environment.TickCount64;
    var isDouble = _lastClickRowIndex == rowIndex && _lastClickColumnIndex == columnIndex && now - _lastClickTime <= this.Theme.DoubleClickTime;
    _lastClickRowIndex = rowIndex;
    _lastClickColumnIndex = columnIndex;
    _lastClickTime = isDouble ? 0 : now;
    this.SetCurrentColumn(columnIndex);
    if ((isDouble && this.EditMode != DataGridViewEditMode.EditProgrammatically) || this.EditMode == DataGridViewEditMode.EditOnEnter)
      this.BeginEdit(rowIndex, columnIndex);
  }

  /// <summary>Whether the row at a model index is the one typing into the new row added and nothing stored yet.</summary>
  private bool IsPendingNewRow(int rowIndex)
      => _rowState?.PendingNewItem is VirtualRow row ? row.Index == rowIndex
          : _rowState?.PendingNewItem is { } pending && (uint)rowIndex < (uint)this.Items.Count && ReferenceEquals(this.Items[rowIndex], pending);

  /// <summary>Takes the row typing into the new row added away again: out of <see cref="Items"/>, or off the virtual rows.</summary>
  private void RemoveNewRowItem(int rowIndex) {
    if (this.VirtualCells)
      this.VirtualRowCount = rowIndex;
    else
      this.Items.RemoveAt(rowIndex);
  }

  /// <summary>Removes the pending new row again, raising <see cref="CancelRowEdit"/>.</summary>
  private void DropPendingNewRow(int rowIndex) {
    _rowState!.PendingNewItem = null;
    this.RemoveNewRowItem(rowIndex);
    if (this.GetHandler(_cancelRowEditEvent) is not null)
      this.OnCancelRowEdit(new());
  }

  /// <summary>The Delete key: removes every selected row the handlers let go, last first, and makes the row
  /// that took the first one's place current. <see langword="false"/> when nothing could be deleted.</summary>
  private bool DeleteSelectedRows() {
    if (!this.CanUserDeleteRows)
      return false;

    var count = this.RowSourceCount;
    List<int> rows = [];
    if (this.HeaderSelectedRows is { } headerRows) {
      foreach (var index in headerRows)
        if (index < count)
          rows.Add(index);
    } else if (this.MultiSelect && _multiSelection is { Count: > 0 } multi) {
      foreach (var index in multi)
        if (index < count)
          rows.Add(index);
    } else if (_selectedRowIndex >= 0 && _selectedRowIndex < count)
      rows.Add(_selectedRowIndex);

    if (rows.Count == 0)
      return false;

    rows.Sort();
    var deleted = false;
    for (var i = rows.Count - 1; i >= 0; --i) {
      var index = rows[i];
      var item = this.Items[index];
      if (this.GetHandler(_userDeletingRowEvent) is not null) {
        var e = new DataGridViewRowCancelEventArgs(this, index, item);
        this.OnUserDeletingRow(e);
        if (e.Cancel)
          continue;
      }

      deleted = true;
      this.Items.RemoveAt(index);
      if (this.GetHandler(_userDeletedRowEvent) is not null)
        this.OnUserDeletedRow(new(index, item));
    }

    if (!deleted)
      return true;

    // The rows moved under the selection: start over from the row that took the first one's place.
    _multiSelection?.Clear();
    _selection?.Clear();
    _selectedRowIndex = -1;
    _anchorRowIndex = -1;
    var next = Math.Min(rows[0], this.DisplayRowCount - 1);
    if (next >= 0)
      this.SelectedRowIndex = next;
    else
      this.OnSelectionChanged(EventArgs.Empty);

    return true;
  }

  /// <summary>The height the user dragged a row to or code set, if any.</summary>
  private bool TryGetResizedHeight(object? item, out int height) {
    height = 0;
    if (!this.TryGetRowExtras(item, out var extras) || extras.Height < 0)
      return false;

    height = extras.Height;
    return true;
  }

  /// <summary>Whether a press grabs a row's bottom edge in the row headers; starts the drag when it does.</summary>
  private bool BeginRowResize(MouseEventArgs e) {
    if (this.HitTestRowDivider(e.X, e.Y, out var height) is not { } item)
      return false;

    var state = this.RowSettings;
    state.ResizeItem = item;
    state.ResizeIndex = this.GetHandler(_rowHeightChangedEvent) is null ? -1 : this.Items.IndexOf(item);
    state.ResizeStart = e.Y;
    state.ResizeStartHeight = height;
    return true;
  }

  /// <summary>The item of the resizable row whose bottom edge in the row headers lies at a point, and its height; <see langword="null"/> for none.</summary>
  private object? HitTestRowDivider(int x, int y, out int height) {
    height = 0;
    if (!this.ShowRowHeaders || !(this.AllowUserToResizeRows || (_rowState?.AnyResizable ?? false)) || this.VirtualMode
        || x >= this.RowHeaderWidth || y < this.HeaderHeight)
      return null;

    var rowIndex = this.HitTestRow(y, out var top, out height);
    if (rowIndex < 0 || rowIndex >= this.RowSourceCount)
      return null;

    if (y < top + height + this.RowStripHeightAt(rowIndex) - _DividerZone) {
      // The top edge of a row is the bottom edge of the one above it.
      if (y >= top + _DividerZone || top <= this.HeaderHeight)
        return null;

      rowIndex = this.HitTestRow(top - 1, out top, out height);
      if (rowIndex < 0 || rowIndex >= this.RowSourceCount)
        return null;
    }

    return this.GetRowItem(rowIndex) is { } item && this.IsRowResizable(item) ? item : null;
  }

  /// <summary>Follows an active row resize; <see langword="false"/> when none is active.</summary>
  private bool DragRowResize(MouseEventArgs e) {
    if (_rowState is not { ResizeItem: { } item } state)
      return false;

    var minimum = this.OwnMinimumRowHeight(item);
    var height = Math.Max(minimum, state.ResizeStartHeight + (e.Y - state.ResizeStart));
    if (height == this.CellsHeightFor(item, state.ResizeIndex))
      return true;

    if (this.PushRowHeight(state.ResizeIndex, height, minimum)) {
      this.OnRowLayoutChanged();
      this.ReportRowHeightChanged(state.ResizeIndex);
      return true;
    }

    var extras = this.RowExtrasFor(item);
    if (extras.Height == height)
      return true;

    extras.Height = height;
    this.OnRowLayoutChanged();
    this.ReportRowHeightChanged(state.ResizeIndex);
    return true;
  }

  private void EndRowResize() {
    if (_rowState is { } state)
      state.ResizeItem = null;
  }
}
