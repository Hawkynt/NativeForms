using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>What a window's delegate heard, as <see cref="ICocoaWindowDelegateTarget.OnWindowNotice"/> passes it on.</summary>
internal enum CocoaWindowNotice : byte {
  /// <summary><c>windowWillMove:</c> — the user is about to drag the window.</summary>
  WillMove,

  /// <summary><c>windowDidMove:</c> — the frame's origin changed.</summary>
  DidMove,

  /// <summary><c>windowDidResize:</c> — the frame's size changed.</summary>
  DidResize,

  /// <summary><c>windowWillStartLiveResize:</c> — the user is about to resize the window by its frame.</summary>
  WillStartLiveResize,

  /// <summary><c>windowDidEndLiveResize:</c> — that resize is over.</summary>
  DidEndLiveResize,

  /// <summary><c>windowDidBecomeKey:</c> — the window takes the keyboard: it is the active window now.</summary>
  DidBecomeKey,

  /// <summary><c>windowDidResignKey:</c> — another window took the keyboard.</summary>
  DidResignKey,

  /// <summary><c>windowDidChangeBackingProperties:</c> — the window moved to a display of another scale.</summary>
  DidChangeBackingProperties,
}

/// <summary>Something that wants to hear what AppKit tells a window's delegate.</summary>
internal interface ICocoaWindowDelegateTarget {
  /// <summary>The window's delegate received <paramref name="notice"/>.</summary>
  void OnWindowNotice(CocoaWindowNotice notice);
}

/// <summary>
/// The object AppKit tells about a window's moves and resizes: an <c>NSWindowDelegate</c> built at run
/// time, one per window (#162).
/// </summary>
/// <remarks>
/// <para>
/// The delegate methods are the only place AppKit announces that the user is about to drag a window or
/// resize it — <c>NSWindow</c> has no method to override for either. They want an object, and there is no
/// managed instance Objective-C can message, so the class is built with <c>objc_allocateClassPair</c>
/// and its methods are <see cref="UnmanagedCallersOnlyAttribute"/> statics, the shape
/// <see cref="CocoaAction"/> uses. The peer comes back out of a static map keyed by the delegate.
/// </para>
/// <para>
/// A window does not retain its delegate, so the delegate is owned here until <see cref="Detach"/>
/// takes it off the window again and releases it.
/// </para>
/// </remarks>
internal static unsafe class CocoaWindowDelegate {
  /// <summary>The runtime class, built on first use.</summary>
  private static nint _class;

  /// <summary>Whom each delegate reports to, by delegate pointer.</summary>
  private static readonly ConcurrentDictionary<nint, ICocoaWindowDelegateTarget> _targets = new();

  /// <summary>Makes a delegate reporting to <paramref name="target"/> the delegate of <paramref name="window"/>; answers it, or zero.</summary>
  internal static nint Attach(nint window, ICocoaWindowDelegateTarget target) {
    EnsureClass();
    if (_class == 0 || window == 0)
      return 0;

    var allocated = CocoaRuntime.SendPointer(_class, CocoaRuntime.sel_registerName("alloc"));
    var created = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
    if (created == 0)
      return 0;

    _targets[created] = target;
    CocoaRuntime.SendVoid(window, CocoaRuntime.sel_registerName("setDelegate:"), created);
    return created;
  }

  /// <summary>Takes <paramref name="created"/> off <paramref name="window"/> and lets it go.</summary>
  internal static void Detach(nint window, nint created) {
    if (created == 0)
      return;

    if (window != 0)
      CocoaRuntime.SendVoid(window, CocoaRuntime.sel_registerName("setDelegate:"), 0);

    _targets.TryRemove(created, out _);
    CocoaTyping.Forget(created);
    CocoaLifetime.Release(created);
  }

  private static void EnsureClass() {
    if (_class != 0 || !CocoaRuntime.Available)
      return;

    var superclass = CocoaRuntime.objc_getClass("NSObject");
    if (superclass == 0)
      return;

    var created = CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsWindowDelegate", 0);
    if (created == 0)
      return;

    // "v@:@": returns void, takes self, _cmd and the NSNotification.
    Add(created, "windowWillMove:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&WillMove);
    Add(created, "windowDidMove:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidMove);
    Add(created, "windowDidResize:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidResize);
    Add(created, "windowWillStartLiveResize:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&WillStartLiveResize);
    Add(created, "windowDidEndLiveResize:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidEndLiveResize);
    Add(created, "windowDidBecomeKey:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidBecomeKey);
    Add(created, "windowDidResignKey:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidResignKey);
    Add(created, "windowDidChangeBackingProperties:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DidChangeBackingProperties);

    // "@@:@@": answers an object, takes self, _cmd, the window and the object about to be edited.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("windowWillReturnFieldEditor:toObject:"),
        (nint)(delegate* unmanaged<nint, nint, nint, nint, nint>)&FieldEditor,
        "@@:@@");
    CocoaRuntime.objc_registerClassPair(created);
    _class = created;

    static void Add(nint cls, string selector, nint implementation)
        => CocoaRuntime.class_addMethod(cls, CocoaRuntime.sel_registerName(selector), implementation, "v@:@");
  }

  private static void Notify(nint self, CocoaWindowNotice notice) {
    try {
      if (_targets.TryGetValue(self, out var target))
        target.OnWindowNotice(notice);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>The field editor a box's field types through (<see cref="CocoaTyping"/>), or nil for AppKit's own.</summary>
  [UnmanagedCallersOnly]
  private static nint FieldEditor(nint self, nint selector, nint window, nint client) {
    try {
      return CocoaTyping.FieldEditorFor(self, client);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly]
  private static void WillMove(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.WillMove);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidMove(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidMove);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidResize(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidResize);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void WillStartLiveResize(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.WillStartLiveResize);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidEndLiveResize(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidEndLiveResize);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidBecomeKey(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidBecomeKey);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidResignKey(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidResignKey);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly]
  private static void DidChangeBackingProperties(nint self, nint selector, nint notification) {
    try {
      using var held = CocoaLifetime.Hold();
      Notify(self, CocoaWindowNotice.DidChangeBackingProperties);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }
}
