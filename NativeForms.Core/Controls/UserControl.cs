using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The base of a reusable piece of UI that is designed like a form: a <see cref="Panel"/> with its own
/// <c>InitializeComponent</c> in a <c>.Designer.cs</c>, placed on forms like any control. Derive from it,
/// design it in the NativeForms Designer, and other forms show it with its own design. It is not in the
/// toolbox itself; the project's user controls are.
/// </summary>
/// <example>
/// <code>
/// public partial class AddressBox : UserControl {
///   public AddressBox() => this.InitializeComponent();
///
///   public string? Caption { get; set; }
/// }
/// </code>
/// </example>
[DesignerBrowsable(false)]
public partial class UserControl : Panel, IContainerControl {
  /// <summary>The Windows Forms default of 150×150 — what a user control whose designer sets no size shows at.</summary>
  protected override Size DefaultSize => new(150, 150);

  /// <summary>
  /// As in Windows Forms, a user control with nothing inside that takes the focus takes it itself, by Tab and by a
  /// click: one that paints itself and handles the keys. Otherwise the focus goes to the controls inside.
  /// </summary>
  protected override bool Focusable => !HoldsFocusable(this);

  /// <summary>A mnemonic inside is found before the same letter outside.</summary>
  protected override bool ProcessDialogChar(char charCode) => this.ActivateOwnMnemonic(charCode) || base.ProcessDialogChar(charCode);

  private static bool HoldsFocusable(Control container) {
    var children = container.Controls;
    for (var i = 0; i < children.Count; ++i)
      if (children[i].TakesFocus || HoldsFocusable(children[i]))
        return true;

    return false;
  }

  /// <inheritdoc/>
  protected override void OnControlAdded(ControlEventArgs e) {
    (this.Peer as ICanvasPeer)?.SetFocusable(this.Focusable);
    base.OnControlAdded(e);
  }

  /// <inheritdoc/>
  protected override void OnControlRemoved(ControlEventArgs e) {
    (this.Peer as ICanvasPeer)?.SetFocusable(this.Focusable);
    base.OnControlRemoved(e);
  }

  private static readonly object _loadEvent = new();

  /// <summary>
  /// Raised once, when the user control first gets its native handle: after its own controls got theirs,
  /// so a handler can focus or measure them. As in Windows Forms, a later re-creation (removed from a form
  /// and added again) does not raise it again.
  /// </summary>
  public event EventHandler? Load {
    add => this.AddHandler(_loadEvent, value);
    remove => this.RemoveHandler(_loadEvent, value);
  }

  /// <summary>Raises <see cref="Load"/>.</summary>
  protected virtual void OnLoad(EventArgs e) => this.RaiseEvent(_loadEvent, e);

  /// <inheritdoc/>
  /// <remarks>Raises <see cref="Load"/> after the base, as Windows Forms' user control does.</remarks>
  protected override void OnCreateControl() {
    base.OnCreateControl();
    this.OnLoad(EventArgs.Empty);
  }

  /// <summary>
  /// The size of the area its controls are laid out in, which a <c>.Designer.cs</c> sets as for a form.
  /// The same as <see cref="Control.Size"/>, as for a <see cref="Form"/>.
  /// </summary>
  [DesignerBrowsable(true)]
  public override Size ClientSize {
    get => this.Size;
    set => base.ClientSize = value;
  }

  /// <inheritdoc/>
  protected override Size SizeFromClientSize(Size clientSize) => clientSize;

  private static readonly object _autoValidateChangedEvent = new();

  /// <summary>
  /// Whether moving the focus between this user control's own controls validates them, and whether a
  /// cancelled <see cref="Control.Validating"/> keeps the focus — as <see cref="Form.AutoValidate"/>, for
  /// the controls inside this one. <see cref="NativeForms.AutoValidate.Inherit"/>, the initial setting,
  /// reads back as the setting of the form or user control around it.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="NativeForms.AutoValidate"/>.</exception>
  public AutoValidate AutoValidate {
    get => field != AutoValidate.Inherit ? field : AutoValidateFor(this);
    set {
      if (value is < AutoValidate.Inherit or > AutoValidate.EnableAllowFocusChange)
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (field == value)
        return;

      field = value;
      this.OnAutoValidateChanged(EventArgs.Empty);
    }
  } = AutoValidate.Inherit;

  /// <summary>Raised after <see cref="AutoValidate"/> was assigned a different value.</summary>
  public event EventHandler? AutoValidateChanged {
    add => this.AddHandler(_autoValidateChangedEvent, value);
    remove => this.RemoveHandler(_autoValidateChangedEvent, value);
  }

  /// <summary>Raises <see cref="AutoValidateChanged"/>.</summary>
  protected virtual void OnAutoValidateChanged(EventArgs e) => this.RaiseEvent(_autoValidateChangedEvent, e);

  /// <summary>Validates this user control's controls that can take the focus, in tab order; see <see cref="Form.ValidateChildren()"/>.</summary>
  public bool ValidateChildren() => this.ValidateChildren(ValidationConstraints.Selectable);

  /// <summary>Validates this user control's controls in tab order; see <see cref="Form.ValidateChildren(ValidationConstraints)"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The flags are not <see cref="ValidationConstraints"/>.</exception>
  public bool ValidateChildren(ValidationConstraints validationConstraints) {
    if ((int)validationConstraints is < 0 or > 0x1F)
      throw new ArgumentOutOfRangeException(nameof(validationConstraints), validationConstraints, null);

    return !this.PerformContainerValidation(validationConstraints);
  }

  /// <summary>
  /// Validates the focused control inside this user control and its containers up to this one; see
  /// <see cref="Form.Validate()"/>. <see langword="true"/> when the focus is elsewhere.
  /// </summary>
  public bool Validate() => this.Validate(checkAutoValidate: false);

  /// <summary>As <see cref="Validate()"/>; see <see cref="Form.Validate(bool)"/>.</summary>
  public bool Validate(bool checkAutoValidate) => this.FindForm() is not { } form || form.ValidateWithin(this, checkAutoValidate, out _);

  /// <summary>
  /// The control inside this user control that has the focus, or had it last, as Windows Forms'
  /// <c>ContainerControl.ActiveControl</c>; <see langword="null"/> before the focus ever entered it. Assigning
  /// moves the focus there while the focus is inside this user control (to the user control itself for
  /// <see langword="null"/>, when it can take the focus); otherwise it is remembered, and focusing the user control
  /// (<see cref="Control.Focus"/>) focuses it.
  /// </summary>
  /// <exception cref="ArgumentException">The control is not inside this user control.</exception>
  [DesignerBrowsable(false)]
  public Control? ActiveControl {
    get => ContainerActivation.Get(this);
    set => ContainerActivation.Set(this, value);
  }

  /// <inheritdoc/>
  bool IContainerControl.ActivateControl(Control active) {
    this.ActiveControl = active;
    return ReferenceEquals(this.ActiveControl, active);
  }

  /// <summary>Focusing the user control focuses its remembered <see cref="ActiveControl"/>, as Windows Forms' container does.</summary>
  private protected override Control FocusTarget => ContainerActivation.Get(this) is { CanFocus: true } active ? active : this;

  /// <summary>
  /// Moves the focus to the next (or previous) control inside this user control in tab order, from its
  /// <see cref="ActiveControl"/>, as Windows Forms' <c>ContainerControl.ProcessTabKey</c>; <see langword="false"/> at the
  /// last (first) one, so the form's Tab walk goes on past it. Tab and Shift+Tab inside the user control ask it first;
  /// an override that returns <see langword="true"/> keeps the key.
  /// </summary>
  protected virtual bool ProcessTabKey(bool forward) => this.SelectNextControl(this.ActiveControl, forward, tabStopOnly: true, nested: true, wrap: false);

  /// <summary>
  /// Called whenever the focus moved to a control inside this user control, as Windows Forms'
  /// <c>ContainerControl.UpdateDefaultButton</c>; the base does nothing. The <see cref="Form"/> shows its default
  /// button from its own override.
  /// </summary>
  protected virtual void UpdateDefaultButton() { }

  /// <summary>
  /// The factor its controls were scaled by for the display, as Windows Forms' <c>ContainerControl.AutoScaleFactor</c>:
  /// NativeForms scales a whole form at once, so this is the <see cref="Form.AutoScaleFactor"/> of the form it is on
  /// (1×1 off a form, and once the form has scaled).
  /// </summary>
  protected SizeF AutoScaleFactor => this.FindForm()?.AutoScaleFactor ?? new(1f, 1f);

  /// <summary>The <see cref="Form.CurrentAutoScaleDimensions"/> of the form it is on, which scales it; empty off a form.</summary>
  [DesignerBrowsable(false)]
  public SizeF CurrentAutoScaleDimensions => this.FindForm()?.CurrentAutoScaleDimensions ?? SizeF.Empty;

  internal bool TabKey(bool forward) => this.ProcessTabKey(forward);

  internal void ActiveControlChanged() => this.UpdateDefaultButton();
}
