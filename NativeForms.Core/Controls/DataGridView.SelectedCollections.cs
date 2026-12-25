using System.Globalization;

namespace Hawkynt.NativeForms;

// The Windows Forms selection collections (#449): SelectedRows, SelectedCells and SelectedColumns as snapshots of
// the selection, in the WinForms order. WinForms prepends every row, column or cell as it joins the selection, so
// a collection reads the most recently selected first and a range, added top to bottom, comes out reversed. The
// grid records the order the selection grew in on each change while MultiSelect is on (one selected band or cell
// needs no order), and nothing of it runs while painting.
public partial class DataGridView {
  /// <summary>
  /// The rows selected as a whole, the most recently selected first: in
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/> the selected rows, in
  /// <see cref="DataGridViewSelectionMode.RowHeaderSelect"/> the rows selected through their headers, otherwise
  /// none. A snapshot; read it again after the selection changed.
  /// </summary>
  public DataGridViewSelectedRowCollection SelectedRows => new(this, this.SelectedRowIndexes());

  /// <summary>
  /// The selected cells: those of the selected rows or columns (the most recently selected band first), then the
  /// individually selected cells, the most recently selected first. A snapshot; read it again after the selection
  /// changed.
  /// </summary>
  public DataGridViewSelectedCellCollection SelectedCells => new(this, this.SelectedCellKeys());

  /// <summary>
  /// The columns selected as a whole, the most recently selected first, in
  /// <see cref="DataGridViewSelectionMode.FullColumnSelect"/> and <see cref="DataGridViewSelectionMode.ColumnHeaderSelect"/>;
  /// none in the other modes. A snapshot; read it again after the selection changed.
  /// </summary>
  public DataGridViewSelectedColumnCollection SelectedColumns => new(this.SelectedColumnObjects());

  /// <summary>The row item at a model index, or <see langword="null"/> once it is gone.</summary>
  internal object? RowItemOrNull(int rowIndex) => (uint)rowIndex < (uint)this.RowSourceCount && this.TryGetRowItem(rowIndex, out var item) ? item : null;

  /// <summary>Whether a row is selected as a whole, as <see cref="SelectedRows"/> counts it.</summary>
  internal bool IsRowSelectedAsWhole(int rowIndex) {
    if ((uint)rowIndex >= (uint)this.RowSourceCount)
      return false;

    return this.SelectionMode switch {
      DataGridViewSelectionMode.FullRowSelect => this.IsRowSelected(rowIndex),
      DataGridViewSelectionMode.RowHeaderSelect => _selection is { } state && state.Rows.BinarySearch(rowIndex) >= 0,
      _ => false,
    };
  }

  /// <summary>Selects or deselects a row as a whole; see <see cref="DataGridViewRow.Selected"/>.</summary>
  internal void SetRowSelected(int rowIndex, bool value) {
    var count = this.RowSourceCount;
    if ((uint)rowIndex >= (uint)count || value == this.IsRowSelectedAsWhole(rowIndex))
      return;

    switch (this.SelectionMode) {
      case DataGridViewSelectionMode.FullRowSelect when !this.MultiSelect:
        if (value)
          this.SelectedRowIndex = rowIndex;
        else
          this.ClearSelection();
        return;
      case DataGridViewSelectionMode.FullRowSelect: {
        var multi = _multiSelection ??= [];
        if (multi.Count == 0 && _selectedRowIndex >= 0 && _selectedRowIndex < count)
          multi.Add(_selectedRowIndex);
        Toggle(multi, rowIndex, value);
        break;
      }
      case DataGridViewSelectionMode.RowHeaderSelect: {
        var state = this.CellSelection!;
        if (value && !this.MultiSelect)
          state.Clear();
        Toggle(state.Rows, rowIndex, value);
        break;
      }
      default:
        if (value)
          throw new InvalidOperationException($"A row cannot be selected while SelectionMode is {this.SelectionMode}.");
        return;
    }

    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);

    static void Toggle(List<int> sorted, int index, bool value) {
      var position = sorted.BinarySearch(index);
      if (value && position < 0)
        sorted.Insert(~position, index);
      else if (!value && position >= 0)
        sorted.RemoveAt(position);
    }
  }

  /// <summary>A cell's raw value: the column's <see cref="DataGridViewColumn.ValueSelector"/> over the row item.</summary>
  internal object? GetCellValue(int columnIndex, int rowIndex)
      => (uint)columnIndex < (uint)_columns.Count && (uint)rowIndex < (uint)this.RowSourceCount && this.TryGetRowItem(rowIndex, out var item)
          ? _columns[columnIndex].ValueSelector(item)
          : null;

  /// <summary>The text a cell shows.</summary>
  internal string GetCellFormattedValue(int columnIndex, int rowIndex)
      => (uint)columnIndex < (uint)_columns.Count && (uint)rowIndex < (uint)this.RowSourceCount && this.TryGetRowItem(rowIndex, out var item)
          ? this.GetDisplayText(_columns[columnIndex], item, rowIndex)
          : string.Empty;

  /// <summary>Stores a cell's value; see <see cref="DataGridViewCell.Value"/>.</summary>
  internal void SetCellValue(int columnIndex, int rowIndex, object? value) {
    ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(columnIndex, _columns.Count);
    ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(rowIndex, this.RowSourceCount);
    if (!this.TryGetRowItem(rowIndex, out var item))
      throw new ArgumentOutOfRangeException(nameof(rowIndex));

    var column = _columns[columnIndex];
    if (column.ValueSetter is { } setter)
      setter(item, value);
    else if (column.TextSetter is { } textSetter)
      textSetter(item, Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty);
    else if (item is object?[] cells && columnIndex < cells.Length)
      cells[columnIndex] = value;
    else
      throw new NotSupportedException($"Column {columnIndex} has no ValueSetter or TextSetter to store the value through.");

    this.InvalidateDisplayText(rowIndex);
    this.Invalidate();
    this.ReportStored(rowIndex, columnIndex, validated: false);
  }

  /// <summary>Records the order the selection grew in, on each change while <see cref="MultiSelect"/> is on.</summary>
  private void TrackSelectionOrder() {
    if (!this.MultiSelect)
      return;

    switch (this.SelectionMode) {
      case DataGridViewSelectionMode.FullRowSelect:
        if (_multiSelection is { } multi)
          this.TrackRows(multi);
        break;
      case DataGridViewSelectionMode.RowHeaderSelect:
        this.TrackRows(this.CellSelection!.Rows);
        this.TrackCells(_selection!);
        break;
      case DataGridViewSelectionMode.CellSelect:
        this.TrackCells(this.CellSelection!);
        break;
      default:
        this.TrackColumns(this.CellSelection!.Columns);
        if (this.SelectionMode == DataGridViewSelectionMode.ColumnHeaderSelect)
          this.TrackCells(_selection!);
        break;
    }
  }

  /// <summary>Forgets the order once rows moved under the selection; what stays selected reads in display order.</summary>
  private void ForgetSelectionOrder() => _selection?.ClearOrder();

  private List<int> TrackRows(List<int> rows) {
    var order = (_selection ??= new()).RowOrder ??= [];
    Reconcile(order, rows, () => {
      this.EnsureSortMap();
      var inverse = InverseOf(_sortMap);
      return index => inverse is null || (uint)index >= (uint)inverse.Length ? index : inverse[index];
    });
    return order;
  }

  private List<int> TrackColumns(List<int> columns) {
    var order = (_selection ??= new()).ColumnOrder ??= [];
    Reconcile(order, columns, () => {
      this.EnsureDisplayMap();
      var inverse = InverseOf(_displayMap);
      return index => inverse is null || (uint)index >= (uint)inverse.Length ? index : inverse[index];
    });
    return order;
  }

  private List<long> TrackCells(SelectionState state) {
    var order = state.CellOrder ??= [];
    Reconcile(order, state.Cells, () => {
      this.EnsureSortMap();
      this.EnsureDisplayMap();
      var rows = InverseOf(_sortMap);
      var columns = InverseOf(_displayMap);
      // WinForms walks a range column by column and down each column, so the cells order column-major.
      return key => {
        var row = (int)(key >> 32);
        var column = (int)(uint)key;
        var displayRow = rows is null || (uint)row >= (uint)rows.Length ? row : rows[row];
        var displayColumn = columns is null || (uint)column >= (uint)columns.Length ? column : columns[column];
        return ((long)displayColumn << 32) | (uint)displayRow;
      };
    });
    return order;
  }

  /// <summary>
  /// Brings <paramref name="order"/> (oldest first) in line with the sorted <paramref name="current"/> set: drops
  /// what left the selection and appends what joined it in display order, as WinForms adds a range. The display
  /// key is made only when more than one member joined at once.
  /// </summary>
  private static void Reconcile<T>(List<T> order, List<T> current, Func<Func<T, long>> displayKey) where T : struct, IComparable<T> {
    if (order.Count > 0)
      order.RemoveAll(x => current.BinarySearch(x) < 0);
    if (order.Count == current.Count)
      return;

    var known = order.ToArray();
    Array.Sort(known);
    List<T> added = [];
    foreach (var x in current)
      if (Array.BinarySearch(known, x) < 0)
        added.Add(x);

    if (added.Count > 1) {
      var key = displayKey();
      added.Sort((a, b) => key(a).CompareTo(key(b)));
    }

    order.AddRange(added);
  }

  /// <summary>The display position of each model index of a map, or <see langword="null"/> for the identity.</summary>
  private static int[]? InverseOf(int[]? map) {
    if (map is null)
      return null;

    var inverse = new int[map.Length];
    for (var i = 0; i < map.Length; ++i)
      if ((uint)map[i] < (uint)inverse.Length)
        inverse[map[i]] = i;

    return inverse;
  }

  /// <summary>An order list read newest first, keeping the indices below <paramref name="limit"/>.</summary>
  private static int[] Newest(List<int> order, int limit) {
    var result = new List<int>(order.Count);
    for (var i = order.Count - 1; i >= 0; --i)
      if (order[i] < limit)
        result.Add(order[i]);

    return [.. result];
  }

  private int[] SelectedRowIndexes() {
    var count = this.RowSourceCount;
    switch (this.SelectionMode) {
      case DataGridViewSelectionMode.FullRowSelect when this.MultiSelect && _multiSelection is { } multi:
        return Newest(this.TrackRows(multi), count);
      case DataGridViewSelectionMode.FullRowSelect:
        return _selectedRowIndex >= 0 && _selectedRowIndex < count ? [_selectedRowIndex] : [];
      case DataGridViewSelectionMode.RowHeaderSelect:
        return Newest(this.TrackRows(this.CellSelection!.Rows), count);
      default:
        return [];
    }
  }

  private DataGridViewColumn[] SelectedColumnObjects() {
    if (this.SelectionMode is not (DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect))
      return [];

    var indexes = Newest(this.TrackColumns(this.CellSelection!.Columns), _columns.Count);
    var result = new DataGridViewColumn[indexes.Length];
    for (var i = 0; i < indexes.Length; ++i)
      result[i] = _columns[indexes[i]];

    return result;
  }

  private long[] SelectedCellKeys() {
    var count = this.RowSourceCount;
    var columns = _columns.Count;
    List<long> keys = [];
    switch (this.SelectionMode) {
      case DataGridViewSelectionMode.CellSelect when this.CellSelection is { AllCells: true }:
        // SelectAll walks every column down every row, so the last cell of the last column leads.
        this.EnsureSortMap();
        this.EnsureDisplayMap();
        for (var d = _displayMap!.Length - 1; d >= 0; --d)
          for (var display = count - 1; display >= 0; --display)
            keys.Add(CellKey(_displayMap[d], this.ToModelIndex(display)));
        break;
      case DataGridViewSelectionMode.CellSelect:
        this.AddNewestCells(keys, count, columns);
        break;
      case DataGridViewSelectionMode.FullColumnSelect or DataGridViewSelectionMode.ColumnHeaderSelect:
        this.EnsureSortMap();
        foreach (var column in Newest(this.TrackColumns(this.CellSelection!.Columns), columns))
          for (var display = 0; display < count; ++display)
            keys.Add(CellKey(column, this.ToModelIndex(display)));
        if (this.SelectionMode == DataGridViewSelectionMode.ColumnHeaderSelect)
          this.AddNewestCells(keys, count, columns);
        break;
      default:
        foreach (var row in this.SelectedRowIndexes())
          for (var column = 0; column < columns; ++column)
            keys.Add(CellKey(column, row));
        if (this.SelectionMode == DataGridViewSelectionMode.RowHeaderSelect)
          this.AddNewestCells(keys, count, columns);
        break;
    }

    return [.. keys];
  }

  private void AddNewestCells(List<long> keys, int rowCount, int columnCount) {
    var order = this.TrackCells(this.CellSelection!);
    for (var i = order.Count - 1; i >= 0; --i) {
      var key = order[i];
      if ((int)(key >> 32) < rowCount && (int)(uint)key < columnCount)
        keys.Add(key);
    }
  }
}
