using System.Collections;
using System.ComponentModel;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// WinForms' <c>BindableComponent</c> (#771): the base of a component of the application's own that has
/// <see cref="DataBindings"/> as a control has.
/// </summary>
/// <remarks>
/// It is a <see cref="Component"/> of .NET, as in WinForms, so a class deriving from it keeps its <c>Site</c>,
/// <c>Events</c> and <c>Dispose</c>. It inherits no <see cref="BindingContext"/> from a parent: set the form's to have
/// the bindings follow the form's current rows. A binding finds a property of a derived class through its compiled
/// <see cref="Binding.PropertyMember"/>, which the importer writes, or the class's <c>[Bindable]</c> lookup.
/// </remarks>
public class BindableComponent : Component, IBindableComponent {
  private ControlBindingsCollection? _dataBindings;
  private BindingContext? _bindingContext;

  /// <summary>The component's simple data bindings.</summary>
  public ControlBindingsCollection DataBindings => _dataBindings ??= new(this);

  /// <summary>The currencies the bindings follow; one of the component's own until another is set.</summary>
  public BindingContext? BindingContext {
    get => _bindingContext ??= new();
    set {
      if (ReferenceEquals(_bindingContext, value))
        return;

      _bindingContext = value;
      this.OnBindingContextChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="BindingContext"/> was set to another one.</summary>
  public event EventHandler? BindingContextChanged;

  /// <summary>Has the bindings follow the new <see cref="BindingContext"/>, then raises <see cref="BindingContextChanged"/>.</summary>
  protected virtual void OnBindingContextChanged(EventArgs e) {
    if (_dataBindings is { } bindings)
      for (var i = 0; i < bindings.Count; ++i)
        NativeForms.BindingContext.UpdateBinding(this.BindingContext, bindings[i]);

    this.BindingContextChanged?.Invoke(this, e);
  }
}

/// <summary>
/// WinForms' <c>BaseCollection</c> (#771): the base of a read-only collection over the <see cref="List"/> a derived
/// class hands out. The toolkit's own collections do not derive from it.
/// </summary>
public class BaseCollection : MarshalByRefObject, ICollection {
  /// <summary>The items; a derived class returns its list, and without one the collection cannot be counted, copied or enumerated.</summary>
  protected virtual ArrayList? List => null;

  /// <summary>The number of items.</summary>
  public virtual int Count => this.Items.Count;

  /// <summary>Always <see langword="false"/>, as in WinForms.</summary>
  public bool IsReadOnly => false;

  /// <summary>Always <see langword="false"/>.</summary>
  public bool IsSynchronized => false;

  /// <summary>The collection itself.</summary>
  public object SyncRoot => this;

  /// <summary>Copies the items to <paramref name="ar"/>, starting at <paramref name="index"/>.</summary>
  public void CopyTo(Array ar, int index) => this.Items.CopyTo(ar, index);

  /// <summary>Enumerates the items.</summary>
  public IEnumerator GetEnumerator() => this.Items.GetEnumerator();

  private ArrayList Items => this.List ?? throw new InvalidOperationException($"{this.GetType().Name} has no items: override {nameof(this.List)}.");
}
