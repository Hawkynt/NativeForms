using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Shows a dialog that needs a single-threaded apartment from a UI thread that has none (#1026): the dialog runs on an
/// STA thread of its own, and the UI thread pumps its messages until the dialog has answered.
/// </summary>
/// <remarks>
/// <para>
/// The print dialogs of COMDLG32 initialise a single-threaded apartment themselves and go on when that fails with
/// <c>RPC_E_CHANGED_MODE</c>. On a multithreaded one the printer list then answers with a proxy COM cannot forward:
/// Server 2025 (the build of Windows 11 24H2) ends the process in <c>CPrintDialog::CreatePrintBrowser</c>, where
/// <c>combase!NdrProxyForwardingFunction3</c> reads address 0; Server 2022 answers as if cancelled without showing a
/// dialog. An apartment cannot be changed once a thread has it, and the runtime makes a <c>Main</c> without
/// <c>[STAThread]</c> multithreaded before any code runs.
/// </para>
/// <para>
/// The owner may belong to another thread than the dialog: Windows attaches the two input queues, and the dialog
/// disables the owner and enables it again. It sends the owner messages for that, so the UI thread must not just wait.
/// </para>
/// </remarks>
internal static partial class Win32StaDialog {
  /// <summary>
  /// Runs <paramref name="show"/> on this thread when that is an STA, else on one of its own while this thread pumps.
  /// An exception of <paramref name="show"/> reaches the caller either way.
  /// </summary>
  internal static T Run<T>(Func<T> show) {
    // Off Windows there are no apartments, nor dialogs.
    if (!OperatingSystem.IsWindows() || Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
      return Themed(show);

    T result = default!;
    ExceptionDispatchInfo? failure = null;
    uint id = 0;
    using var done = new ManualResetEvent(false);
    var thread = new Thread(() => {
      try {
        Volatile.Write(ref id, GetCurrentThreadId());
        result = Themed(show);
      } catch (Exception exception) {
        failure = ExceptionDispatchInfo.Capture(exception);
      } finally {
        done.Set();
      }
    }) { IsBackground = true, Name = "NativeForms dialog" };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Pump(done, ref id);
    failure?.Throw();
    return result;
  }

  /// <summary>Shows the dialog with ComCtl32 version 6, as the other dialogs of COMDLG32: it cannot mix the two in one process.</summary>
  private static T Themed<T>(Func<T> show) {
    var cookie = Win32CommonControls.Enter();
    try {
      return show();
    } finally {
      Win32CommonControls.Leave(cookie);
    }
  }

  /// <summary>
  /// Pumps this thread's messages until <paramref name="done"/> is set. A <c>WM_QUIT</c> cancels the dialog, so it puts
  /// its owner in order, and is posted again for the loop outside.
  /// </summary>
  private static void Pump(ManualResetEvent done, ref uint dialogThread) {
    var handle = done.SafeWaitHandle.DangerousGetHandle();
    int? quit = null;
    while (true) {
      // Again and again: the dialog may not be up yet, and one of its own message boxes comes before it.
      if (quit is not null)
        Cancel(Volatile.Read(ref dialogThread));

      if (MsgWaitForMultipleObjectsEx(1, in handle, quit is null ? _INFINITE : 50, _QS_ALLINPUT, _MWMO_INPUTAVAILABLE) == 0)
        break;

      while (RuntimeNative.PeekMessageW(out var message, 0, 0, 0, RuntimeNative.PM_REMOVE)) {
        if (message.message == RuntimeNative.WM_QUIT) {
          quit = (int)message.wParam;
          break;
        }

        if (WindowPeer.PreDispatch(in message))
          continue;
        NativeMethods.TranslateMessage(in message);
        NativeMethods.DispatchMessageW(in message);
      }
    }

    if (quit is { } code)
      NativeMethods.PostQuitMessage(code);
  }

  /// <summary>Presses Cancel in the dialog of <paramref name="thread"/> that takes input.</summary>
  private static void Cancel(uint thread) {
    const uint WM_COMMAND = 0x0111;
    const nint IDCANCEL = 2;
    for (nint dialog = 0; (dialog = FindWindowExW(0, dialog, "#32770", null)) != 0;)
      if (GetWindowThreadProcessId(dialog, 0) == thread && IsWindowVisible(dialog) && IsWindowEnabled(dialog))
        PostMessageW(dialog, WM_COMMAND, IDCANCEL, 0);
  }

  private const uint _INFINITE = 0xFFFFFFFF;
  private const uint _QS_ALLINPUT = 0x04FF;
  private const uint _MWMO_INPUTAVAILABLE = 0x0004;

  [LibraryImport("user32.dll")]
  private static partial uint MsgWaitForMultipleObjectsEx(uint count, in nint handles, uint milliseconds, uint wakeMask, uint flags);

  [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
  private static partial nint FindWindowExW(nint parent, nint after, string className, string? title);

  [LibraryImport("user32.dll")]
  private static partial uint GetWindowThreadProcessId(nint window, nint process);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsWindowVisible(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsWindowEnabled(nint window);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

  [LibraryImport("kernel32.dll")]
  private static partial uint GetCurrentThreadId();
}
