using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK side of a <see cref="NotifyIcon"/>: no tray icon, but its notifications. A tray needs the
/// StatusNotifier protocol (<c>GtkStatusIcon</c> is deprecated and missing from many desktops), tracked in
/// <c>docs/PRD.md</c> §7.7, so showing the icon still throws. A balloon tip does not need the tray: it is
/// a desktop notification sent to <c>org.freedesktop.Notifications</c> on the session bus, which every
/// Linux desktop's notification server implements.
/// </summary>
/// <remarks>
/// The bus is reached through GIO's own D-Bus client, asynchronously, so a missing notification server
/// never blocks the loop. The reply and the server's <c>ActionInvoked</c>/<c>NotificationClosed</c> signals
/// arrive on the main context as <see cref="UnmanagedCallersOnlyAttribute"/> callbacks, and find their
/// peer through static maps by call token and notification id — no delegates cross the boundary.
/// </remarks>
internal sealed unsafe partial class GtkNotifyIconPeer : INotifyIconPeer {
  private const string Service = "org.freedesktop.Notifications";
  private const string ObjectPath = "/org/freedesktop/Notifications";

  /// <summary>The action the server invokes when the notification itself is clicked.</summary>
  private const string DefaultAction = "default";

  internal const string TrayNotSupported = "Tray icons are not supported by the GTK backend yet: GtkStatusIcon is deprecated and the "
      + "StatusNotifier (D-Bus) integration is tracked in docs/PRD.md §7.7. ShowBalloonTip works without one.";

  private static readonly ConcurrentDictionary<nint, GtkNotifyIconPeer> _pending = new();
  private static readonly ConcurrentDictionary<uint, GtkNotifyIconPeer> _shown = new();
  private static nint _bus;
  private static bool _subscribed;
  private static long _nextToken;

  /// <summary>The id of this icon's notification on screen, which the next one replaces; 0 for none.</summary>
  private uint _current;
  private bool _disposed;

  /// <inheritdoc/>
  public event EventHandler? Click { add { } remove { } }

  /// <inheritdoc/>
  public event EventHandler? DoubleClick { add { } remove { } }

  /// <inheritdoc/>
  public event EventHandler? BalloonTipShown;

  /// <inheritdoc/>
  public event EventHandler? BalloonTipClicked;

  /// <inheritdoc/>
  public event EventHandler? BalloonTipClosed;

  /// <inheritdoc/>
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) { }

  /// <inheritdoc/>
  public void SetToolTip(string text) { }

  /// <inheritdoc/>
  /// <exception cref="NotSupportedException">Showing the icon: there is no tray surface yet.</exception>
  public void SetVisible(bool visible) {
    if (visible)
      throw new NotSupportedException(TrayNotSupported);
  }

  /// <inheritdoc/>
  public void ShowBalloonTip(string title, string text, ToolTipIcon icon, int timeout) {
    if (_disposed || Bus() is not (not 0 and var bus))
      return;

    EnsureSubscribed(bus);
    var token = (nint)Interlocked.Increment(ref _nextToken);
    _pending[token] = this;
    var parameters = BuildNotify(AppDomain.CurrentDomain.FriendlyName, _current, IconName(icon), title, text, timeout > 0 ? timeout : -1);
    NativeMethods.g_dbus_connection_call(bus, Service, ObjectPath, Service, "Notify", parameters, 0, 0, -1, 0, (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)OnNotifiedPointer, token);
  }

  /// <inheritdoc/>
  public void Dispose() {
    _disposed = true;
    if (_current != 0)
      _shown.TryRemove(_current, out _);

    _current = 0;
  }

  /// <summary>The freedesktop icon name for a balloon icon, or empty for none.</summary>
  internal static string IconName(ToolTipIcon icon) => icon switch {
    ToolTipIcon.Info => "dialog-information",
    ToolTipIcon.Warning => "dialog-warning",
    ToolTipIcon.Error => "dialog-error",
    _ => string.Empty,
  };

  /// <summary>
  /// The floating <c>(susssasa{sv}i)</c> arguments of <c>Notify</c>: application name, the id it replaces,
  /// icon name, summary, body, the <c>default</c> action that makes the body clickable (servers do not
  /// label it), no hints, and the
  /// expiry in milliseconds (-1 for the server's default).
  /// </summary>
  internal static nint BuildNotify(string application, uint replaces, string icon, string title, string body, int expire) {
    var actions = stackalloc nint[2] { NativeMethods.g_variant_new_string(DefaultAction), NativeMethods.g_variant_new_string(string.Empty) };
    var hintType = NativeMethods.g_variant_type_new("{sv}");
    var hints = NativeMethods.g_variant_new_array(hintType, null, 0);
    NativeMethods.g_variant_type_free(hintType);
    var arguments = stackalloc nint[8] {
      NativeMethods.g_variant_new_string(application),
      NativeMethods.g_variant_new_uint32(replaces),
      NativeMethods.g_variant_new_string(icon),
      NativeMethods.g_variant_new_string(title),
      NativeMethods.g_variant_new_string(body),
      NativeMethods.g_variant_new_array(0, actions, 2),
      hints,
      NativeMethods.g_variant_new_int32(expire),
    };
    return NativeMethods.g_variant_new_tuple(arguments, 8);
  }

  /// <summary>The session bus, connected on first use; 0 when there is none.</summary>
  private static nint Bus() {
    if (_bus != 0)
      return _bus;

    var bus = NativeMethods.g_bus_get_sync(NativeMethods.G_BUS_TYPE_SESSION, 0, out var error);
    if (error != 0)
      NativeMethods.g_error_free(error);

    return _bus = bus;
  }

  /// <summary>Listens once per process for the server's click and close signals.</summary>
  private static void EnsureSubscribed(nint bus) {
    if (_subscribed)
      return;

    _subscribed = true;
    NativeMethods.g_dbus_connection_signal_subscribe(bus, null, Service, null, ObjectPath, null, 0, (delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, void>)OnSignalPointer, 0, 0);
  }

  /// <summary>The <c>Notify</c> reply: the notification is up, under the id it returned.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnNotified(nint source, nint result, nint token) {
    try {
      var reply = NativeMethods.g_dbus_connection_call_finish(source, result, out var error);
      if (error != 0)
        NativeMethods.g_error_free(error);

      if (!_pending.TryRemove(token, out var peer) || reply == 0) {
        if (reply != 0)
          NativeMethods.g_variant_unref(reply);

        return;
      }

      var id = FirstUInt32(reply);
      NativeMethods.g_variant_unref(reply);
      if (peer._disposed || id == 0)
        return;

      peer.BalloonTipShown?.Invoke(peer, EventArgs.Empty);
      if (TakeEarly(id, out var clicked)) {
        peer.Finish(id, clicked);
        return;
      }

      peer._current = id;
      _shown[id] = peer;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>A signal from the notification server: a click on one of ours, or one of ours went away.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnSignal(nint connection, nint sender, nint objectPath, nint interfaceName, nint signalName, nint parameters, nint userData) {
    try {
      var name = Marshal.PtrToStringUTF8(signalName);
      if (name is not ("ActionInvoked" or "NotificationClosed") || parameters == 0)
        return;

      // Either way the notification is done with: a click closes it too, and WinForms reports a clicked
      // balloon only as clicked.
      var id = FirstUInt32(parameters);
      var clicked = name == "ActionInvoked";
      if (_shown.TryRemove(id, out var peer))
        peer.Finish(id, clicked);
      else
        RememberEarly(id, clicked);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Raises the end of notification <paramref name="id"/>: clicked, or closed.</summary>
  private void Finish(uint id, bool clicked) {
    if (_current == id)
      _current = 0;

    if (clicked)
      this.BalloonTipClicked?.Invoke(this, EventArgs.Empty);
    else
      this.BalloonTipClosed?.Invoke(this, EventArgs.Empty);
  }

  // A server may close a notification before the reply that names it is dispatched (one that shows it
  // somewhere else at once does). The last few endings of unknown ids are kept so the reply can still
  // report them; a small ring, since every other application's notifications end here too.
  private const int _EarlyCapacity = 16;
  private static readonly uint[] _earlyIds = new uint[_EarlyCapacity];
  private static readonly bool[] _earlyClicked = new bool[_EarlyCapacity];
  private static int _earlyNext;

  private static void RememberEarly(uint id, bool clicked) {
    _earlyIds[_earlyNext] = id;
    _earlyClicked[_earlyNext] = clicked;
    _earlyNext = (_earlyNext + 1) % _EarlyCapacity;
  }

  /// <summary>Takes a remembered early ending of <paramref name="id"/>, if there is one.</summary>
  private static bool TakeEarly(uint id, out bool clicked) {
    for (var i = 0; i < _EarlyCapacity; ++i)
      if (_earlyIds[i] == id) {
        _earlyIds[i] = 0;
        clicked = _earlyClicked[i];
        return true;
      }

    clicked = false;
    return false;
  }

  /// <summary>The first child of a tuple, read as a <c>u</c>.</summary>
  private static uint FirstUInt32(nint tuple) {
    var child = NativeMethods.g_variant_get_child_value(tuple, 0);
    if (child == 0)
      return 0;

    var value = NativeMethods.g_variant_get_uint32(child);
    NativeMethods.g_variant_unref(child);
    return value;
  }
}
