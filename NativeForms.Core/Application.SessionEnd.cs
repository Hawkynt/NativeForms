namespace Hawkynt.NativeForms;

// The end of the desktop session (#1009). A backend asks QuerySessionEnd when the platform announces it and calls
// EndSession once it is certain: WM_QUERYENDSESSION/WM_ENDSESSION, the session manager's QueryEndSession/EndSession,
// applicationShouldTerminate:/applicationWillTerminate:.
public static partial class Application {
  /// <summary>
  /// Asks every open form of the running loop whether the session may end: each hears <see cref="Form.FormClosing"/>
  /// with <see cref="CloseReason.WindowsShutDown"/>, up to the first that cancels. Nothing closes yet.
  /// </summary>
  /// <returns><see langword="false"/> when a form refused, or while the forms are still being asked or closed.</returns>
  internal static bool QuerySessionEnd() {
    if (Current is not { } backend)
      return true;

    return !_exiting && !AnyFormVetoes(backend, CloseReason.WindowsShutDown);
  }

  /// <summary>
  /// The session ends, whether or not the forms agreed: every open form closes with
  /// <see cref="CloseReason.WindowsShutDown"/> and the loop ends.
  /// </summary>
  /// <param name="loopReturns">
  /// <see langword="false"/> when the platform ends the process itself, so <see cref="Run(Form)"/> never returns:
  /// <see cref="ApplicationExit"/> is then raised here.
  /// </param>
  internal static void EndSession(bool loopReturns = true) {
    if (Current is not { } backend)
      return;

    CloseFormsAndQuit(backend, CloseReason.WindowsShutDown);
    if (!loopReturns)
      DetachRuntime(backend);
  }
}
