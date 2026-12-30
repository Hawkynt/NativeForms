using System.Runtime.ExceptionServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The <see cref="SynchronizationContext"/> <see cref="Application.Run(Form)"/> installs on the UI
/// thread for the duration of the message loop: <see cref="Post"/> queues onto the loop through the
/// backend (like <see cref="Control.BeginInvoke"/>), <see cref="Send"/> runs inline on the loop
/// thread and blocks — propagating exceptions — from any other (like <see cref="Control.Invoke"/>).
/// This is what makes <c>await</c> continuations inside event handlers resume on the UI thread.
/// </summary>
/// <remarks>
/// WinForms' <c>WindowsFormsSynchronizationContext</c> imports as this type: <see cref="AutoInstall"/>,
/// <see cref="Uninstall"/>, the public constructor and <see cref="Dispose"/> behave as there.
/// </remarks>
public sealed partial class NativeFormsSynchronizationContext : SynchronizationContext, IDisposable {
  // Thread statics start false on every thread, so the flag is kept inverted, as WinForms keeps it.
  [ThreadStatic]
  private static bool t_doNotAutoInstall;

  [ThreadStatic]
  private static SynchronizationContext? t_previous;

  [ThreadStatic]
  private static bool t_installed;

  private readonly IPlatformBackend? _backend;

  /// <summary>Creates a context that marshals onto <paramref name="backend"/>'s message loop.</summary>
  internal NativeFormsSynchronizationContext(IPlatformBackend backend) => _backend = backend;

  /// <summary>
  /// Creates a context that marshals onto the running message loop (<see cref="Application.Current"/>), else onto
  /// the backend <see cref="BackendRegistry"/> picks.
  /// </summary>
  public NativeFormsSynchronizationContext() => _backend = Application.Current ?? BackendRegistry.TryResolve();

  /// <summary>
  /// Whether <see cref="Application.Run(Form)"/> installs a context on the calling thread for its loop; on until
  /// <see cref="Uninstall"/> or an assignment turns it off. Per thread, as in WinForms.
  /// </summary>
  public static bool AutoInstall {
    get => !t_doNotAutoInstall;
    set => t_doNotAutoInstall = !value;
  }

  /// <summary>
  /// Puts back the context the thread had before <see cref="Application.Run(Form)"/> installed this one, and turns
  /// <see cref="AutoInstall"/> off.
  /// </summary>
  public static void Uninstall() {
    if (AutoInstall && t_installed && Current is NativeFormsSynchronizationContext) {
      SetSynchronizationContext(t_previous);
      t_installed = false;
      t_previous = null;
    }

    AutoInstall = false;
  }

  /// <summary>Installs a context for <paramref name="backend"/>'s loop on the calling thread, unless <see cref="AutoInstall"/> is off.</summary>
  internal static void InstallIfNeeded(IPlatformBackend backend) {
    if (!AutoInstall)
      return;

    t_previous = Current;
    t_installed = true;
    SetSynchronizationContext(new NativeFormsSynchronizationContext(backend));
  }

  /// <summary>Forgets the installation when the loop ends (the loop puts the thread's context back itself).</summary>
  internal static void ForgetInstallation() {
    t_installed = false;
    t_previous = null;
  }

  /// <summary>Releases nothing: the context owns no window to marshal through, unlike WinForms' parking control.</summary>
  public void Dispose() { }

  /// <summary>The loop this context marshals onto.</summary>
  private IPlatformBackend Backend
    => _backend ?? Application.Current ?? throw new InvalidOperationException("No message loop to marshal onto: no backend is registered or running.");

  /// <inheritdoc/>
  public override void Post(SendOrPostCallback d, object? state) {
    ArgumentNullException.ThrowIfNull(d);
    this.Backend.Post(() => {
      try {
        d(state);
      } catch (Exception exception) when (Application.CatchesThreadExceptions) {
        Application.OnThreadException(exception);
      }
    });
  }

  /// <inheritdoc/>
  public override void Send(SendOrPostCallback d, object? state) {
    ArgumentNullException.ThrowIfNull(d);
    if (!Application.InvokeRequired) {
      d(state);
      return;
    }

    SendBlocking(this.Backend, () => d(state));
  }

  /// <inheritdoc/>
  public override SynchronizationContext CreateCopy() => new NativeFormsSynchronizationContext(this.Backend);

  /// <summary>
  /// Queues <paramref name="action"/> onto the loop and blocks the calling thread until it ran,
  /// rethrowing (with its original stack) anything it threw — the shared marshalling core behind
  /// <see cref="Send"/> and <see cref="Control.Invoke"/>.
  /// </summary>
  internal static void SendBlocking(IPlatformBackend backend, Action action) {
    using var completed = new ManualResetEventSlim();
    ExceptionDispatchInfo? failure = null;
    backend.Post(() => {
      try {
        action();
      } catch (Exception exception) {
        failure = ExceptionDispatchInfo.Capture(exception);
      } finally {
        completed.Set();
      }
    });

    completed.Wait();
    failure?.Throw();
  }
}
