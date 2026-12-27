using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Base class for the native common dialogs (<see cref="OpenFileDialog"/>, <see cref="ColorDialog"/> …).
/// A dialog object is a thin option holder: <see cref="ShowDialog()"/> hands the options to the running
/// backend, which presents the platform's own dialog application-modal and blocks until it closes.
/// </summary>
/// <remarks>
/// A dialog is a <see cref="Component"/>, so a form's designer file can create and configure it in the
/// component tray, and a container disposes it with the form. It holds no native resource between
/// shows.
/// </remarks>
public abstract class CommonDialog : Component {
  private readonly IPlatformBackend? _backend;

  /// <summary>Creates a dialog bound to whatever backend the application runs on.</summary>
  protected CommonDialog() { }

  /// <summary>Creates a dialog against an explicit backend. Intended for tests.</summary>
  private protected CommonDialog(IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(backend);
    _backend = backend;
  }

  /// <summary>
  /// Raised when the user presses the dialog's Help button — shown when the dialog's <c>ShowHelp</c>
  /// is set and the platform's dialog can carry one (see <c>docs/backends.md</c>).
  /// </summary>
  public event EventHandler? HelpRequest;

  /// <summary>
  /// Shows the native dialog and blocks until it closes. Returns <see cref="DialogResult.OK"/> when
  /// the user confirmed (the dialog's properties then carry the choice) or
  /// <see cref="DialogResult.Cancel"/> when they backed out.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public DialogResult ShowDialog()
      => this.RunModal();

  /// <summary>
  /// Shows the native dialog owned by <paramref name="owner"/> and blocks until it closes, as Windows Forms does: a
  /// control stands for its top-level form, another <see cref="IWin32Window"/> for the open form with its handle. The
  /// file and folder dialogs open over the owner's window (Win32, GTK); the other dialogs, and Cocoa, show as without one.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public DialogResult ShowDialog(IWin32Window? owner) {
    var previous = this.OwnerWindow;
    this.OwnerWindow = owner.OwnerForm()?.WindowPeer;
    try {
      return this.RunModal();
    } finally {
      this.OwnerWindow = previous;
    }
  }

  /// <summary>Runs the dialog, counted as a modal loop of the thread (<see cref="Application.EnterThreadModal"/>).</summary>
  private DialogResult RunModal() {
    var backend = this.Backend;
    Application.BeginModal();
    try {
      return this.RunDialog(backend);
    } finally {
      Application.EndModal();
    }
  }

  /// <summary>The window of the owner <see cref="ShowDialog(IWin32Window?)"/> was given, while it runs.</summary>
  private protected IWindowPeer? OwnerWindow { get; private set; }

  /// <summary>Raises <see cref="HelpRequest"/>.</summary>
  protected virtual void OnHelpRequest(EventArgs e) => this.HelpRequest?.Invoke(this, e);

  /// <summary>The backend the dialog shows on.</summary>
  private protected IPlatformBackend Backend
      => _backend ?? Application.Current ?? throw new InvalidOperationException(
          $"{this.GetType().Name}.ShowDialog needs a running backend — call it from inside Application.Run.");

  /// <summary>The callback a backend calls when its Help button is pressed.</summary>
  private protected Action RaiseHelpRequest => () => this.OnHelpRequest(EventArgs.Empty);

  /// <summary>Presents the dialog on the given backend and translates its outcome.</summary>
  private protected abstract DialogResult RunDialog(IPlatformBackend backend);
}
