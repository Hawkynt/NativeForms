using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// GIO's D-Bus client and the GVariant constructors a desktop notification needs
// (org.freedesktop.Notifications). Only fixed-argument entry points: the variadic g_variant_new is avoided.
internal static unsafe partial class NativeMethods {
  private const string Gio = "libgio-2.0.so.0";

  /// <summary><c>G_BUS_TYPE_SESSION</c>: the user's session bus, where the notification server lives.</summary>
  internal const int G_BUS_TYPE_SESSION = 2;

  /// <summary>The session bus connection, shared per process (a new reference), or 0 with an error.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_bus_get_sync(int busType, nint cancellable, out nint error);

  /// <summary>Calls a D-Bus method asynchronously; <paramref name="parameters"/> is consumed when floating.</summary>
  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void g_dbus_connection_call(
      nint connection,
      string busName,
      string objectPath,
      string interfaceName,
      string methodName,
      nint parameters,
      nint replyType,
      int flags,
      int timeoutMsec,
      nint cancellable,
      delegate* unmanaged[Cdecl]<nint, nint, nint, void> callback,
      nint userData);

  /// <summary>Finishes <see cref="g_dbus_connection_call"/>: the reply tuple, or 0 with an error.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_dbus_connection_call_finish(nint connection, nint result, out nint error);

  /// <summary>Subscribes to a D-Bus signal; the callback runs on the main context it was subscribed from.</summary>
  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial uint g_dbus_connection_signal_subscribe(
      nint connection,
      string? sender,
      string? interfaceName,
      string? member,
      string? objectPath,
      string? arg0,
      int flags,
      delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, void> callback,
      nint userData,
      nint userDataFreeFunc);

  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_variant_new_string(string value);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_uint32(uint value);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_int32(int value);

  /// <summary>An array of <paramref name="count"/> children; <paramref name="childType"/> may be 0 when there
  /// is at least one child.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_array(nint childType, nint* children, nuint count);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_new_tuple(nint* children, nuint count);

  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_variant_type_new(string typeString);

  [LibraryImport(GLib)]
  internal static partial void g_variant_type_free(nint type);

  /// <summary>Takes ownership of a floating variant, so the caller can unref it.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_variant_ref_sink(nint value);

  [LibraryImport(GLib)]
  internal static partial void g_variant_unref(nint value);

  [LibraryImport(GLib)]
  internal static partial nint g_variant_get_child_value(nint value, nuint index);

  [LibraryImport(GLib)]
  internal static partial uint g_variant_get_uint32(nint value);

  /// <summary>The variant's text form, a heap string to free with <see cref="g_free"/>.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_variant_print(nint value, [MarshalAs(UnmanagedType.I4)] bool typeAnnotate);
}
