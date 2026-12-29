using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// Tray balloon tips as user notifications, through <c>NSUserNotificationCenter</c>: posted without a
/// permission prompt and reported back through a delegate built at run time, like
/// <see cref="CocoaAction"/>. The delegate's methods are <see cref="UnmanagedCallersOnlyAttribute"/> statics
/// that find the icon through a static map by notification pointer — no closures cross the boundary.
/// </summary>
/// <remarks>
/// The centre exists only for an application with a bundle identifier, so a process started from a
/// terminal gets none and <see cref="Deliver"/> shows nothing. <c>shouldPresentNotification:</c> answers
/// yes, so the notification shows while the application is in front, as a tray balloon would.
/// </remarks>
internal static unsafe class CocoaNotifications {
  private static readonly ConcurrentDictionary<nint, (Action Shown, Action Clicked)> _routes = new();
  private static nint _delegate;

  /// <summary>Posts a notification and returns it retained (release with <see cref="Remove"/>), or 0 when
  /// the application cannot post one.</summary>
  internal static nint Deliver(string title, string text, ToolTipIcon icon, Action shown, Action clicked) {
    var center = Center();
    if (center == 0)
      return 0;

    var allocated = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSUserNotification"), CocoaRuntime.sel_registerName("alloc"));
    var note = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
    if (note == 0)
      return 0;

    SetString(note, "setTitle:", title);
    SetString(note, "setInformativeText:", text);
    if (IconName(icon) is { } name) {
      var nameString = CocoaRuntime.NSString(name);
      var image = nameString == 0 ? 0 : CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSImage"), CocoaRuntime.sel_registerName("imageNamed:"), nameString);
      if (nameString != 0)
        CocoaNative.CFRelease(nameString);

      if (image != 0)
        CocoaRuntime.SendVoid(note, CocoaRuntime.sel_registerName("setContentImage:"), image);
    }

    _routes[note] = (shown, clicked);
    CocoaRuntime.SendVoid(center, CocoaRuntime.sel_registerName("deliverNotification:"), note);
    return note;
  }

  /// <summary>Takes a notification off the screen, stops routing it and releases it.</summary>
  internal static void Remove(nint note) {
    _routes.TryRemove(note, out _);
    if (Center() is not 0 and var center)
      CocoaRuntime.SendVoid(center, CocoaRuntime.sel_registerName("removeDeliveredNotification:"), note);

    CocoaRuntime.SendVoid(note, CocoaRuntime.sel_registerName("release"));
  }

  /// <summary>The system image a balloon icon shows as, or <see langword="null"/> for none.</summary>
  internal static string? IconName(ToolTipIcon icon) => icon switch {
    ToolTipIcon.Info => "NSInfo",
    ToolTipIcon.Warning or ToolTipIcon.Error => "NSCaution",
    _ => null,
  };

  private static void SetString(nint target, string selector, string value) {
    var text = CocoaRuntime.NSString(value);
    if (text == 0)
      return;

    CocoaRuntime.SendVoid(target, CocoaRuntime.sel_registerName(selector), text);
    CocoaNative.CFRelease(text);
  }

  /// <summary>The default centre with this toolkit's delegate on it, or 0 without a bundle identifier.</summary>
  private static nint Center() {
    if (!CocoaRuntime.Available)
      return 0;

    var center = CocoaRuntime.SendToClass("NSUserNotificationCenter", "defaultUserNotificationCenter");
    if (center == 0)
      return 0;

    if (_delegate == 0 && CreateDelegate() is not 0 and var created) {
      _delegate = created;
      CocoaRuntime.SendVoid(center, CocoaRuntime.sel_registerName("setDelegate:"), created);
    }

    return center;
  }

  private static nint CreateDelegate() {
    var superclass = CocoaRuntime.objc_getClass("NSObject");
    if (superclass == 0)
      return 0;

    var created = CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsNotificationDelegate", 0);
    if (created == 0)
      return 0;

    // "v@:@@": returns void, takes self, _cmd, the centre and the notification; "c@:@@" returns a BOOL.
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("userNotificationCenter:didDeliverNotification:"),
        (nint)(delegate* unmanaged<nint, nint, nint, nint, void>)&Delivered, "v@:@@");
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("userNotificationCenter:didActivateNotification:"),
        (nint)(delegate* unmanaged<nint, nint, nint, nint, void>)&Activated, "v@:@@");
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("userNotificationCenter:shouldPresentNotification:"),
        (nint)(delegate* unmanaged<nint, nint, nint, nint, byte>)&ShouldPresent, "c@:@@");
    CocoaRuntime.objc_registerClassPair(created);

    var allocated = CocoaRuntime.SendPointer(created, CocoaRuntime.sel_registerName("alloc"));
    return allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
  }

  [UnmanagedCallersOnly]
  private static void Delivered(nint self, nint selector, nint center, nint note) {
    try {
      using var held = CocoaLifetime.Hold();
      if (_routes.TryGetValue(note, out var route))
        route.Shown();
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void Activated(nint self, nint selector, nint center, nint note) {
    try {
      using var held = CocoaLifetime.Hold();
      if (_routes.TryGetValue(note, out var route))
        route.Clicked();
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static byte ShouldPresent(nint self, nint selector, nint center, nint note) {
    try {
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }
}
