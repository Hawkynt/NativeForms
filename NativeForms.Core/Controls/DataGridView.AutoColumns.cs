using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using ITypedList = System.ComponentModel.ITypedList;
using PropertyDescriptor = System.ComponentModel.PropertyDescriptor;

namespace Hawkynt.NativeForms;

// AutoGenerateColumns, as WinForms' DataGridView: a grid bound to a data source makes a column for each field of its
// items that no column of its own already binds by DataPropertyName. The fields come from the items' [Bindable] lookup
// (compiled, no reflection) or, for a DataTable or DataView, from its columns.
public partial class DataGridView {
  /// <summary>
  /// Whether binding <see cref="DataSource"/> makes a column for each field of the items that no column binds
  /// already, as WinForms does (default <see langword="true"/>). The fields are the items' public readable properties
  /// in declaration order, through their <c>[Bindable]</c> lookup, or a <c>DataTable</c>'s or <c>DataView</c>'s columns;
  /// a <c>[Browsable(false)]</c> property and a list-valued one get none. Each column is named after its field, headed
  /// with its <c>[DisplayName]</c> (else its name), bound through <see cref="DataGridViewColumn.DataPropertyName"/>, typed
  /// with <see cref="DataGridViewColumn.ValueType"/> and read-only for a read-only field; a <c>bool</c> or
  /// <see cref="CheckState"/> field (not a nullable one, as in WinForms) gets a check box column, an image field an image cell. Turning it off keeps the columns made so far.
  /// </summary>
  public bool AutoGenerateColumns {
    get => _rowState is not { NoAutoColumns: true };
    set {
      if (value == this.AutoGenerateColumns)
        return;

      this.RowSettings.NoAutoColumns = !value;
      if (value && this.DataSource is not null)
        this.GenerateColumns(ResolveRows(this.DataSource, this.DataMember), sourceChanged: false);
      this.RaiseChanged(_autoGenerateColumnsChangedEvent);
    }
  }

  /// <summary>
  /// Makes the columns <see cref="AutoGenerateColumns"/> makes for items of <typeparamref name="T"/>, before any item
  /// is there: the headers of an empty typed list, as WinForms shows them. Does nothing while
  /// <see cref="AutoGenerateColumns"/> is off.
  /// </summary>
  /// <typeparam name="T">The item type, with the <c>[Bindable]</c> lookup.</typeparam>
  public void GenerateColumnsFor<T>() where T : IBindableMembers {
    if (this.AutoGenerateColumns)
#if SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
      this.ApplyFields(Fields(T.GetBindableMembers()));
#else
      this.ApplyFields(Fields(BindableMemberLookup<T>.GetMembers?.Invoke() ?? []));
#endif
  }

  /// <summary>Makes the columns for the rows a data source resolved to; called before the rows are replaced.</summary>
  private void GenerateColumns(IEnumerable? rows, bool sourceChanged) {
    if (!this.AutoGenerateColumns)
      return;

    // A binding source over a DataTable (or a DataSet's table) shows the table's view, whose columns name the fields.
    var fields = (rows is BindingSource { List: var shown } ? shown : rows) switch {
      ITypedList typed => Fields(typed.GetItemProperties(null)),
      _ => FirstItem(rows) is IBindableItem item ? Fields(item.GetBindableMembers()) : null,
    };

    // Without items there is nothing to read the fields from: an emptied list keeps its columns, a new source drops them.
    if (fields is null) {
      if (sourceChanged)
        this.ApplyFields([]);
      return;
    }

    this.ApplyFields(fields);
  }

  private static object? FirstItem(IEnumerable? rows) {
    if (rows is null)
      return null;

    if (rows is IList list)
      return list.Count > 0 ? list[0] : null;

    foreach (var row in rows)
      return row;

    return null;
  }

  /// <summary>One field of the items a column can be made for.</summary>
  private readonly record struct Field(string Name, string Header, Type Type, bool IsReadOnly, Func<object?, object?>? Get, Action<object?, object?>? Set);

  private static List<Field> Fields(IReadOnlyList<BindableMember> members) {
    var fields = new List<Field>(members.Count);
    foreach (var member in members)
      if (member.IsBrowsable && Shows(member.MemberType))
        fields.Add(new(member.Name, member.DisplayName, member.MemberType, member.IsReadOnly, null, null));

    return fields;
  }

  private static List<Field> Fields(System.ComponentModel.PropertyDescriptorCollection properties) {
    var fields = new List<Field>(properties.Count);
    foreach (PropertyDescriptor property in properties)
      if (property.IsBrowsable && Shows(property.PropertyType)) {
        var name = property.DisplayName;
        fields.Add(new(property.Name, string.IsNullOrEmpty(name) ? property.Name : name, property.PropertyType, property.IsReadOnly,
          item => item is null ? null : property.GetValue(item),
          property.IsReadOnly ? null : (item, value) => { if (item is not null) property.SetValue(item, value); }));
      }

    return fields;
  }

  /// <summary>Whether a field of the type gets a column: not a list (a child table, a collection), as in WinForms.</summary>
  private static bool Shows(Type type) => type == typeof(string) || !typeof(IList).IsAssignableFrom(type);

  /// <summary>
  /// Drops the generated columns no field names any more and adds one, after the grid's own columns, for each field
  /// that no column binds by <see cref="DataGridViewColumn.DataPropertyName"/>.
  /// </summary>
  private void ApplyFields(List<Field> fields) {
    for (var i = _columns.Count - 1; i >= 0; --i)
      if (_columns[i].IsGenerated && !Named(fields, _columns[i].DataPropertyName))
        _columns.RemoveAt(i);

    foreach (var field in fields)
      if (!this.Binds(field.Name))
        _columns.Add(MakeColumn(field));
  }

  /// <summary>A column of the grid's own now binds a field by name: the column generated for that field goes, as WinForms
  /// keeps the grid's own column for a field rather than generating one.</summary>
  internal void OnColumnBound(DataGridViewColumn column) {
    if (column.IsGenerated)
      return;

    for (var i = _columns.Count - 1; i >= 0; --i)
      if (_columns[i].IsGenerated && string.Equals(_columns[i].DataPropertyName, column.DataPropertyName, StringComparison.OrdinalIgnoreCase))
        _columns.RemoveAt(i);
  }

  private static bool Named(List<Field> fields, string name) {
    foreach (var field in fields)
      if (string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase))
        return true;

    return false;
  }

  private bool Binds(string name) {
    for (var i = 0; i < _columns.Count; ++i)
      if (string.Equals(_columns[i].DataPropertyName, name, StringComparison.OrdinalIgnoreCase))
        return true;

    return false;
  }

  private static DataGridViewColumn MakeColumn(Field field) {
    var type = field.Type;
    var column = new DataGridViewColumn(field.Header) { Name = field.Name, DataPropertyName = field.Name, ValueType = field.Type, ReadOnly = field.IsReadOnly, IsGenerated = true };
    if (field.Get is { } get) {
      column.ValueSelector = get;
      column.ValueSetter = field.Set;
      column.TextSetter = field.Set is { } set ? (item, text) => set(item, BindingFormatter.ParseObject(text, field.Type, System.Globalization.CultureInfo.CurrentCulture, null, BindingFormatter.DefaultDataSourceNullValue(field.Type))) : null;
    }

    if (type == typeof(bool) || type == typeof(CheckState)) {
      column.Kind = DataGridViewColumnKind.Check;
      column.ThreeState = type == typeof(CheckState);
    } else if (typeof(IImage).IsAssignableFrom(Nullable.GetUnderlyingType(type) ?? type)) {
      var value = column.ValueSelector;
      column.ImageSelector = item => value(item) as IImage;
      column.DisplayTextSelector = static _ => string.Empty;
    }

    return column;
  }
}
