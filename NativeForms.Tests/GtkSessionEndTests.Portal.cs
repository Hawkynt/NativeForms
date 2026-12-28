using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Glib = Hawkynt.NativeForms.Backends.Gtk.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

// #1026: a sandboxed application and a stand-in for the desktop portal on the private bus. The portal hands out the paths
// xdg-desktop-portal does, made of the caller's name and its token.
public sealed unsafe partial class GtkSessionEndTests {
  private const string _Portal = "org.freedesktop.portal.Desktop";
  private const string _PortalPath = "/org/freedesktop/portal/desktop";
  private const string _Inhibit = "org.freedesktop.portal.Inhibit";
  private const string _Request = $"{_PortalPath}/request/stand_in/t";
  private const string _MonitorClosed = "monitor closed";
  private const uint _Running = 1, _QueryEnd = 2, _Ending = 3;

  private static string _session = "";

  private nint ServePortal() {
    var portal = this.Own(_Portal);
    var node = g_dbus_node_info_new_for_xml($"""
      <node>
        <interface name='{_Inhibit}'>
          <method name='CreateMonitor'><arg type='s' direction='in'/><arg type='a(sv)' direction='in'/><arg type='o' direction='out'/></method>
          <method name='Inhibit'><arg type='s' direction='in'/><arg type='u' direction='in'/><arg type='a(sv)' direction='in'/><arg type='o' direction='out'/></method>
          <method name='QueryEndResponse'><arg type='o' direction='in'/></method>
        </interface>
        <interface name='org.freedesktop.portal.Request'><method name='Close'/></interface>
      </node>
      """.Replace("a(sv)", "a{sv}"), out var error);
    Assert.That(error, Is.EqualTo(nint.Zero));
    foreach (var (path, name) in ((string, string)[])[(_PortalPath, _Inhibit), (_Request, "org.freedesktop.portal.Request")])
      RegisterPortalObject(portal, path, g_dbus_node_info_lookup_interface(node, name));

    GtkSessionPortal.SandboxedForTest = true;
    return portal;
  }

  private static void RegisterPortalObject(nint portal, string path, nint info) {
    var vtable = stackalloc nint[11];
    new Span<nint>(vtable, 11).Clear();
    vtable[0] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, nint, void>)&OnPortalCall;
    Assert.That(g_dbus_connection_register_object(portal, path, info, vtable, 0, 0, out var error), Is.Not.Zero);
    Assert.That(error, Is.EqualTo(nint.Zero));
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnPortalCall(nint connection, nint sender, nint path, nint @interface, nint method, nint parameters, nint invocation, nint data) {
    var name = Marshal.PtrToStringUTF8(method)!;
    var printed = Glib.g_variant_print(parameters, false);
    var arguments = Marshal.PtrToStringUTF8(printed)!;
    Glib.g_free(printed);

    nint reply = 0;
    var text = name;
    switch (name) {
      case "CreateMonitor":
        var token = arguments.Split("'session_handle_token': <'")[1].Split('\'')[0];
        _session = $"{_PortalPath}/session/{Marshal.PtrToStringUTF8(sender)![1..].Replace('.', '_')}/{token}";
        var node = g_dbus_node_info_new_for_xml("<node><interface name='org.freedesktop.portal.Session'><method name='Close'/></interface></node>", out _);
        RegisterPortalObject(connection, _session, g_dbus_node_info_lookup_interface(node, "org.freedesktop.portal.Session"));
        reply = Path(_Request);
        break;
      case "Inhibit":
        text = arguments.StartsWith("('', 1, {'reason': <'", StringComparison.Ordinal) ? "log-out inhibited" : name + arguments;
        reply = Path(_Request);
        break;
      case "QueryEndResponse":
        text = arguments == $"('{_session}',)" ? "answered" : name + arguments;
        break;
      case "Close":
        text = Marshal.PtrToStringUTF8(path) == _session ? _MonitorClosed : "log-out released";
        break;
    }

    g_dbus_method_invocation_return_value(invocation, reply);
    _events.Add(text);
    _called?.Invoke(text);

    static nint Path(string path) {
      var handle = Glib.g_variant_new_object_path(path);
      return Glib.g_variant_new_tuple(&handle, 1);
    }
  }

  /// <summary>Emits <c>StateChanged</c> with both details, as the portals do for either change.</summary>
  private static void Announce(nint portal, uint state, bool locked = false, string? session = null) {
    var entries = stackalloc nint[2] {
      Glib.g_variant_new_dict_entry(Glib.g_variant_new_string("screensaver-active"), Glib.g_variant_new_variant(Glib.g_variant_new_boolean(locked))),
      Glib.g_variant_new_dict_entry(Glib.g_variant_new_string("session-state"), Glib.g_variant_new_variant(Glib.g_variant_new_uint32(state))),
    };
    var arguments = stackalloc nint[2] { Glib.g_variant_new_object_path(session ?? _session), Glib.g_variant_new_array(0, entries, 2) };
    Assert.That(g_dbus_connection_emit_signal(portal, null, _PortalPath, _Inhibit, "StateChanged", Glib.g_variant_new_tuple(arguments, 2), out _), Is.Not.Zero);
  }

  [Test]
  public void Given_a_sandboxed_application_When_the_portal_asks_and_ends_the_session_Then_the_form_agrees_and_closes() {
    var portal = this.ServePortal();
    _called = name => {
      if (name == "CreateMonitor") {
        Announce(portal, _Running);
        Announce(portal, _QueryEnd, session: $"{_PortalPath}/session/another/one");
        Announce(portal, _QueryEnd);
      } else if (name == "answered")
        Announce(portal, _Ending);
    };

    this.Run(Recording("main", static () => false), _MonitorClosed);
    g_dbus_connection_close_sync(portal, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])["CreateMonitor", "main closing WindowsShutDown", "answered", "main closed WindowsShutDown", _MonitorClosed]));
  }

  [Test]
  public void Given_a_form_that_cancels_When_the_portal_asks_Then_the_log_out_is_inhibited_before_the_answer_and_released_when_the_session_goes_on() {
    var portal = this.ServePortal();
    var refuse = true;
    _called = name => {
      switch (name) {
        case "CreateMonitor":
          Announce(portal, _QueryEnd);
          break;
        case "answered" when refuse:
          refuse = false;
          Announce(portal, _Running);
          break;
        case "log-out released":
          Announce(portal, _QueryEnd);
          break;
        case "answered":
          Announce(portal, _Ending);
          break;
      }
    };

    this.Run(Recording("main", () => refuse), _MonitorClosed);
    g_dbus_connection_close_sync(portal, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])[
      "CreateMonitor", "main closing WindowsShutDown", "log-out inhibited", "answered", "log-out released",
      "main closing WindowsShutDown", "answered", "main closed WindowsShutDown", _MonitorClosed]));
  }

  /// <summary>KDE's portal announces no "running" after a refusal, and repeats the state when the screen is locked.</summary>
  [Test]
  public void Given_a_portal_that_stays_at_asking_When_the_screen_is_locked_Then_the_forms_are_not_asked_until_the_next_log_out() {
    var portal = this.ServePortal();
    var answers = 0;
    _called = name => {
      if (name == "CreateMonitor")
        Announce(portal, _QueryEnd);
      else if (name == "answered" && ++answers == 1) {
        Announce(portal, _QueryEnd, locked: true);
        Announce(portal, _QueryEnd, locked: false);
        Announce(portal, _QueryEnd, locked: false);
      } else if (name == "answered")
        Announce(portal, _Ending);
    };

    this.Run(Recording("main", () => answers == 0), _MonitorClosed);
    g_dbus_connection_close_sync(portal, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])[
      "CreateMonitor", "main closing WindowsShutDown", "log-out inhibited", "answered",
      "main closing WindowsShutDown", "log-out released", "answered", "main closed WindowsShutDown", _MonitorClosed]));
  }

  [Test]
  public void Given_a_form_that_asks_the_user_When_that_takes_longer_than_the_portal_waits_Then_the_log_out_is_held_up_until_the_forms_agree() {
    var portal = this.ServePortal();
    var question = Recording("question", static () => false);
    _called = name => {
      if (name == "CreateMonitor")
        Announce(portal, _QueryEnd);
      else if (name == "log-out inhibited")
        question.BeginInvoke(question.Close);
      else if (name == "answered")
        Announce(portal, _Ending);
    };

    this.Run(Recording("main", () => {
      question.ShowDialog();
      return false;
    }), _MonitorClosed);
    g_dbus_connection_close_sync(portal, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])[
      "CreateMonitor", "main closing WindowsShutDown", "log-out inhibited", "question closing ProgrammaticClosing", "question closed ProgrammaticClosing",
      "log-out released", "answered", "main closed WindowsShutDown", _MonitorClosed]));
  }

  [Test]
  public void Given_a_sandbox_without_the_portal_When_the_session_manager_is_let_through_Then_it_is_used() {
    var manager = this.ServeManager(_Gnome);
    GtkSessionPortal.SandboxedForTest = true;
    _called = name => {
      if (name == "RegisterClient")
        Emit(manager, _Gnome, "Stop");
    };

    this.Run(Recording("main", static () => false));
    g_dbus_connection_close_sync(manager, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])["RegisterClient", "main closed WindowsShutDown", _Left]));
  }
}
