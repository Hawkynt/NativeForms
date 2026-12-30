using System.Collections;
using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The columns of a <see cref="DataGridView"/>, in their model order: a list, plus the Windows Forms lookups by
/// <see cref="DataGridViewColumn.Name"/> (matched regardless of case) and <see cref="Add(string?, string?)"/>. It is the
/// grid's own column store, so it costs no object beyond the list it replaces, and <c>foreach</c> over it allocates
/// nothing. Changing it does not repaint the grid; call <see cref="Control.Invalidate()"/> afterwards.
/// </summary>
public sealed partial class DataGridViewColumnCollection : IList<DataGridViewColumn>, IReadOnlyList<DataGridViewColumn> {
  private DataGridViewColumn[] _items = [];

  internal DataGridViewColumnCollection(DataGridView grid) => this.Grid = grid;

  /// <summary>The grid the columns belong to.</summary>
  internal DataGridView Grid { get; }

  /// <summary>
  /// Raised after the columns changed, as in Windows Forms: <see cref="CollectionChangeAction.Add"/> or
  /// <see cref="CollectionChangeAction.Remove"/> with the column, or one <see cref="CollectionChangeAction.Refresh"/>
  /// without one for <see cref="AddRange"/>, <see cref="Clear"/> and a column replaced at its index.
  /// </summary>
  public event CollectionChangeEventHandler? CollectionChanged {
    add => this.Grid.ColumnsChanged += value;
    remove => this.Grid.ColumnsChanged -= value;
  }

  /// <summary>The number of columns.</summary>
  public int Count { get; private set; }

  /// <summary>The grid the columns belong to.</summary>
  public DataGridView DataGridView => this.Grid;

  /// <summary>How many columns have all of <paramref name="includeFilter"/>'s states.</summary>
  public int GetColumnCount(DataGridViewElementStates includeFilter) {
    var count = 0;
    for (var i = 0; i < this.Count; ++i)
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(i), includeFilter, DataGridViewElementStates.None))
        ++count;
    return count;
  }

  /// <summary>The combined width of the columns that have all of <paramref name="includeFilter"/>'s states.</summary>
  public int GetColumnsWidth(DataGridViewElementStates includeFilter) {
    var width = 0;
    for (var i = 0; i < this.Count; ++i)
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(i), includeFilter, DataGridViewElementStates.None))
        width += _items[i].Width;
    return width;
  }

  /// <summary>The first column, in display order, with all of <paramref name="includeFilter"/>'s states, or <see langword="null"/>.</summary>
  public DataGridViewColumn? GetFirstColumn(DataGridViewElementStates includeFilter) => this.GetFirstColumn(includeFilter, DataGridViewElementStates.None);

  /// <summary>The first column, in display order, with all of <paramref name="includeFilter"/>'s states and none of
  /// <paramref name="excludeFilter"/>'s, or <see langword="null"/>.</summary>
  public DataGridViewColumn? GetFirstColumn(DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    foreach (var column in this.InDisplayOrder())
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(column.Index), includeFilter, excludeFilter))
        return column;
    return null;
  }

  /// <summary>The last column, in display order, with all of <paramref name="includeFilter"/>'s states and none of
  /// <paramref name="excludeFilter"/>'s, or <see langword="null"/>.</summary>
  public DataGridViewColumn? GetLastColumn(DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    var ordered = this.InDisplayOrder();
    for (var i = ordered.Length - 1; i >= 0; --i)
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(ordered[i].Index), includeFilter, excludeFilter))
        return ordered[i];
    return null;
  }

  /// <summary>The column after <paramref name="dataGridViewColumnStart"/>, in display order, with all of
  /// <paramref name="includeFilter"/>'s states and none of <paramref name="excludeFilter"/>'s, or <see langword="null"/>.</summary>
  public DataGridViewColumn? GetNextColumn(DataGridViewColumn dataGridViewColumnStart, DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    var ordered = this.InDisplayOrder();
    for (var i = this.DisplayPosition(ordered, dataGridViewColumnStart) + 1; i < ordered.Length; ++i)
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(ordered[i].Index), includeFilter, excludeFilter))
        return ordered[i];
    return null;
  }

  /// <summary>The column before <paramref name="dataGridViewColumnStart"/>, in display order, with all of
  /// <paramref name="includeFilter"/>'s states and none of <paramref name="excludeFilter"/>'s, or <see langword="null"/>.</summary>
  public DataGridViewColumn? GetPreviousColumn(DataGridViewColumn dataGridViewColumnStart, DataGridViewElementStates includeFilter, DataGridViewElementStates excludeFilter) {
    var ordered = this.InDisplayOrder();
    for (var i = this.DisplayPosition(ordered, dataGridViewColumnStart) - 1; i >= 0; --i)
      if (DataGridView.HasStates(this.Grid.ColumnStatesOf(ordered[i].Index), includeFilter, excludeFilter))
        return ordered[i];
    return null;
  }

  /// <summary>Every column, hidden ones included, by <see cref="DataGridViewColumn.DisplayIndex"/>.</summary>
  private DataGridViewColumn[] InDisplayOrder() {
    var order = new int[this.Count];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    Array.Sort(order, this.Grid.CompareColumnOrder);
    var ordered = new DataGridViewColumn[order.Length];
    for (var i = 0; i < order.Length; ++i)
      ordered[i] = _items[order[i]];
    return ordered;
  }

  private int DisplayPosition(DataGridViewColumn[] ordered, DataGridViewColumn column) {
    ArgumentNullException.ThrowIfNull(column);
    var position = Array.IndexOf(ordered, column);
    if (position < 0)
      throw new ArgumentException("The column is not one of the grid's.", nameof(column));
    return position;
  }

  bool ICollection<DataGridViewColumn>.IsReadOnly => false;

  /// <summary>The column at <paramref name="index"/>.</summary>
  public DataGridViewColumn this[int index] {
    get {
      if ((uint)index >= (uint)this.Count)
        throw new ArgumentOutOfRangeException(nameof(index));

      return _items[index];
    }
    set {
      ArgumentNullException.ThrowIfNull(value);
      if ((uint)index >= (uint)this.Count)
        throw new ArgumentOutOfRangeException(nameof(index));

      this.Release(_items[index]);
      _items[index] = value;
      value.Owner = this;
      this.Grid.OnColumnsChanged(CollectionChangeAction.Refresh, null);
    }
  }

  /// <summary>The column named <paramref name="columnName"/>, matched regardless of case, or <see langword="null"/> when
  /// no column has that name, as in Windows Forms.</summary>
  public DataGridViewColumn? this[string columnName] {
    get {
      ArgumentNullException.ThrowIfNull(columnName);
      var index = this.IndexOfName(columnName);
      return index < 0 ? null : _items[index];
    }
  }

  /// <summary>Adds <paramref name="dataGridViewColumn"/> at the end and returns its index.</summary>
  public int Add(DataGridViewColumn dataGridViewColumn) {
    this.Insert(this.Count, dataGridViewColumn);
    return this.Count - 1;
  }

  /// <summary>Adds an unbound column (<see cref="DataGridViewColumn(string)"/>) named <paramref name="columnName"/> with
  /// <paramref name="headerText"/> in its header, as Windows Forms adds a text box column, and returns its index.</summary>
  public int Add(string? columnName, string? headerText)
    => this.Add(new DataGridViewColumn(headerText ?? string.Empty) { Name = columnName ?? string.Empty });

  void ICollection<DataGridViewColumn>.Add(DataGridViewColumn item) => this.Add(item);

  /// <summary>Adds the columns at the end, in order.</summary>
  public void AddRange(params DataGridViewColumn[] dataGridViewColumns) {
    ArgumentNullException.ThrowIfNull(dataGridViewColumns);
    if (dataGridViewColumns.Length == 0)
      return;

    foreach (var column in dataGridViewColumns)
      this.InsertCore(this.Count, column);
    this.Grid.OnColumnsChanged(CollectionChangeAction.Refresh, null);
  }

  /// <summary>Inserts <paramref name="dataGridViewColumn"/> at <paramref name="columnIndex"/>.</summary>
  public void Insert(int columnIndex, DataGridViewColumn dataGridViewColumn) {
    this.InsertCore(columnIndex, dataGridViewColumn);
    this.Grid.OnColumnsChanged(CollectionChangeAction.Add, dataGridViewColumn);
  }

  private void InsertCore(int columnIndex, DataGridViewColumn dataGridViewColumn) {
    ArgumentNullException.ThrowIfNull(dataGridViewColumn);
    if ((uint)columnIndex > (uint)this.Count)
      throw new ArgumentOutOfRangeException(nameof(columnIndex));

    if (this.Count == _items.Length)
      Array.Resize(ref _items, Math.Max(4, _items.Length * 2));
    if (columnIndex < this.Count)
      Array.Copy(_items, columnIndex, _items, columnIndex + 1, this.Count - columnIndex);

    _items[columnIndex] = dataGridViewColumn;
    ++this.Count;
    dataGridViewColumn.Owner = this;
    this.Grid.OnColumnAdded(dataGridViewColumn);
  }

  /// <summary>Removes the column at <paramref name="index"/>.</summary>
  public void RemoveAt(int index) => this.Grid.OnColumnsChanged(CollectionChangeAction.Remove, this.RemoveCore(index));

  private DataGridViewColumn RemoveCore(int index) {
    if ((uint)index >= (uint)this.Count)
      throw new ArgumentOutOfRangeException(nameof(index));

    var column = _items[index];
    this.Release(column);
    --this.Count;
    if (index < this.Count)
      Array.Copy(_items, index + 1, _items, index, this.Count - index);
    _items[this.Count] = null!;
    this.Grid.OnColumnRemoved(column);
    return column;
  }

  /// <summary>Removes <paramref name="dataGridViewColumn"/>; <see langword="false"/> when it is not one of these columns.</summary>
  public bool Remove(DataGridViewColumn dataGridViewColumn) {
    var index = this.IndexOf(dataGridViewColumn);
    if (index < 0)
      return false;

    this.RemoveAt(index);
    return true;
  }

  /// <summary>Removes the column named <paramref name="columnName"/>; throws <see cref="ArgumentException"/> when no
  /// column has that name, as in Windows Forms.</summary>
  public void Remove(string columnName) {
    ArgumentNullException.ThrowIfNull(columnName);
    var index = this.IndexOfName(columnName);
    if (index < 0)
      throw new ArgumentException($"Column named {columnName} cannot be found.", nameof(columnName));

    this.RemoveAt(index);
  }

  /// <summary>Removes every column.</summary>
  public void Clear() {
    if (this.Count == 0)
      return;

    while (this.Count > 0)
      this.RemoveCore(this.Count - 1);
    this.Grid.OnColumnsChanged(CollectionChangeAction.Refresh, null);
  }

  /// <summary>Whether <paramref name="dataGridViewColumn"/> is one of these columns.</summary>
  public bool Contains(DataGridViewColumn dataGridViewColumn) => this.IndexOf(dataGridViewColumn) >= 0;

  /// <summary>Whether a column is named <paramref name="columnName"/>, matched regardless of case.</summary>
  public bool Contains(string columnName) {
    ArgumentNullException.ThrowIfNull(columnName);
    return this.IndexOfName(columnName) >= 0;
  }

  /// <summary>The index of <paramref name="dataGridViewColumn"/>, or -1.</summary>
  public int IndexOf(DataGridViewColumn dataGridViewColumn) {
    for (var i = 0; i < this.Count; ++i)
      if (ReferenceEquals(_items[i], dataGridViewColumn))
        return i;

    return -1;
  }

  /// <inheritdoc/>
  public void CopyTo(DataGridViewColumn[] array, int arrayIndex) => Array.Copy(_items, 0, array, arrayIndex, this.Count);

  /// <summary>The columns in order; a value enumerator, so <c>foreach</c> allocates nothing.</summary>
  public Enumerator GetEnumerator() => new(this);

  IEnumerator<DataGridViewColumn> IEnumerable<DataGridViewColumn>.GetEnumerator() => this.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  private int IndexOfName(string columnName) {
    for (var i = 0; i < this.Count; ++i)
      if (string.Equals(_items[i].Name, columnName, StringComparison.OrdinalIgnoreCase))
        return i;

    return -1;
  }

  private void Release(DataGridViewColumn column) {
    if (ReferenceEquals(column.Owner, this))
      column.Owner = null;
  }

  /// <summary>Walks the columns in order.</summary>
  public partial struct Enumerator : IEnumerator<DataGridViewColumn> {
    private readonly DataGridViewColumnCollection _columns;
    private int _index;

    internal Enumerator(DataGridViewColumnCollection columns) {
      _columns = columns;
      _index = -1;
    }

    /// <inheritdoc/>
    public readonly DataGridViewColumn Current => _columns._items[_index];

    readonly object IEnumerator.Current => this.Current;

    /// <inheritdoc/>
    public bool MoveNext() => ++_index < _columns.Count;

    /// <inheritdoc/>
    public void Reset() => _index = -1;

    /// <inheritdoc/>
    public readonly void Dispose() { }
  }
}
