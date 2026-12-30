using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// The login manager's Suspend/Hibernate over the system bus (org.freedesktop.login1), behind
// Application.SetSuspendState. The GIO imports this shares live in NativeMethods.Notifications.cs.
internal static partial class NativeMethods {
  /// <summary><c>G_BUS_TYPE_SYSTEM</c>: the machine's bus, where logind lives.</summary>
  internal const int G_BUS_TYPE_SYSTEM = 1;

  /// <summary>A floating boolean GVariant.</summary>
  [LibraryImport(Gio)]
  internal static partial nint g_variant_new_boolean([MarshalAs(UnmanagedType.I4)] bool value);

  /// <summary>Calls a D-Bus method and waits for its reply tuple, or 0 with an error; <paramref name="parameters"/> is consumed when floating.</summary>
  [LibraryImport(Gio, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint g_dbus_connection_call_sync(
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
      out nint error);
}
