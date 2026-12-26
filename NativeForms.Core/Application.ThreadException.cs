using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

public static partial class Application {
  private static ThreadExceptionEventHandler? _threadException;
  private static UnhandledExceptionMode _applicationExceptionMode;

  [ThreadStatic]
  private static UnhandledExceptionMode _threadExceptionMode;

  [ThreadStatic]
  private static bool _inThreadException;

  /// <summary>An exception a native callback caught under <see cref="UnhandledExceptionMode.ThrowException"/>, waiting for its loop to end.</summary>
  [ThreadStatic]
  private static ExceptionDispatchInfo? _pendingNative;

  /// <summary>
  /// Raised for an exception that escaped an event handler on the UI thread — a <see cref="Form.Load"/>,
  /// a <see cref="Control.Click"/>, a <see cref="Timer.Tick"/>, a paint, anything the message loop
  /// dispatched. The message loop goes on once the handler returns. Without a subscriber the
  /// <see cref="ThreadExceptionDialog"/> reports the exception and offers to continue or quit.
  /// </summary>
  /// <remarks>
  /// As in Windows Forms there is one handler: subscribing replaces the previous one, so a library
  /// cannot silently add itself next to the application's. Whether an exception is caught at all is
  /// set by <see cref="SetUnhandledExceptionMode(UnhandledExceptionMode, bool)"/>.
  /// </remarks>
  public static event ThreadExceptionEventHandler? ThreadException {
    add => _threadException = value;
    remove => _threadException -= value;
  }

  /// <summary>Sets what happens to an exception escaping a UI-thread event handler, for the calling thread.</summary>
  public static void SetUnhandledExceptionMode(UnhandledExceptionMode mode) => SetUnhandledExceptionMode(mode, threadScope: true);

  /// <summary>
  /// Sets what happens to an exception escaping a UI-thread event handler: for the calling thread when
  /// <paramref name="threadScope"/> is <see langword="true"/>, otherwise for the application. A thread
  /// mode other than <see cref="UnhandledExceptionMode.Automatic"/> overrides the application mode.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined value.</exception>
  public static void SetUnhandledExceptionMode(UnhandledExceptionMode mode, bool threadScope) {
    if (mode is not (UnhandledExceptionMode.Automatic or UnhandledExceptionMode.ThrowException or UnhandledExceptionMode.CatchException))
      throw new ArgumentOutOfRangeException(nameof(mode), mode, "Not an UnhandledExceptionMode.");

    if (threadScope)
      _threadExceptionMode = mode;
    else
      _applicationExceptionMode = mode;
  }

  /// <summary>
  /// Whether an exception escaping a UI-thread callback is caught and handed to
  /// <see cref="OnThreadException(Exception)"/>, rather than left to propagate. The managed places that call
  /// application code from the loop (a form's Load, the idle notification) filter their catch on this, so a
  /// <see cref="UnhandledExceptionMode.ThrowException"/> exception passes them with its stack; the native callback
  /// it reaches hands it to <see cref="OnNativeCallbackException"/>.
  /// </summary>
  internal static bool CatchesThreadExceptions {
    get {
      var mode = _threadExceptionMode != UnhandledExceptionMode.Automatic ? _threadExceptionMode : _applicationExceptionMode;
      return mode switch {
        UnhandledExceptionMode.CatchException => true,
        UnhandledExceptionMode.ThrowException => false,
        _ => _threadException is not null || !Debugger.IsAttached,
      };
    }
  }

  /// <summary>
  /// Reports <paramref name="t"/> as an exception that escaped a UI-thread event handler: raises
  /// <see cref="ThreadException"/>, or without a subscriber shows the <see cref="ThreadExceptionDialog"/>,
  /// whose Quit ends the application. A call made while one is being reported is ignored.
  /// </summary>
  public static void OnThreadException(Exception t) => OnThreadException(t, Current);

  /// <summary>The funnel of <see cref="OnThreadException(Exception)"/>: <paramref name="backend"/> shows
  /// the dialog, so a form shown on an explicit backend reports on it. Without one, or outside an
  /// interactive session, an exception nobody subscribed to is ignored, as in Windows Forms.</summary>
  internal static void OnThreadException(Exception t, IPlatformBackend? backend) {
    ArgumentNullException.ThrowIfNull(t);
    if (_inThreadException)
      return;

    _inThreadException = true;
    try {
      if (_threadException is { } handler) {
        handler(Thread.CurrentThread, new ThreadExceptionEventArgs(t));
        return;
      }

      if (backend is null || !Environment.UserInteractive)
        return;

      var dialog = new ThreadExceptionDialog(t, backend);
      ThreadExceptionDialog.ConfiguredForTest?.Invoke(dialog);
      switch (dialog.ShowDialog(null, backend)) {
        case DialogResult.Abort:
          backend.Quit();
          (ProcessExitForTest ?? Environment.Exit)(0);
          break;
        case DialogResult.Yes when t is WarningException { HelpUrl: { } url } warning:
          Help.ShowHelp(null, url, warning.HelpTopic);
          break;
      }
    } finally {
      _inThreadException = false;
    }
  }

  /// <summary>
  /// The one way out of every callback a platform calls into (a GTK signal, a Cocoa delegate method, a Win32 window
  /// procedure): an exception must never unwind through the native frames below it. When the mode catches
  /// (<see cref="CatchesThreadExceptions"/>) it is reported through <see cref="OnThreadException(Exception)"/> and the
  /// loop goes on. Under <see cref="UnhandledExceptionMode.ThrowException"/> it is kept, the loop it was thrown in ends
  /// (the innermost modal dialog is cancelled, or the main loop quits), and <see cref="Form.ShowDialog(IWin32Window?)"/>,
  /// <see cref="DoEvents"/> or <see cref="Run(Form)"/> rethrows it with the stack it was thrown with. Only the first
  /// such exception is kept until it is rethrown.
  /// </summary>
  internal static void OnNativeCallbackException(Exception exception) {
    if (CatchesThreadExceptions) {
      OnThreadException(exception);
      return;
    }

    _pendingNative ??= ExceptionDispatchInfo.Capture(exception);
    if (Form.InnermostModal is { } modal)
      modal.DialogResult = DialogResult.Cancel;
    else
      Current?.Quit();
  }

  /// <summary>Rethrows the exception <see cref="OnNativeCallbackException"/> kept, once its loop returned.</summary>
  internal static void ThrowPendingNativeException() {
    if (_pendingNative is not { } pending)
      return;

    _pendingNative = null;
    pending.Throw();
  }

  /// <summary>Test seam: stands in for <see cref="Environment.Exit(int)"/> after the dialog's Quit.</summary>
  internal static Action<int>? ProcessExitForTest;

  /// <summary>Test seam: forgets the handler, both modes and the seams, so fixtures do not leak into each other.</summary>
  internal static void ResetThreadExceptionStateForTest() {
    _threadException = null;
    _applicationExceptionMode = UnhandledExceptionMode.Automatic;
    _threadExceptionMode = UnhandledExceptionMode.Automatic;
    _inThreadException = false;
    _pendingNative = null;
    ProcessExitForTest = null;
    ThreadExceptionDialog.ConfiguredForTest = null;
  }
}
