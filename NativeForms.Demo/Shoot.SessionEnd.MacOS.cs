using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Demo;

// The end of the session on macOS (#1009), posed by the application to itself: the quit Apple event a log-out sends,
// addressed to this process only, so the desktop session is never touched.
internal static partial class Shoot {
  /// <summary>Sends a log-out quit a form refuses and says whether the application stayed; counts a failure otherwise.</summary>
  public static string RefusedSessionEnd(Form form, ref int failures) {
    var reasons = new List<CloseReason>();
    EventHandler<FormClosingEventArgs> refuse = (_, e) => {
      reasons.Add(e.CloseReason);
      e.Cancel = true;
    };
    form.FormClosing += refuse;
    try {
      var sent = ShootMacOS.SendLogOutQuit();
      if (sent && reasons is [CloseReason.WindowsShutDown])
        return "session end: a log-out quit asked the form once with WindowsShutDown, and refusing it kept the application";

      ++failures;
      return $"session end: FAILED, sent {sent}, asked with [{string.Join(", ", reasons)}]";
    } finally {
      form.FormClosing -= refuse;
    }
  }

  /// <summary>Sends a log-out quit every form accepts: AppKit then ends the process, so this does not return when it works.</summary>
  public static void EndSession(Form form, Action<string> note) {
    form.FormClosed += (_, e) => note($"session end: the form closed with {e.CloseReason}");
    Application.ApplicationExit += (_, _) => note("session end: ApplicationExit raised, AppKit ends the process");
    ShootMacOS.SendLogOutQuit();
  }
}

internal static unsafe partial class ShootMacOS {
  /// <summary>Builds <c>aevt/quit</c> with <c>kAEQuitReason</c> = <c>kAEReallyLogOut</c>, sends it to this process and turns the loop.</summary>
  public static bool SendLogOutQuit() {
    var descriptor = objc_getClass("NSAppleEventDescriptor");
    if (descriptor == 0)
      return false;

    var self = Send(descriptor, sel_registerName("currentProcessDescriptor"));
    var quit = SendAppleEvent(descriptor, sel_registerName("appleEventWithEventClass:eventID:targetDescriptor:returnID:transactionID:"),
        0x61657674, 0x71756974, self, -1, 0); // 'aevt', 'quit', kAutoGenerateReturnID, kAnyTransactionID
    var reason = Send(descriptor, sel_registerName("descriptorWithEnumCode:"), 0x726C676F); // 'rlgo'
    if (quit == 0 || reason == 0)
      return false;

    Send(quit, sel_registerName("setAttributeDescriptor:forKeyword:"), reason, 0x7768793F); // 'why?'
    SendOptions(quit, sel_registerName("sendEventWithOptions:timeout:error:"), 1, 5, null); // NSAppleEventSendNoReply
    ShootInputMac.Drain();
    return true;
  }

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  private static partial nint SendAppleEvent(nint receiver, nint selector, nint eventClass, nint eventId, nint target, nint returnId, nint transactionId);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  private static partial nint SendOptions(nint receiver, nint selector, nint options, double timeout, nint* error);
}
