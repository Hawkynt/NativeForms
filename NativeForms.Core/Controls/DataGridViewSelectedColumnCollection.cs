using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The columns <see cref="DataGridView.SelectedColumns"/> held when it was read, the most recently selected first, as
/// in WinForms.
/// </summary>
public sealed partial class DataGridViewSelectedColumnCollection : IReadOnlyList<DataGridViewColumn> {
  private readonly DataGridViewColumn[] _columns;

  internal DataGridViewSelectedColumnCollection(DataGridViewColumn[] columns) => _columns = columns;

  /// <inheritdoc/>
  public int Count => _columns.Length;

  /// <inheritdoc/>
  public DataGridViewColumn this[int index] => _columns[index];

  /// <summary>Whether the collection holds <paramref name="column"/>.</summary>
  public bool Contains(DataGridViewColumn? column) => column is not null && Array.IndexOf(_columns, column) >= 0;

  /// <summary>Copies the columns into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(DataGridViewColumn[] array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    _columns.CopyTo(array, index);
  }

  /// <inheritdoc/>
  public IEnumerator<DataGridViewColumn> GetEnumerator() => ((IEnumerable<DataGridViewColumn>)_columns).GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
