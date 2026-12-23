namespace Hawkynt.NativeForms;

public partial class Form : IDisposable {
  /// <summary>
  /// Brings the form's window to the front and gives it the keyboard focus. A no-op before the form is shown. Where
  /// the platform does not let a background application take the focus, the window asks for attention instead.
  /// </summary>
  public void Activate() => _window?.Activate();

  /// <summary>
  /// Destroys the form's window if it is still open, without the <see cref="FormClosing"/> veto, as WinForms'
  /// <c>Form.Dispose</c>; the managed state stays, so the form could be shown again. A dialog shown with
  /// <see cref="ShowDialog(Form?)"/> has already given its window up when the call returns, so
  /// <c>using (var dialog = new MyDialog()) dialog.ShowDialog(this);</c> costs nothing extra.
  /// </summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Releases the window when <paramref name="disposing"/>; a derived form releases its own resources too.</summary>
  protected virtual void Dispose(bool disposing) {
    if (disposing && !_modal && _window is not null)
      this.DisposePeerTree();
  }
}
