using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Base class for the native common dialogs (<see cref="OpenFileDialog"/>, <see cref="ColorDialog"/> …).
/// A dialog object is a thin option holder: <see cref="ShowDialog"/> hands the options to the running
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

  /// <summary>Any object the application wants to keep with the dialog; the toolkit never reads it.</summary>
  public object? Tag { get; set; }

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
      => this.RunDialog(this.Backend);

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
