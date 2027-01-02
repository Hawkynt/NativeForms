using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>The cells of one <see cref="DataGridViewRow"/>, one per column in <see cref="DataGridView.Columns"/> order,
/// found by index or by <see cref="DataGridViewColumn.Name"/>.</summary>
public sealed partial class DataGridViewCellCollection : IReadOnlyList<DataGridViewCell> {
  private readonly DataGridViewRow _row;

  internal DataGridViewCellCollection(DataGridViewRow row) => _row = row;

  /// <summary>The number of cells: the grid's column count.</summary>
  public int Count => _row.DataGridView.Columns.Count;

  /// <summary>The cell in the column at <paramref name="index"/> (into <see cref="DataGridView.Columns"/>).</summary>
  public DataGridViewCell this[int index] {
    get {
      ArgumentOutOfRangeException.ThrowIfNegative(index);
      ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
      return DataGridViewCell.For(_row.DataGridView, index, _row.Index);
    }
  }

  /// <summary>The cell in the column named <paramref name="columnName"/>, matched regardless of case; throws
  /// <see cref="ArgumentException"/> when no column has that name.</summary>
  public DataGridViewCell this[string columnName] {
    get {
      ArgumentNullException.ThrowIfNull(columnName);
      var columns = _row.DataGridView.Columns;
      for (var i = 0; i < columns.Count; ++i)
        if (string.Equals(columns[i].Name, columnName, StringComparison.OrdinalIgnoreCase))
          return DataGridViewCell.For(_row.DataGridView, i, _row.Index);

      throw new ArgumentException($"Column named {columnName} cannot be found.", nameof(columnName));
    }
  }

  /// <summary>Whether <paramref name="dataGridViewCell"/> is a cell of this row.</summary>
  public bool Contains(DataGridViewCell dataGridViewCell) => this.IndexOf(dataGridViewCell) >= 0;

  /// <summary>The column index of <paramref name="dataGridViewCell"/> when it is a cell of this row, or -1.</summary>
  public int IndexOf(DataGridViewCell dataGridViewCell)
      => dataGridViewCell is not null && ReferenceEquals(dataGridViewCell.DataGridView, _row.DataGridView) && dataGridViewCell.RowIndex == _row.Index
          && dataGridViewCell.ColumnIndex < this.Count ? dataGridViewCell.ColumnIndex : -1;

  /// <summary>Copies the row's cells into <paramref name="array"/>, starting at <paramref name="index"/>.</summary>
  public void CopyTo(DataGridViewCell[] array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(this.Count, array.Length - index, nameof(array));
    for (var i = 0; i < this.Count; ++i)
      array[index + i] = DataGridViewCell.For(_row.DataGridView, i, _row.Index);
  }

  /// <inheritdoc/>
  public IEnumerator<DataGridViewCell> GetEnumerator() {
    for (var i = 0; i < this.Count; ++i)
      yield return DataGridViewCell.For(_row.DataGridView, i, _row.Index);
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
