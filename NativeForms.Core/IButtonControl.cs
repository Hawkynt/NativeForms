namespace Hawkynt.NativeForms;

/// <summary>
/// A control that can be a form's <see cref="Form.AcceptButton"/> or <see cref="Form.CancelButton"/>, as Windows Forms'
/// <c>System.Windows.Forms.IButtonControl</c>: <see cref="Button"/>, or a project's own control. Enter and Escape click it
/// through <see cref="PerformClick"/>, and the form tells it through <see cref="NotifyDefault"/> when it becomes or stops
/// being the button Enter works.
/// </summary>
public interface IButtonControl {
  /// <summary>The verdict a click reports to the form; anything but <see cref="DialogResult.None"/> closes a modal form.</summary>
  DialogResult DialogResult { get; set; }

  /// <summary>Tells the control whether it is the form's default button now, so it can show it.</summary>
  /// <param name="value"><see langword="true"/> while it is the default button.</param>
  void NotifyDefault(bool value);

  /// <summary>Clicks the control.</summary>
  void PerformClick();
}
