using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// A cell's own settings (#715), as its DataGridViewCell view reads and writes them: kept with the row item and the column,
// so they follow the item through sorting, and made only for a cell that is given one. The grid keeps no cell objects;
// a grid whose cells have no settings of their own pays one flag test per cell on the paint path.
public partial class DataGridView {
  /// <summary>One cell's own settings.</summary>
  private sealed class CellExtras {
    public DataGridViewCellStyle Style;
    public object? Tag;
    public ContextMenuStrip? ContextMenuStrip;
    public string? ErrorText;
    public string? ToolTipText;
    public bool ReadOnly;
    public ObservableList<object?>? Items;
  }

  private static readonly object _cellStyleChangedEvent = new();
  private static readonly object _cellContextMenuStripChangedEvent = new();
  private static readonly object _cellErrorTextChangedEvent = new();
  private static readonly object _cellToolTipTextChangedEvent = new();
  private static readonly object _cellStateChangedEvent = new();
  private static readonly object _rowContextMenuStripChangedEvent = new();

  /// <summary>A cell's <see cref="DataGridViewCell.Style"/> changed.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellStyleChanged {
    add => this.AddHandler(_cellStyleChangedEvent, value);
    remove => this.RemoveHandler(_cellStyleChangedEvent, value);
  }

  /// <summary>A cell's <see cref="DataGridViewCell.ContextMenuStrip"/> changed.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellContextMenuStripChanged {
    add => this.AddHandler(_cellContextMenuStripChangedEvent, value);
    remove => this.RemoveHandler(_cellContextMenuStripChangedEvent, value);
  }

  /// <summary>A cell's <see cref="DataGridViewCell.ErrorText"/> changed.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellErrorTextChanged {
    add => this.AddHandler(_cellErrorTextChangedEvent, value);
    remove => this.RemoveHandler(_cellErrorTextChangedEvent, value);
  }

  /// <summary>A cell's <see cref="DataGridViewCell.ToolTipText"/> changed.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellToolTipTextChanged {
    add => this.AddHandler(_cellToolTipTextChangedEvent, value);
    remove => this.RemoveHandler(_cellToolTipTextChangedEvent, value);
  }

  /// <summary>A cell's own <see cref="DataGridViewCell.ReadOnly"/> changed, or it joined or left the selection on its own.</summary>
  public event EventHandler<DataGridViewCellStateChangedEventArgs>? CellStateChanged {
    add {
      this.StartReportingSelection();
      this.AddHandler(_cellStateChangedEvent, value);
    }
    remove => this.RemoveHandler(_cellStateChangedEvent, value);
  }

  /// <summary>A row's <see cref="DataGridViewRow.ContextMenuStrip"/> changed.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? RowContextMenuStripChanged {
    add => this.AddHandler(_rowContextMenuStripChangedEvent, value);
    remove => this.RemoveHandler(_rowContextMenuStripChangedEvent, value);
  }

  /// <summary>A cell's own settings, if it has any; one flag test for a grid whose cells have none.</summary>
  private CellExtras? CellExtrasOrNull(DataGridViewColumn column, object? item)
      => (_rowState?.AnyCellSettings ?? false) && this.TryGetRowExtras(item, out var row) && row.Cells is { } cells
         && cells.TryGetValue(column, out var cell) ? cell : null;

  private CellExtras? CellExtrasOrNull(int columnIndex, int rowIndex)
      => (uint)columnIndex < (uint)_columns.Count && (_rowState?.AnyCellSettings ?? false) && this.RowExtrasOrNull(rowIndex)?.Cells is { } cells
         && cells.TryGetValue(_columns[columnIndex], out var cell) ? cell : null;

  /// <summary>A cell's own settings, made on first use; throws for a cell without a row item.</summary>
  private CellExtras CellExtrasAt(int columnIndex, int rowIndex) {
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)columnIndex, (uint)_columns.Count, nameof(columnIndex));
    var row = this.RowExtrasAt(rowIndex);
    var cells = row.Cells ??= [];
    var column = _columns[columnIndex];
    if (!cells.TryGetValue(column, out var cell))
      cells[column] = cell = new();

    this.RowSettings.AnyCellSettings = true;
    return cell;
  }

  /// <summary>The cell level of the style chain: the cell's own <see cref="DataGridViewCell.Style"/> over the column's
  /// <see cref="DataGridViewColumn.CellStyleSelector"/>.</summary>
  private DataGridViewCellStyle OwnCellStyle(DataGridViewColumn column, object? item) {
    var selected = column.CellStyleSelector?.Invoke(item) ?? default;
    return this.CellExtrasOrNull(column, item) is { Style.IsEmpty: false } own ? own.Style.InheritFrom(selected) : selected;
  }

  private bool IsCellOwnReadOnly(DataGridViewColumn column, object? item) => this.CellExtrasOrNull(column, item)?.ReadOnly ?? false;

  private string? OwnCellErrorText(DataGridViewColumn column, object? item)
      => this.CellExtrasOrNull(column, item)?.ErrorText is { Length: > 0 } text ? text : null;

  private string? OwnCellToolTipText(DataGridViewColumn column, object? item)
      => this.CellExtrasOrNull(column, item)?.ToolTipText is { Length: > 0 } text ? text : null;

  /// <summary>A cell's style through the chain WinForms' <c>InheritedStyle</c> walks: the cell level, the row levels
  /// (<see cref="InheritedRowLevel"/>), the column's and the grid's style.</summary>
  internal DataGridViewCellStyle GetCellViewInheritedStyle(int columnIndex, int rowIndex) {
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)columnIndex, (uint)_columns.Count, nameof(columnIndex));
    var column = _columns[columnIndex];
    var cell = column.CellStyleSelector?.Invoke(this.RowItemOrNull(rowIndex)) ?? default;
    if (this.CellExtrasOrNull(columnIndex, rowIndex) is { Style.IsEmpty: false } own)
      cell = own.Style.InheritFrom(cell);
    return cell.InheritFrom(this.InheritedRowLevel(rowIndex)).InheritFrom(column.DefaultCellStyle).InheritFrom(this.DefaultCellStyle);
  }

  internal DataGridViewCellStyle GetCellViewStyle(int columnIndex, int rowIndex) => this.CellExtrasOrNull(columnIndex, rowIndex)?.Style ?? default;

  internal void SetCellViewStyle(int columnIndex, int rowIndex, DataGridViewCellStyle style) {
    if (style.Equals(this.GetCellViewStyle(columnIndex, rowIndex)))
      return;

    this.CellExtrasAt(columnIndex, rowIndex).Style = style;
    this.InvalidateDisplayText(rowIndex);
    this.Invalidate();
    this.RaiseCellSettingEvent(_cellStyleChangedEvent, columnIndex, rowIndex);
  }

  /// <summary>A combo box cell's own choices, made (and watched) on first use.</summary>
  internal ObservableList<object?> GetCellViewItems(int columnIndex, int rowIndex) {
    var extras = this.CellExtrasAt(columnIndex, rowIndex);
    if (extras.Items is { } items)
      return items;

    items = extras.Items = new();
    items.ListChanged += this.OnCellItemsChanged;
    _columns[columnIndex].HasCellChoices = true;
    return items;
  }

  /// <summary>A cell's choices changed: what its value shows may have.</summary>
  private void OnCellItemsChanged(object? sender, ListChangedEventArgs e) {
    this.InvalidateDisplayText();
    this.Invalidate();
  }

  /// <summary>The choices a cell offers: its own while it has any, else its column's.</summary>
  private IReadOnlyList<object?> ChoicesFor(DataGridViewColumn column, object? item)
      => column.HasCellChoices && this.CellExtrasOrNull(column, item)?.Items is { Count: > 0 } own ? own : column.Choices(item);

  internal object? GetCellViewTag(int columnIndex, int rowIndex) => this.CellExtrasOrNull(columnIndex, rowIndex)?.Tag;

  internal void SetCellViewTag(int columnIndex, int rowIndex, object? tag) {
    if (tag is null && this.CellExtrasOrNull(columnIndex, rowIndex) is null)
      return;

    this.CellExtrasAt(columnIndex, rowIndex).Tag = tag;
  }

  internal ContextMenuStrip? GetCellViewContextMenuStrip(int columnIndex, int rowIndex) => this.CellExtrasOrNull(columnIndex, rowIndex)?.ContextMenuStrip;

  internal void SetCellViewContextMenuStrip(int columnIndex, int rowIndex, ContextMenuStrip? menu) {
    if (ReferenceEquals(menu, this.GetCellViewContextMenuStrip(columnIndex, rowIndex)))
      return;

    this.CellExtrasAt(columnIndex, rowIndex).ContextMenuStrip = menu;
    this.RaiseCellSettingEvent(_cellContextMenuStripChangedEvent, columnIndex, rowIndex);
  }

  internal string GetCellViewErrorText(int columnIndex, int rowIndex) => this.CellExtrasOrNull(columnIndex, rowIndex)?.ErrorText ?? string.Empty;

  internal void SetCellViewErrorText(int columnIndex, int rowIndex, string? text) {
    text ??= string.Empty;
    if (text == this.GetCellViewErrorText(columnIndex, rowIndex))
      return;

    this.CellExtrasAt(columnIndex, rowIndex).ErrorText = text;
    this.Invalidate();
    this.RaiseCellSettingEvent(_cellErrorTextChangedEvent, columnIndex, rowIndex);
  }

  internal string GetCellViewToolTipText(int columnIndex, int rowIndex) => this.CellExtrasOrNull(columnIndex, rowIndex)?.ToolTipText ?? string.Empty;

  internal void SetCellViewToolTipText(int columnIndex, int rowIndex, string? text) {
    text ??= string.Empty;
    if (text == this.GetCellViewToolTipText(columnIndex, rowIndex))
      return;

    this.CellExtrasAt(columnIndex, rowIndex).ToolTipText = text;
    this.RaiseCellSettingEvent(_cellToolTipTextChangedEvent, columnIndex, rowIndex);
  }

  internal bool GetCellViewReadOnly(int columnIndex, int rowIndex)
      => (uint)columnIndex < (uint)_columns.Count && this.IsCellReadOnly(this.RowItemOrNull(rowIndex), _columns[columnIndex]);

  internal void SetCellViewReadOnly(int columnIndex, int rowIndex, bool readOnly) {
    if (readOnly == (this.CellExtrasOrNull(columnIndex, rowIndex)?.ReadOnly ?? false))
      return;

    this.CellExtrasAt(columnIndex, rowIndex).ReadOnly = readOnly;
    this.Invalidate();
    if (this.GetHandler(_cellStateChangedEvent) is EventHandler<DataGridViewCellStateChangedEventArgs> handler)
      handler(this, new(DataGridViewCell.For(this, columnIndex, rowIndex), DataGridViewElementStates.ReadOnly));
  }

  internal ContextMenuStrip? GetRowViewContextMenuStrip(int rowIndex) => this.RowExtrasOrNull(rowIndex)?.ContextMenuStrip;

  internal void SetRowViewContextMenuStrip(int rowIndex, ContextMenuStrip? menu) {
    if (ReferenceEquals(menu, this.GetRowViewContextMenuStrip(rowIndex)))
      return;

    this.RowExtrasAt(rowIndex).ContextMenuStrip = menu;
    this.RaiseRowEvent(_rowContextMenuStripChangedEvent, rowIndex);
  }

  private void RaiseCellSettingEvent(object key, int columnIndex, int rowIndex) {
    if (this.GetHandler(key) is EventHandler<DataGridViewCellEventArgs> handler)
      handler(this, new(rowIndex, columnIndex));
  }
}
