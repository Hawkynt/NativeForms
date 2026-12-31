using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rows <see cref="DataGridView.SelectedRows"/> held when it was read, the most recently selected first, as in
/// WinForms: a range selected at once comes last row first. Read again after the selection changed.
/// </summary>
public sealed partial class DataGridViewSelectedRowCollection : IReadOnlyList<DataGridViewRow> {
  private readonly DataGridView _grid;
  private readonly int[] _indexes;

  internal DataGridViewSelectedRowCollection(DataGridView grid, int[] indexes) {
    _grid = grid;
    _indexes = indexes;
  }

  /// <inheritdoc/>
  public int Count => _indexes.Length;

  /// <inheritdoc/>
  public DataGridViewRow this[int index] => new(_grid, _indexes[index]);

  /// <summary>Whether the collection holds <paramref name="row"/>.</summary>
  public bool Contains(DataGridViewRow? row) => row is not null && ReferenceEquals(row.DataGridView, _grid) && Array.IndexOf(_indexes, row.Index) >= 0;

  /// <summary>Copies the rows into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(DataGridViewRow[] array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    for (var i = 0; i < _indexes.Length; ++i)
      array[index + i] = this[i];
  }

  /// <inheritdoc/>
  public IEnumerator<DataGridViewRow> GetEnumerator() {
    for (var i = 0; i < _indexes.Length; ++i)
      yield return this[i];
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
