using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// Simple data binding on strip items (#626): an item is a bindable component, as in Windows Forms. Its bindings and
// any context of its own live in the item's lazy settings, so an item that never binds pays nothing. Without a
// context of its own an item uses its strip's — a drop-down's is that of the item owning it, or its own (#716) — and
// one on no strip makes its own; the bindings follow when the item moves or the strip's context changes.
public abstract partial class ToolStripItem : IBindableComponent {
  private static readonly object _bindingContextChangedEvent = new();

  /// <summary>An item's data binding state, apart from its other settings: most items never bind.</summary>
  private sealed partial class ItemBindings {
    public ControlBindingsCollection? DataBindings;

    /// <summary>The context set on the item itself.</summary>
    public BindingContext? BindingContext;

    /// <summary>The context the item made while on no strip.</summary>
    public BindingContext? ImplicitBindingContext;
  }

  private ItemBindings? Bindings => _settings?.Bindings;

  private ItemBindings OwnBindings => this.Settings.Bindings ??= new();

  /// <summary>
  /// The item's simple data bindings: <c>saveButton.DataBindings.Add("Enabled", document, "IsDirty")</c> enables the
  /// button while the current document has changes. See <see cref="Binding"/>.
  /// </summary>
  [DesignerBrowsable(false)]
  public ControlBindingsCollection DataBindings => this.OwnBindings.DataBindings ??= new(this);

  /// <summary>
  /// The currencies the item's bindings follow: the one set here, else the hosting strip's (for an item of a
  /// drop-down, the <see cref="ToolStripDropDown.BindingContext"/>); an item on no strip makes its own.
  /// </summary>
  [DesignerBrowsable(false)]
  public BindingContext? BindingContext {
    get {
      if (this.Bindings?.BindingContext is { } own)
        return own;

      var inherited = this.Owner switch {
        Control strip => strip.BindingContext,
        ToolStripDropDown dropDown => dropDown.BindingContext,
        _ => null,
      };
      return inherited ?? (this.OwnBindings.ImplicitBindingContext ??= new());
    }
    set {
      if (ReferenceEquals(this.Bindings?.BindingContext, value))
        return;

      this.OwnBindings.BindingContext = value;
      this.NotifyBindingContextChanged(force: true);
    }
  }

  /// <summary>Raised when <see cref="BindingContext"/> changed: set here, or on the strip, or the item moved to another one.</summary>
  public event EventHandler? BindingContextChanged {
    add {
      if (value is null)
        return;

      (_events ??= new()).Add(_bindingContextChangedEvent, value);
      Control.RetainBindingContextListener();
    }
    remove {
      if (value is null || _events?[_bindingContextChangedEvent] is not EventHandler handlers || Array.IndexOf(handlers.GetInvocationList(), value) < 0)
        return;

      _events.Remove(_bindingContextChangedEvent, value);
      Control.ReleaseBindingContextListener();
    }
  }

  /// <summary>Raises <see cref="BindingContextChanged"/>.</summary>
  protected virtual void OnBindingContextChanged(EventArgs e) => (_events?[_bindingContextChangedEvent] as EventHandler)?.Invoke(this, e);

  private void OnCollectionChangedForBindings() {
    if (this.Collection is not null)
      this.Bindings?.ImplicitBindingContext = null;
    if (Control.HasBindingContextListeners)
      this.NotifyBindingContextChanged(force: false);
  }

  /// <summary>
  /// The context the item inherits may be another now: tells the item, binds its bindings again, and passes it on to
  /// the items of its drop-down. An item with a context of its own is only told when that one changed (<paramref name="force"/>).
  /// </summary>
  internal void NotifyBindingContextChanged(bool force) {
    if (!force && this.Bindings?.BindingContext is not null)
      return;

    this.OnBindingContextChanged(EventArgs.Empty);
    this.Bindings?.DataBindings?.UpdateContext();
    if (this is ToolStripDropDownItem { HasDropDown: true, DropDown: var dropDown } && ReferenceEquals(dropDown.OwnerItem, this))
      dropDown.NotifyBindingContextChanged(force: false);
  }
}
