using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The application's delegate, an <c>NSApplicationDelegate</c> built at run time (#1009): AppKit asks it whether the
/// application may terminate, which is how macOS asks before a log-out, restart or shut-down.
/// </summary>
/// <remarks>
/// AppKit asks the same question for every quit. What sets the end of the session apart is the quit Apple event being
/// handled: its <c>kAEQuitReason</c> attribute names the log-out, restart or shut-down, and an ordinary Quit has none.
/// An ordinary Quit terminates at once, as without a delegate. <c>applicationShouldTerminate:</c> answering
/// <c>NSTerminateCancel</c> calls the log-out off; once it agreed, <c>applicationWillTerminate:</c> closes the forms, and
/// AppKit then ends the process, so <see cref="Application.Run(Form)"/> does not return.
/// </remarks>
internal static unsafe class CocoaApplicationDelegate {
  private const nint _TerminateCancel = 0;
  private const nint _TerminateNow = 1;

  /// <summary><c>kAEQuitReason</c>, from <c>AERegistry.h</c>.</summary>
  private const nint _QuitReason = 0x7768793F; // 'why?'

  /// <summary>The delegate, made once and kept: the application does not retain it.</summary>
  private static nint _delegate;

  /// <summary>Whether the forms agreed to the end of the session, so <c>applicationWillTerminate:</c> closes them.</summary>
  private static bool _sessionEnds;

  /// <summary>Gives <paramref name="app"/> the delegate, unless the application has set one of its own.</summary>
  internal static void Install(nint app) {
    if (CocoaRuntime.SendPointer(app, CocoaRuntime.sel_registerName("delegate")) != 0)
      return;

    if (_delegate == 0)
      _delegate = Create();
    if (_delegate != 0)
      CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("setDelegate:"), _delegate);
  }

  /// <summary>Whether a <c>kAEQuitReason</c> code means the session ends; <c>kAEQuitAll</c> and 0 (none) do not.</summary>
  internal static bool IsSessionEnd(uint reason) => reason is
    0x6C6F676F     // 'logo', kAELogOut
    or 0x726C676F  // 'rlgo', kAEReallyLogOut
    or 0x72727374  // 'rrst', kAEShowRestartDialog
    or 0x72657374  // 'rest', kAERestart
    or 0x7273646E  // 'rsdn', kAEShowShutdownDialog
    or 0x73687574; // 'shut', kAEShutDown

  private static nint Create() {
    var superclass = CocoaRuntime.objc_getClass("NSObject");
    var created = superclass == 0 ? 0 : CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsApplicationDelegate", 0);
    if (created == 0)
      return 0;

    // "Q@:@": answers an NSApplicationTerminateReply, takes self, _cmd and the application; "v@:@": the notification.
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("applicationShouldTerminate:"),
        (nint)(delegate* unmanaged<nint, nint, nint, nint>)&ShouldTerminate, "Q@:@");
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("applicationWillTerminate:"),
        (nint)(delegate* unmanaged<nint, nint, nint, void>)&WillTerminate, "v@:@");
    CocoaRuntime.objc_registerClassPair(created);

    var allocated = CocoaRuntime.SendPointer(created, CocoaRuntime.sel_registerName("alloc"));
    return allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
  }

  /// <summary>The reason the quit Apple event being handled gives, or 0 without one.</summary>
  private static uint CurrentQuitReason() {
    var manager = CocoaRuntime.SendToClass("NSAppleEventManager", "sharedAppleEventManager");
    var quit = manager == 0 ? 0 : CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("currentAppleEvent"));
    var reason = quit == 0 ? 0 : CocoaRuntime.SendPointer(quit, CocoaRuntime.sel_registerName("attributeDescriptorForKeyword:"), _QuitReason);
    if (reason == 0)
      return 0;

    // The attribute is an enumerator, but one sent as a plain type code reads the same.
    var code = (uint)CocoaRuntime.SendInteger(reason, CocoaRuntime.sel_registerName("enumCodeValue"));
    return code != 0 ? code : (uint)CocoaRuntime.SendInteger(reason, CocoaRuntime.sel_registerName("typeCodeValue"));
  }

  [UnmanagedCallersOnly]
  private static nint ShouldTerminate(nint self, nint selector, nint app) {
    try {
      using var held = CocoaLifetime.Hold();
      _sessionEnds = false;
      if (!IsSessionEnd(CurrentQuitReason()))
        return _TerminateNow;

      _sessionEnds = Application.QuerySessionEnd();
      return _sessionEnds ? _TerminateNow : _TerminateCancel;
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return _TerminateCancel;
  }

  [UnmanagedCallersOnly]
  private static void WillTerminate(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      if (_sessionEnds)
        Application.EndSession(loopReturns: false);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }
}
