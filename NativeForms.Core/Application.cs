using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Entry point for a NativeForms UI. Selects a backend, realizes the main form's control tree into
/// native widgets, and pumps the platform message loop — the moral equivalent of
/// <c>System.Windows.Forms.Application</c>.
/// </summary>
public static class Application {
  /// <summary>
  /// Whether controls that have a faithful platform counterpart realize onto a **real native widget**
  /// instead of the owner-drawn surface, when their configured properties stay inside what that widget
  /// supports (PRD §12). Defaults to <see langword="true"/>.
  /// </summary>
  /// <remarks>
  /// Set it to <see langword="false"/> before <see cref="Run(Form)"/> for pixel-identical rendering on
  /// every platform, which is what a screenshot-comparing test suite wants. A backend that does not
  /// implement a given widget declines regardless, so this is a preference and never a guarantee; an
  /// individual control can override it (see <see cref="Control.UseNativeWidget"/>).
  /// </remarks>
  public static bool PreferNativeWidgets { get; set; } = true;

  /// <summary>
  /// The application's own theme, or <see langword="null"/> (the default) to paint with the backend's
  /// native one. Owner-drawn controls read it in place of <see cref="IPlatformBackend.Theme"/>, so an
  /// application can supply, for example, dark chrome on a light desktop without wrapping the backend.
  /// </summary>
  /// <remarks>
  /// Every assignment raises <see cref="ThemeChanged"/>, and realized controls adopt the value and
  /// repaint exactly as they do after a desktop theme change. Assigning the same instance again is
  /// how an application announces that the theme it serves has new values. While set, a desktop theme
  /// change still repaints, but keeps the application's theme. See <c>docs/application.md</c>.
  /// </remarks>
  public static ITheme? Theme {
    get => field;
    set {
      field = value;
      ++ThemeVersion;
      ThemeChanged?.Invoke(null, EventArgs.Empty);
    }
  }

  /// <summary>Counts assignments to <see cref="Theme"/>, so a cache built from theme colours can tell
  /// that the same instance announced new values.</summary>
  internal static int ThemeVersion { get; private set; }

  /// <summary>Raised after every assignment to <see cref="Theme"/>; realized controls listen to it to
  /// adopt the new value.</summary>
  public static event EventHandler? ThemeChanged;

  /// <summary>The theme controls realized on <paramref name="backend"/> paint with: the application's,
  /// else the backend's own.</summary>
  internal static ITheme ThemeFor(IPlatformBackend backend) => Theme ?? backend.Theme;

  /// <summary>The managed id of the thread pumping the loop, or -1 outside <see cref="Run(Form)"/>.</summary>
  private static int _loopThreadId = -1;

  /// <summary>
  /// The backend the message loop is currently running on, or <see langword="null"/> outside
  /// <see cref="Run(Form)"/>. Components that need a backend after startup — <see cref="Timer"/>,
  /// for example — resolve it here instead of dragging one through every constructor.
  /// </summary>
  internal static IPlatformBackend? Current { get; private set; }

  /// <summary>
  /// Whether a message loop is running and the caller is not on its thread — the condition under
  /// which UI state must be reached through <see cref="Control.Invoke"/> instead of directly.
  /// </summary>
  internal static bool InvokeRequired {
    get {
      var loopThreadId = _loopThreadId;
      return loopThreadId != -1 && loopThreadId != Environment.CurrentManagedThreadId;
    }
  }

  /// <summary>
  /// Shows <paramref name="mainForm"/> and runs the message loop until it closes, choosing the
  /// backend registered for the current platform.
  /// </summary>
  public static void Run(Form mainForm) => Run(mainForm, BackendRegistry.Resolve());

  /// <summary>
  /// Shows <paramref name="mainForm"/> and runs the message loop on an explicit backend. The
  /// calling thread becomes the UI thread: its id anchors <see cref="Control.InvokeRequired"/>, and
  /// a <see cref="NativeFormsSynchronizationContext"/> is installed on it for the duration of the
  /// loop so <c>await</c> continuations resume on the loop.
  /// </summary>
  public static void Run(Form mainForm, IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(mainForm);
    ArgumentNullException.ThrowIfNull(backend);

    Current = backend;
    _loopThreadId = Environment.CurrentManagedThreadId;
    var previousContext = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(new NativeFormsSynchronizationContext(backend));
    try {
      var window = mainForm.RealizeWindow(backend);
      Timer.ArmPendingTimers();
      backend.Run(window);
    } finally {
      SynchronizationContext.SetSynchronizationContext(previousContext);
      _loopThreadId = -1;
      Current = null;
    }
  }

  /// <summary>Requests the running message loop to exit.</summary>
  public static void Exit() => Current?.Quit();
}
