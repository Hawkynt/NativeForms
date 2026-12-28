namespace Hawkynt.NativeForms;

// Focus-change validation (#437), after Windows Forms' ContainerControl. The form tracks every focus
// change of its window (the peers report them, whatever the backend), so it runs validation for the
// whole tree; a UserControl contributes only its AutoValidate. The model:
//
// - The control the focus leaves becomes the "unvalidated" control, unless one is already pending —
//   so a field left for a Cancel button (CausesValidation off) is still validated when the focus then
//   moves on to a control that causes validation.
// - When the focus arrives on a control whose CausesValidation is set, the unvalidated control and
//   its ancestors are validated, up to the ancestor it shares with the arriving control.
// - A cancel under EnablePreventFocusChange puts the focus back; the arriving control announces
//   neither the arrival nor the loss that follows, and a click the press was part of is dropped.
public partial class Form {
  private AutoValidate _autoValidate = AutoValidate.Inherit;

  /// <summary>The control the focus left that still has to be validated, or <see langword="null"/>.</summary>
  private Control? _unvalidatedControl;

  /// <summary>A validation pass is running; focus changes it causes are not validated again.</summary>
  private bool _validating;

  /// <summary>The control whose focus arrival validation refused; its loss is the toolkit's, not news.</summary>
  private Control? _vetoedFocus;

  /// <summary>The control the user was pressing when validation kept the focus away from it.</summary>
  private Control? _cancelledClick;

  private static readonly object _autoValidateChangedEvent = new();

  /// <summary>
  /// Whether moving the focus between the form's controls validates them, and whether a cancelled
  /// <see cref="Control.Validating"/> keeps the focus. Defaults to
  /// <see cref="NativeForms.AutoValidate.EnablePreventFocusChange"/>, as in Windows Forms;
  /// <see cref="NativeForms.AutoValidate.Inherit"/> reads back as that default, since a form has no
  /// container to inherit from. <see cref="UserControl.AutoValidate"/> overrides it for the user control's
  /// own controls.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="NativeForms.AutoValidate"/>.</exception>
  public AutoValidate AutoValidate {
    get => _autoValidate != AutoValidate.Inherit ? _autoValidate : AutoValidateFor(this);
    set {
      if (value is < AutoValidate.Inherit or > AutoValidate.EnableAllowFocusChange)
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (_autoValidate == value)
        return;

      _autoValidate = value;
      this.OnAutoValidateChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="AutoValidate"/> was assigned a different value.</summary>
  public event EventHandler? AutoValidateChanged {
    add => this.AddHandler(_autoValidateChangedEvent, value);
    remove => this.RemoveHandler(_autoValidateChangedEvent, value);
  }

  /// <summary>Raises <see cref="AutoValidateChanged"/>.</summary>
  protected virtual void OnAutoValidateChanged(EventArgs e) => this.RaiseEvent(_autoValidateChangedEvent, e);

  /// <summary>
  /// Validates every control on the form that can take the focus, in tab order, whatever
  /// <see cref="AutoValidate"/> says; the same as <see cref="ValidateChildren(ValidationConstraints)"/>
  /// with <see cref="ValidationConstraints.Selectable"/>. Returns whether all of them are valid.
  /// </summary>
  public bool ValidateChildren() => this.ValidateChildren(ValidationConstraints.Selectable);

  /// <summary>
  /// Validates the form's controls in tab order — each container's controls before the container —
  /// skipping those <paramref name="validationConstraints"/> excludes, whatever <see cref="AutoValidate"/>
  /// says. Every control is validated even after one fails, so each can flag its own error (an
  /// <see cref="ErrorProvider"/>); the focus does not move. Returns whether all of them are valid.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The flags are not <see cref="ValidationConstraints"/>.</exception>
  public bool ValidateChildren(ValidationConstraints validationConstraints) {
    if ((int)validationConstraints is < 0 or > 0x1F)
      throw new ArgumentOutOfRangeException(nameof(validationConstraints), validationConstraints, null);

    return !this.PerformContainerValidation(validationConstraints);
  }

  /// <summary>
  /// Validates the control that has the focus — or the one it left that still waits for validation —
  /// and its containers, whatever <see cref="AutoValidate"/> says. Returns whether it is valid; when it is
  /// not and its container prevents focus changes, the focus goes back to it.
  /// </summary>
  public bool Validate() => this.Validate(checkAutoValidate: false);

  /// <summary>
  /// As <see cref="Validate()"/>, but with <paramref name="checkAutoValidate"/> set it validates nothing
  /// (and returns <see langword="true"/>) when the control's container has
  /// <see cref="NativeForms.AutoValidate.Disable"/> — the check closing the form runs.
  /// </summary>
  public bool Validate(bool checkAutoValidate) => this.ValidateWithin(this, checkAutoValidate, out _);

  /// <summary>
  /// The validation <see cref="Validate(bool)"/> runs, for the focused control inside
  /// <paramref name="container"/> (this form or one of its user controls): the pending or focused
  /// control and its ancestors up to, not including, the container. <paramref name="allowsFocusChange"/>
  /// tells whether that control's container lets the focus go despite a failure.
  /// </summary>
  internal bool ValidateWithin(Control container, bool checkAutoValidate, out bool allowsFocusChange) {
    allowsFocusChange = false;
    var active = _activeControl is { } focused && container.IsAncestorOf(focused) ? focused : null;
    var pending = _unvalidatedControl is { } waiting && container.IsAncestorOf(waiting) ? waiting : null;
    var target = pending ?? active;
    if (target is null)
      return true;

    var containerMode = ReferenceEquals(container, this) ? this.AutoValidate : AutoValidateOf(container);
    if (containerMode != AutoValidate.EnablePreventFocusChange && active is not { CausesValidation: true })
      return true;

    var mode = AutoValidateFor(target);
    if (checkAutoValidate && mode == AutoValidate.Disable)
      return true;

    allowsFocusChange = mode == AutoValidate.EnableAllowFocusChange;
    _unvalidatedControl = target;
    return this.ValidateThroughAncestor(container, preventFocusChange: mode == AutoValidate.EnablePreventFocusChange, entering: null, out _);
  }

  /// <summary>
  /// The check a <see cref="Button"/> runs before it clicks (<see cref="Control.PerformClick"/>, or a click
  /// that did not take the focus): validates the active control unless the button does not cause
  /// validation, and says whether the click may go ahead — the control is valid, or its container lets
  /// the focus go anyway.
  /// </summary>
  internal bool ValidateActiveControlFor(Control clicked) {
    if (!clicked.CausesValidation || _activeControl is null || ReferenceEquals(_activeControl, clicked))
      return true;

    var valid = this.ValidateWithin(this, checkAutoValidate: true, out var allowsFocusChange);
    return valid || allowsFocusChange;
  }

  /// <summary>The own <see cref="AutoValidate"/> of a form or user control, its parent's when inherited.</summary>
  private static AutoValidate AutoValidateOf(Control container) => container switch {
    UserControl user => user.AutoValidate,
    Form form => form.AutoValidate,
    _ => AutoValidateFor(container),
  };

  /// <summary>
  /// Runs focus-change validation for the focus moving from <paramref name="previous"/> to
  /// <paramref name="gained"/>. Returns <see langword="false"/> when it cancelled and put the focus back,
  /// so the arrival must not be adopted.
  /// </summary>
  private bool ValidateOnFocusChange(Control? previous, Control gained) {
    if (_validating)
      return true; // the focus moving back from a cancelled validation

    // The focus going back to where it was keeps the record of a refused press: on a platform that
    // reports the move back later, that report may come before the release the click is made of.
    _vetoedFocus = null;
    if (!ReferenceEquals(previous, gained))
      _cancelledClick = null;

    // Pick the control to validate: the one the focus left, unless one is still waiting.
    if (_unvalidatedControl is { } stale && !ReferenceEquals(stale.FindForm(), this))
      _unvalidatedControl = null;
    if (_unvalidatedControl is null && previous is not null && AutoValidateFor(previous) != AutoValidate.Disable)
      _unvalidatedControl = previous;

    if (_unvalidatedControl is not { } unvalidated || !gained.CausesValidation)
      return true;

    var mode = AutoValidateFor(unvalidated);
    if (mode == AutoValidate.Disable)
      return true;

    // Validate up to the ancestor both share: moving within a group box validates the field, not the box.
    var common = (Control?)gained;
    while (common is not null && !ReferenceEquals(common, unvalidated) && !common.IsAncestorOf(unvalidated))
      common = common.Parent;

    this.ValidateThroughAncestor(common ?? this, mode == AutoValidate.EnablePreventFocusChange, gained, out var keptFocus);
    return !keptFocus;
  }

  /// <summary>
  /// Validates the unvalidated control and its ancestors up to, not including,
  /// <paramref name="ancestor"/>, stopping at the first that cancels. A cancel with
  /// <paramref name="preventFocusChange"/> puts the focus back on the unvalidated control and refuses the
  /// arrival of <paramref name="entering"/>, which also drops the click being made on it;
  /// <paramref name="keptFocus"/> then tells the arrival must not be adopted. Returns whether everything
  /// validated.
  /// </summary>
  private bool ValidateThroughAncestor(Control ancestor, bool preventFocusChange, Control? entering, out bool keptFocus) {
    keptFocus = false;
    if (_validating || _unvalidatedControl is not { } unvalidated)
      return !_validating;

    if (!ReferenceEquals(ancestor, unvalidated) && !ancestor.IsAncestorOf(unvalidated)) {
      _unvalidatedControl = null;
      return true;
    }

    _validating = true;
    var cancelled = false;
    try {
      for (var current = unvalidated; current is not null && !ReferenceEquals(current, ancestor); current = current.Parent)
        if (current.PerformControlValidation()) {
          cancelled = true;
          break;
        }

      // A control that can no longer hold the focus (hidden, disabled) has nothing to keep it on.
      if (cancelled && preventFocusChange && unvalidated.CanFocus) {
        if (entering is not null) {
          keptFocus = true;
          _vetoedFocus = entering;
          _cancelledClick = entering;
        }

        if (!unvalidated.Focused)
          unvalidated.Focus();
      }
    } finally {
      _unvalidatedControl = null;
      _validating = false;
    }

    return !cancelled;
  }

  /// <summary>
  /// Whether <paramref name="control"/> is the one whose focus arrival validation refused, clearing the
  /// record: the loss its peer reports next belongs to the focus going back, not to the user.
  /// </summary>
  internal bool TakeVetoedFocus(Control control) {
    if (!ReferenceEquals(_vetoedFocus, control))
      return false;

    _vetoedFocus = null;
    return true;
  }

  /// <summary>Whether validation refused the focus to the press now held on <paramref name="control"/>.</summary>
  internal bool RefusedPressOn(Control control) => ReferenceEquals(_cancelledClick, control);

  /// <summary>
  /// Whether a click the user is completing on <paramref name="control"/> started with a press that
  /// validation refused the focus to; the record is cleared, so only that one click is dropped.
  /// </summary>
  internal bool ConsumeCancelledClick(Control control) {
    if (!ReferenceEquals(_cancelledClick, control))
      return false;

    _cancelledClick = null;
    return true;
  }

  /// <summary>Forgets the validation state of a window that closed.</summary>
  private void ResetValidationState() {
    _unvalidatedControl = null;
    _vetoedFocus = null;
    _cancelledClick = null;
    _validating = false;
  }
}
