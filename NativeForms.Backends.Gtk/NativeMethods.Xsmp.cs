using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// The client side of libSM and the little of libICE it needs (GtkXsmpClient); values from X11/SM/SM.h and X11/ICE/ICElib.h.
internal static unsafe partial class NativeMethods {
  private const string _Sm = "libSM.so.6";
  private const string _Ice = "libICE.so.6";

  internal const int SmProtoMajor = 1;
  internal const int SmProtoMinor = 0;
  internal const int SmInteractStyleNone = 0;
  internal const int SmInteractStyleAny = 2;
  internal const int SmDialogError = 0;
  internal const int SmDialogNormal = 1;

  /// <summary>All four callbacks of <see cref="SmcCallbacks"/>, which the protocol makes mandatory.</summary>
  internal const nuint SmcAllProcMask = 0b1111;

  internal const int IceProcessMessagesSuccess = 0;
  internal const int IceProcessMessagesConnectionClosed = 2;

  internal const int G_IO_IN = 1;
  internal const int G_IO_ERR = 8;
  internal const int G_IO_HUP = 16;

  /// <summary><c>SmcCallbacks</c>: four callbacks, each followed by its client data.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct SmcCallbacks {
    /// <summary>Connection, data, save type, shutdown, interact style, fast.</summary>
    public delegate* unmanaged[Cdecl]<nint, nint, int, int, int, int, void> SaveYourself;
    public nint SaveYourselfData;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Die;
    public nint DieData;
    public delegate* unmanaged[Cdecl]<nint, nint, void> SaveComplete;
    public nint SaveCompleteData;
    public delegate* unmanaged[Cdecl]<nint, nint, void> ShutdownCancelled;
    public nint ShutdownCancelledData;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal partial struct SmPropValue {
    public int Length;
    public byte* Value;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal partial struct SmProp {
    public byte* Name;
    public byte* Type;
    public int Count;
    public SmPropValue* Values;
  }

  /// <summary>Connects and registers; blocks for the exchange. <paramref name="client"/> is the caller's to free.</summary>
  [LibraryImport(_Sm, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint SmcOpenConnection(string networkIds, nint context, int major, int minor, nuint mask, in SmcCallbacks callbacks, nint previousId, out nint client, int errorLength, byte* error);

  [LibraryImport(_Sm)]
  internal static partial int SmcCloseConnection(nint connection, int count, nint reasons);

  [LibraryImport(_Sm)]
  internal static partial void SmcSetProperties(nint connection, int count, SmProp** properties);

  [LibraryImport(_Sm)]
  internal static partial int SmcInteractRequest(nint connection, int dialogType, delegate* unmanaged[Cdecl]<nint, nint, void> interact, nint data);

  [LibraryImport(_Sm)]
  internal static partial void SmcInteractDone(nint connection, int cancelShutdown);

  [LibraryImport(_Sm)]
  internal static partial void SmcSaveYourselfDone(nint connection, int success);

  [LibraryImport(_Sm)]
  internal static partial nint SmcGetIceConnection(nint connection);

  [LibraryImport(_Sm)]
  internal static partial nint SmcSetErrorHandler(delegate* unmanaged[Cdecl]<nint, int, int, nuint, int, int, nint, void> handler);

  [LibraryImport(_Ice)]
  internal static partial int IceConnectionNumber(nint connection);

  /// <summary>Reads one message and calls its callback.</summary>
  [LibraryImport(_Ice)]
  internal static partial int IceProcessMessages(nint connection, nint replyWait, nint replyReady);

  [LibraryImport(_Ice)]
  internal static partial nint IceSetErrorHandler(delegate* unmanaged[Cdecl]<nint, int, int, nuint, int, int, nint, void> handler);

  [LibraryImport(_Ice)]
  internal static partial nint IceSetIOErrorHandler(delegate* unmanaged[Cdecl]<nint, void> handler);

  /// <summary>Watches a file descriptor on the main loop until the callback answers 0.</summary>
  [LibraryImport(GLib)]
  internal static partial uint g_unix_fd_add(int descriptor, int condition, delegate* unmanaged[Cdecl]<int, int, nint, int> callback, nint data);
}
