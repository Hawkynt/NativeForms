using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rows of a <see cref="DataGridView"/>, as <see cref="DataGridView.Rows"/> hands them out: one
/// <see cref="DataGridViewRow"/> view per item of <see cref="DataGridView.Items"/> (by its index there), then the
/// new row while it shows, as Windows Forms counts it. Adding and inserting store unbound rows (one cell value
/// per column, or the <see cref="DataGridView.NewItemFactory"/>'s item) and are refused for a bound grid;
/// removing from a bound grid goes to the bound list when it allows it, as in Windows Forms.
/// </summary>
public sealed class DataGridViewRowCollection : IReadOnlyList<DataGridViewRow> {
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

  /// <summary>The rows in index order, the new row last.</summary>
  public IEnumerator<DataGridViewRow> GetEnumerator() {
    for (var i = 0; i < this.Count; ++i)
      yield return new(_grid, i);
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
