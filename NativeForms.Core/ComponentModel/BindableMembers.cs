using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Resolves member names against the lookup a <see cref="BindableAttribute"/> model's generated code
/// provides, turning a miss into an immediate, legible failure.
/// </summary>
internal static partial class BindableMembers {
  /// <summary>
  /// The accessor for a named member of <typeparamref name="T"/>.
  /// </summary>
  /// <remarks>
  /// A missing member throws at the call that named it. The reflection-based libraries this shape is
  /// borrowed from bind blank and carry on, which turns a typo into a control that renders empty rows
  /// with nothing to say why; the whole point of resolving members at compile time is that the mistake
  /// is cheap to find.
  /// </remarks>
  /// <typeparam name="T">The model type carrying the generated lookup.</typeparam>
  /// <param name="memberName">The property name to resolve.</param>
  /// <param name="parameterName">The caller's parameter name, for the exception.</param>
  /// <exception cref="ArgumentException">No public readable property of that name exists.</exception>
  public static Func<object?, object?> Require<T>(string memberName, string parameterName)
      where T : IBindableMembers
#if SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
      => T.GetMemberAccessor(memberName)
#else
      => BindableMemberLookup<T>.GetMemberAccessor?.Invoke(memberName)
#endif
         ?? throw new ArgumentException(
             $"'{memberName}' is not a public readable property of {typeof(T).Name}.",
             parameterName);

  /// <summary>
  /// The accessor for a named member of <paramref name="item"/>'s type, through its
  /// <see cref="IBindableItem"/> lookup, or <see langword="null"/> when it has none (or is not bindable).
  /// </summary>
  public static Func<object?, object?>? Find(object? item, string memberName)
      => item is IBindableItem bindable ? bindable.FindMember(memberName) : null;

  /// <summary>
  /// A named member of <paramref name="item"/> as a <see cref="BindableMember"/>: through its
  /// <see cref="IBindableItem"/> lookup, else, for a control, one of the toolkit's common control properties;
  /// <see langword="null"/> when neither knows the name.
  /// </summary>
  public static BindableMember? FindBindable(object? item, string memberName)
      => item is Control control ? ControlBindingMembers.Find(control, memberName) : (item as IBindableItem)?.FindBindableMember(memberName);

  /// <summary>
  /// The member <paramref name="memberName"/> (matched ignoring case) of <paramref name="item"/> that the
  /// <see cref="System.ComponentModel.ITypedList"/> descriptors of <paramref name="list"/>, the list it is an item of,
  /// name; <see langword="null"/> when they do not. A source of lists (a <c>DataSet</c>) is its own list's one item,
  /// which carries the tables: <paramref name="item"/> becomes it when the member is found there.
  /// </summary>
  public static DescribedMember? FindDescribed(object? list, ref object? item, string memberName) {
    var owner = item;
    if (item is System.ComponentModel.IListSource { ContainsListCollection: true } source) {
      list = source.GetList();
      owner = list is System.Collections.IList { Count: > 0 } items ? items[0] : null;
    }

    if ((list as System.ComponentModel.ITypedList)?.GetItemProperties(null).Find(memberName, ignoreCase: true) is not { } descriptor)
      return null;

    item = owner;
    return new(descriptor);
  }

  /// <summary>
  /// Reads the member <paramref name="memberName"/> (matched ignoring case) of <paramref name="item"/>, an item of
  /// <paramref name="list"/>, through the list's <see cref="System.ComponentModel.ITypedList"/> descriptors: a
  /// <c>DataSet</c>'s tables, the relations of a <c>DataTable</c>'s rows. The list writes those descriptors itself,
  /// so this finds them without reflection, and without the toolkit referencing System.Data.
  /// </summary>
  /// <returns>Whether the list has such a member.</returns>
  public static bool TryReadTypedListMember(object? list, object? item, string memberName, out object? value) {
    value = null;
    if (list is not System.ComponentModel.ITypedList typed || item is null
        || typed.GetItemProperties(null).Find(memberName, ignoreCase: true) is not { } descriptor)
      return false;

    value = descriptor.GetValue(item);
    return true;
  }
}

/// <summary>A member a list describes itself (a <c>DataView</c>'s column), over the descriptor the list wrote.</summary>
/// <remarks>Its change is heard through the item's <see cref="System.ComponentModel.INotifyPropertyChanged"/>, as a <c>DataRowView</c> raises it.</remarks>
internal sealed partial class DescribedMember(System.ComponentModel.PropertyDescriptor descriptor) : BindableMember(descriptor.Name) {
  /// <summary>Whether the member is a list: a data set's table, a relation's rows.</summary>
  public bool IsList => typeof(System.Collections.IList).IsAssignableFrom(descriptor.PropertyType) && !descriptor.PropertyType.IsArray;

  public override Type MemberType => descriptor.PropertyType;

  public override bool IsReadOnly => descriptor.IsReadOnly;

  public override bool SupportsChangeEvents => false;

  public override object? GetValue(object component) => descriptor.GetValue(component);

  public override void SetValue(object component, object? value) => descriptor.SetValue(component, value);

  public override bool AddValueChanged(object component, EventHandler handler) => false;

  public override void RemoveValueChanged(object component, EventHandler handler) { }

  public override bool IsMemberOf(object? component) => component is not null;
}

#if !SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
/// <summary>
/// Where a <see cref="BindableAttribute"/> model's generated lookup is found on frameworks without
/// static abstract interface members.
/// </summary>
/// <remarks>
/// The generated code registers the type's lookup here from a module initializer, so it is in place
/// before any code of the model's assembly runs. Not meant to be called directly.
/// </remarks>
/// <typeparam name="T">The model type.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class BindableMemberLookup<T> where T : IBindableMembers {
  /// <summary>The model's member lookup, set by its generated code.</summary>
  public static Func<string, Func<object?, object?>?>? GetMemberAccessor { get; set; }

  /// <summary>The model's readable properties, set by its generated code.</summary>
  public static Func<IReadOnlyList<BindableMember>>? GetMembers { get; set; }
}
#endif
