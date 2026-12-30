using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The desktop's session manager over D-Bus (#1009): while the loop runs the application is one of its clients, so it is
/// asked before the session ends and told when it does.
/// </summary>
/// <remarks>
/// <para>
/// The protocol is the one <c>GtkApplication</c> speaks (<c>gtk/gtkapplication-dbus.c</c>, LGPL 2.1 or later), which the
/// toolkit does not use because it runs <c>gtk_main</c> itself: <c>RegisterClient</c> on GNOME's manager (Cinnamon and MATE
/// own the same name) or Xfce's, then the client object's <c>QueryEndSession</c>, <c>EndSession</c> and <c>Stop</c>
/// signals, answered with <c>EndSessionResponse</c>. Unlike <c>GtkApplication</c>, which always agrees, a refused
/// <see cref="Form.FormClosing"/> answers <c>FALSE</c>.
/// </para>
/// <para>
/// Everything is asynchronous, so the start of the loop does not wait for the bus. Without a session bus or such a manager
/// <see cref="GtkXsmpClient"/> looks for one that speaks the older X protocol; without that too the session ends unannounced.
/// A sandboxed application asks the desktop portal first (<see cref="GtkSessionPortal"/>).
/// </para>
/// </remarks>
internal static unsafe partial class GtkSessionManager {
  private readonly record struct Service(string Name, string Path, string Manager, string Client);

  private static readonly Service[] _services = [
    new("org.gnome.SessionManager", "/org/gnome/SessionManager", "org.gnome.SessionManager", "org.gnome.SessionManager.ClientPrivate"),
    new("org.xfce.SessionManager", "/org/xfce/SessionManager", "org.xfce.Session.Manager", "org.xfce.Session.Client"),
  ];

  /// <summary>Test seam: the connection to use in place of the session bus, so a test never talks to the user's session.</summary>
  internal static nint BusForTest;

  /// <summary>The id the session manager started the application under; GDK takes it out of the environment, so it is read before <c>gtk_init</c>.</summary>
  internal static string? AutostartId;

  /// <summary>Counts the loops, so an answer to one that has ended is told from an answer to the running one.</summary>
  private static nint _run;

  private static int _service;
  private static nint _bus;
  private static string? _client;
  private static uint _subscription;

  /// <summary>Registers with the session manager; the answer arrives on the loop.</summary>
  internal static void Start() {
    ++_run;
    _service = 0;
    if (BusForTest != 0)
      Connect(BusForTest);
    else if (GtkXsmpClient.ManagerForTest is null && HasSessionBus())
      NativeMethods.g_bus_get(NativeMethods.G_BUS_TYPE_SESSION, 0, (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)OnBusPointer, _run);
    else
      GtkXsmpClient.Start();
  }

  /// <summary>Leaves the session manager again, so it does not ask an application that no longer runs a loop.</summary>
  internal static void Stop() {
    ++_run;
    GtkXsmpClient.Stop();
    GtkSessionPortal.Stop();
    Unsubscribe();
    if (_client is { } client)
      Unregister(_bus, client);
    _client = null;

    if (_bus != 0 && _bus != BusForTest)
      NativeMethods.g_object_unref(_bus);
    _bus = 0;
  }

  /// <summary>Looks for who announces the end of the session on <paramref name="bus"/>: in a sandbox the portal first.</summary>
  private static void Connect(nint bus) {
    _bus = bus;
    if (GtkSessionPortal.IsSandboxed)
      GtkSessionPortal.Start(bus);
    else
      Register(bus);
  }

  /// <summary>There is no portal that announces it: a sandbox may still let the session manager through.</summary>
  internal static void OnNoPortal(nint bus) => Register(bus);

  /// <summary>Whether there is a session bus to connect to: without one GIO would try to launch it.</summary>
  private static bool HasSessionBus()
    => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS"))
       || Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime && File.Exists(Path.Combine(runtime, "bus"));

  /// <summary>
  /// Asks the session manager tried next to take the application as a client. The signals are subscribed first, for every
  /// client's path since the own one is not known yet: one sent right after the answer would otherwise be missed.
  /// </summary>
  private static void Register(nint bus) {
    var service = _services[_service];
    _subscription = NativeMethods.g_dbus_connection_signal_subscribe(bus, service.Name, service.Client, null, null, null, 0, (delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, void>)OnSignalPointer, _run, 0);
    var arguments = stackalloc nint[2] {
      NativeMethods.g_variant_new_string(AppDomain.CurrentDomain.FriendlyName),
      NativeMethods.g_variant_new_string(AutostartId ?? string.Empty),
    };
    Call(bus, service.Path, service.Manager, "RegisterClient", NativeMethods.g_variant_new_tuple(arguments, 2), (delegate* unmanaged[Cdecl]<nint, nint, nint, void>)OnRegisteredPointer);
  }

  private static void Unsubscribe() {
    if (_subscription != 0)
      NativeMethods.g_dbus_connection_signal_unsubscribe(_bus, _subscription);
    _subscription = 0;
  }

  private static void Unregister(nint bus, string client) {
    var path = NativeMethods.g_variant_new_object_path(client);
    Call(bus, _services[_service].Path, _services[_service].Manager, "UnregisterClient", NativeMethods.g_variant_new_tuple(&path, 1), null);
  }

  /// <summary>Answers the session manager: whether the application is ready for the session to end.</summary>
  private static void Respond(nint bus, string client, bool ready) {
    var arguments = stackalloc nint[2] { NativeMethods.g_variant_new_boolean(ready), NativeMethods.g_variant_new_string(string.Empty) };
    Call(bus, client, _services[_service].Client, "EndSessionResponse", NativeMethods.g_variant_new_tuple(arguments, 2), null);
  }

  private static void Call(nint bus, string path, string @interface, string method, nint arguments, delegate* unmanaged[Cdecl]<nint, nint, nint, void> callback)
    => NativeMethods.g_dbus_connection_call(bus, _services[_service].Name, path, @interface, method, arguments, 0,
      NativeMethods.G_DBUS_CALL_FLAGS_NO_AUTO_START, -1, 0, callback, _run);

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnBus(nint source, nint result, nint run) {
    try {
      var bus = NativeMethods.g_bus_get_finish(result, out var error);
      if (error != 0)
        NativeMethods.g_error_free(error);
      if (run != _run) {
        if (bus != 0)
          NativeMethods.g_object_unref(bus);
        return;
      }

      if (bus == 0) {
        GtkXsmpClient.Start();
        return;
      }

      // A shared connection ends the process when the bus goes away; an application that only listens must survive that.
      NativeMethods.g_dbus_connection_set_exit_on_close(bus, 0);
      Connect(bus);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnRegistered(nint bus, nint result, nint run) {
    try {
      var client = ReadPath(NativeMethods.g_dbus_connection_call_finish(bus, result, out var error), error);
      if (run != _run) {
        // The loop ended before the answer came.
        if (client is not null)
          Unregister(bus, client);
        return;
      }

      if (client is null) {
        Unsubscribe();
        if (++_service < _services.Length)
          Register(bus);
        else {
          _service = 0;
          GtkXsmpClient.Start();
        }
        return;
      }

      AutostartId = null;
      _client = client;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>The object path out of a call's <c>(o)</c> reply; null without one. Releases the reply and the error.</summary>
  internal static string? ReadPath(nint reply, nint error) {
    if (error != 0)
      NativeMethods.g_error_free(error);
    if (reply == 0)
      return null;

    string? path = null;
    if (Marshal.PtrToStringUTF8(NativeMethods.g_variant_get_type_string(reply)) == "(o)") {
      var child = NativeMethods.g_variant_get_child_value(reply, 0);
      path = Marshal.PtrToStringUTF8(NativeMethods.g_variant_get_string(child, 0));
      NativeMethods.g_variant_unref(child);
    }

    NativeMethods.g_variant_unref(reply);
    return path;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnSignal(nint bus, nint sender, nint path, nint @interface, nint name, nint parameters, nint run) {
    try {
      if (run != _run || _client is not { } client || Marshal.PtrToStringUTF8(path) != client)
        return;

      switch (Marshal.PtrToStringUTF8(name)) {
        case "QueryEndSession":
          // Always answered: a manager left waiting reports the application as hanging.
          var ready = false;
          try {
            ready = Application.QuerySessionEnd();
          } finally {
            Respond(bus, client, ready);
          }
          break;
        case "EndSession":
          try {
            Application.EndSession();
          } finally {
            Respond(bus, client, true);
          }
          break;
        case "Stop":
          Application.EndSession();
          break;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
