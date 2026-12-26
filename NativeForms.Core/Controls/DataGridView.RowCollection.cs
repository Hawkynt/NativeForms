using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// <see cref="Rows"/>, <see cref="CurrentRow"/>, <see cref="CurrentCell"/> and the cell indexers (#449): views over
/// <see cref="Items"/> by index, with the Windows Forms rules for what an unbound and a bound grid let code add and
/// remove. The grid keeps no row or cell objects; the row collection is made on first use.
/// </summary>
public partial class DataGridView {
  internal const string RowIndexOutOfRangeMessage = "Row index provided is out of range.";
  internal const string CountOutOfRangeMessage = "Number of copies to create must be strictly positive.";
  private const string _AddUnboundRowMessage = "Rows cannot be programmatically added to the DataGridView's rows collection when the control is data-bound.";
  private const string _NoColumnsMessage = "No row can be added to a DataGridView control that does not have columns. Columns must be added first.";
  private const string _VirtualModeMessage = "Operation is not valid when the DataGridView control is in virtual mode.";
  private const string _NoInsertionAfterNewRowMessage = "No row can be inserted after the uncommitted new row.";
  private const string _IndexDestinationOutOfRangeMessage = "Index of the destination row is out of range.";
  private const string _CannotDeleteNewRowMessage = "Uncommitted new row cannot be deleted.";
  private const string _CantRemoveRowsMessage = "Rows cannot be programmatically removed unless the DataGridView is data-bound to an IBindingList that supports change notification and allows deletion.";
  private const string _CantClearRowsMessage = "Rows collection cannot be programmatically cleared when the DataGridView control is data-bound to anything else than an IBindingList that supports change notification and allows deletion.";
  private const string _CellNotInGridMessage = "Provided cell does not belong to this DataGridView control.";

  /// <summary>
  /// The rows: one <see cref="DataGridViewRow"/> per item of <see cref="Items"/> (by its index there), then the new
  /// row while it shows, as Windows Forms counts them. <c>Rows.Add</c> and <c>Rows.Insert</c> store unbound rows and
  /// are refused for a bound grid; <c>Rows.RemoveAt</c> and <c>Rows.Clear</c> on a bound grid also remove from the
  /// bound list, which must allow it. Indexes follow <see cref="Items"/>, not the sorted order.
  /// </summary>
  [DesignerBrowsable(false)]
  public DataGridViewRowCollection Rows => this.RowSettings.Rows ??= new(this);

  /// <summary>The row of the current cell, or <see langword="null"/> when there is none.</summary>
  [DesignerBrowsable(false)]
  public DataGridViewRow? CurrentRow => _selectedRowIndex >= 0 && _selectedRowIndex < this.DisplayRowCount ? new(this, _selectedRowIndex) : null;

  /// <summary>
  /// The current cell, or <see langword="null"/> when there is none. Setting it makes the cell's row the selected row
  /// and its column the current column; <see langword="null"/> leaves no current cell. A cell of another grid throws
  /// <see cref="ArgumentException"/>, as in Windows Forms.
  /// </summary>
  [DesignerBrowsable(false)]
  public DataGridViewCell? CurrentCell {
    get => this.CurrentCellAddress is { X: >= 0, Y: >= 0 } address ? DataGridViewCell.For(this, address.X, address.Y) : null;
    set {
      if (value is null) {
        this.SelectedRowIndex = -1;
        return;
      }

      if (!ReferenceEquals(value.DataGridView, this))
        throw new ArgumentException(_CellNotInGridMessage, nameof(value));

      this.SelectedRowIndex = value.RowIndex;
      if (this.SelectedRowIndex == value.RowIndex)
        this.CurrentColumnIndex = value.ColumnIndex;
    }
  }

  /// <summary>The cell in the column at <paramref name="columnIndex"/> of the row at <paramref name="rowIndex"/>.</summary>
  public DataGridViewCell this[int columnIndex, int rowIndex] => this.Rows[rowIndex].Cells[columnIndex];

  /// <summary>The cell in the column named <paramref name="columnName"/> of the row at <paramref name="rowIndex"/>.</summary>
  public DataGridViewCell this[string columnName, int rowIndex] => this.Rows[rowIndex].Cells[columnName];

  /// <summary>The number of rows <see cref="Rows"/> holds: the data rows and the new row while it shows.</summary>
  internal int RowViewCount => this.DisplayRowCount;

  /// <summary>A cell's value: an unbound column's cell of an <c>object?[]</c> row, else the column's selector.</summary>
  private object? CellValue(DataGridViewColumn column, object? item) {
    if (item is VirtualRow row)
      return this.VirtualCellValue(_columns.IndexOf(column), row.Index);
    if (!column.IsUnbound)
      return column.ValueSelector(item);

    var index = _columns.IndexOf(column);
    return item is object?[] cells && (uint)index < (uint)cells.Length ? cells[index] : null;
  }

  /// <summary>The item a new unbound row holds: the <see cref="NewItemFactory"/>'s, else one cell value per column.</summary>
  private object? MakeUnboundItem() => this.NewItemFactory is { } factory ? factory() : new object?[_columns.Count];

  /// <summary>
  /// Stores a cell's value in a row item: into an unbound column's cell of an <c>object?[]</c> row, else through the
  /// column's <see cref="DataGridViewColumn.ValueSetter"/>, then its <see cref="DataGridViewColumn.TextSetter"/>, then
  /// into an <c>object?[]</c> row. <see langword="false"/> when the item cannot take it.
  /// </summary>
  private bool TryStoreCellValue(int columnIndex, object? item, object? value) {
    var column = _columns[columnIndex];
    if (item is VirtualRow row)
      this.PushVirtualCellValue(columnIndex, row.Index, value);
    else if (column.IsUnbound && item is object?[] unbound && columnIndex < unbound.Length)
      unbound[columnIndex] = value;
    else if (column.ValueSetter is { } setter)
      setter(item, value);
    else if (column.TextSetter is { } textSetter)
      textSetter(item, Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty);
    else if (item is object?[] cells && columnIndex < cells.Length)
      cells[columnIndex] = value;
    else
      return false;

    return true;
  }

  /// <summary>
  /// <c>Rows.Add</c> and <c>Rows.Insert</c>: <paramref name="count"/> unbound rows at <paramref name="rowIndex"/>
  /// (-1: before the new row), each holding <paramref name="values"/> when given. Returns the index of the last.
  /// </summary>
  internal int AddRows(int rowIndex, int count, object?[]? values) {
    if (this.VirtualMode && (values is not null || rowIndex >= 0))
      throw new InvalidOperationException(_VirtualModeMessage);
    if (this.DataSource is not null)
      throw new InvalidOperationException(_AddUnboundRowMessage);
    if (_columns.Count == 0)
      throw new InvalidOperationException(_NoColumnsMessage);

    if (this.VirtualMode) {
      this.VirtualRowCount = this.RowSourceCount + count;
      return this.RowSourceCount - 1;
    }

    var items = this.Items;
    if (rowIndex >= 0) {
      if (rowIndex > this.RowViewCount)
        throw new ArgumentOutOfRangeException(nameof(rowIndex), _IndexDestinationOutOfRangeMessage);
      if (this.ShowsNewRow && rowIndex == this.RowViewCount)
        throw new InvalidOperationException(_NoInsertionAfterNewRowMessage);
    }

    var at = rowIndex < 0 ? items.Count : rowIndex;
    for (var i = 0; i < count; ++i) {
      var item = this.MakeUnboundItem();
      if (values is not null)
        for (var c = 0; c < values.Length && c < _columns.Count; ++c)
          if (!this.TryStoreCellValue(c, item, values[c]))
            throw new NotSupportedException($"Column {c} has no ValueSetter or TextSetter to store the value through.");

      items.Insert(at + i, item);
    }

    return at + count - 1;
  }

  /// <summary><c>Rows.RemoveAt</c>: removes a data row, and for a bound grid its item from the bound list.</summary>
  internal void RemoveRowAt(int index) {
    if ((uint)index >= (uint)this.RowViewCount)
      throw new ArgumentOutOfRangeException(nameof(index), RowIndexOutOfRangeMessage);
    if (index == this.NewRowIndex)
      throw new InvalidOperationException(_CannotDeleteNewRowMessage);

    if (this.VirtualMode) {
      this.VirtualRowCount = this.RowSourceCount - 1;
      return;
    }

    var item = this.Items[index];
    if (this.DataSource is not null) {
      if (this.BoundRowList() is not { } list || !AllowsRemoval(list))
        throw new InvalidOperationException(_CantRemoveRowsMessage);

      var at = list.IndexOf(item);
      if (at >= 0)
        this.ChangeBoundList(list, at, static (l, i) => l.RemoveAt(i));
    }

    if (_rowState is { } state && ReferenceEquals(state.PendingNewItem, item))
      state.PendingNewItem = null;
    this.Items.RemoveAt(index);
  }

  /// <summary><c>Rows.Clear</c>: removes every data row, and for a bound grid every item of the bound list.</summary>
  internal void ClearRows() {
    if (this.VirtualMode) {
      this.VirtualRowCount = 0;
      return;
    }

    if (this.DataSource is not null) {
      if (this.BoundRowList() is not { } list || !AllowsRemoval(list))
        throw new InvalidOperationException(_CantClearRowsMessage);

      this.ChangeBoundList(list, 0, static (l, _) => l.Clear());
    }

    if (_rowState is { } state)
      state.PendingNewItem = null;
    this.Items.Clear();
  }

  /// <summary>Changes the bound list without the followed binding source reading the rows back mid-change.</summary>
  private void ChangeBoundList(IList list, int index, Action<IList, int> change) {
    var state = _rowState;
    if (state is not null)
      ++state.OwnChange;
    try {
      change(list, index);
    } finally {
      if (state is not null)
        --state.OwnChange;
    }
  }

  /// <summary>The list the rows were read from: the <see cref="DataMember"/>'s list, a list source's list, or the
  /// data source itself when it is a list.</summary>
  private IList? BoundRowList() {
    var source = this.DataSource;
    if (this.DataMember is { Length: > 0 } member) {
      using var resolved = new BindingSource(source, member);
      return resolved.List;
    }

    return source switch {
      IListSource listSource => listSource.GetList(),
      IList list => list,
      _ => null,
    };
  }

  /// <summary>Whether code may remove rows of a bound list, as Windows Forms decides: a binding list that reports its
  /// changes and allows removal (a <see cref="BindingSource"/> reports its changes).</summary>
  private static bool AllowsRemoval(IList list) => list switch {
    IBindingList binding => binding.AllowRemove && binding.SupportsChangeNotification,
    BindingSource source => source.AllowRemove,
    _ => false,
  };
}
