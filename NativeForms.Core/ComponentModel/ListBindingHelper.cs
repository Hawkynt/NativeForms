using System.Collections;
using IListSource = System.ComponentModel.IListSource;
using ITypedList = System.ComponentModel.ITypedList;
using PropertyDescriptor = System.ComponentModel.PropertyDescriptor;
using PropertyDescriptorCollection = System.ComponentModel.PropertyDescriptorCollection;

namespace Hawkynt.NativeForms;

/// <summary>
/// What a data source's list is, what its items are and which properties they have: the Windows Forms
/// <c>ListBindingHelper</c>, without reflection. A list that describes itself (<see cref="ITypedList"/>, as a
/// <c>DataView</c> does) is asked; otherwise the properties come from the items' <see cref="IBindableItem"/> lookup,
/// which the <c>[Bindable]</c> generator writes, as <see cref="PropertyDescriptor"/>s over its
/// <see cref="BindableMember"/>s.
/// </summary>
/// <remarks>
/// Windows Forms describes an item <em>type</em> through reflection, so it describes an empty typed list too; here
/// the items describe themselves, so a list without items has no properties to show, and an item type is read from
/// an array, from a generic list's type argument or from the first item.
/// </remarks>
public static class ListBindingHelper {
  private static readonly PropertyDescriptorCollection None = new([], readOnly: true);

  /// <summary>The list <paramref name="list"/> stands for: an <see cref="IListSource"/>'s list, else <paramref name="list"/> itself.</summary>
  public static object? GetList(object? list) => list is IListSource source ? source.GetList() : list;

  /// <summary>
  /// The value of <paramref name="dataMember"/> of the current item of <paramref name="dataSource"/> (the current item
  /// of a binding source, the first item of any other list, or the object itself); the list itself when the member is
  /// empty.
  /// </summary>
  /// <exception cref="ArgumentException">The items have no member of that name.</exception>
  public static object? GetList(object? dataSource, string? dataMember) {
    dataSource = GetList(dataSource);
    if (dataSource is null || string.IsNullOrEmpty(dataMember))
      return dataSource;

    var member = Member(dataSource, dataMember)
      ?? throw new ArgumentException($"'{dataMember}' is not a member of the data source's items; mark their class [Bindable] (and partial) to name it.", nameof(dataMember));
    return Current(dataSource) is { } current ? member.GetValue(current) : null;
  }

  /// <summary>The name of the list: a self-describing list's own, else the name of its item type.</summary>
  /// <param name="list">The list.</param>
  /// <param name="listAccessors">The members leading from the list's items to the list to name; <see langword="null"/> for the list itself.</param>
  public static string GetListName(object? list, PropertyDescriptor[]? listAccessors) {
    list = GetList(list);
    if (list is ITypedList typed)
      return typed.GetListName(listAccessors);

    var type = listAccessors is { Length: > 0 } ? GetListItemType(Walk(list, listAccessors)) ?? ItemType(listAccessors[^1].PropertyType)
      : GetListItemType(list);
    return type?.Name ?? string.Empty;
  }

  /// <summary>The properties of the items of <paramref name="list"/> (of the object itself when it is no list).</summary>
  public static PropertyDescriptorCollection GetListItemProperties(object? list) => GetListItemProperties(list, null);

  /// <summary>The properties of the items of the list <paramref name="listAccessors"/> lead to from <paramref name="list"/>.</summary>
  /// <param name="list">The list.</param>
  /// <param name="listAccessors">The members leading from the list's items to the list to describe; <see langword="null"/> for the list itself.</param>
  public static PropertyDescriptorCollection GetListItemProperties(object? list, PropertyDescriptor[]? listAccessors) {
    list = GetList(list);
    if (list is ITypedList typed)
      return typed.GetItemProperties(listAccessors is { Length: > 0 } ? listAccessors : null);

    return Describe(listAccessors is { Length: > 0 } ? Walk(list, listAccessors) : list);
  }

  /// <summary>The properties of the items of <paramref name="dataMember"/> of <paramref name="dataSource"/>, then of the list <paramref name="listAccessors"/> lead to.</summary>
  /// <exception cref="ArgumentException">The items have no member <paramref name="dataMember"/>.</exception>
  public static PropertyDescriptorCollection GetListItemProperties(object? dataSource, string? dataMember, PropertyDescriptor[]? listAccessors) {
    dataSource = GetList(dataSource);
    if (dataSource is null || string.IsNullOrEmpty(dataMember))
      return GetListItemProperties(dataSource, listAccessors);

    var member = Member(dataSource, dataMember)
      ?? throw new ArgumentException($"'{dataMember}' is not a member of the data source's items; mark their class [Bindable] (and partial) to name it.", nameof(dataMember));
    return GetListItemProperties(dataSource, [member, .. listAccessors ?? []]);
  }

  /// <summary>
  /// The type of the items of <paramref name="list"/>: an array's element type, a generic list's type argument, the
  /// first item's type (<see cref="object"/> for an empty list), or the type of an object that is no list;
  /// <see langword="null"/> for <see langword="null"/>.
  /// </summary>
  public static Type? GetListItemType(object? list) {
    list = GetList(list);
    switch (list) {
      case null:
        return null;
      case string:
        return typeof(string);
      case Array array:
        return array.GetType().GetElementType();
      case IEnumerable items:
        return GenericItemType(list.GetType()) ?? (First(items) is { } first ? first.GetType() : typeof(object));
      default:
        return list.GetType();
    }
  }

  /// <summary>The type of the items of <paramref name="dataMember"/> of <paramref name="dataSource"/>.</summary>
  /// <exception cref="ArgumentException">The items have no member <paramref name="dataMember"/>.</exception>
  public static Type? GetListItemType(object? dataSource, string? dataMember) {
    var source = GetList(dataSource);
    if (source is null || string.IsNullOrEmpty(dataMember))
      return GetListItemType(source);

    var member = Member(source, dataMember)
      ?? throw new ArgumentException($"'{dataMember}' is not a member of the data source's items; mark their class [Bindable] (and partial) to name it.", nameof(dataMember));
    return Current(source) is { } current && member.GetValue(current) is { } value ? GetListItemType(value) : ItemType(member.PropertyType);
  }

  /// <summary>The member <paramref name="name"/> of the items of <paramref name="dataSource"/>, matched as Windows Forms does: ignoring case, else exactly through the lookup.</summary>
  internal static PropertyDescriptor? Member(object dataSource, string name) {
    if (GetListItemProperties(dataSource).Find(name, ignoreCase: true) is { } described)
      return described;

    var item = dataSource is IEnumerable and not string ? Current(dataSource) : dataSource;
    return item is not null && BindableMembers.FindBindable(item, name) is { } member ? new BindableMemberDescriptor(member, item.GetType()) : null;
  }

  /// <summary>The properties of the items of a list, or of an object that is no list.</summary>
  private static PropertyDescriptorCollection Describe(object? list) {
    switch (list) {
      case null or string:
        return None;
      case BindingSource source:
        return source.GetItemProperties(null);
      case ITypedList typed:
        return typed.GetItemProperties(null);
      case IEnumerable items:
        return First(items) is { } first ? DescribeItem(first) : None;
      default:
        return DescribeItem(list);
    }
  }

  /// <summary>The browsable members of one item.</summary>
  private static PropertyDescriptorCollection DescribeItem(object item) {
    if (item is not IBindableItem bindable)
      return None;

    var members = bindable.GetBindableMembers();
    var descriptors = new List<PropertyDescriptor>(members.Count);
    var type = item.GetType();
    foreach (var member in members)
      if (member.IsBrowsable)
        descriptors.Add(new BindableMemberDescriptor(member, type));

    return new([.. descriptors], readOnly: true);
  }

  /// <summary>Follows <paramref name="listAccessors"/> from the current item of <paramref name="list"/>, each from the current item of what the one before reached.</summary>
  private static object? Walk(object? list, PropertyDescriptor[] listAccessors) {
    foreach (var accessor in listAccessors) {
      if (accessor is null || list is null)
        return null;

      list = Current(list) is { } current ? GetList(accessor.GetValue(current)) : null;
    }

    return list;
  }

  /// <summary>The item a member is read from: a currency's current item, a list's first, or the object itself.</summary>
  private static object? Current(object dataSource) => dataSource switch {
    ICurrencyManagerProvider { CurrencyManager: var manager } => manager.Count > 0 ? manager.Current : null,
    string => dataSource,
    IEnumerable items => First(items),
    _ => dataSource,
  };

  private static object? First(IEnumerable items) {
    if (items is IList list)
      return list.Count > 0 ? list[0] : null;

    foreach (var item in items)
      return item;

    return null;
  }

  /// <summary>The item type a list type names: an array's element type, a generic list's type argument, else the type itself.</summary>
  private static Type ItemType(Type type)
    => type.IsArray ? type.GetElementType()! : typeof(IEnumerable).IsAssignableFrom(type) && type != typeof(string) ? GenericItemType(type) ?? typeof(object) : type;

  /// <summary>The single type argument of a generic list type or of the generic list it derives from (<c>List&lt;T&gt;</c>, <c>BindingList&lt;T&gt;</c>).</summary>
  private static Type? GenericItemType(Type type) {
    for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
      if (t.IsGenericType && t.GenericTypeArguments is [var item])
        return item;

    return null;
  }
}

/// <summary>A <see cref="PropertyDescriptor"/> over a <see cref="BindableMember"/>: the descriptor Windows Forms code expects, read and written through the generated delegates.</summary>
internal sealed class BindableMemberDescriptor(BindableMember member, Type componentType) : PropertyDescriptor(member.Name, null) {
  /// <summary>The member described.</summary>
  public BindableMember Member => member;

  public override Type ComponentType => componentType;

  public override Type PropertyType => member.MemberType;

  public override bool IsReadOnly => member.IsReadOnly;

  public override string DisplayName => member.DisplayName;

  public override bool IsBrowsable => member.IsBrowsable;

  public override bool SupportsChangeEvents => member.SupportsChangeEvents;

  public override bool CanResetValue(object component) => false;

  public override object? GetValue(object? component) => component is null ? null : member.GetValue(component);

  public override void ResetValue(object component) { }

  public override void SetValue(object? component, object? value) {
    if (component is null)
      return;

    member.SetValue(component, value);
    if (!member.SupportsChangeEvents)
      this.OnValueChanged(component, EventArgs.Empty);
  }

  public override bool ShouldSerializeValue(object component) => false;

  public override void AddValueChanged(object component, EventHandler handler) {
    if (!member.AddValueChanged(component, handler))
      base.AddValueChanged(component, handler);
  }

  public override void RemoveValueChanged(object component, EventHandler handler) {
    member.RemoveValueChanged(component, handler);
    base.RemoveValueChanged(component, handler);
  }
}
