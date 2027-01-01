using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>How a process scales its windows for the display, as <c>System.Windows.Forms.HighDpiMode</c> names it.</summary>
public enum HighDpiMode {
  /// <summary>Not DPI aware: the system scales the windows as bitmaps.</summary>
  DpiUnaware = 0,

  /// <summary>Aware of the primary display's DPI only.</summary>
  SystemAware = 1,

  /// <summary>Aware of each display's DPI.</summary>
  PerMonitor = 2,

  /// <summary>Aware of each display's DPI, the frame and the child windows scaled too.</summary>
  PerMonitorV2 = 3,

  /// <summary>Not DPI aware, GDI content scaled by the system.</summary>
  DpiUnawareGdiScaled = 4,
}

/// <summary>What <see cref="Application.SetSuspendState"/> puts the machine into, as <c>System.Windows.Forms.PowerState</c>.</summary>
public enum PowerState {
  /// <summary>Sleep: the session stays in memory.</summary>
  Suspend = 0,

  /// <summary>Hibernation: the session is written to disk and the machine powers off.</summary>
  Hibernate = 1,
}

/// <summary>
/// Answers whether a host's message loop is running, for <see cref="Application.MessageLoop"/> outside
/// <see cref="Application.Run(Form)"/> (<see cref="Application.RegisterMessageLoop"/>); WinForms' <c>Application.MessageLoopCallback</c>.
/// </summary>
public delegate bool MessageLoopCallback();

// The WinForms Application members the toolkit answers itself (#769): the data folders, culture and input language,
// Restart, the modal events, the message loop callback, the idle raiser, the DPI mode and SetSuspendState.
public static partial class Application {
  private static MessageLoopCallback? _messageLoopCallback;
  private static string _safeTopLevelCaptionFormat = "{1} - {0} - {2}";
  private static int _modalDepth;

  /// <summary>Whether the application may quit: always, since a toolkit application is never hosted in a browser.</summary>
  public static bool AllowQuit => true;

  /// <summary>Whether controls use the platform's visual styles: always (see <see cref="RenderWithVisualStyles"/>).</summary>
  public static bool UseVisualStyles => true;

  /// <summary>
  /// The DPI mode the process runs in: <see cref="HighDpiMode.PerMonitorV2"/>, since every backend scales each window
  /// for its own display (the import writes the Win32 manifest that declares it).
  /// </summary>
  public static HighDpiMode HighDpiMode => HighDpiMode.PerMonitorV2;

  /// <summary>
  /// The caption format WinForms gave a top-level window of partially trusted code (<c>{0}</c> the caption,
  /// <c>{1}</c> the zone, <c>{2}</c> the site). Kept as set; .NET runs no partially trusted code, so no caption uses it.
  /// </summary>
  public static string SafeTopLevelCaptionFormat {
    get => _safeTopLevelCaptionFormat;
    set => _safeTopLevelCaptionFormat = value ?? string.Empty;
  }

  /// <summary>The culture of the calling thread, which formats numbers and dates.</summary>
  public static CultureInfo CurrentCulture {
    get => Thread.CurrentThread.CurrentCulture;
    set => Thread.CurrentThread.CurrentCulture = value;
  }

  /// <summary>The keyboard input language in use: <see cref="InputLanguage.CurrentInputLanguage"/>.</summary>
  public static InputLanguage CurrentInputLanguage {
    get => InputLanguage.CurrentInputLanguage;
    set => InputLanguage.CurrentInputLanguage = value;
  }

  /// <summary>
  /// The folder for data every user of the machine shares: <c>CompanyName\ProductName\ProductVersion</c> under
  /// <see cref="Environment.SpecialFolder.CommonApplicationData"/>, created when missing, as in WinForms.
  /// </summary>
  /// <exception cref="UnauthorizedAccessException">The user may not create it (often so for the shared folder on Linux and macOS).</exception>
  public static string CommonAppDataPath => DataPath(Environment.SpecialFolder.CommonApplicationData);

  /// <summary>The user's folder for data that stays on the machine, under <see cref="Environment.SpecialFolder.LocalApplicationData"/>, created when missing.</summary>
  public static string LocalUserAppDataPath => DataPath(Environment.SpecialFolder.LocalApplicationData);

  /// <summary>The user's folder for data that roams with the profile, under <see cref="Environment.SpecialFolder.ApplicationData"/>, created when missing.</summary>
  public static string UserAppDataPath => DataPath(Environment.SpecialFolder.ApplicationData);

  /// <summary><c>CompanyName\ProductName\ProductVersion</c> under the special folder, created when missing.</summary>
  private static string DataPath(Environment.SpecialFolder folder) {
    var path = Path.Join(Environment.GetFolderPath(folder, Environment.SpecialFolderOption.Create), CompanyName, ProductName, ProductVersion);
    Directory.CreateDirectory(path);
    return path;
  }

  /// <summary>
  /// Raised when the first modal loop of the UI thread begins — a <see cref="Form.ShowDialog(IWin32Window?)"/>, a
  /// <see cref="MessageBox"/>, a common dialog — with the thread as sender; a nested one raises nothing.
  /// </summary>
  public static event EventHandler? EnterThreadModal;

  /// <summary>Raised when the last modal loop of the UI thread has ended, with the thread as sender.</summary>
  public static event EventHandler? LeaveThreadModal;

  /// <summary>How many modal loops have begun so far: a change tells that one ran in between, and took the mouse and keys.</summary>
  internal static int ModalLoops { get; private set; }

  /// <summary>Counts a modal loop in; the outermost raises <see cref="EnterThreadModal"/>.</summary>
  internal static void BeginModal() {
    ++ModalLoops;
    if (++_modalDepth == 1)
      EnterThreadModal?.Invoke(Thread.CurrentThread, EventArgs.Empty);
  }

  /// <summary>Counts a modal loop out; the outermost raises <see cref="LeaveThreadModal"/>.</summary>
  internal static void EndModal() {
    if (--_modalDepth == 0)
      LeaveThreadModal?.Invoke(Thread.CurrentThread, EventArgs.Empty);
  }

  /// <summary>Registers the callback <see cref="MessageLoop"/> asks outside <see cref="Run(Form)"/>, for a host that pumps messages itself.</summary>
  public static void RegisterMessageLoop(MessageLoopCallback? callback) => _messageLoopCallback = callback;

  /// <summary>Removes the callback <see cref="RegisterMessageLoop"/> registered.</summary>
  public static void UnregisterMessageLoop() => _messageLoopCallback = null;

  /// <summary>Raises <see cref="Idle"/> with <paramref name="e"/>, as the loop does when it runs out of messages.</summary>
  public static void RaiseIdle(EventArgs e) => Guard(() => _idle?.Invoke(null, e));

  /// <summary>Test seam: starts the process <see cref="Restart"/> asks for instead of the operating system.</summary>
  internal static Action<ProcessStartInfo>? ProcessStarter;

  /// <summary>
  /// Ends the application as <see cref="Exit()"/> does and, unless a form refused to close, starts the executable
  /// again with the arguments it was started with.
  /// </summary>
  public static void Restart() {
    var info = new ProcessStartInfo(ExecutablePath) { UseShellExecute = false };
#if NETCOREAPP || NETSTANDARD2_1_OR_GREATER
    foreach (var argument in Environment.GetCommandLineArgs().AsSpan(1))
      info.ArgumentList.Add(argument);
#else
    info.Arguments = CommandLine.Join(Environment.GetCommandLineArgs().Skip(1));
#endif

    var e = new CancelEventArgs();
    Exit(e);
    if (e.Cancel)
      return;

    if (ProcessStarter is { } start)
      start(info);
    else
      Process.Start(info)?.Dispose();
  }

  /// <summary>
  /// Asks the platform to put the machine to sleep or into hibernation: Win32 <c>SetSuspendState</c>; GTK the
  /// login manager's <c>Suspend</c>/<c>Hibernate</c> over the system bus (logind, which may ask for authorization);
  /// Cocoa cannot (<c>docs/backends.md</c>). Answers whether the platform took the request.
  /// </summary>
  /// <param name="state">Sleep or hibernation.</param>
  /// <param name="force">Win32: suspend at once, without asking the applications (ignored on Windows Vista and later, as in WinForms).</param>
  /// <param name="disableWakeEvent">Win32: no wake-up events restore the machine.</param>
  public static bool SetSuspendState(PowerState state, bool force, bool disableWakeEvent)
    => (Current ?? Backends.BackendRegistry.TryResolve())?.SetSuspendState(state == PowerState.Hibernate, force, disableWakeEvent) ?? false;
}
