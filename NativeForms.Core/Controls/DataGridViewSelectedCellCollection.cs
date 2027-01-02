using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The cells <see cref="DataGridView.SelectedCells"/> held when it was read, in the WinForms order: the cells of the
/// selected rows or columns first (the most recently selected band first, a row's cells in column order, a column's
/// cells down the rows), then the individually selected cells, the most recently selected first.
/// </summary>
public sealed partial class DataGridViewSelectedCellCollection : IReadOnlyList<DataGridViewCell> {
  private readonly DataGridView _grid;
  private readonly long[] _keys;

  internal DataGridViewSelectedCellCollection(DataGridView grid, long[] keys) {
    _grid = grid;
    _keys = keys;
  }

  /// <inheritdoc/>
  public int Count => _keys.Length;

  /// <inheritdoc/>
  public DataGridViewCell this[int index] {
    get {
      var key = _keys[index];
      return DataGridViewCell.For(_grid, (int)(uint)key, (int)(key >> 32));
    }
  }

  /// <summary>Whether the collection holds <paramref name="cell"/>.</summary>
  public bool Contains(DataGridViewCell? cell)
      => cell is not null && ReferenceEquals(cell.DataGridView, _grid) && Array.IndexOf(_keys, ((long)cell.RowIndex << 32) | (uint)cell.ColumnIndex) >= 0;

  /// <summary>Copies the cells into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(DataGridViewCell[] array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    for (var i = 0; i < _keys.Length; ++i)
      array[index + i] = this[i];
  }

  /// <inheritdoc/>
  public IEnumerator<DataGridViewCell> GetEnumerator() {
    for (var i = 0; i < _keys.Length; ++i)
      yield return this[i];
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
