using System.Collections;
using System.ComponentModel;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>The table styles of a <see cref="DataGrid"/>, as <c>System.Windows.Forms.GridTableStylesCollection</c> (#1135).</summary>
public class GridTableStylesCollection : BaseCollection, IList {
  private readonly DataGrid _grid;

  internal GridTableStylesCollection(DataGrid grid) => _grid = grid;

  /// <inheritdoc/>
  protected override ArrayList List { get; } = [];

  /// <summary>The style at an index.</summary>
  public DataGridTableStyle this[int index] => (DataGridTableStyle)this.List[index]!;

  /// <summary>The style of the table named <paramref name="tableName"/>, regardless of case, or <see langword="null"/>.</summary>
  public DataGridTableStyle? this[string tableName] {
    get {
      foreach (DataGridTableStyle style in this.List)
        if (string.Equals(style.MappingName, tableName, StringComparison.OrdinalIgnoreCase))
          return style;

      return null;
    }
  }

  /// <summary>Raised after a style was added or removed.</summary>
  public event CollectionChangeEventHandler? CollectionChanged;

  /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
  protected void OnCollectionChanged(CollectionChangeEventArgs e) {
    this.CollectionChanged?.Invoke(this, e);
    _grid.StylesChanged();
  }

  /// <summary>Adds a style; one for a table that has a style already is refused.</summary>
  public virtual int Add(DataGridTableStyle table) {
    ArgumentNullException.ThrowIfNull(table);
    if (table.MappingName.Length > 0 && this[table.MappingName] is not null)
      throw new ArgumentException($"The grid already has a style for the table '{table.MappingName}'.", nameof(table));

    var index = this.List.Add(table);
    table.DataGrid = _grid;
    this.OnCollectionChanged(new(CollectionChangeAction.Add, table));
    return index;
  }

  /// <summary>Adds several styles.</summary>
  public virtual void AddRange(params DataGridTableStyle[] tables) {
    ArgumentNullException.ThrowIfNull(tables);
    foreach (var table in tables)
      this.Add(table);
  }

  /// <summary>Takes all styles out.</summary>
  public void Clear() {
    foreach (DataGridTableStyle style in this.List)
      style.DataGrid = null;
    this.List.Clear();
    this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }

  /// <summary>Whether a style is in the grid.</summary>
  public bool Contains(DataGridTableStyle table) => this.List.Contains(table);

  /// <summary>Whether a table has a style.</summary>
  public bool Contains(string name) => this[name] is not null;

  /// <summary>Takes a style out.</summary>
  public void Remove(DataGridTableStyle table) {
    if (!this.List.Contains(table))
      throw new ArgumentException("The table style is not in the grid.", nameof(table));
    this.List.Remove(table);
    table.DataGrid = null;
    this.OnCollectionChanged(new(CollectionChangeAction.Remove, table));
  }

  /// <summary>Takes the style at an index out.</summary>
  public void RemoveAt(int index) => this.Remove(this[index]);

  bool IList.IsFixedSize => false;
  object? IList.this[int index] { get => this.List[index]; set => throw new NotSupportedException(); }
  int IList.Add(object? value) => this.Add((DataGridTableStyle)value!);
  bool IList.Contains(object? value) => this.List.Contains(value);
  int IList.IndexOf(object? value) => this.List.IndexOf(value);
  void IList.Insert(int index, object? value) => throw new NotSupportedException();
  void IList.Remove(object? value) => this.Remove((DataGridTableStyle)value!);
}

/// <summary>The columns of a <see cref="DataGridTableStyle"/>, as <c>System.Windows.Forms.GridColumnStylesCollection</c> (#1135).</summary>
public class GridColumnStylesCollection : BaseCollection, IList {
  private readonly DataGridTableStyle _owner;

  internal GridColumnStylesCollection(DataGridTableStyle owner) => _owner = owner;

  /// <inheritdoc/>
  protected override ArrayList List { get; } = [];

  /// <summary>The column at an index.</summary>
  public DataGridColumnStyle this[int index] => (DataGridColumnStyle)this.List[index]!;

  /// <summary>The column of the field named <paramref name="columnName"/>, regardless of case, or <see langword="null"/>.</summary>
  public DataGridColumnStyle? this[string columnName] {
    get {
      foreach (DataGridColumnStyle column in this.List)
        if (string.Equals(column.MappingName, columnName, StringComparison.OrdinalIgnoreCase))
          return column;

      return null;
    }
  }

  /// <summary>The column that shows <paramref name="propertyDesciptor"/>, or <see langword="null"/>.</summary>
  public DataGridColumnStyle? this[PropertyDescriptor propertyDesciptor] {
    get {
      foreach (DataGridColumnStyle column in this.List)
        if (Equals(column.PropertyDescriptor, propertyDesciptor))
          return column;

      return null;
    }
  }

  /// <summary>Raised after a column was added or removed.</summary>
  public event CollectionChangeEventHandler? CollectionChanged;

  /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
  protected void OnCollectionChanged(CollectionChangeEventArgs e) {
    this.CollectionChanged?.Invoke(this, e);
    _owner.Changed();
  }

  /// <summary>Adds a column; a second one of the same field is refused.</summary>
  public virtual int Add(DataGridColumnStyle column) {
    ArgumentNullException.ThrowIfNull(column);
    if (this.List.Contains(column) || (column.MappingName.Length > 0 && this[column.MappingName] is { IsGenerated: false }))
      throw new ArgumentException($"The table style already has a column for '{column.MappingName}'.", nameof(column));

    var index = this.List.Add(column);
    column.DataGridTableStyle = _owner;
    this.OnCollectionChanged(new(CollectionChangeAction.Add, column));
    return index;
  }

  /// <summary>Adds several columns.</summary>
  public void AddRange(params DataGridColumnStyle[] columns) {
    ArgumentNullException.ThrowIfNull(columns);
    foreach (var column in columns)
      this.Add(column);
  }

  /// <summary>Takes all columns out.</summary>
  public void Clear() {
    this.Release(generatedOnly: false);
    this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }

  /// <summary>Takes the columns the grid made, or all of them, out without telling anyone.</summary>
  internal void Release(bool generatedOnly) {
    for (var i = this.List.Count - 1; i >= 0; --i) {
      var column = this[i];
      if (generatedOnly && !column.IsGenerated)
        continue;
      column.ReleaseHostedControl();
      column.DataGridTableStyle = null;
      this.List.RemoveAt(i);
    }
  }

  /// <summary>Adds a column the grid made for a field.</summary>
  internal void AddGenerated(DataGridColumnStyle column) {
    column.IsGenerated = true;
    column.DataGridTableStyle = _owner;
    this.List.Add(column);
  }

  /// <summary>Whether a column is in the style.</summary>
  public bool Contains(DataGridColumnStyle column) => this.List.Contains(column);

  /// <summary>Whether a field has a column.</summary>
  public bool Contains(string name) => this[name] is not null;

  /// <summary>Whether a field has a column.</summary>
  public bool Contains(PropertyDescriptor propertyDescriptor) => this[propertyDescriptor] is not null;

  /// <summary>The place of a column, -1 when it is not in the style.</summary>
  public int IndexOf(DataGridColumnStyle element) => this.List.IndexOf(element);

  /// <summary>Takes a column out.</summary>
  public void Remove(DataGridColumnStyle column) {
    if (!this.List.Contains(column))
      throw new ArgumentException("The column is not in the table style.", nameof(column));
    column.ReleaseHostedControl();
    this.List.Remove(column);
    column.DataGridTableStyle = null;
    this.OnCollectionChanged(new(CollectionChangeAction.Remove, column));
  }

  /// <summary>Takes the column at an index out.</summary>
  public void RemoveAt(int index) => this.Remove(this[index]);

  /// <summary>Lets go of the fields the columns show.</summary>
  public void ResetPropertyDescriptors() {
    foreach (DataGridColumnStyle column in this.List)
      column.PropertyDescriptor = null;
  }

  bool IList.IsFixedSize => false;
  object? IList.this[int index] { get => this.List[index]; set => throw new NotSupportedException(); }
  int IList.Add(object? value) => this.Add((DataGridColumnStyle)value!);
  bool IList.Contains(object? value) => this.List.Contains(value);
  int IList.IndexOf(object? value) => this.List.IndexOf(value);
  void IList.Insert(int index, object? value) => throw new NotSupportedException();
  void IList.Remove(object? value) => this.Remove((DataGridColumnStyle)value!);
}
