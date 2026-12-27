using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>The cells of one <see cref="DataGridViewRow"/>, one per column in <see cref="DataGridView.Columns"/> order,
/// found by index or by <see cref="DataGridViewColumn.Name"/>.</summary>
public sealed class DataGridViewCellCollection : IReadOnlyList<DataGridViewCell> {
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

  /// <inheritdoc/>
  public IEnumerator<DataGridViewCell> GetEnumerator() {
    for (var i = 0; i < this.Count; ++i)
      yield return DataGridViewCell.For(_row.DataGridView, i, _row.Index);
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
