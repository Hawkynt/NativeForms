using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Glib = Hawkynt.NativeForms.Backends.Gtk.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1009 on a real GTK loop: a stand-in session manager on a private message bus asks the application to end and ends
/// it. The user's own session bus is never used. Ignored without a display or <c>dbus-daemon</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe partial class GtkSessionEndTests {
  private const string _Client = "/org/gnome/SessionManager/Client7";
  private const string _Left = $"UnregisterClient('{_Client}',)";

  /// <summary>GNOME's names, then Xfce's: bus name, manager path, manager interface, client interface.</summary>
  private static readonly string[] _Gnome = ["org.gnome.SessionManager", "/org/gnome/SessionManager", "org.gnome.SessionManager", "org.gnome.SessionManager.ClientPrivate"];
  private static readonly string[] _Xfce = ["org.xfce.SessionManager", "/org/xfce/SessionManager", "org.xfce.Session.Manager", "org.xfce.Session.Client"];

  private Process? _daemon;
  private string? _configuration;
  private string _address = "";
  private static readonly List<string> _events = [];
  private static Action<string>? _called;

  [OneTimeSetUp]
  public void StartBus() {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Needs a GTK display.");

    // A session bus without the installed services: the usual one would start the real desktop portal when it is asked for.
    _configuration = Path.GetTempFileName();
    File.WriteAllText(_configuration, $"""
      <busconfig>
        <type>session</type>
        <listen>unix:tmpdir={Path.GetTempPath()}</listen>
        <policy context="default"><allow send_destination="*" eavesdrop="true"/><allow eavesdrop="true"/><allow own="*"/></policy>
      </busconfig>
      """);

    try {
      _daemon = Process.Start(new ProcessStartInfo("dbus-daemon", [$"--config-file={_configuration}", "--nofork", "--print-address"]) { RedirectStandardOutput = true });
    } catch (System.ComponentModel.Win32Exception) {
      Assert.Ignore("Needs dbus-daemon.");
    }
    _address = _daemon!.StandardOutput.ReadLine()!;
  }

  [OneTimeTearDown]
  public void StopBus() {
    if (_configuration is not null)
      File.Delete(_configuration);
    if (_daemon is null)
      return;
    _daemon.Kill();
    _daemon.WaitForExit();
    _daemon.Dispose();
  }

  [TearDown]
  public void Restore() {
    GtkSessionManager.BusForTest = 0;
    GtkSessionPortal.SandboxedForTest = null;
    _called = null;
    _events.Clear();
  }

  private nint Connect() {
    // G_DBUS_CONNECTION_FLAGS_AUTHENTICATION_CLIENT | G_DBUS_CONNECTION_FLAGS_MESSAGE_BUS_CONNECTION
    var connection = g_dbus_connection_new_for_address_sync(_address, 1 | 8, 0, 0, out var error);
    Assert.That(error, Is.EqualTo(nint.Zero));
    return connection;
  }

  /// <summary>A connection to the private bus that owns <paramref name="name"/>.</summary>
  private nint Own(string name) {
    var connection = this.Connect();
    var arguments = stackalloc nint[2] { Glib.g_variant_new_string(name), Glib.g_variant_new_uint32(0) };
    var reply = Glib.g_dbus_connection_call_sync(connection, "org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "RequestName",
      Glib.g_variant_new_tuple(arguments, 2), 0, 0, -1, 0, out var error);
    Assert.That(error, Is.EqualTo(nint.Zero));
    Glib.g_variant_unref(reply);
    return connection;
  }

  /// <summary>Puts a session manager with <paramref name="names"/> on the private bus.</summary>
  private nint ServeManager(string[] names) {
    var manager = this.Own(names[0]);

    var node = g_dbus_node_info_new_for_xml($"""
      <node>
        <interface name='{names[2]}'>
          <method name='RegisterClient'><arg type='s' direction='in'/><arg type='s' direction='in'/><arg type='o' direction='out'/></method>
          <method name='UnregisterClient'><arg type='o' direction='in'/></method>
        </interface>
        <interface name='{names[3]}'>
          <method name='EndSessionResponse'><arg type='b' direction='in'/><arg type='s' direction='in'/></method>
        </interface>
      </node>
      """, out var error);
    Assert.That(error, Is.EqualTo(nint.Zero));

    // GDBusInterfaceVTable: method_call, get_property, set_property and eight reserved pointers; GIO copies it.
    var vtable = stackalloc nint[11];
    new Span<nint>(vtable, 11).Clear();
    vtable[0] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, nint, void>)&OnMethodCall;
    foreach (var (path, name) in ((string, string)[])[(names[1], names[2]), (_Client, names[3])]) {
      Assert.That(g_dbus_connection_register_object(manager, path, g_dbus_node_info_lookup_interface(node, name), vtable, 0, 0, out error), Is.Not.Zero);
      Assert.That(error, Is.EqualTo(nint.Zero));
    }
    return manager;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnMethodCall(nint connection, nint sender, nint path, nint @interface, nint method, nint parameters, nint invocation, nint data) {
    var name = Marshal.PtrToStringUTF8(method)!;
    var printed = Glib.g_variant_print(parameters, false);
    var arguments = Marshal.PtrToStringUTF8(printed)!;
    Glib.g_free(printed);

    nint reply = 0;
    if (name == "RegisterClient") {
      var client = Glib.g_variant_new_object_path(_Client);
      reply = Glib.g_variant_new_tuple(&client, 1);
      arguments = "";
    }
    g_dbus_method_invocation_return_value(invocation, reply);
    _events.Add(name + arguments);
    _called?.Invoke(name);
  }

  private static void Emit(nint manager, string[] names, string signal) {
    var flags = Glib.g_variant_new_uint32(0);
    Assert.That(g_dbus_connection_emit_signal(manager, null, _Client, names[3], signal, Glib.g_variant_new_tuple(&flags, 1), out _), Is.Not.Zero);
  }

  private static Form Recording(string name, Func<bool> cancel) {
    var form = new Form { Text = name, Width = 240, Height = 120 };
    form.FormClosing += (_, e) => {
      _events.Add($"{name} closing {e.CloseReason}");
      e.Cancel = cancel();
    };
    form.FormClosed += (_, e) => _events.Add($"{name} closed {e.CloseReason}");
    return form;
  }

  /// <summary>Runs <paramref name="main"/> as a client of the stand-in, with a guard that ends a loop which should have ended by itself.</summary>
  private void Run(Form main, string left = _Left) {
    GtkSessionManager.BusForTest = this.Connect();
    using var guard = new Timer { Interval = 10000 };
    guard.Tick += (_, _) => {
      guard.Stop();
      _events.Add("guard ended the loop");
      Application.ExitThread();
    };
    guard.Start();
    Application.Run(main, new GtkBackend());

    // What the ended loop still sent is delivered here, not to the next test.
    Settle(() => _events.Contains(left));
  }

  /// <summary>Lets the private bus deliver what the ended loop still sent.</summary>
  private static void Settle(Func<bool> done) {
    var watch = Stopwatch.StartNew();
    while (!done() && watch.Elapsed < TimeSpan.FromSeconds(5)) {
      new GtkBackend().DoEvents();
      Thread.Sleep(5);
    }
  }

  [TestCase(false, TestName = "GNOME's session manager")]
  [TestCase(true, TestName = "Xfce's session manager")]
  public void Given_a_session_manager_When_it_asks_and_ends_the_session_Then_the_form_agrees_closes_and_the_client_leaves(bool xfce) {
    var names = xfce ? _Xfce : _Gnome;
    var manager = this.ServeManager(names);
    var responses = 0;
    _called = name => {
      if (name == "RegisterClient")
        Emit(manager, names, "QueryEndSession");
      else if (name == "EndSessionResponse" && ++responses == 1)
        Emit(manager, names, "EndSession");
    };

    this.Run(Recording("main", static () => false));
    g_dbus_connection_close_sync(manager, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])[
      "RegisterClient", "main closing WindowsShutDown", "EndSessionResponse(true, '')",
      "main closed WindowsShutDown", "EndSessionResponse(true, '')", _Left]));
  }

  [Test]
  public void Given_a_form_that_cancels_When_the_session_manager_asks_Then_it_is_refused_and_the_loop_goes_on_until_the_end_is_forced() {
    var manager = this.ServeManager(_Gnome);
    var responses = 0;
    _called = name => {
      if (name == "RegisterClient" || name == "EndSessionResponse" && ++responses == 1)
        Emit(manager, _Gnome, "QueryEndSession");
      else if (name == "EndSessionResponse" && responses == 2)
        Emit(manager, _Gnome, "Stop");
    };

    this.Run(Recording("main", static () => true));
    g_dbus_connection_close_sync(manager, 0, out _);

    Assert.That(_events, Is.EqualTo((string[])[
      "RegisterClient", "main closing WindowsShutDown", "EndSessionResponse(false, '')",
      "main closing WindowsShutDown", "EndSessionResponse(false, '')", "main closed WindowsShutDown", _Left]));
  }

  [Test]
  public void Given_an_open_modal_dialog_When_the_session_ends_Then_the_dialog_the_main_form_and_the_loop_end() {
    var manager = this.ServeManager(_Gnome);
    var main = Recording("main", static () => false);
    var dialog = Recording("dialog", static () => false);
    dialog.Shown += (_, _) => Emit(manager, _Gnome, "EndSession");
    _called = name => {
      if (name == "RegisterClient")
        main.BeginInvoke(() => dialog.ShowDialog(main));
    };

    this.Run(main);
    g_dbus_connection_close_sync(manager, 0, out _);

    Assert.That(_events.Where(static e => e.Contains("closed") || e.Contains("guard")), Is.EqualTo((string[])[
      "main closed WindowsShutDown", "dialog closed WindowsShutDown"]));
  }

  private const string _Gio = "libgio-2.0.so.0";

  [LibraryImport(_Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_dbus_connection_new_for_address_sync(string address, int flags, nint observer, nint cancellable, out nint error);

  [LibraryImport(_Gio)]
  private static partial int g_dbus_connection_close_sync(nint connection, nint cancellable, out nint error);

  [LibraryImport(_Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_dbus_node_info_new_for_xml(string xml, out nint error);

  [LibraryImport(_Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_dbus_node_info_lookup_interface(nint info, string name);

  [LibraryImport(_Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial uint g_dbus_connection_register_object(nint connection, string path, nint info, nint* vtable, nint data, nint free, out nint error);

  [LibraryImport(_Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int g_dbus_connection_emit_signal(nint connection, string? destination, string path, string @interface, string signal, nint parameters, out nint error);

  [LibraryImport(_Gio)]
  private static partial void g_dbus_method_invocation_return_value(nint invocation, nint parameters);
}
