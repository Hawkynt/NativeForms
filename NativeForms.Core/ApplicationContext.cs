namespace Hawkynt.NativeForms;

/// <summary>
/// What a message loop runs for, as in Windows Forms: <see cref="Application.Run(ApplicationContext)"/> runs until
/// the context raises <see cref="ThreadExit"/>. Closing <see cref="MainForm"/> calls <see cref="OnMainFormClosed"/>,
/// which by default ends the loop; a derived context overrides it to live on (a tray application, one that ends
/// with its last form). <see cref="Application.Run(Form)"/> runs a context around its form.
/// </summary>
public partial class ApplicationContext : IDisposable {
  private Form? _mainForm;

  /// <summary>A context without a main form: the loop runs until <see cref="ExitThread"/> or <see cref="Application.Exit()"/>.</summary>
  public ApplicationContext() : this(null) { }

  /// <summary>A context whose loop ends when <paramref name="mainForm"/> closes.</summary>
  public ApplicationContext(Form? mainForm) => this.MainForm = mainForm;

  /// <summary>
  /// The form whose closing calls <see cref="OnMainFormClosed"/>; <see cref="Application.Run(ApplicationContext)"/>
  /// shows it. Assigning another form moves that role to it; the form it had is no longer watched.
  /// </summary>
  public Form? MainForm {
    get => _mainForm;
    set {
      if (_mainForm is { } previous)
        previous.HandleDestroyed -= this.OnMainFormDestroy;
      _mainForm = value;
      if (value is not null)
        value.HandleDestroyed += this.OnMainFormDestroy;
    }
  }

  /// <summary>Data the application associates with the context.</summary>
  public object? Tag { get; set; }

  /// <summary>Raised when the context's loop is to end: by <see cref="ExitThread"/>, or the main form closing.</summary>
  public event EventHandler? ThreadExit;

  /// <summary>Disposes the context and its <see cref="MainForm"/>.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Disposes <see cref="MainForm"/> when <paramref name="disposing"/>, and forgets it.</summary>
  protected virtual void Dispose(bool disposing) {
    if (!disposing || _mainForm is not { } form)
      return;

    form.HandleDestroyed -= this.OnMainFormDestroy;
    _mainForm = null;
    if (!form.IsDisposed)
      form.Dispose();
  }

  /// <summary>Ends the context's loop: calls <see cref="ExitThreadCore"/>.</summary>
  public void ExitThread() => this.ExitThreadCore();

  /// <summary>Raises <see cref="ThreadExit"/>.</summary>
  protected virtual void ExitThreadCore() => this.ThreadExit?.Invoke(this, EventArgs.Empty);

  /// <summary>Called when <see cref="MainForm"/> closed; ends the loop unless a derived context does otherwise.</summary>
  protected virtual void OnMainFormClosed(object? sender, EventArgs e) => this.ExitThreadCore();

  private void OnMainFormDestroy(object? sender, EventArgs e) {
    var form = (Form)sender!;
    form.HandleDestroyed -= this.OnMainFormDestroy;

    // A main form that cleared QuitsOnClose keeps the loop running after it closed (NativeForms before
    // ApplicationContext); Windows Forms has no such switch, so it is true unless the application changed it.
    if (form.QuitsOnClose)
      this.OnMainFormClosed(sender, e);
  }
}
