using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// What GtkSessionManager needs on top of the notification's D-Bus calls (NativeMethods.Notifications.cs).
internal static unsafe partial class NativeMethods {
  /// <summary><c>G_DBUS_CALL_FLAGS_NO_AUTO_START</c>: the call fails when nobody owns the name, instead of starting a service.</summary>
  internal const int G_DBUS_CALL_FLAGS_NO_AUTO_START = 1;

  /// <summary>Connects to the shared bus without blocking the caller.</summary>
  [LibraryImport(Gio)]
  internal static partial void g_bus_get(int busType, nint cancellable, delegate* unmanaged[Cdecl]<nint, nint, nint, void> callback, nint userData);

  /// <summary>Finishes <see cref="g_bus_get"/>: a reference to the connection, or 0 with an error.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_bus_get_finish(nint result, out nint error);

  /// <summary>Whether GIO ends the process when the bus goes away, which a shared connection does by default.</summary>
  [LibraryImport(Gio)]
  internal static partial void g_dbus_connection_set_exit_on_close(nint connection, int exit);

  [LibraryImport(Gio)]
  internal static partial void g_dbus_connection_signal_unsubscribe(nint connection, uint subscription);

  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_variant_new_object_path(string path);

  /// <summary>The type string of a variant, which the variant owns.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_variant_get_type_string(nint value);

  /// <summary>The text of a string or object path variant, which the variant owns.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_variant_get_string(nint value, nint length);

  /// <summary>The name the bus gave this connection, which the connection owns.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_dbus_connection_get_unique_name(nint connection);

  [LibraryImport(GLib)]
  internal static partial int g_variant_get_boolean(nint value);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_variant(nint value);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_dict_entry(nint key, nint value);

  /// <summary>A dictionary's value under a key, taken out of its variant: a new reference, or 0. An expected type of 0 accepts any.</summary>
  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_variant_lookup_value(nint dictionary, string key, nint expectedType);

  /// <summary>How many <see cref="gtk_main"/> calls are nested; 0 outside any.</summary>
  [LibraryImport("libgtk-3.so.0")]
  internal static partial uint gtk_main_level();
}
