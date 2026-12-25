namespace Hawkynt.NativeForms;

/// <summary>
/// One bindable property of a type, as compiled code: how to read it, write it and hear it change. The
/// reflection-free stand-in for the <c>PropertyDescriptor</c> a Windows Forms <see cref="Binding"/> resolves a
/// member name into.
/// </summary>
/// <remarks>
/// <para>
/// The <c>[Bindable]</c> generator writes one for every public readable property of a class and serves it from
/// <see cref="IBindableItem.FindBindableMember"/>; <see cref="Create{TOwner, TValue}"/> makes one from lambdas,
/// which is what the WinForms importer writes when it knows the types at compile time.
/// </para>
/// <para>
/// A change is heard through the owner's <see cref="System.ComponentModel.INotifyPropertyChanged"/>, which a
/// binding checks itself, and through the property's own change event when the member carries one — the
/// Windows Forms <c>NameChanged</c> convention a control's <c>TextChanged</c> follows.
/// </para>
/// </remarks>
public abstract class BindableMember {
  private protected BindableMember(string name) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    this.Name = name;
  }

  /// <summary>The property name, as a binding's member path spells it.</summary>
  public string Name { get; }

  /// <summary>The name shown for the property, as its <c>[DisplayName]</c> gives it; the <see cref="Name"/> without one.</summary>
  public string DisplayName { get => field ?? this.Name; private init; }

  /// <summary>Whether the property is shown, as its <c>[Browsable]</c> says; <see langword="true"/> without one. A grid generates no column for one that is not.</summary>
  public bool IsBrowsable { get; private init; } = true;

  /// <summary>The property's type: what a value written through <see cref="SetValue"/> is parsed into.</summary>
  public abstract Type MemberType { get; }

  /// <summary>Whether the property cannot be written.</summary>
  public abstract bool IsReadOnly { get; }

  /// <summary>Whether the property has a change event of its own (<see cref="AddValueChanged"/> subscribes to it).</summary>
  public abstract bool SupportsChangeEvents { get; }

  /// <summary>Reads the property off <paramref name="component"/>.</summary>
  public abstract object? GetValue(object component);

  /// <summary>Writes the property of <paramref name="component"/>; <see langword="null"/> writes the type's default.</summary>
  /// <exception cref="InvalidOperationException">The property is read-only.</exception>
  public abstract void SetValue(object component, object? value);

  /// <summary>Subscribes <paramref name="handler"/> to the property's change event; <see langword="false"/> when it has none. Remove it with the same handler instance.</summary>
  public abstract bool AddValueChanged(object component, EventHandler handler);

  /// <summary>Removes a handler <see cref="AddValueChanged"/> subscribed.</summary>
  public abstract void RemoveValueChanged(object component, EventHandler handler);

  /// <summary>Whether <paramref name="component"/> is of the type the member belongs to.</summary>
  public abstract bool IsMemberOf(object? component);

  /// <summary>
  /// A member from lambdas: <c>BindableMember.Create&lt;Person, string&gt;("Name", static p =&gt; p.Name, static (p, v) =&gt; p.Name = v)</c>.
  /// </summary>
  /// <typeparam name="TOwner">The type the property belongs to.</typeparam>
  /// <typeparam name="TValue">The property's type.</typeparam>
  /// <param name="name">The property name.</param>
  /// <param name="get">Reads the property.</param>
  /// <param name="set">Writes the property; <see langword="null"/> for a read-only one.</param>
  /// <param name="addChanged">Subscribes to the property's change event, when it has one.</param>
  /// <param name="removeChanged">Removes that subscription.</param>
  /// <param name="displayName">The name shown for the property; <see langword="null"/> for <paramref name="name"/>.</param>
  /// <param name="browsable">Whether the property is shown (a grid generates a column for it).</param>
  public static BindableMember Create<TOwner, TValue>(
      string name,
      Func<TOwner, TValue> get,
      Action<TOwner, TValue>? set = null,
      Action<TOwner, EventHandler>? addChanged = null,
      Action<TOwner, EventHandler>? removeChanged = null,
      string? displayName = null,
      bool browsable = true) {
    ArgumentNullException.ThrowIfNull(get);
    return new Typed<TOwner, TValue>(name, get, set, addChanged, removeChanged) { DisplayName = displayName!, IsBrowsable = browsable };
  }

  /// <summary>
  /// <paramref name="handler"/> as the <see cref="EventHandler{TEventArgs}"/> an event with arguments of its own
  /// takes: the same adapter for the same handler, so the subscription it makes can be removed again. What the
  /// generator writes for a <c>NameChanged</c> event of that shape.
  /// </summary>
  /// <typeparam name="TEventArgs">The event's arguments.</typeparam>
  /// <param name="handler">The handler; pass the same instance to subscribe and to unsubscribe.</param>
  public static EventHandler<TEventArgs> Adapt<TEventArgs>(EventHandler handler) {
    ArgumentNullException.ThrowIfNull(handler);
    return Adapters<TEventArgs>.Table.GetValue(handler, static inner => (sender, e) => inner(sender, e as EventArgs ?? EventArgs.Empty));
  }

  private static class Adapters<TEventArgs> {
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EventHandler, EventHandler<TEventArgs>> Table = new();
  }

  /// <summary>A read-only member over an untyped accessor: what a hand-written <see cref="IBindableItem"/> offers by default.</summary>
  internal static BindableMember ReadOnly(string name, Func<object?, object?> get) => new Untyped(name, get);

  private sealed class Typed<TOwner, TValue>(
      string name,
      Func<TOwner, TValue> get,
      Action<TOwner, TValue>? set,
      Action<TOwner, EventHandler>? addChanged,
      Action<TOwner, EventHandler>? removeChanged) : BindableMember(name) {
    public override Type MemberType => typeof(TValue);

    public override bool IsReadOnly => set is null;

    public override bool SupportsChangeEvents => addChanged is not null;

    public override object? GetValue(object component) => get((TOwner)component);

    public override void SetValue(object component, object? value) {
      if (set is null)
        throw new InvalidOperationException($"'{this.Name}' is read-only.");

      set((TOwner)component, value is null ? default! : (TValue)value);
    }

    public override bool AddValueChanged(object component, EventHandler handler) {
      if (addChanged is null)
        return false;

      addChanged((TOwner)component, handler);
      return true;
    }

    public override void RemoveValueChanged(object component, EventHandler handler) => removeChanged?.Invoke((TOwner)component, handler);

    public override bool IsMemberOf(object? component) => component is TOwner;
  }

  private sealed class Untyped(string name, Func<object?, object?> get) : BindableMember(name) {
    public override Type MemberType => typeof(object);

    public override bool IsReadOnly => true;

    public override bool SupportsChangeEvents => false;

    public override object? GetValue(object component) => get(component);

    public override void SetValue(object component, object? value) => throw new InvalidOperationException($"'{this.Name}' is read-only.");

    public override bool AddValueChanged(object component, EventHandler handler) => false;

    public override void RemoveValueChanged(object component, EventHandler handler) { }

    public override bool IsMemberOf(object? component) => component is not null;
  }
}
