using System.Drawing;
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
public class UserControl : Panel {
  /// <summary>The Windows Forms default of 150×150 — what a user control whose designer sets no size shows at.</summary>
  protected override Size DefaultSize => new(150, 150);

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
    set => this.Size = value;
  }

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
}
