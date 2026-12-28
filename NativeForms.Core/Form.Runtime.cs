namespace Hawkynt.NativeForms;

public partial class Form {
  /// <summary>
  /// Brings the form's window to the front and gives it the keyboard focus. A no-op before the form is shown. Where
  /// the platform does not let a background application take the focus, the window asks for attention instead.
  /// </summary>
  public void Activate() => _window?.Activate();

  /// <summary>
  /// Destroys the form's window if it is still open, without the <see cref="FormClosing"/> veto, and disposes its
  /// controls, as WinForms' <c>Form.Dispose</c>. A dialog shown with <see cref="ShowDialog(IWin32Window?)"/> has already
  /// given its window up when the call returns, so <c>using (var dialog = new MyDialog()) dialog.ShowDialog(this);</c>
  /// costs nothing extra; disposing a dialog while it still runs modally does nothing.
  /// </summary>
  protected override void Dispose(bool disposing) {
    if (_modal != ModalPhase.Running)
      base.Dispose(disposing);
  }
}
