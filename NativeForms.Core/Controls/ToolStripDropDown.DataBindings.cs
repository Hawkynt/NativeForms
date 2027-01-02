using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// The currencies a drop-down's items share (#716). A drop-down is a component, not a control, so it keeps its own
// context: the one set on it, else its owner item's, else one it makes for its items (a ContextMenuStrip's).
public partial class ToolStripDropDown {
  /// <summary>The drop-down's binding state; most drop-downs never bind.</summary>
  private sealed class DropDownBindings {
    /// <summary>The context set on the drop-down itself.</summary>
    public BindingContext? Context;

    /// <summary>The context made for the items of a drop-down no item owns.</summary>
    public BindingContext? ImplicitContext;

    /// <summary>The <see cref="BindingContextChanged"/> handlers.</summary>
    public EventHandler? Changed;
  }

  private DropDownBindings? _bindings;

  /// <summary>
  /// The currencies the bindings of the drop-down's items follow: the one set here, else the owning item's; a
  /// drop-down no item owns, such as a <see cref="ContextMenuStrip"/>, makes one its items share. A menu whose items
  /// follow a form's current row takes the form's: <c>menu.BindingContext = form.BindingContext</c>.
  /// </summary>
  [DesignerBrowsable(false)]
  public BindingContext? BindingContext {
    get => _bindings?.Context ?? this.OwnerItem?.BindingContext ?? ((_bindings ??= new()).ImplicitContext ??= new());
    set {
      if (ReferenceEquals(_bindings?.Context, value))
        return;

      (_bindings ??= new()).Context = value;
      this.NotifyBindingContextChanged(force: true);
    }
  }

  /// <summary>Raised when <see cref="BindingContext"/> changed: set here or above the owning item, or the drop-down went to another item.</summary>
  public event EventHandler? BindingContextChanged {
    add {
      if (value is null)
        return;

      (_bindings ??= new()).Changed += value;
      Control.RetainBindingContextListener();
    }
    remove {
      if (value is null || _bindings?.Changed is not { } handlers || Array.IndexOf(handlers.GetInvocationList(), value) < 0)
        return;

      _bindings.Changed -= value;
      Control.ReleaseBindingContextListener();
    }
  }

  /// <summary>Raises <see cref="BindingContextChanged"/>.</summary>
  protected virtual void OnBindingContextChanged(EventArgs e) => _bindings?.Changed?.Invoke(this, e);

  /// <summary>
  /// The context the items inherit may be another now: raises <see cref="BindingContextChanged"/> and passes it on. A
  /// drop-down with a context of its own is only told when that one changed (<paramref name="force"/>).
  /// </summary>
  internal void NotifyBindingContextChanged(bool force) {
    if (!force && _bindings?.Context is not null)
      return;

    this.OnBindingContextChanged(EventArgs.Empty);
    foreach (var item in this.Items)
      item.NotifyBindingContextChanged(force: false);
  }

  private void OnOwnerItemChangedForBindings() {
    if (this.OwnerItem is not null)
      _bindings?.ImplicitContext = null;
    if (Control.HasBindingContextListeners)
      this.NotifyBindingContextChanged(force: false);
  }
}
