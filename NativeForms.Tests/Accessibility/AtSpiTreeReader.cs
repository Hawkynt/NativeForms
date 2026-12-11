using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// Reads this process's accessibility tree the way Orca does: over D-Bus from the AT-SPI registry, through
/// GDBus, never through ATK or the toolkit's own objects.
/// </summary>
/// <remarks>
/// <para>
/// GTK's ATK bridge publishes the widgets on the accessibility bus when GTK starts, which needs a session
/// bus whose <c>org.a11y.Bus</c> service hands out the accessibility bus address (<c>at-spi2-core</c>).
/// Run the suite under <c>dbus-run-session</c> on a display (Xvfb) to get both.
/// </para>
/// <para>
/// The bridge answers on the GTK main loop, so every call here has to be made from another thread while
/// that loop runs; a call from the GTK thread itself would wait for an answer it can never give.
/// </para>
/// </remarks>
internal static partial class AtSpiTreeReader {
  private const string GLib = "libglib-2.0.so.0";
  private const string GObject = "libgobject-2.0.so.0";
  private const string Gio = "libgio-2.0.so.0";

  private const string AccessibleInterface = "org.a11y.atspi.Accessible";
  private const string RegistryName = "org.a11y.atspi.Registry";
  private const string RootPath = "/org/a11y/atspi/accessible/root";
  private const int CallTimeout = 3000;

  /// <summary>Stops a broken tree from walking forever.</summary>
  private const int MaxNodes = 20000;

  /// <summary>
  /// Connects to the accessibility bus, or returns why it cannot: no session bus, or no AT-SPI service on it.
  /// </summary>
  public static nint Connect(out string? failure) {
    failure = null;
    var session = g_bus_get_sync(2 /* G_BUS_TYPE_SESSION */, 0, out var error);
    if (session == 0) {
      failure = "no D-Bus session bus (" + TakeError(error) + "); run under dbus-run-session";
      return 0;
    }

    var reply = Call(session, "org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress", 0, out failure);
    g_object_unref(session);
    if (reply == 0) {
      failure = "no AT-SPI bus on the session bus (" + failure + "); install at-spi2-core";
      return 0;
    }

    var address = StringAt(reply, 0);
    g_variant_unref(reply);
    var connection = g_dbus_connection_new_for_address_sync(address ?? string.Empty, 1 | 8 /* AUTHENTICATION_CLIENT | MESSAGE_BUS_CONNECTION */, 0, 0, out error);
    if (connection == 0)
      failure = "cannot open the AT-SPI bus at " + address + " (" + TakeError(error) + ")";

    return connection;
  }

  /// <summary>Releases a connection from <see cref="Connect"/>.</summary>
  public static void Disconnect(nint connection) {
    if (connection != 0)
      g_object_unref(connection);
  }

  /// <summary>
  /// Finds this process's top-level window named <paramref name="title"/> on the accessibility bus and
  /// reads its whole subtree, waiting up to <paramref name="timeout"/> for the bridge to register it.
  /// </summary>
  public static AccessibleNode? ReadWindow(nint connection, string title, TimeSpan timeout, out string? failure) {
    failure = null;
    var deadline = DateTime.UtcNow + timeout;
    var pid = (uint)Environment.ProcessId;
    do {
      foreach (var (bus, path) in Children(connection, RegistryName, RootPath)) {
        if (ProcessOf(connection, bus) != pid)
          continue;

        foreach (var (windowBus, windowPath) in Children(connection, bus, path))
          if (NameOf(connection, windowBus, windowPath) == title) {
            var budget = MaxNodes;
            return Read(connection, windowBus, windowPath, ref budget);
          }
      }

      Thread.Sleep(100);
    } while (DateTime.UtcNow < deadline);

    failure = $"no window \"{title}\" of process {pid} appeared on the AT-SPI bus; is the ATK bridge loaded (NO_AT_BRIDGE unset, GTK started inside the D-Bus session)?";
    return null;
  }

  /// <summary>
  /// Reads an element and the subtree under it, leaving out children that are not showing (the other
  /// pages of a tab control, rows scrolled out of view): what is on screen is what a reviewer can check,
  /// and walking every row of every grid over D-Bus would take minutes.
  /// </summary>
  private static AccessibleNode Read(nint connection, string bus, string path, ref int budget) {
    var role = RoleNameOf(connection, bus, path);
    var name = NameOf(connection, bus, path);
    var states = StatesOf(connection, bus, path, out _);
    var children = new List<AccessibleNode>();
    foreach (var (childBus, childPath) in Children(connection, bus, path)) {
      if (--budget <= 0)
        break;

      StatesOf(connection, childBus, childPath, out var showing);
      if (showing)
        children.Add(Read(connection, childBus, childPath, ref budget));
    }

    return new(role, string.IsNullOrEmpty(name) ? null : name, states, children);
  }

  private static List<(string Bus, string Path)> Children(nint connection, string bus, string path) {
    var result = new List<(string, string)>();
    var reply = Call(connection, bus, path, AccessibleInterface, "GetChildren", 0, out _);
    if (reply == 0)
      return result;

    var array = g_variant_get_child_value(reply, 0);
    var count = (int)g_variant_n_children(array);
    for (var i = 0; i < count; ++i) {
      var pair = g_variant_get_child_value(array, (nuint)i);
      var childBus = StringAt(pair, 0);
      var childPath = StringAt(pair, 1);
      g_variant_unref(pair);
      if (childBus is not null && childPath is not null && childPath != "/org/a11y/atspi/null")
        result.Add((childBus, childPath));
    }

    g_variant_unref(array);
    g_variant_unref(reply);
    return result;
  }

  private static uint ProcessOf(nint connection, string bus) {
    var reply = Call(connection, "org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "GetConnectionUnixProcessID", Tuple(bus), out _);
    if (reply == 0)
      return 0;

    var value = g_variant_get_child_value(reply, 0);
    var pid = g_variant_get_uint32(value);
    g_variant_unref(value);
    g_variant_unref(reply);
    return pid;
  }

  private static string RoleNameOf(nint connection, string bus, string path) {
    var reply = Call(connection, bus, path, AccessibleInterface, "GetRoleName", 0, out _);
    if (reply == 0)
      return "?";

    var role = StringAt(reply, 0) ?? "?";
    g_variant_unref(reply);
    return role;
  }

  private static string? NameOf(nint connection, string bus, string path) {
    var reply = Call(connection, bus, path, "org.freedesktop.DBus.Properties", "Get", Tuple(AccessibleInterface, "Name"), out _);
    if (reply == 0)
      return null;

    var boxed = g_variant_get_child_value(reply, 0);
    var inner = g_variant_get_variant(boxed);
    var name = Marshal.PtrToStringUTF8(g_variant_get_string(inner, 0));
    g_variant_unref(inner);
    g_variant_unref(boxed);
    g_variant_unref(reply);
    return name;
  }

  /// <summary>The AT-SPI states a snapshot records, by bit number in <c>AtspiStateType</c>.</summary>
  private static readonly (int Bit, string Name)[] _recordedStates = [
    (4, "checked"),
    (32, "mixed"),
    (7, "editable"),
    (9, "expandable"),
    (10, "expanded"),
    (5, "collapsed"),
    (11, "focusable"),
    (22, "selectable"),
    (23, "selected"),
  ];

  private static List<string> StatesOf(nint connection, string bus, string path, out bool showing) {
    var states = new List<string>();
    showing = false;
    var reply = Call(connection, bus, path, AccessibleInterface, "GetState", 0, out _);
    if (reply == 0)
      return states;

    var array = g_variant_get_child_value(reply, 0);
    ulong bits = 0;
    var count = (int)g_variant_n_children(array);
    for (var i = 0; i < count && i < 2; ++i) {
      var word = g_variant_get_child_value(array, (nuint)i);
      bits |= (ulong)g_variant_get_uint32(word) << (32 * i);
      g_variant_unref(word);
    }

    g_variant_unref(array);
    g_variant_unref(reply);

    showing = (bits & (1UL << 25)) != 0; // SHOWING

    // ENABLED (8) is the normal case; only its absence is worth a word.
    if ((bits & (1UL << 8)) == 0)
      states.Add("disabled");

    foreach (var (bit, name) in _recordedStates)
      if ((bits & (1UL << bit)) != 0)
        states.Add(name);

    return states;
  }

  private static nint Tuple(params string[] values) {
    var items = new nint[values.Length];
    for (var i = 0; i < values.Length; ++i)
      items[i] = g_variant_new_string(values[i]);

    return g_variant_new_tuple(items, (nuint)items.Length);
  }

  private static nint Call(nint connection, string bus, string path, string iface, string method, nint parameters, out string? failure) {
    var reply = g_dbus_connection_call_sync(connection, bus, path, iface, method, parameters, 0, 0, CallTimeout, 0, out var error);
    failure = reply == 0 ? TakeError(error) : null;
    return reply;
  }

  private static string? StringAt(nint tuple, int index) {
    var item = g_variant_get_child_value(tuple, (nuint)index);
    var text = Marshal.PtrToStringUTF8(g_variant_get_string(item, 0));
    g_variant_unref(item);
    return text;
  }

  /// <summary>The message of a <c>GError</c>, freeing it.</summary>
  private static string TakeError(nint error) {
    if (error == 0)
      return "unknown error";

    // struct GError { GQuark domain; gint code; gchar *message; }
    var message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error, 8)) ?? "unknown error";
    g_error_free(error);
    return message;
  }

  [LibraryImport(Gio)]
  private static partial nint g_bus_get_sync(int busType, nint cancellable, out nint error);

  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_dbus_connection_new_for_address_sync(string address, int flags, nint observer, nint cancellable, out nint error);

  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_dbus_connection_call_sync(
      nint connection, string busName, string objectPath, string interfaceName, string methodName,
      nint parameters, nint replyType, int flags, int timeoutMsec, nint cancellable, out nint error);

  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint g_variant_new_string(string value);

  [LibraryImport(GLib)]
  private static partial nint g_variant_new_tuple(nint[] children, nuint count);

  [LibraryImport(GLib)]
  private static partial nint g_variant_get_child_value(nint value, nuint index);

  [LibraryImport(GLib)]
  private static partial nuint g_variant_n_children(nint value);

  [LibraryImport(GLib)]
  private static partial nint g_variant_get_string(nint value, nint length);

  [LibraryImport(GLib)]
  private static partial uint g_variant_get_uint32(nint value);

  [LibraryImport(GLib)]
  private static partial nint g_variant_get_variant(nint value);

  [LibraryImport(GLib)]
  private static partial void g_variant_unref(nint value);

  [LibraryImport(GLib)]
  private static partial void g_error_free(nint error);

  [LibraryImport(GObject)]
  private static partial void g_object_unref(nint instance);
}
