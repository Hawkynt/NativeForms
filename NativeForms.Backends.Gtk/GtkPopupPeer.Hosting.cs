using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// A popup whose controls the user works in (#1037). A GTK_WINDOW_POPUP never gets the display server's keyboard focus:
// that stays with the window it belongs to. So when a widget on the popup takes the focus, the popup's toplevel is told
// it has it, the owner's focused widget that it lost it, and the keys the owner receives are passed on, as GtkTreeView
// does for its search entry. All of it is undone when the focus goes back into the owner or the popup hides.
internal sealed partial class GtkPopupPeer {
  /// <summary>The <c>GtkWindow</c> the popup belongs to, or zero.</summary>
  private readonly nint _owner;

  /// <summary>The open popups that host controls, deepest last.</summary>
  private static readonly List<GtkPopupPeer> _hosting = [];

  /// <summary>The popup the last pointer grab was taken for, while it stands.</summary>
  private static GtkPopupPeer? _grabHolder;

  /// <summary>The popup a hosted widget has the keyboard in.</summary>
  private static GtkPopupPeer? _keyboardHolder;

  /// <summary>The ids of the handlers on the owner while this popup has the keyboard.</summary>
  private (nuint SetFocus, nuint KeyPress, nuint KeyRelease, nuint FocusOut) _ownerHandlers;

  private bool _watchesFocus;

  /// <inheritdoc/>
  public bool HostsControls { get; set; }

  /// <inheritdoc/>
  private protected override bool IgnoresPointerOf(nint window) => this.HostsControls && window != NativeMethods.gtk_widget_get_window(_widget);

  private bool HasKeyboard => ReferenceEquals(_keyboardHolder, this);

  /// <summary>Shows the popup with only the widgets that are to show, its own canvas holding the popup's focus until a hosted widget takes it.</summary>
  private void ShowHosting() {
    if (!_watchesFocus) {
      _watchesFocus = true;
      unsafe {
        NativeMethods.g_signal_connect_data(
            _window, "set-focus", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnPopupSetFocus, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      }
    }

    NativeMethods.gtk_window_set_focus(_window, _widget);
    NativeMethods.gtk_widget_show(_widget);
    NativeMethods.gtk_widget_show(_window);
    if (!_hosting.Contains(this))
      _hosting.Add(this);
  }

  /// <summary>Tells the hosting popups below that the grab now goes to this one, which a control on them may have opened.</summary>
  private void AnnounceGrab() {
    foreach (var popup in _hosting)
      if (!ReferenceEquals(popup, this) && popup._grabbed)
        popup._expectGrabBroken = true;

    _grabHolder = this;
  }

  /// <summary>Gives the grab back to the deepest hosting popup that is still open.</summary>
  private void HandGrabBack() {
    if (!ReferenceEquals(_grabHolder, this))
      return;

    _grabHolder = null;
    if (_hosting.Count > 0 && _hosting[^1] is { LightDismiss: true, _shown: true } below)
      below.TakeGrab();
  }

  /// <summary>Whether a broken grab went to a window of this application (a hosted entry's menu, a combo box list): no dismissal.</summary>
  private unsafe bool GrabStaysInside(nint eventPtr) => this.HostsControls && ((GdkEventGrabBroken*)eventPtr)->GrabWindow != 0;

  private void TakeKeyboard() {
    if (this.HasKeyboard || !_shown)
      return;

    _keyboardHolder?.ReleaseKeyboard(restore: false);
    _keyboardHolder = this;
    if (_owner != 0) {
      var data = GCHandle.ToIntPtr(_selfHandle);
      unsafe {
        _ownerHandlers = (
            NativeMethods.g_signal_connect_data(_owner, "set-focus", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnOwnerSetFocus, data, 0, 0),
            NativeMethods.g_signal_connect_data(_owner, "key-press-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnOwnerKey, data, 0, 0),
            NativeMethods.g_signal_connect_data(_owner, "key-release-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnOwnerKey, data, 0, 0),
            NativeMethods.g_signal_connect_data(_owner, "focus-out-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnOwnerFocusOut, data, 0, 0));
      }

      var focused = NativeMethods.gtk_window_get_focus(_owner);
      if (focused != 0 && GtkPopupNative.gtk_widget_has_focus(focused) != 0)
        SendFocus(focused, gained: false);

      // An owner that closes the popup because it lost the focus has released the keyboard again.
      if (!this.HasKeyboard)
        return;
    }

    SendFocus(_window, gained: true);
  }

  /// <summary>Takes the keyboard from the hosted widget; with <paramref name="restore"/> the owner's focused widget gets it back.</summary>
  private void ReleaseKeyboard(bool restore) {
    if (!this.HasKeyboard)
      return;

    _keyboardHolder = null;
    if (_owner != 0) {
      GtkPopupNative.g_signal_handler_disconnect(_owner, _ownerHandlers.SetFocus);
      GtkPopupNative.g_signal_handler_disconnect(_owner, _ownerHandlers.KeyPress);
      GtkPopupNative.g_signal_handler_disconnect(_owner, _ownerHandlers.KeyRelease);
      GtkPopupNative.g_signal_handler_disconnect(_owner, _ownerHandlers.FocusOut);
      _ownerHandlers = default;
    }

    SendFocus(_window, gained: false);
    NativeMethods.gtk_window_set_focus(_window, _widget);
    if (!restore || _owner == 0 || GtkPopupNative.gtk_window_has_toplevel_focus(_owner) == 0)
      return;

    var focused = NativeMethods.gtk_window_get_focus(_owner);
    if (focused != 0 && GtkPopupNative.gtk_widget_has_focus(focused) == 0)
      SendFocus(focused, gained: true);
  }

  /// <summary>Tells a widget, or a toplevel and through it its focus widget, that it gained or lost the keyboard.</summary>
  private static unsafe void SendFocus(nint widget, bool gained) {
    var window = NativeMethods.gtk_widget_get_window(widget);
    if (window == 0)
      return;

    var evt = GtkKeyNative.gdk_event_new(12); // GDK_FOCUS_CHANGE
    var focus = (GdkEventFocus*)evt;
    focus->Window = NativeMethods.g_object_ref(window); // the event owns a reference, released by gdk_event_free
    focus->SendEvent = 1;
    focus->In = (short)(gained ? 1 : 0);
    if (GtkMessageNative.gtk_widget_is_toplevel(widget) != 0)
      GtkPopupNative.gtk_widget_event(widget, evt);
    else
      GtkPopupNative.gtk_widget_send_focus_change(widget, evt);

    NativeMethods.gdk_event_free(evt);
  }

  /// <summary>
  /// Escape while a hosted widget has the keyboard: the widget sees it first, and may keep it. Otherwise it dismisses a
  /// popup that dismisses itself. Always answers the key as handled, as the widget has had it.
  /// </summary>
  private void EscapeInHosted(nint eventPtr) {
    if (GtkPopupNative.gtk_window_propagate_key_event(_window, eventPtr) == 0 && this.LightDismiss)
      this.Dismiss();
  }

  /// <summary>Native "set-focus" on the popup: a hosted widget was focused, by a click or by code.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnPopupSetFocus(nint window, nint widget, nint userData) {
    try {
      if (PopupFromData(userData) is { } peer && widget != 0 && widget != peer._widget)
        peer.TakeKeyboard();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "set-focus" on the owner: one of its widgets is focused again, by a click or by code.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnOwnerSetFocus(nint window, nint widget, nint userData) {
    try {
      if (widget != 0)
        PopupFromData(userData)?.ReleaseKeyboard(restore: false);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native key events of the owner, which has the display server's focus: they belong to the hosted widget.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnOwnerKey(nint window, nint eventPtr, nint userData) {
    try {
      if (PopupFromData(userData) is not { HasKeyboard: true } peer)
        return 0;

      GtkPopupNative.gtk_widget_event(peer._window, eventPtr);
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "focus-out-event" of the owner: the user went to another window, and the hosted widget loses the keyboard too.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnOwnerFocusOut(nint window, nint eventPtr, nint userData) {
    try {
      PopupFromData(userData)?.ReleaseKeyboard(restore: false);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct GdkEventFocus {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public short In;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct GdkEventGrabBroken {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public int Keyboard;
    public int Implicit;
    public nint GrabWindow;
  }
}

internal static partial class GtkPopupNative {
  private const string Gtk = "libgtk-3.so.0";

  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_event(nint widget, nint gdkEvent);

  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_send_focus_change(nint widget, nint gdkEvent);

  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_has_focus(nint widget);

  [LibraryImport(Gtk)]
  internal static partial int gtk_window_has_toplevel_focus(nint window);

  /// <summary>Offers a key event to the window's focus widget and its parents, as the window does itself.</summary>
  [LibraryImport(Gtk)]
  internal static partial int gtk_window_propagate_key_event(nint window, nint gdkEvent);

  [LibraryImport("libgobject-2.0.so.0")]
  internal static partial void g_signal_handler_disconnect(nint instance, nuint handler);
}
