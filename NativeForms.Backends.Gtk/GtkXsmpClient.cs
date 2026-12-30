using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The session manager over the X session management protocol (#1026), which KDE Plasma speaks, on X11 and Wayland alike:
/// the last resort of <see cref="GtkSessionManager"/>, tried when none of the D-Bus managers is there.
/// </summary>
/// <remarks>
/// <para>
/// The message flow follows libegg's <c>eggsmclient-xsmp.c</c> (LGPL 2 or later), the client GTK applications used before
/// D-Bus. <c>SaveYourself</c> with <c>shutdown</c> set is the question, but a client may not refuse until it may
/// interact: it asks for that, and once the manager says <c>Interact</c> the forms are asked. <c>InteractDone</c>
/// carries the refusal. <c>Die</c> ends the session, <c>ShutdownCancelled</c> calls it off.
/// </para>
/// <para>
/// <c>libSM</c> comes with every desktop that speaks the protocol; it is loaded when <c>SESSION_MANAGER</c> names a manager,
/// and without it nothing is announced. Connecting is a short synchronous exchange over a local socket, as in Qt.
/// The application asks not to be started again with the next session, since it has no state to come back with.
/// </para>
/// </remarks>
internal static unsafe partial class GtkXsmpClient {
  private enum State {
    /// <summary>Nothing is being saved, or the answer is given.</summary>
    Idle,

    /// <summary>The session is about to end and the application wants to interact.</summary>
    Requested,

    /// <summary>The application may interact: the forms are asked, or about to be.</summary>
    Asking,

    /// <summary>The end was called off while the forms were being asked.</summary>
    CalledOff,
  }

  /// <summary>Test seam: the network ids to connect to in place of <c>SESSION_MANAGER</c>.</summary>
  internal static string? ManagerForTest;

  private static nint _connection;
  private static uint _source;
  private static State _state;

  /// <summary>Whether the libraries are there: 0 not yet asked, 1 yes, -1 no.</summary>
  private static int _available;

  /// <summary>Connects to the session manager, when there is one.</summary>
  internal static void Start() {
    // A test that brings its own bus never reaches the user's session manager.
    var manager = ManagerForTest ?? (GtkSessionManager.BusForTest == 0 ? Environment.GetEnvironmentVariable("SESSION_MANAGER") : null);
    if (string.IsNullOrEmpty(manager) || _connection != 0 || !IsAvailable())
      return;

    var callbacks = new NativeMethods.SmcCallbacks {
      SaveYourself = (delegate* unmanaged[Cdecl]<nint, nint, int, int, int, int, void>)OnSaveYourselfPointer,
      Die = (delegate* unmanaged[Cdecl]<nint, nint, void>)OnDiePointer,
      SaveComplete = (delegate* unmanaged[Cdecl]<nint, nint, void>)OnSaveCompletePointer,
      ShutdownCancelled = (delegate* unmanaged[Cdecl]<nint, nint, void>)OnShutdownCancelledPointer,
    };
    byte error = 0;
    _state = State.Idle;
    _connection = NativeMethods.SmcOpenConnection(manager, 0, NativeMethods.SmProtoMajor, NativeMethods.SmProtoMinor, NativeMethods.SmcAllProcMask,
      in callbacks, 0, out var client, 1, &error);
    if (_connection == 0)
      return;

    NativeMemory.Free((void*)client);
    SetProperties(_connection);
    _source = NativeMethods.g_unix_fd_add(NativeMethods.IceConnectionNumber(NativeMethods.SmcGetIceConnection(_connection)),
      NativeMethods.G_IO_IN | NativeMethods.G_IO_ERR | NativeMethods.G_IO_HUP, (delegate* unmanaged[Cdecl]<int, int, nint, int>)OnReadablePointer, 0);
  }

  /// <summary>Leaves the session manager, which waits for its clients to go before the session ends.</summary>
  internal static void Stop() {
    if (_source != 0)
      NativeMethods.g_source_remove(_source);
    _source = 0;

    if (_connection is var connection and not 0) {
      _connection = 0;
      _ = NativeMethods.SmcCloseConnection(connection, 0, 0);
    }
  }

  private static bool IsAvailable() {
    if (_available != 0)
      return _available > 0;

    _available = NativeLibrary.TryLoad("libICE.so.6", out _) && NativeLibrary.TryLoad("libSM.so.6", out _) ? 1 : -1;
    if (_available < 0)
      return false;

    // libICE's own handlers end the process when the session manager goes away or misunderstands a message.
    NativeMethods.IceSetIOErrorHandler((delegate* unmanaged[Cdecl]<nint, void>)OnIOErrorPointer);
    NativeMethods.IceSetErrorHandler((delegate* unmanaged[Cdecl]<nint, int, int, nuint, int, int, nint, void>)OnErrorPointer);
    NativeMethods.SmcSetErrorHandler((delegate* unmanaged[Cdecl]<nint, int, int, nuint, int, int, nint, void>)OnErrorPointer);
    return true;
  }

  /// <summary>Tells the manager what the protocol requires, and that it is not to start the application again.</summary>
  private static void SetProperties(nint connection) {
    const byte SmRestartNever = 3;
    fixed (byte* path = Utf8(Environment.ProcessPath ?? string.Empty), name = Utf8(AppDomain.CurrentDomain.FriendlyName),
           user = Utf8(Environment.UserName), process = Utf8(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)))
    fixed (byte* program = "Program\0"u8, clone = "CloneCommand\0"u8, restart = "RestartCommand\0"u8, userId = "UserID\0"u8, processId = "ProcessID\0"u8,
           style = "RestartStyleHint\0"u8, text = "ARRAY8\0"u8, list = "LISTofARRAY8\0"u8, number = "CARD8\0"u8) {
      var never = SmRestartNever;
      var command = Value(path);
      var called = Value(name);
      var owner = Value(user);
      var id = Value(process);
      var hint = new NativeMethods.SmPropValue { Length = 1, Value = &never };
      var properties = stackalloc NativeMethods.SmProp[6] {
        new() { Name = program, Type = text, Count = 1, Values = &called },
        new() { Name = clone, Type = list, Count = 1, Values = &command },
        new() { Name = restart, Type = list, Count = 1, Values = &command },
        new() { Name = userId, Type = text, Count = 1, Values = &owner },
        new() { Name = processId, Type = text, Count = 1, Values = &id },
        new() { Name = style, Type = number, Count = 1, Values = &hint },
      };
      var pointers = stackalloc NativeMethods.SmProp*[6];
      for (var i = 0; i < 6; ++i)
        pointers[i] = properties + i;
      NativeMethods.SmcSetProperties(connection, 6, pointers);
    }

    static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + '\0');
    static NativeMethods.SmPropValue Value(byte* text) => new() { Length = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length, Value = text };
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnReadable(int descriptor, int condition, nint data) {
    try {
      if (_connection == 0)
        return 0;

      switch (NativeMethods.IceProcessMessages(NativeMethods.SmcGetIceConnection(_connection), 0, 0)) {
        case NativeMethods.IceProcessMessagesSuccess:
          return 1;
        case NativeMethods.IceProcessMessagesConnectionClosed:
          _connection = 0; // already freed
          break;
      }

      // The manager is gone. That is not the end of the session: the application goes on without one.
      _source = 0;
      Stop();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnSaveYourself(nint connection, nint data, int type, int shutdown, int interactStyle, int fast) {
    try {
      // Only the end of the session concerns the forms: there is no state to save, neither right after connecting nor
      // at a checkpoint. An end that allows no interaction cannot be refused either; Die follows.
      if (shutdown != 0 && interactStyle != NativeMethods.SmInteractStyleNone && _state == State.Idle) {
        _state = State.Requested;
        var dialog = interactStyle == NativeMethods.SmInteractStyleAny ? NativeMethods.SmDialogNormal : NativeMethods.SmDialogError;
        if (NativeMethods.SmcInteractRequest(connection, dialog, (delegate* unmanaged[Cdecl]<nint, nint, void>)OnInteractPointer, 0) != 0)
          return;
        _state = State.Idle;
      }

      NativeMethods.SmcSaveYourselfDone(connection, 1);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnInteract(nint connection, nint data) {
    try {
      _state = State.Asking;

      // Not from here: a form that shows a message box runs a loop inside, in which GLib would not dispatch this source again,
      // and the manager's Die or ShutdownCancelled would go unheard.
      NativeMethods.g_idle_add_full(NativeMethods.G_PRIORITY_DEFAULT, OnAskPointer, connection, 0);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnAsk(nint connection) {
    try {
      if (connection != _connection || _state != State.Asking)
        return 0;

      // Always answered: the manager lets one application interact at a time, and the others wait for it.
      var ready = false;
      try {
        ready = Application.QuerySessionEnd();
      } finally {
        var calledOff = _state == State.CalledOff;
        _state = State.Idle;
        if (connection == _connection && !calledOff) {
          NativeMethods.SmcInteractDone(connection, ready ? 0 : 1);
          NativeMethods.SmcSaveYourselfDone(connection, ready ? 1 : 0);
        }
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnShutdownCancelled(nint connection, nint data) {
    try {
      if (_state is State.Requested or State.Asking) {
        // Still owed for the SaveYourself; an answer of the forms after this comes too late and is not sent.
        NativeMethods.SmcSaveYourselfDone(connection, 0);
        _state = _state == State.Asking ? State.CalledOff : State.Idle;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnDie(nint connection, nint data) {
    try {
      // The connection stays until the loop has ended: the manager goes on once its clients are gone.
      Application.EndSession();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnSaveComplete(nint connection, nint data) {
    try {
      // Nothing was saved, so nothing is to be done; libSM needs the callback.
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnIOError(nint connection) {
    try {
      System.Diagnostics.Trace.WriteLine("NativeForms: the session manager is gone.");
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnError(nint connection, int swap, int offendingMinorOpcode, nuint offendingSequence, int errorClass, int severity, nint values) {
    try {
      System.Diagnostics.Trace.WriteLine($"NativeForms: the session manager reports error {errorClass:x} to message {offendingMinorOpcode}.");
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
