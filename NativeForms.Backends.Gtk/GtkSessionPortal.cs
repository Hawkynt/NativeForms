using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The end of the session as a sandboxed application hears of it (#1026): a monitor of the desktop portal's
/// <c>org.freedesktop.portal.Inhibit</c>, since a sandbox hides the session managers <see cref="GtkSessionManager"/> knows.
/// </summary>
/// <remarks>
/// <para>
/// The interface is the one <c>GtkApplication</c> uses (<c>gtk/gtkapplication-dbus.c</c>, LGPL 2.1 or later), documented with
/// the portal (<c>org.freedesktop.portal.Inhibit.xml</c>). <c>StateChanged</c> carries the state: running, asking, ending.
/// The answer, <c>QueryEndResponse</c>, has no room for a refusal; an application refuses by inhibiting the log-out
/// first, and lifts that when the session goes on.
/// </para>
/// <para>
/// The portal waits about a second and then goes on without the answer. So the log-out is also inhibited when the forms
/// take longer, a "save changes?" for instance, and released again once they agree.
/// </para>
/// </remarks>
internal static unsafe partial class GtkSessionPortal {
  private const string _Name = "org.freedesktop.portal.Desktop";
  private const string _Path = "/org/freedesktop/portal/desktop";
  private const string _Interface = "org.freedesktop.portal.Inhibit";
  private const uint _Running = 1, _QueryEnd = 2, _Ending = 3;

  /// <summary>How long the forms may take before the log-out is inhibited; the portals wait 1000 and 1500 ms.</summary>
  private const uint _Patience = 500;

  private enum Hold {
    None,

    /// <summary><c>Inhibit</c> is on its way; the path to release it by is not known yet.</summary>
    Requested,

    /// <summary>To be released as soon as the path is known.</summary>
    Unwanted,

    /// <summary>The log-out is inhibited.</summary>
    Held,
  }

  /// <summary>Test seam: whether the application counts as sandboxed; null looks.</summary>
  internal static bool? SandboxedForTest;

  /// <summary>Counts the monitors, so an answer to a closed one is told from an answer to the open one.</summary>
  private static nint _run;

  private static nint _bus;
  private static uint _subscription;
  private static string? _session;
  private static uint _state;
  private static bool _screenSaver;
  private static bool _asking;
  private static bool _calledOff;
  private static bool _owed;
  private static uint _timer;
  private static Hold _hold;
  private static string? _request;

  /// <summary>Whether the application runs in Flatpak or Snap, or was told to use the portals as GTK applications are.</summary>
  internal static bool IsSandboxed
    => SandboxedForTest ?? (File.Exists("/.flatpak-info")
        || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SNAP"))
        || Environment.GetEnvironmentVariable("GTK_USE_PORTAL") == "1");

  /// <summary>Opens the monitor on <paramref name="bus"/>; <see cref="GtkSessionManager.OnNoPortal"/> hears when there is no such portal.</summary>
  internal static void Start(nint bus) {
    ++_run;
    _bus = bus;
    _state = _Running;
    _screenSaver = _calledOff = _owed = false;
    var token = $"nativeforms{Environment.ProcessId}_{_run}";

    // The portal derives the session's path from the caller and its token, so signals can be told apart from the first on.
    var caller = Marshal.PtrToStringUTF8(NativeMethods.g_dbus_connection_get_unique_name(bus)) ?? string.Empty;
    _session = $"{_Path}/session/{caller.TrimStart(':').Replace('.', '_')}/{token}";
    _subscription = NativeMethods.g_dbus_connection_signal_subscribe(bus, _Name, _Interface, "StateChanged", _Path, null, 0, (delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, void>)OnStateChangedPointer, _run, 0);
    var arguments = stackalloc nint[2] { NativeMethods.g_variant_new_string(string.Empty), Options("session_handle_token", token) };
    Call(_Path, _Interface, "CreateMonitor", NativeMethods.g_variant_new_tuple(arguments, 2), (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)OnMonitorCreatedPointer);
  }

  /// <summary>Closes the monitor and whatever still holds the log-out up.</summary>
  internal static void Stop() {
    if (_session is not { } session)
      return;

    Release();
    Unsubscribe();
    Call(session, "org.freedesktop.portal.Session", "Close", 0, null);
  }

  private static void Unsubscribe() {
    ++_run;
    StopTimer();
    if (_subscription != 0)
      NativeMethods.g_dbus_connection_signal_unsubscribe(_bus, _subscription);
    _subscription = 0;
    _session = null;
  }

  private static void Call(string path, string @interface, string method, nint arguments, delegate* unmanaged[Cdecl]<nint, nint, nint, void> callback)
    => Call(_bus, path, @interface, method, arguments, callback);

  private static void Call(nint bus, string path, string @interface, string method, nint arguments, delegate* unmanaged[Cdecl]<nint, nint, nint, void> callback)
    => NativeMethods.g_dbus_connection_call(bus, _Name, path, @interface, method, arguments, 0, 0, -1, 0, callback, _run);

  /// <summary>An <c>a{sv}</c> with one text in it.</summary>
  private static nint Options(string key, string value) {
    var entry = NativeMethods.g_variant_new_dict_entry(NativeMethods.g_variant_new_string(key), NativeMethods.g_variant_new_variant(NativeMethods.g_variant_new_string(value)));
    return NativeMethods.g_variant_new_array(0, &entry, 1);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnMonitorCreated(nint bus, nint result, nint run) {
    try {
      if (GtkSessionManager.ReadPath(NativeMethods.g_dbus_connection_call_finish(bus, result, out var error), error) is not null || run != _run)
        return;

      Unsubscribe();
      GtkSessionManager.OnNoPortal(bus);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnStateChanged(nint bus, nint sender, nint path, nint @interface, nint name, nint parameters, nint run) {
    try {
      if (run != _run || Marshal.PtrToStringUTF8(NativeMethods.g_variant_get_type_string(parameters)) != "(oa{sv})")
        return;

      var session = NativeMethods.g_variant_get_child_value(parameters, 0);
      var own = Marshal.PtrToStringUTF8(NativeMethods.g_variant_get_string(session, 0)) == _session;
      NativeMethods.g_variant_unref(session);
      if (!own)
        return;

      var details = NativeMethods.g_variant_get_child_value(parameters, 1);
      var state = Read(details, "session-state", "u", static v => NativeMethods.g_variant_get_uint32(v)) ?? _state;
      var screenSaver = Read(details, "screensaver-active", "b", static v => (uint)NativeMethods.g_variant_get_boolean(v)) is 1;
      NativeMethods.g_variant_unref(details);

      // The state comes along when only the screen was locked, too. KDE's portal never says "running" after a refused
      // log-out, so the same state again is the next one, unless it is the lock that changed.
      var locked = screenSaver != _screenSaver;
      _screenSaver = screenSaver;
      if (locked && state == _state)
        return;

      _state = state;
      switch (state) {
        case _Running:
          _calledOff = _asking;
          _owed = false;
          Release();
          break;
        case _QueryEnd when !_asking:
          Ask();
          break;
        case _Ending:
          Application.EndSession();
          break;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>A value of <paramref name="details"/> with the given type, or null.</summary>
  private static uint? Read(nint details, string key, string type, Func<nint, uint> read) {
    if (NativeMethods.g_variant_lookup_value(details, key, 0) is not (var value and not 0))
      return null;

    uint? result = Marshal.PtrToStringUTF8(NativeMethods.g_variant_get_type_string(value)) == type ? read(value) : null;
    NativeMethods.g_variant_unref(value);
    return result;
  }

  private static void Ask() {
    var run = _run;
    var ready = false;
    _asking = true;
    _calledOff = false;
    _timer = NativeMethods.g_timeout_add_full(NativeMethods.G_PRIORITY_DEFAULT, _Patience, OnPatienceOverPointer, 0, 0);
    try {
      ready = Application.QuerySessionEnd();
    } finally {
      _asking = false;
      if (run == _run) {
        StopTimer();
        if (!_calledOff) {
          if (ready)
            Release();
          else
            Inhibit();

          // The portal looks at the inhibitors once it has the answer, so that waits for the inhibitor to be in place.
          if (_hold is Hold.Requested or Hold.Unwanted)
            _owed = true;
          else
            Respond();
        }
      }
    }
  }

  private static void Respond() {
    var session = NativeMethods.g_variant_new_object_path(_session!);
    Call(_Path, _Interface, "QueryEndResponse", NativeMethods.g_variant_new_tuple(&session, 1), null);
  }

  private static void StopTimer() {
    if (_timer != 0)
      NativeMethods.g_source_remove(_timer);
    _timer = 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnPatienceOver(nint data) {
    try {
      _timer = 0;
      if (_asking && !_calledOff)
        Inhibit();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>Holds the log-out up, unless it is already.</summary>
  private static void Inhibit() {
    const uint Logout = 1;
    if (_hold is not Hold.None) {
      if (_hold == Hold.Unwanted)
        _hold = Hold.Requested;
      return;
    }

    _hold = Hold.Requested;
    var arguments = stackalloc nint[3] {
      NativeMethods.g_variant_new_string(string.Empty),
      NativeMethods.g_variant_new_uint32(Logout),
      Options("reason", AppDomain.CurrentDomain.FriendlyName),
    };
    Call(_Path, _Interface, "Inhibit", NativeMethods.g_variant_new_tuple(arguments, 3), (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)OnInhibitedPointer);
  }

  /// <summary>Lets the log-out go on again.</summary>
  private static void Release() => Release(_bus);

  private static void Release(nint bus) {
    switch (_hold) {
      case Hold.Requested:
        _hold = Hold.Unwanted;
        break;
      case Hold.Held:
        Call(bus, _request!, "org.freedesktop.portal.Request", "Close", 0, null);
        _hold = Hold.None;
        break;
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnInhibited(nint bus, nint result, nint run) {
    try {
      _request = GtkSessionManager.ReadPath(NativeMethods.g_dbus_connection_call_finish(bus, result, out var error), error);
      var unwanted = _hold == Hold.Unwanted;
      _hold = _request is null ? Hold.None : Hold.Held;
      if (unwanted)
        Release(bus); // the monitor may be closed by now

      if (!_owed || run != _run)
        return;

      _owed = false;
      Respond();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
