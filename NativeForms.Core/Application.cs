using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Entry point for a NativeForms UI. Selects a backend, realizes the main form's control tree into
/// native widgets, and pumps the platform message loop — the moral equivalent of
/// <c>System.Windows.Forms.Application</c>.
/// </summary>
public static partial class Application {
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
    get => _theme;
    set {
      StopFollowingSystemTheme();
      AssignTheme(value);
    }
  }

  private static ITheme? _theme;

  /// <summary>Counts assignments to <see cref="Theme"/>, so a cache built from theme colours can tell
  /// that the same instance announced new values.</summary>
  internal static int ThemeVersion { get; private set; }

  private static void AssignTheme(ITheme? value) {
    _theme = value;
    ++ThemeVersion;
    if (!IsFollowingSystemTheme)
      Current?.SetApplicationAppearance(value is null ? null : IsDark(value.WindowBackground));
    ThemeChanged?.Invoke(null, EventArgs.Empty);
  }

  // ---- Following the desktop's light/dark setting -------------------------------------------------

  // A follower may answer null: the desktop's own theme for that side (SetColorMode).
  private static Func<ITheme, ITheme?>? _followLight;
  private static Func<ITheme, ITheme?>? _followDark;
  private static IPlatformBackend? _followBackend;

  /// <summary>
  /// Whether <see cref="Theme"/> follows the desktop: set by
  /// <see cref="FollowSystemTheme(ThemeResource, ThemeResource)"/>, cleared by
  /// <see cref="StopFollowingSystemTheme"/> or any assignment to <see cref="Theme"/>.
  /// </summary>
  public static bool IsFollowingSystemTheme => _followLight is not null;

  /// <summary>
  /// Makes <see cref="Theme"/> follow the desktop: <paramref name="light"/> while the desktop runs a light
  /// theme, <paramref name="dark"/> while it runs a dark one, switched without a restart when the desktop
  /// changes. A high-contrast desktop always wins: while one is active the application paints with the
  /// desktop's own theme (<see cref="Theme"/> is <see langword="null"/>).
  /// </summary>
  /// <remarks>Light or dark is read from the desktop theme's window background (its luminance), which every
  /// backend queries from the platform, so the decision needs nothing platform-specific.</remarks>
  public static void FollowSystemTheme(ThemeResource light, ThemeResource dark) {
    ArgumentNullException.ThrowIfNull(light);
    ArgumentNullException.ThrowIfNull(dark);
    FollowSystemTheme(light.CreateTheme, dark.CreateTheme);
  }

  /// <summary>Makes <see cref="Theme"/> follow the desktop with two fixed themes; see
  /// <see cref="FollowSystemTheme(ThemeResource, ThemeResource)"/>.</summary>
  public static void FollowSystemTheme(ITheme light, ITheme dark) {
    ArgumentNullException.ThrowIfNull(light);
    ArgumentNullException.ThrowIfNull(dark);
    FollowSystemTheme(_ => light, _ => dark);
  }

  private static void FollowSystemTheme(Func<ITheme, ITheme?> light, Func<ITheme, ITheme?> dark) {
    StopFollowingSystemTheme();
    _followLight = light;
    _followDark = dark;
    if (Current is { } backend) {
      // Remove any explicit override before sampling and observing the desktop.
      backend.SetApplicationAppearance(null);
      AttachFollow(backend);
    } else
      ApplyFollowedTheme(null);
  }

  /// <summary>Stops following the desktop; <see cref="Theme"/> keeps its current value.</summary>
  public static void StopFollowingSystemTheme() {
    if (_followBackend is { } backend)
      backend.ThemeChanged -= OnFollowedBackendThemeChanged;

    _followBackend = null;
    _followLight = null;
    _followDark = null;
  }

  private static void AttachFollow(IPlatformBackend backend) {
    if (ReferenceEquals(_followBackend, backend))
      return;

    if (_followBackend is { } previous)
      previous.ThemeChanged -= OnFollowedBackendThemeChanged;

    _followBackend = backend;
    backend.ThemeChanged += OnFollowedBackendThemeChanged;
    ApplyFollowedTheme(backend.Theme);
  }

  private static void OnFollowedBackendThemeChanged(object? sender, EventArgs e) {
    if (_followBackend is { } backend)
      ApplyFollowedTheme(backend.Theme);
  }

  private static void ApplyFollowedTheme(ITheme? system) {
    if (_followLight is not { } light || _followDark is not { } dark)
      return;

    var desktop = system ?? DefaultTheme.Instance;
    if (desktop.IsHighContrast) {
      AssignTheme(null);
      return;
    }

    AssignTheme(IsDark(desktop.WindowBackground) ? dark(desktop) : light(desktop));
  }

  /// <summary>Whether a background reads as dark: relative luminance (sRGB weights) under one half.</summary>
  internal static bool IsDark(Color color) => ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) < 128;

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

  /// <summary>The context the running loop runs for, whose <see cref="ApplicationContext.ThreadExit"/> ends it; null outside it.</summary>
  private static ApplicationContext? _context;

  /// <summary>Whether the running loop's context raised <see cref="ApplicationContext.ThreadExit"/> already.</summary>
  private static bool _threadExited;

  /// <summary>Whether the backend's loop was entered: a quit sent before that would be lost, or end the next loop.</summary>
  private static bool _looping;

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
  /// Runs the message loop without a form until <see cref="ExitThread"/> or <see cref="Exit()"/> (a tray or
  /// background application), choosing the backend registered for the current platform.
  /// </summary>
  public static void Run() => Run(new ApplicationContext(), BackendRegistry.Resolve());

  /// <summary>Runs the message loop without a form on an explicit backend; see <see cref="Run()"/>.</summary>
  public static void Run(IPlatformBackend backend) => Run(new ApplicationContext(), backend);

  /// <summary>
  /// Shows <paramref name="mainForm"/> and runs the message loop until it closes, choosing the
  /// backend registered for the current platform. Forms shown beside it close without ending the loop.
  /// </summary>
  public static void Run(Form mainForm) => Run(mainForm, BackendRegistry.Resolve());

  /// <summary>Shows <paramref name="mainForm"/> and runs the message loop on an explicit backend until it closes.</summary>
  public static void Run(Form mainForm, IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(mainForm);
    Run(new ApplicationContext(mainForm), backend);
  }

  /// <summary>
  /// Runs the message loop for <paramref name="context"/>, choosing the backend registered for the current
  /// platform: its <see cref="ApplicationContext.MainForm"/> is shown, and the loop ends when the context raises
  /// <see cref="ApplicationContext.ThreadExit"/>.
  /// </summary>
  public static void Run(ApplicationContext context) => Run(context, BackendRegistry.Resolve());

  /// <summary>
  /// Runs the message loop for <paramref name="context"/> on an explicit backend. The calling thread becomes
  /// the UI thread: its id anchors <see cref="Control.InvokeRequired"/>, and a
  /// <see cref="NativeFormsSynchronizationContext"/> is installed on it for the duration of the loop so
  /// <c>await</c> continuations resume on the loop. When the loop ended, <see cref="ThreadExit"/> is raised.
  /// </summary>
  public static void Run(ApplicationContext context, IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(backend);

    Current = backend;
    var previousContext = _context;
    var previousThreadExited = _threadExited;
    var previousLooping = _looping;
    _looping = false;
    _context = context;
    _threadExited = false;
    context.ThreadExit += OnContextThreadExit;
    backend.ThemeChanged += OnSystemThemeChanged;
    if (IsFollowingSystemTheme)
      AttachFollow(backend);

    _loopThreadId = Environment.CurrentManagedThreadId;
    var previousSynchronizationContext = SynchronizationContext.Current;
    NativeFormsSynchronizationContext.InstallIfNeeded(backend);
    try {
      AttachRenderingMode(backend);
      if (!IsFollowingSystemTheme && _theme is { } theme)
        backend.SetApplicationAppearance(IsDark(theme.WindowBackground));
      var window = context.MainForm?.RealizeWindow(backend);
      Timer.ArmPendingTimers();
      AttachRuntime(backend);

      // Load may have ended the application already (a login that was refused): no loop then, nothing would end it.
      if (!_threadExited) {
        _looping = true;
        backend.Run(window);
      }
    } finally {
      _looping = previousLooping;
      DetachRuntime(backend);
      DetachRenderingMode(backend);
      SynchronizationContext.SetSynchronizationContext(previousSynchronizationContext);
      NativeFormsSynchronizationContext.ForgetInstallation();
      _loopThreadId = -1;
      backend.ThemeChanged -= OnSystemThemeChanged;
      context.ThreadExit -= OnContextThreadExit;
      _context = previousContext;
      _threadExited = previousThreadExited;
      Current = null;
      if (!IsFollowingSystemTheme && _theme is not null)
        backend.SetApplicationAppearance(null);
      ThreadExit?.Invoke(null, EventArgs.Empty);
    }

    // A native callback that threw under ThrowException ended the loop: the exception leaves Run.
    ThrowPendingNativeException();
  }

  // The running context ended: the loop it runs for ends with it.
  private static void OnContextThreadExit(object? sender, EventArgs e) {
    if (!ReferenceEquals(sender, _context) || _threadExited)
      return;
    QuitLoop();
  }

  /// <summary>Ends the backend's loop, from its own thread: a platform quits the loop of the thread that asks.</summary>
  private static void QuitLoop() {
    _threadExited = true;
    if (!_looping || Current is not { } backend)
      return;

    if (InvokeRequired)
      backend.Post(backend.Quit);
    else
      backend.Quit();
  }

  /// <summary>
  /// Ends the running message loop: through its <see cref="ApplicationContext.ExitThread"/>, so the context's
  /// <see cref="ApplicationContext.ThreadExit"/> is raised. Its forms stay as they are; <see cref="Exit()"/> closes them.
  /// </summary>
  public static void ExitThread() {
    if (_context is { } context)
      context.ExitThread();
  }

  /// <summary>Raised on the loop's thread after its message loop ended.</summary>
  public static event EventHandler? ThreadExit;

  /// <summary>
  /// The desktop's own theme: the running backend's (light, dark or high contrast, with its fonts and
  /// metrics), or <see cref="DefaultTheme"/> outside <see cref="Run(Form)"/>. Unlike <see cref="Theme"/>
  /// it never holds the application's choice, so an application that themes itself can still show
  /// something in the desktop's look, or tell whether the desktop runs high contrast.
  /// </summary>
  public static ITheme SystemTheme => Current?.Theme ?? DefaultTheme.Instance;

  /// <summary>Raised when the desktop's theme changed (<see cref="SystemTheme"/> has new values), while a loop runs.</summary>
  public static event EventHandler? SystemThemeChanged;

  private static void OnSystemThemeChanged(object? sender, EventArgs e) => SystemThemeChanged?.Invoke(null, EventArgs.Empty);

  /// <summary>
  /// Closes the open forms and ends the running message loop, as Windows Forms does: every form open on the running
  /// loop's backend first hears
  /// <see cref="Form.FormClosing"/> with <see cref="CloseReason.ApplicationExitCall"/>; one cancel keeps them all
  /// open and the loop running. Otherwise every form closes (<see cref="Form.FormClosed"/>) and the loop ends.
  /// </summary>
  public static void Exit() => Exit(null);

  /// <summary>
  /// Closes the open forms and ends the running message loop like <see cref="Exit()"/>, telling the caller through
  /// <paramref name="e"/> when a form's <see cref="Form.FormClosing"/> cancelled.
  /// </summary>
  /// <remarks>Another thread may call it: the forms are asked and closed on the loop's thread while the caller waits.</remarks>
  /// <param name="e">Set to cancelled when a form kept the application open; may be <see langword="null"/>.</param>
  public static void Exit(System.ComponentModel.CancelEventArgs? e) {
    if (InvokeRequired && Current is { } running)
      ExitFromWorker(running, e);
    else
      ExitOnLoop(e);
  }

  /// <summary>
  /// Runs the exit on the loop's thread and waits for it, but no longer than the loop runs: when it ended meanwhile
  /// nobody takes the work any more, and the caller would keep the process alive.
  /// </summary>
  private static void ExitFromWorker(IPlatformBackend backend, System.ComponentModel.CancelEventArgs? e) {
    var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    backend.Post(() => {
      try {
        ExitOnLoop(e);
        completed.SetResult();
      } catch (Exception exception) {
        completed.SetException(exception);
      }
    });

    while (ReferenceEquals(Current, backend))
      if (((IAsyncResult)completed.Task).AsyncWaitHandle.WaitOne(50)) {
        completed.Task.GetAwaiter().GetResult();
        return;
      }
  }

  private static void ExitOnLoop(System.ComponentModel.CancelEventArgs? e) {
    // A FormClosing or FormClosed handler that calls Exit again is already part of this exit.
    if (Current is not { } backend || _exiting)
      return;

    if (AnyFormVetoes(backend, CloseReason.ApplicationExitCall)) {
      if (e is not null)
        e.Cancel = true;
      return;
    }

    CloseFormsAndQuit(backend, CloseReason.ApplicationExitCall);
  }

  /// <summary>Asks every form of the running loop whether it may close for <paramref name="reason"/>, stopping at the first that cancels.</summary>
  private static bool AnyFormVetoes(IPlatformBackend backend, CloseReason reason) {
    var exiting = _exiting;
    _exiting = true;
    try {
      foreach (var form in FormsOn(backend))
        if (form.VetoesExit(reason))
          return true;
      return false;
    } finally {
      _exiting = exiting;
    }
  }

  /// <summary>Closes every form of the running loop without asking, then ends the loop.</summary>
  private static void CloseFormsAndQuit(IPlatformBackend backend, CloseReason reason) {
    var exiting = _exiting;
    _exiting = true;
    try {
      var forms = FormsOn(backend);
      foreach (var form in forms)
        form.PrepareExit(reason);
      foreach (var form in forms)
        form.CloseForExit(reason);

      // As Windows Forms does, the loop ends through its context; closing the main form may have ended it already.
      if (_context is { } context && !_threadExited)
        context.ExitThread();
      if (!_threadExited)
        QuitLoop();
    } finally {
      _exiting = exiting;
    }
  }

  /// <summary>A copy of the open forms on <paramref name="backend"/>, which closing them does not change.</summary>
  private static List<Form> FormsOn(IPlatformBackend backend) {
    // Only the forms of the running loop: one a finished loop (or another backend) left open is not part of
    // this application run, and its veto would keep this loop going for ever.
    var open = Form.OpenWindows();
    var forms = new List<Form>(open.Count);
    foreach (var form in open)
      if (ReferenceEquals(form.Backend, backend))
        forms.Add(form);

    return forms;
  }

  /// <summary>Whether the forms are being asked or closed, by <see cref="Exit(System.ComponentModel.CancelEventArgs?)"/> or the end of the session.</summary>
  private static bool _exiting;
}
