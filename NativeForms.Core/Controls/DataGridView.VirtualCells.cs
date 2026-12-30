namespace Hawkynt.NativeForms;

// WinForms' virtual mode (#450): with VirtualMode on and no RetrieveVirtualRow handler, the grid holds no row items at
// all. Each of the RowCount rows stands for its index, every cell asks CellValueNeeded for its value on every paint, an
// edited value goes out through CellValuePushed, and typing into the new row raises NewRowNeeded and grows RowCount.
public partial class DataGridView {
  private static readonly object _cellValueNeededEvent = new();
  private static readonly object _cellValuePushedEvent = new();
  private static readonly object _newRowNeededEvent = new();

  /// <summary>A virtual row: the item a row of the cell-valued virtual mode passes around, standing for its index.</summary>
  internal sealed class VirtualRow(int index) {
    public int Index { get; } = index;
  }

  /// <summary>How many virtual rows the grid keeps made before it starts over; the visible ones are made again on demand.</summary>
  private const int _VirtualRowCacheSize = 4096;

  /// <summary>A cell in <see cref="VirtualMode"/> without a <see cref="RetrieveVirtualRow"/> handler needs its value;
  /// set <see cref="DataGridViewCellValueEventArgs.Value"/>. Raised for every painted cell on every paint, so keep it cheap.</summary>
  public event EventHandler<DataGridViewCellValueEventArgs>? CellValueNeeded {
    add => this.AddHandler(_cellValueNeededEvent, value);
    remove => this.RemoveHandler(_cellValueNeededEvent, value);
  }

  /// <summary>A cell in <see cref="VirtualMode"/> without a <see cref="RetrieveVirtualRow"/> handler took a new value:
  /// an edit, a toggle, a paste or <see cref="DataGridViewCell.Value"/>; store it.</summary>
  public event EventHandler<DataGridViewCellValueEventArgs>? CellValuePushed {
    add => this.AddHandler(_cellValuePushedEvent, value);
    remove => this.RemoveHandler(_cellValuePushedEvent, value);
  }

  /// <summary>Typing into the new row of a <see cref="VirtualMode"/> grid without a <see cref="RetrieveVirtualRow"/>
  /// handler made it a row; <see cref="RowCount"/> grows by one after the handlers ran. The new row shows only while
  /// someone handles this.</summary>
  public event EventHandler<DataGridViewRowEventArgs>? NewRowNeeded {
    add => this.AddHandler(_newRowNeededEvent, value);
    remove => this.RemoveHandler(_newRowNeededEvent, value);
  }

  /// <summary>Raises <see cref="CellValueNeeded"/>.</summary>
  protected virtual void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
      => (this.GetHandler(_cellValueNeededEvent) as EventHandler<DataGridViewCellValueEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CellValuePushed"/>.</summary>
  protected virtual void OnCellValuePushed(DataGridViewCellValueEventArgs e)
      => (this.GetHandler(_cellValuePushedEvent) as EventHandler<DataGridViewCellValueEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="NewRowNeeded"/>.</summary>
  protected virtual void OnNewRowNeeded(DataGridViewRowEventArgs e)
      => (this.GetHandler(_newRowNeededEvent) as EventHandler<DataGridViewRowEventArgs>)?.Invoke(this, e);

  /// <summary>Whether the rows are cell-valued virtual rows: <see cref="VirtualMode"/> over a known
  /// <see cref="RowCount"/> without a <see cref="RetrieveVirtualRow"/> handler.</summary>
  private bool VirtualCells => this.VirtualMode && this.RetrieveVirtualRow is null && this.VirtualRowCount >= 0;

  /// <summary>Whether the cell-valued virtual mode shows the new row: someone handles <see cref="NewRowNeeded"/>.</summary>
  private bool ShowsVirtualNewRow => this.VirtualCells && this.GetHandler(_newRowNeededEvent) is not null;

  /// <summary>The virtual row at an index, made once and kept while the cache holds it, so a paint allocates nothing.</summary>
  private VirtualRow VirtualRowAt(int index) {
    var rows = this.RowSettings.VirtualRows ??= [];
    if (rows.TryGetValue(index, out var row))
      return row;

    if (rows.Count >= _VirtualRowCacheSize)
      rows.Clear();
    return rows[index] = new(index);
  }

  /// <summary>Asks <see cref="CellValueNeeded"/> for a virtual cell's value; <see langword="null"/> without a handler.</summary>
  private object? VirtualCellValue(int columnIndex, int rowIndex) {
    if (this.GetHandler(_cellValueNeededEvent) is null)
      return null;

    var e = this.Pipeline.CellValue ??= new(0, 0);
    e.Reset(columnIndex, rowIndex, null);
    this.OnCellValueNeeded(e);
    var value = e.Value;
    e.Value = null;
    return value;
  }

  /// <summary>Hands a virtual cell's new value to <see cref="CellValuePushed"/>.</summary>
  private void PushVirtualCellValue(int columnIndex, int rowIndex, object? value) {
    if (this.GetHandler(_cellValuePushedEvent) is not null)
      this.OnCellValuePushed(new(columnIndex, rowIndex) { Value = value });
  }

  /// <summary>Makes the new row a virtual row: raises <see cref="NewRowNeeded"/> and grows <see cref="RowCount"/>.</summary>
  private int AddVirtualNewRow() {
    var index = this.VirtualRowCount;
    this.OnNewRowNeeded(new(index, null));
    this.VirtualRowCount = index + 1;
    var row = this.VirtualRowAt(index);
    this.RowSettings.PendingNewItem = row;
    this.HandNewRowSettingsTo(row);
    return index;
  }
}
