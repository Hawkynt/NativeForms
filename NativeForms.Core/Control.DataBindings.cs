using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// Simple data binding, the Windows Forms model (#469): DataBindings holds the control's Binding objects and
// BindingContext the currencies they follow. Both are sparse — attached entries made on first use — so a
// control that never binds pays nothing. A control without a context of its own uses its parent's; a control
// without a parent (a form, or a control not added yet) makes one for itself, which it gives up for the
// parent's once it is added. Bindings follow such a change: when a control joins or leaves a parent while
// anything listens (a binding, or a BindingContextChanged handler), the subtree is told.
public abstract partial class Control : IBindableComponent {
  private static readonly object _dataBindingsKey = new();
  private static readonly object _bindingContextKey = new();
  private static readonly object _implicitBindingContextKey = new();
  private static readonly object _bindingContextChangedEvent = new();
  private static readonly object _silentChangeEvent = new();

  /// <summary>How many binding collections hold bindings, plus how many <see cref="BindingContextChanged"/> handlers exist: while 0, a parent change has nobody to tell.</summary>
  private static int _bindingContextListeners;

  /// <summary>
  /// The control's simple data bindings: <c>textBox.DataBindings.Add("Text", customers, "Name")</c> shows the
  /// current customer's name and writes edits back. See <see cref="Binding"/>.
  /// </summary>
  public ControlBindingsCollection DataBindings {
    get {
      if (this.TryGetAttached(_dataBindingsKey, out var value))
        return (ControlBindingsCollection)value!;

      var bindings = new ControlBindingsCollection(this);
      this.SetAttached(_dataBindingsKey, bindings);
      return bindings;
    }
  }

  /// <summary>Whether a change made in code is told of now: always, unless the control follows Windows Forms and is not shown yet.</summary>
  private protected bool TellsOfChanges => this.IsRealized || !Application.FollowsWindowsForms;

  /// <summary>A property changed without its change event: a binding that listens to that event listens here, too.</summary>
  internal event EventHandler SilentlyChanged {
    add => this.SetAttached(_silentChangeEvent, (this.TryGetAttached(_silentChangeEvent, out var own) ? (EventHandler?)own : null) + value);
    remove {
      if (!this.TryGetAttached(_silentChangeEvent, out var own))
        return;

      if ((EventHandler?)own - value is { } left)
        this.SetAttached(_silentChangeEvent, left);
      else
        this.ClearAttached(_silentChangeEvent);
    }
  }

  /// <summary>Lets the bindings of <paramref name="properties"/> follow a change that raises no event.</summary>
  private protected void TellBindings(params ReadOnlySpan<string> properties) {
    if (this.TryGetAttached(_dataBindingsKey, out var bindings))
      foreach (var property in properties)
        ((ControlBindingsCollection)bindings!)[property]?.OnSilentChange();

    if (this.TryGetAttached(_silentChangeEvent, out var handler))
      ((EventHandler)handler!)(this, EventArgs.Empty);
  }

  /// <summary>
  /// The currencies the control's bindings follow: the one set here, else the parent's; a control without a
  /// parent makes its own. Setting one makes the control and the controls below it that have none of their own
  /// bind again through it.
  /// </summary>
  [DesignerBrowsable(false)]
  public BindingContext? BindingContext {
    get {
      for (var control = this; control is not null; control = control.Parent) {
        if (control.TryGetAttached(_bindingContextKey, out var own))
          return (BindingContext?)own;
        if (control.Parent is null) {
          if (control.TryGetAttached(_implicitBindingContextKey, out var made))
            return (BindingContext)made!;

          var context = new BindingContext();
          control.SetAttached(_implicitBindingContextKey, context);
          return context;
        }
      }

      return null;
    }
    set {
      if (this.TryGetAttached(_bindingContextKey, out var own) && ReferenceEquals(own, value))
        return;

      if (value is null)
        this.ClearAttached(_bindingContextKey);
      else
        this.SetAttached(_bindingContextKey, value);
      this.NotifyBindingContextChanged(includeSelf: true);
    }
  }

  /// <summary>Raised when <see cref="BindingContext"/> changed: set here or on a container above, or the control moved under another one.</summary>
  public event EventHandler? BindingContextChanged {
    add {
      if (value is null)
        return;

      this.AddHandler(_bindingContextChangedEvent, value);
      ++_bindingContextListeners;
    }
    remove {
      if (value is null || this.GetHandler(_bindingContextChangedEvent) is not { } handlers || Array.IndexOf(handlers.GetInvocationList(), value) < 0)
        return;

      this.RemoveHandler(_bindingContextChangedEvent, value);
      --_bindingContextListeners;
    }
  }

  /// <summary>Raises <see cref="BindingContextChanged"/>.</summary>
  protected virtual void OnBindingContextChanged(EventArgs e) => this.RaiseEvent(_bindingContextChangedEvent, e);

  internal static void RetainBindingContextListener() => ++_bindingContextListeners;

  /// <summary>Whether a parent change has anybody to tell: a binding, or a <c>BindingContextChanged</c> handler, of a control or a strip item.</summary>
  internal static bool HasBindingContextListeners => _bindingContextListeners > 0;

  internal static void ReleaseBindingContextListener() => --_bindingContextListeners;

  /// <summary>Called after the control joined or left a parent: its context, and that of everything below it without one of its own, may be another now.</summary>
  private void OnParentChangedForBindings() {
    if (this.Parent is not null)
      this.ClearAttached(_implicitBindingContextKey);
    if (_bindingContextListeners > 0 && !this.TryGetAttached(_bindingContextKey, out _))
      this.NotifyBindingContextChanged(includeSelf: true);
  }

  private void NotifyBindingContextChanged(bool includeSelf) {
    if (includeSelf) {
      this.OnBindingContextChanged(EventArgs.Empty);
      if (this.TryGetAttached(_dataBindingsKey, out var bindings))
        ((ControlBindingsCollection)bindings!).UpdateContext();
    }

    if (this.ChildrenOrNull is not { Count: > 0 } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentBindingContextChanged(EventArgs.Empty);
  }

  /// <summary>The parent's binding context changed: a control without one of its own raises <see cref="BindingContextChanged"/> and rebinds, and tells its own children.</summary>
  protected virtual void OnParentBindingContextChanged(EventArgs e) {
    if (!this.TryGetAttached(_bindingContextKey, out _))
      this.NotifyBindingContextChanged(includeSelf: true);
  }
}
