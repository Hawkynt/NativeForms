namespace Hawkynt.NativeForms;

/// <summary>
/// Whether, and how, a container validates its controls when the focus moves between them — the
/// Windows Forms <c>AutoValidate</c>. Set on a <see cref="Form"/> or a <see cref="UserControl"/>; it governs
/// the controls whose nearest such container it is.
/// </summary>
public enum AutoValidate {
  /// <summary>Focus changes never validate; <see cref="Form.ValidateChildren()"/> and <see cref="Form.Validate()"/> still do.</summary>
  Disable = 0,

  /// <summary>Focus changes validate, and a cancelled <see cref="Control.Validating"/> keeps the focus where it was.</summary>
  EnablePreventFocusChange = 1,

  /// <summary>Focus changes validate, but the focus moves on even when <see cref="Control.Validating"/> cancels.</summary>
  EnableAllowFocusChange = 2,

  /// <summary>Takes the setting of the enclosing container; a form with nothing around it prevents the focus change.</summary>
  Inherit = -1,
}
