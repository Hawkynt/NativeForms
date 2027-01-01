using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rows of a <see cref="DataGridView"/>, as <see cref="DataGridView.Rows"/> hands them out: one
/// <see cref="DataGridViewRow"/> view per item of <see cref="DataGridView.Items"/> (by its index there), then the
/// new row while it shows, as Windows Forms counts it. Adding and inserting store unbound rows (one cell value
/// per column, or the <see cref="DataGridView.NewItemFactory"/>'s item) and are refused for a bound grid;
/// removing from a bound grid goes to the bound list when it allows it, as in Windows Forms.
/// </summary>
public sealed partial class DataGridViewRowCollection : IReadOnlyList<DataGridViewRow> {
  private readonly DataGridView _grid;

  internal DataGridViewRowCollection(DataGridView grid) => _grid = grid;

  /// <summary>The number of rows: the data rows and the new row while it shows.</summary>
  public int Count => _grid.RowViewCount;

  /// <summary>The row at <paramref name="index"/>; the new row's index is <see cref="DataGridView.NewRowIndex"/>.</summary>
  public DataGridViewRow this[int index] {
    get {
      if ((uint)index >= (uint)this.Count)
        throw new ArgumentOutOfRangeException(nameof(index), DataGridView.RowIndexOutOfRangeMessage);

      return new(_grid, index);
    }
  }

  /// <summary>The row at <paramref name="rowIndex"/>, as WinForms' <c>SharedRow</c>: rows are views, so this is
  /// <see cref="this[int]"/>.</summary>
  public DataGridViewRow SharedRow(int rowIndex) => this[rowIndex];

  /// <summary>Adds an empty unbound row before the new row and returns its index.</summary>
  public int Add() => _grid.AddRows(-1, 1, values: null);

  /// <summary>Adds <paramref name="count"/> empty unbound rows and returns the index of the last.</summary>
  public int Add(int count) {
    if (count <= 0)
      throw new ArgumentOutOfRangeException(nameof(count), DataGridView.CountOutOfRangeMessage);

    return _grid.AddRows(-1, count, values: null);
  }

  /// <summary>Adds an unbound row holding <paramref name="values"/>, one per column in <see cref="DataGridView.Columns"/>
  /// order (values beyond the last column are left out), and returns its index.</summary>
  public int Add(params object?[] values) {
    ArgumentNullException.ThrowIfNull(values);
    return _grid.AddRows(-1, 1, values);
  }

  /// <summary>Inserts an unbound row holding <paramref name="values"/> at <paramref name="rowIndex"/>.</summary>
  public void Insert(int rowIndex, params object?[] values) {
    ArgumentNullException.ThrowIfNull(values);
    _grid.AddRows(rowIndex, 1, values);
  }

  /// <summary>Inserts <paramref name="count"/> empty unbound rows at <paramref name="rowIndex"/>.</summary>
  public void Insert(int rowIndex, int count) {
    if (count <= 0)
      throw new ArgumentOutOfRangeException(nameof(count), DataGridView.CountOutOfRangeMessage);

    _grid.AddRows(rowIndex, count, values: null);
  }

  /// <summary>Removes the row at <paramref name="index"/>; the new row cannot be removed.</summary>
  public void RemoveAt(int index) => _grid.RemoveRowAt(index);

  /// <summary>Removes <paramref name="dataGridViewRow"/>, a row of this grid.</summary>
  public void Remove(DataGridViewRow dataGridViewRow) {
    ArgumentNullException.ThrowIfNull(dataGridViewRow);
    if (!ReferenceEquals(dataGridViewRow.DataGridView, _grid))
      throw new ArgumentException("Row provided does not belong to this DataGridView control.", nameof(dataGridViewRow));

    _grid.RemoveRowAt(dataGridViewRow.Index);
  }

  /// <summary>Removes every row; the new row stays.</summary>
  public void Clear() => _grid.ClearRows();

  /// <summary>Whether <paramref name="dataGridViewRow"/> is one of these rows.</summary>
  public bool Contains(DataGridViewRow dataGridViewRow)
    => dataGridViewRow is not null && ReferenceEquals(dataGridViewRow.DataGridView, _grid) && (uint)dataGridViewRow.Index < (uint)this.Count;

  /// <summary>The index of <paramref name="dataGridViewRow"/>, or -1 when it is not one of these rows.</summary>
  public int IndexOf(DataGridViewRow dataGridViewRow) => this.Contains(dataGridViewRow) ? dataGridViewRow.Index : -1;

  /// <summary>The grid the rows belong to.</summary>
  public DataGridView DataGridView => _grid;

  /// <summary>Copies the rows into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(DataGridViewRow[] array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    for (var i = 0; i < this.Count; ++i)
      array[index + i] = this[i];
  }

  /// <summary>Adds an empty unbound row taking the row at <paramref name="indexSource"/>'s own style and height, and
  /// returns its index.</summary>
  public int AddCopy(int indexSource) => this.AddCopies(indexSource, 1);

  /// <summary>Adds <paramref name="count"/> empty unbound rows taking the row at <paramref name="indexSource"/>'s own
  /// style and height, and returns the index of the last.</summary>
  public int AddCopies(int indexSource, int count) {
    var source = this[indexSource];
    var (style, height) = (source.DefaultCellStyle, source.Height);
    var last = this.Add(count);
    this.CopySettings(style, height, last - count + 1, count);
    return last;
  }

  /// <summary>Inserts an empty unbound row at <paramref name="indexDestination"/> taking the row at
  /// <paramref name="indexSource"/>'s own style and height.</summary>
  public void InsertCopy(int indexSource, int indexDestination) => this.InsertCopies(indexSource, indexDestination, 1);

  /// <summary>Inserts <paramref name="count"/> empty unbound rows at <paramref name="indexDestination"/> taking the row at
  /// <paramref name="indexSource"/>'s own style and height.</summary>
  public void InsertCopies(int indexSource, int indexDestination, int count) {
    var source = this[indexSource];
    var (style, height) = (source.DefaultCellStyle, source.Height);
    this.Insert(indexDestination, count);
    this.CopySettings(style, height, indexDestination, count);
  }

  private void CopySettings(DataGridViewCellStyle style, int height, int first, int count) {
    for (var i = 0; i < count; ++i) {
      var row = this[first + i];
      row.DefaultCellStyle = style;
      row.Height = height;
    }
  }

  /// <summary>How many rows have all of <paramref name="includeFilter"/>'s states.</summary>
  public int GetRowCount(DataGridViewElementStates includeFilter) {
    var count = 0;
    for (var i = 0; i < this.Count; ++i)
      if (DataGridView.HasStates(_grid.RowStatesOf(i), includeFilter, DataGridViewElementStates.None))
        ++count;
    return count;
  }

  /// <summary>The combined height of the rows that have all of <paramref name="includeFilter"/>'s states.</summary>
  public int GetRowsHeight(DataGridViewElementStates includeFilter) {
    var height = 0;
    for (var i = 0; i < this.Count; ++i)
      if (DataGridView.HasStates(_grid.RowStatesOf(i), includeFilter, DataGridViewElementStates.None))
        height += this[i].Height;
    return height;
  }

  /// <summary>The states of the row at <paramref name="rowIndex"/>.</summary>
  public DataGridViewElementStates GetRowState(int rowIndex) {
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)rowIndex, (uint)this.Count, nameof(rowIndex));
    return _grid.RowStatesOf(rowIndex);
  }

  /// <summary>The first row, in index order, with all of <paramref name="includeFilter"/>'s states, or -1.</summary>
  public int GetFirstRow(DataGridViewElementStates includeFilter) => this.GetFirstRow(includeFilter, DataGridViewElementStates.None);

  /// <summary>The first row with all of <paramref name="includeFilter"/>'s states and none of <paramref name="excludeFilter"/>'s, or -1.</summary>
  public int GetFirstRow(DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) => this.GetNextRow(-1, includeFilter, excludeFilter);

  /// <summary>The last row with all of <paramref name="includeFilter"/>'s states, or -1.</summary>
  public int GetLastRow(DataGridViewElementStates includeFilter) => this.GetPreviousRow(this.Count, includeFilter, DataGridViewElementStates.None);

  /// <summary>The next row after <paramref name="indexStart"/> with all of <paramref name="includeFilter"/>'s states, or -1.</summary>
  public int GetNextRow(int indexStart, DataGridViewElementStates includeFilter) => this.GetNextRow(indexStart, includeFilter, DataGridViewElementStates.None);

  /// <summary>The next row after <paramref name="indexStart"/> with all of <paramref name="includeFilter"/>'s states and
  /// none of <paramref name="excludeFilter"/>'s, or -1.</summary>
  public int GetNextRow(int indexStart, DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    ArgumentOutOfRangeException.ThrowIfLessThan(indexStart, -1);
    for (var i = indexStart + 1; i < this.Count; ++i)
      if (DataGridView.HasStates(_grid.RowStatesOf(i), includeFilter, excludeFilter))
        return i;
    return -1;
  }

  /// <summary>The row before <paramref name="indexStart"/> with all of <paramref name="includeFilter"/>'s states, or -1.</summary>
  public int GetPreviousRow(int indexStart, DataGridViewElementStates includeFilter) => this.GetPreviousRow(indexStart, includeFilter, DataGridViewElementStates.None);

  /// <summary>The row before <paramref name="indexStart"/> with all of <paramref name="includeFilter"/>'s states and none
  /// of <paramref name="excludeFilter"/>'s, or -1.</summary>
  public int GetPreviousRow(int indexStart, DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    ArgumentOutOfRangeException.ThrowIfGreaterThan(indexStart, this.Count);
    for (var i = Math.Min(indexStart, this.Count) - 1; i >= 0; --i)
      if (DataGridView.HasStates(_grid.RowStatesOf(i), includeFilter, excludeFilter))
        return i;
    return -1;
  }

  /// <summary>The rows in index order, the new row last.</summary>
  public IEnumerator<DataGridViewRow> GetEnumerator() {
    for (var i = 0; i < this.Count; ++i)
      yield return new(_grid, i);
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
