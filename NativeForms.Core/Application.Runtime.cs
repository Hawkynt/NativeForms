using System.Diagnostics;

namespace Hawkynt.NativeForms;

/// <summary>The forms whose window is open, in the order they opened: <see cref="Application.OpenForms"/>.</summary>
public sealed class FormCollection : IReadOnlyList<Form> {
  private readonly Func<IReadOnlyList<Form>> _forms;

  internal FormCollection(Func<IReadOnlyList<Form>> forms) => _forms = forms;

  /// <summary>The number of open forms.</summary>
  public int Count => _forms().Count;

  /// <summary>The open form at <paramref name="index"/>.</summary>
  public Form this[int index] => _forms()[index];

  /// <summary>The first open form whose <see cref="Control.Name"/> is <paramref name="name"/> (ignoring case), or <see langword="null"/>.</summary>
  public Form? this[string name] {
    get {
      foreach (var form in _forms())
        if (string.Equals(form.Name, name, StringComparison.OrdinalIgnoreCase))
          return form;
      return null;
    }
  }

  /// <inheritdoc/>
  public IEnumerator<Form> GetEnumerator() => _forms().GetEnumerator();

  System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
}

public static partial class Application {
  private static FormCollection? _openForms;
  private static string? _productName;
  private static string? _productVersion;
  private static string? _companyName;
  private static FileVersionInfo? _versionInfo;
  private static bool _versionInfoRead;
  private static EventHandler? _idle;
  private static Timer? _idleFallback;

  /// <summary>
  /// The folder the application started from: the folder of the executable (<see cref="AppContext.BaseDirectory"/>,
  /// which is also right for a single-file or NativeAOT app), without a trailing separator, as WinForms has it.
  /// </summary>
  public static string StartupPath => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

  /// <summary>The full path of the executable that started the application, including its file name.</summary>
  public static string ExecutablePath
    => Environment.ProcessPath ?? Path.Combine(StartupPath, AppDomain.CurrentDomain.FriendlyName);

  /// <summary>
  /// The product name: what this was set to, else the executable's version resource (<c>Product</c>, from the
  /// project's <c>&lt;Product&gt;</c>), else the executable's file name without extension.
  /// </summary>
  /// <remarks>
  /// WinForms reads the entry assembly's attributes; the toolkit reads the file's version information instead,
  /// which needs no reflection. A platform whose executables carry no version resource (a NativeAOT app on Linux
  /// or macOS) falls back to the managed assembly beside it, then to the name; set this at startup to be sure.
  /// </remarks>
  public static string ProductName {
    get => _productName ?? (VersionInfo?.ProductName is { Length: > 0 } name ? name : Path.GetFileNameWithoutExtension(ExecutablePath));
    set => _productName = value;
  }

  /// <summary>The product version: what this was set to, else the version resource's <c>ProductVersion</c>, else <c>1.0.0.0</c>.</summary>
  public static string ProductVersion {
    get => _productVersion ?? (VersionInfo?.ProductVersion is { Length: > 0 } version ? version : "1.0.0.0");
    set => _productVersion = value;
  }

  /// <summary>The company name: what this was set to, else the version resource's <c>CompanyName</c>, else the empty string.</summary>
  public static string CompanyName {
    get => _companyName ?? VersionInfo?.CompanyName ?? string.Empty;
    set => _companyName = value;
  }

  /// <summary>The executable's version information, else the managed assembly's beside it; read once.</summary>
  private static FileVersionInfo? VersionInfo {
    get {
      if (_versionInfoRead)
        return _versionInfo;

      _versionInfoRead = true;
      foreach (var file in (string[])[ExecutablePath, Path.Combine(StartupPath, Path.GetFileNameWithoutExtension(ExecutablePath) + ".dll")])
        try {
          if (File.Exists(file) && FileVersionInfo.GetVersionInfo(file) is { ProductName.Length: > 0 } info)
            return _versionInfo = info;
        } catch (IOException) {
        } catch (UnauthorizedAccessException) {
        }

      return null;
    }
  }

  /// <summary>The forms whose window is open, in the order they opened. A live view: it follows forms opening and closing.</summary>
  public static FormCollection OpenForms => _openForms ??= new(Form.OpenWindows);

  /// <summary>
  /// Processes the window messages that are waiting — input, paints, timers, posted work — and returns, so a
  /// long-running handler on the UI thread keeps its window responsive. Does nothing outside
  /// <see cref="Run(Form)"/>.
  /// </summary>
  /// <remarks>
  /// As in WinForms, a handler that pumps messages can be re-entered (a second click while the first one runs);
  /// moving the work to a <see cref="Task"/> and back with <c>await</c> avoids that.
  /// </remarks>
  public static void DoEvents() => Current?.DoEvents();

  /// <summary>
  /// Raised on the UI thread when a UI callback — an event handler run from the window procedure, a
  /// <see cref="Timer.Tick"/>, work queued with <see cref="Control.BeginInvoke"/> or an <c>await</c>
  /// continuation — throws an exception it does not handle. Subscribing keeps the application running: the
  /// exception is handed here instead of ending the process.
  /// </summary>
  /// <remarks>
  /// Without a subscriber an unhandled exception ends the process, as before. On GTK and Cocoa, exceptions
  /// thrown by an input handler raised directly from a native signal are not routed here yet; timers, posted
  /// work and continuations are, on every backend.
  /// </remarks>
  public static event ThreadExceptionEventHandler? ThreadException;

  /// <summary>Raised once when the message loop of <see cref="Run(Form)"/> has ended, before <c>Run</c> returns.</summary>
  public static event EventHandler? ApplicationExit;

  /// <summary>
  /// Raised on the UI thread when the message loop has processed what was waiting and is about to wait for more —
  /// the moment to update toolbar and menu states. Raised again after the next messages, never in a busy loop.
  /// </summary>
  /// <remarks>
  /// Win32 and GTK raise it from the loop itself. A backend that cannot (Cocoa) raises it from a ten-per-second
  /// timer while the loop runs.
  /// </remarks>
  public static event EventHandler? Idle {
    add {
      var had = _idle is not null;
      _idle += value;
      if (!had && _idle is not null && Current is { } backend)
        StartIdle(backend);
    }
    remove {
      _idle -= value;
      if (_idle is null)
        StopIdle(Current);
    }
  }

  private static void RaiseIdle() => Guard(static () => _idle?.Invoke(null, EventArgs.Empty));

  private static void StartIdle(Backends.IPlatformBackend backend) {
    if (backend.SetIdleHandler(RaiseIdle))
      return;

    if (_idleFallback is null) {
      _idleFallback = new Timer { Interval = 100 };
      _idleFallback.Tick += static (_, _) => RaiseIdle();
    }
    _idleFallback.Start();
  }

  private static void StopIdle(Backends.IPlatformBackend? backend) {
    backend?.SetIdleHandler(null);
    _idleFallback?.Stop();
  }

  /// <summary>Whether somebody subscribed to <see cref="ThreadException"/>, so a UI callback's exception is handed there.</summary>
  internal static bool HasThreadExceptionHandler => ThreadException is not null;

  /// <summary>Hands <paramref name="exception"/> to <see cref="ThreadException"/>; <see langword="false"/> when nobody subscribed.</summary>
  internal static bool OnThreadException(Exception exception) {
    if (ThreadException is not { } handler)
      return false;

    handler(Thread.CurrentThread, new ThreadExceptionEventArgs(exception));
    return true;
  }

  /// <summary>Runs a UI callback, handing an exception it throws to <see cref="ThreadException"/> when somebody subscribed.</summary>
  internal static void Guard(Action callback) {
    try {
      callback();
    } catch (Exception exception) when (ThreadException is not null) {
      OnThreadException(exception);
    }
  }

  /// <summary>Starts what the running loop needs from the runtime members: the idle notification.</summary>
  private static void AttachRuntime(Backends.IPlatformBackend backend) {
    if (_idle is not null)
      StartIdle(backend);
  }

  /// <summary>Stops the idle notification and raises <see cref="ApplicationExit"/>.</summary>
  private static void DetachRuntime(Backends.IPlatformBackend backend) {
    StopIdle(backend);
    ApplicationExit?.Invoke(null, EventArgs.Empty);
  }
}
