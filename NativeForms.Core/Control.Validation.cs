using System.ComponentModel;

namespace Hawkynt.NativeForms;

// Data validation (#437), the Windows Forms model: when the focus moves to a control whose
// CausesValidation is set, the control it left raises Validating and, unless a handler cancels,
// Validated. The owning Form runs it; the effective AutoValidate of the nearest Form or UserControl
// decides whether a cancel keeps the focus. The flag and the handlers are sparse: CausesValidation is
// true unless a control was opted out, which is recorded as an attached entry, and the three events
// share the control's SparseEventList, so a control that never touches validation pays nothing.
public abstract partial class Control {
  private static readonly object _causesValidationChangedEvent = new();
  private static readonly object _validatingEvent = new();
  private static readonly object _validatedEvent = new();

  /// <summary>The <see cref="Validating"/> arguments not in use, so a focus change allocates nothing.</summary>
  [ThreadStatic]
  private static CancelEventArgs? _spareValidatingArgs;

  /// <summary>The attached entry whose presence means <see cref="CausesValidation"/> is off.</summary>
  private static readonly object _noValidationKey = new();

  /// <summary>
  /// Whether moving the focus to this control validates the control the focus leaves, and whether this
  /// control validates at all. Defaults to <see langword="true"/>; a Cancel or Help button sets it to
  /// <see langword="false"/> so the user can leave a form whose fields are not valid yet.
  /// </summary>
  public bool CausesValidation {
    get => !this.TryGetAttached(_noValidationKey, out _);
    set {
      if (value == this.CausesValidation)
        return;

      if (value)
        this.ClearAttached(_noValidationKey);
      else
        this.SetAttached(_noValidationKey, null);

      this.OnCausesValidationChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="CausesValidation"/> changed.</summary>
  public event EventHandler? CausesValidationChanged {
    add => this.AddHandler(_causesValidationChangedEvent, value);
    remove => this.RemoveHandler(_causesValidationChangedEvent, value);
  }

  /// <summary>
  /// Raised when the control is validated: the focus leaves it for a control whose
  /// <see cref="CausesValidation"/> is set, or a form validates explicitly
  /// (<see cref="Form.ValidateChildren()"/>, <see cref="Form.Validate()"/>, closing the form). Setting
  /// <see cref="CancelEventArgs.Cancel"/> rejects the value: <see cref="Validated"/> is not raised and,
  /// under <see cref="AutoValidate.EnablePreventFocusChange"/>, the focus stays on the control.
  /// </summary>
  public event EventHandler<CancelEventArgs>? Validating {
    add => this.AddHandler(_validatingEvent, value);
    remove => this.RemoveHandler(_validatingEvent, value);
  }

  /// <summary>Raised after <see cref="Validating"/> when no handler cancelled it.</summary>
  public event EventHandler? Validated {
    add => this.AddHandler(_validatedEvent, value);
    remove => this.RemoveHandler(_validatedEvent, value);
  }

  /// <summary>Raises <see cref="CausesValidationChanged"/>.</summary>
  protected virtual void OnCausesValidationChanged(EventArgs e) => this.RaiseEvent(_causesValidationChangedEvent, e);

  /// <summary>Raises <see cref="Validating"/>.</summary>
  protected virtual void OnValidating(CancelEventArgs e) => (this.GetHandler(_validatingEvent) as EventHandler<CancelEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="Validated"/>.</summary>
  protected virtual void OnValidated(EventArgs e) => this.RaiseEvent(_validatedEvent, e);

  /// <summary>
  /// Validates this one control: <see cref="Validating"/>, then <see cref="Validated"/> unless a handler
  /// cancelled. A control whose <see cref="CausesValidation"/> is off is skipped. Returns whether the
  /// validation was cancelled — the control's value is rejected.
  /// </summary>
  internal bool PerformControlValidation() {
    if (!this.CausesValidation)
      return false;

    // Every focus change validates, so the arguments are reused like ControlAdded's: one spare per
    // thread, taken for the call (a handler that validates again gets a fresh one) and handed back.
    var e = _spareValidatingArgs ?? new CancelEventArgs();
    _spareValidatingArgs = null;
    e.Cancel = false;
    bool cancelled;
    try {
      this.OnValidating(e);
      cancelled = e.Cancel;
    } finally {
      _spareValidatingArgs = e;
    }

    if (cancelled)
      return true;

    this.OnValidated(EventArgs.Empty);
    return false;
  }

  /// <summary>
  /// Validates the descendants of this control in tab order, each container's own descendants before the
  /// container itself (the Windows Forms order), skipping the controls <paramref name="constraints"/>
  /// excludes. Every candidate is validated even after one fails. Returns whether any validation was
  /// cancelled.
  /// </summary>
  internal bool PerformContainerValidation(ValidationConstraints constraints) {
    if (this.ChildrenOrNull is not { Count: > 0 } children)
      return false;

    var count = children.Count;
    Span<int> order = count <= 64 ? stackalloc int[count] : new int[count];
    for (var i = 0; i < count; ++i)
      order[i] = i;

    // A stable insertion sort by TabIndex, the order Tab walks; sibling lists are short.
    for (var i = 1; i < count; ++i) {
      var current = order[i];
      var key = children[current].TabIndex;
      var j = i - 1;
      for (; j >= 0 && children[order[j]].TabIndex > key; --j)
        order[j + 1] = order[j];

      order[j + 1] = current;
    }

    var failed = false;
    for (var i = 0; i < count; ++i) {
      var child = children[order[i]];
      if ((constraints & ValidationConstraints.ImmediateChildren) == 0 && child.PerformContainerValidation(constraints))
        failed = true;

      if (((constraints & ValidationConstraints.Selectable) != 0 && !child.Focusable)
          || ((constraints & ValidationConstraints.Enabled) != 0 && !child.Enabled)
          || ((constraints & ValidationConstraints.Visible) != 0 && !child.Visible)
          || ((constraints & ValidationConstraints.TabStop) != 0 && !child.TabStop))
        continue;

      if (child.PerformControlValidation())
        failed = true;
    }

    return failed;
  }

  /// <summary>
  /// The <see cref="AutoValidate"/> in effect for <paramref name="control"/>: that of its nearest enclosing
  /// <see cref="UserControl"/>, <see cref="SplitContainer"/> or <see cref="Form"/>, and <see cref="AutoValidate.EnablePreventFocusChange"/>
  /// when there is none — the Windows Forms rule.
  /// </summary>
  internal static AutoValidate AutoValidateFor(Control control) {
    for (var parent = control.Parent; parent is not null; parent = parent.Parent)
      switch (parent) {
        case UserControl user:
          return user.AutoValidate;
        case SplitContainer split:
          return split.AutoValidate;
        case Form form:
          return form.AutoValidate;
      }

    return AutoValidate.EnablePreventFocusChange;
  }

  /// <summary>Whether <see cref="Control.PerformClick"/> validates the active control first, as a Windows Forms button does.</summary>
  private protected virtual bool ValidatesBeforeClick => false;

  /// <summary>
  /// Whether a click the user made on this control has to be dropped: the press tried to move the focus
  /// here, validation cancelled and kept the focus where it was, and the release must not act — or a
  /// control that validates before a click (<see cref="ValidatesBeforeClick"/>) or a platform widget does not take the
  /// focus on one (a macOS button), so the click itself has to validate first, as
  /// <see cref="PerformClick"/> does.
  /// </summary>
  private protected bool SuppressesUserClick() {
    if (this.FindForm() is not { } form)
      return false;

    if (form.ConsumeCancelledClick(this))
      return true;

    return (this.ValidatesBeforeClick || this.IsNativeWidget) && !this.Focused && this.CausesValidation && !form.ValidateActiveControlFor(this);
  }

  /// <summary>
  /// A click the user made with the pointer, on the painted face or the platform widget: dropped when
  /// validation refused this control the focus the press tried to give it, as Windows Forms
  /// does — pressing OK, ticking a check box or picking a radio button next to an invalid field keeps the
  /// field focused and changes nothing.
  /// </summary>
  private protected void OnUserClick() {
    if (!this.SuppressesUserClick())
      this.OnClick(EventArgs.Empty);
  }
}
