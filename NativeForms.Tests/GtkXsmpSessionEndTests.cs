using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Glib = Hawkynt.NativeForms.Backends.Gtk.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1026 on a real GTK loop: a stand-in for KDE's session manager, made of the manager side of <c>libSM</c> on a socket of
/// its own, asks the application to end and ends it, in the order <c>ksmserver</c> does. The user's own session manager
/// is never used: the address is handed over, <c>SESSION_MANAGER</c> is not read. Ignored without a display or <c>libSM</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe partial class GtkXsmpSessionEndTests {
  private const int _SaveGlobal = 0, _SaveLocal = 1;
  private const int _InteractNone = 0, _InteractAny = 2;

  private static readonly List<string> _events = [];
  private static Action<string>? _heard;

  [OneTimeSetUp]
  public void RequireLibraries() {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Needs a GTK display.");
    if (!NativeLibrary.TryLoad(_Sm, out _) || !NativeLibrary.TryLoad(_Ice, out _))
      Assert.Ignore("Needs libSM.");
  }

  [TearDown]
  public void Restore() {
    GtkXsmpClient.ManagerForTest = null;
    _heard = null;
    _events.Clear();
  }

  private static void Note(string text) {
    lock (_events)
      _events.Add(text);
    _heard?.Invoke(text);
  }

  private static string[] Events {
    get {
      lock (_events)
        return [.. _events];
    }
  }

  private static Form Recording(string name, Func<bool> cancel) {
    var form = new Form { Text = name, Width = 240, Height = 120 };
    form.FormClosing += (_, e) => {
      Note($"{name} closing {e.CloseReason}");
      e.Cancel = cancel();
    };
    form.FormClosed += (_, e) => Note($"{name} closed {e.CloseReason}");
    return form;
  }

  /// <summary>Runs <paramref name="main"/> as a client of <paramref name="manager"/>, with a guard that ends a loop which should have ended by itself.</summary>
  private static void Run(Form main, Manager manager) {
    GtkXsmpClient.ManagerForTest = manager.Address;
    using var guard = new Timer { Interval = 10000 };
    guard.Tick += (_, _) => {
      guard.Stop();
      Note("guard ended the loop");
      Application.ExitThread();
    };
    guard.Start();
    Application.Run(main, new GtkBackend());

    var watch = Stopwatch.StartNew();
    while (!manager.IsGone && !Events.Contains("closed connection") && watch.Elapsed < TimeSpan.FromSeconds(5))
      Thread.Sleep(5);
  }

  [Test]
  public void Given_Plasmas_session_manager_When_it_asks_and_ends_the_session_Then_the_form_agrees_closes_and_the_client_leaves() {
    using var manager = new Manager();
    _heard = text => {
      if (text == "saved True") {
        // The first answers the SaveYourself every new client gets, the second the one that ends the session.
        if (Events.Count(static e => e == "saved True") == 1)
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractAny);
        else
          manager.Die();
      } else if (text.StartsWith("wants to interact", StringComparison.Ordinal))
        manager.Interact();
    };

    Run(Recording("main", static () => false), manager);

    Assert.That(Events, Is.EqualTo((string[])[
      "registered", "restart style 3", "saved True", "wants to interact 1", "main closing WindowsShutDown", "interacted, cancel False",
      "saved True", "main closed WindowsShutDown", "closed connection"]));
  }

  [Test]
  public void Given_a_form_that_cancels_When_the_session_manager_asks_Then_the_end_is_refused_and_the_application_is_asked_again_next_time() {
    using var manager = new Manager();
    var refuse = true;
    _heard = text => {
      switch (text) {
        case "saved True" when Events.Count(static e => e == "saved True") == 1:
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractAny);
          break;
        case "saved True":
          manager.Die();
          break;
        case "wants to interact 1":
          manager.Interact();
          break;
        case "interacted, cancel True":
          manager.ShutdownCancelled();
          break;
        case "saved False":
          refuse = false;
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractAny);
          break;
      }
    };

    Run(Recording("main", () => refuse), manager);

    Assert.That(Events, Is.EqualTo((string[])[
      "registered", "restart style 3", "saved True",
      "wants to interact 1", "main closing WindowsShutDown", "interacted, cancel True", "saved False",
      "wants to interact 1", "main closing WindowsShutDown", "interacted, cancel False", "saved True",
      "main closed WindowsShutDown", "closed connection"]));
  }

  [Test]
  public void Given_a_checkpoint_or_an_end_without_interaction_Then_the_forms_are_not_asked_and_close_when_the_session_ends() {
    using var manager = new Manager();
    _heard = text => {
      if (text != "saved True")
        return;
      switch (Events.Count(static e => e == "saved True")) {
        case 1:
          manager.SaveYourself(_SaveLocal, shutdown: false, _InteractAny);
          break;
        case 2:
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractNone);
          break;
        default:
          manager.Die();
          break;
      }
    };

    Run(Recording("main", static () => true), manager);

    Assert.That(Events, Is.EqualTo((string[])[
      "registered", "restart style 3", "saved True", "saved True", "saved True", "main closed WindowsShutDown", "closed connection"]));
  }

  [Test]
  public void Given_a_form_that_asks_the_user_When_the_end_is_called_off_meanwhile_Then_the_late_answer_is_not_sent_and_the_next_end_is_heard() {
    using var manager = new Manager();
    var asking = 0;
    var question = Recording("question", static () => false);
    var main = Recording("main", () => {
      if (++asking == 1)
        question.ShowDialog(); // the loop inside must hear the manager
      return false;
    });
    question.Shown += (_, _) => manager.ShutdownCancelled();
    _heard = text => {
      switch (text) {
        case "saved True" when Events.Count(static e => e == "saved True") == 1:
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractAny);
          break;
        case "saved True":
          manager.Die();
          break;
        case "wants to interact 1":
          manager.Interact();
          break;
        case "saved False":
          question.BeginInvoke(question.Close);
          break;
        case "question closed ProgrammaticClosing":
          manager.SaveYourself(_SaveGlobal, shutdown: true, _InteractAny);
          break;
      }
    };

    Run(main, manager);

    var sent = Events.Where(static e => e.StartsWith("saved", StringComparison.Ordinal) || e.StartsWith("interacted", StringComparison.Ordinal) || e.StartsWith("main", StringComparison.Ordinal));
    Assert.That(sent, Is.EqualTo((string[])[
      "saved True", "main closing WindowsShutDown", "saved False",
      "main closing WindowsShutDown", "interacted, cancel False", "saved True", "main closed WindowsShutDown"]), string.Join(", ", Events));
  }

  [Test]
  public void Given_an_open_modal_dialog_When_the_session_ends_Then_the_dialog_the_main_form_and_the_loop_end() {
    using var manager = new Manager();
    var main = Recording("main", static () => false);
    var dialog = Recording("dialog", static () => false);
    dialog.Shown += (_, _) => manager.Die();
    main.Shown += (_, _) => main.BeginInvoke(() => dialog.ShowDialog(main));

    Run(main, manager);

    Assert.That(Events.Where(static e => e.Contains("closed") || e.Contains("guard")), Is.EqualTo((string[])[
      "main closed WindowsShutDown", "dialog closed WindowsShutDown", "closed connection"]));
  }

  [Test]
  public void Given_a_session_manager_that_goes_away_Then_the_application_goes_on() {
    var manager = new Manager();
    var main = Recording("main", static () => false);
    var ticks = 0;
    using var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      if (Events.Contains("saved True") && ++ticks == 1)
        manager.Dispose();
      else if (ticks == 5)
        main.Close();
    };
    timer.Start();
    _heard = null;

    Run(main, manager);

    Assert.That(Events, Is.EqualTo((string[])["registered", "restart style 3", "saved True", "main closing ProgrammaticClosing", "main closed ProgrammaticClosing"]));
  }

  /// <summary>The manager side of <c>libSM</c> on a thread of its own, since a client that connects blocks until it is answered.</summary>
  private sealed class Manager : IDisposable {
    private static bool _initialized;
    private static Manager? _current;

    private readonly nint* _listeners;
    private readonly int _listenerCount;
    private readonly List<nint> _connections = [];
    private readonly ConcurrentQueue<Action> _orders = new();
    private readonly Thread _thread;
    private volatile bool _stop;
    private nint _client;

    internal string Address { get; }
    internal bool IsGone => _stop;

    internal Manager() {
      var error = stackalloc byte[256];
      if (!_initialized) {
        _ = IceInitThreads();
        Assert.That(SmsInitialize("stand-in", "1", &OnNewClient, 0, &OnAuthenticate, 256, error), Is.Not.Zero, Marshal.PtrToStringUTF8((nint)error));
        _initialized = true;
      }

      Assert.That(IceListenForConnections(out _listenerCount, out _listeners, 256, error), Is.Not.Zero, Marshal.PtrToStringUTF8((nint)error));
      for (var i = 0; i < _listenerCount; ++i)
        IceSetHostBasedAuthProc(_listeners[i], &OnAuthenticate);
      Address = Marshal.PtrToStringUTF8(IceComposeNetworkIdList(_listenerCount, _listeners))!;
      _current = this;
      _thread = new Thread(this.Serve) { IsBackground = true };
      _thread.Start();
    }

    internal void SaveYourself(int type, bool shutdown, int interact) => _orders.Enqueue(() => SmsSaveYourself(_client, type, shutdown ? 1 : 0, interact, 0));
    internal void Interact() => _orders.Enqueue(() => SmsInteract(_client));
    internal void ShutdownCancelled() => _orders.Enqueue(() => SmsShutdownCancelled(_client));
    internal void Die() => _orders.Enqueue(() => SmsDie(_client));

    public void Dispose() {
      _stop = true;
      _thread.Join();
    }

    private void Serve() {
      while (!_stop) {
        while (_orders.TryDequeue(out var order))
          order();

        for (var i = 0; i < _listenerCount; ++i)
          if (IsReadable(IceGetListenConnectionNumber(_listeners[i]), 0) && IceAcceptConnection(_listeners[i], out _) is var accepted and not 0)
            _connections.Add(accepted);
        foreach (var connection in _connections.ToArray())
          while (_connections.Contains(connection) && IsReadable(IceConnectionNumber(connection), 5))
            if (IceProcessMessages(connection, 0, 0) != 0)
              _connections.Remove(connection);
      }

      // As when the process of the manager ends: the sockets just close.
      foreach (var connection in _connections)
        _ = shutdown(IceConnectionNumber(connection), 2);
      IceFreeListenObjs(_listenerCount, _listeners);
    }

    private static bool IsReadable(int descriptor, int milliseconds) {
      var request = new PollRequest { Descriptor = descriptor, Events = 1 };
      return poll(&request, 1, milliseconds) > 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnAuthenticate(nint host) => 1;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnNewClient(nint client, nint data, nuint* mask, nint* callbacks, nint* reason) {
      _current!._client = client;
      *mask = 0b11_1111_1111;
      new Span<nint>(callbacks, 20).Clear();
      callbacks[0] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnRegister;
      callbacks[2] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, void>)&OnInteractRequest;
      callbacks[4] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, void>)&OnInteractDone;
      callbacks[6] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, int, int, int, void>)&OnSaveYourselfRequest;
      callbacks[8] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnPlain;
      callbacks[10] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, void>)&OnSaveYourselfDone;
      callbacks[12] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, void>)&OnCloseConnection;
      callbacks[14] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, Glib.SmProp**, void>)&OnSetProperties;
      callbacks[16] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, void>)&OnDeleteProperties;
      callbacks[18] = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnPlain;
      return 1;
    }

    /// <summary>What <c>KSMClient::registerClient</c> does: a client id, a first <c>SaveYourself</c> and its <c>SaveComplete</c>.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnRegister(nint client, nint data, nint previous) {
      Note(previous == 0 ? "registered" : "registered again");
      _ = SmsRegisterClientReply(client, "10stand-in");
      SmsSaveYourself(client, _SaveLocal, 0, _InteractNone, 0);
      SmsSaveComplete(client);
      return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnInteractRequest(nint client, nint data, int dialog) => Note($"wants to interact {dialog}");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnInteractDone(nint client, nint data, int cancel) => Note($"interacted, cancel {cancel != 0}");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSaveYourselfDone(nint client, nint data, int success) => Note($"saved {success != 0}");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSaveYourselfRequest(nint client, nint data, int type, int shutdown, int interact, int fast, int global) => Note("asks for a SaveYourself");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnPlain(nint client, nint data) => Note("unexpected message");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDeleteProperties(nint client, nint data, int count, nint names) => Note("deletes properties");

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSetProperties(nint client, nint data, int count, Glib.SmProp** properties) {
      for (var i = 0; i < count; ++i)
        if (Marshal.PtrToStringUTF8((nint)properties[i]->Name) == "RestartStyleHint")
          Note($"restart style {properties[i]->Values[0].Value[0]}");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCloseConnection(nint client, nint data, int count, nint reasons) {
      var connection = SmsGetIceConnection(client);
      SmsCleanUp(client);
      IceSetShutdownNegotiation(connection, 0);
      _ = IceCloseConnection(connection);
      _current!._connections.Remove(connection);
      Note("closed connection");
    }
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct PollRequest {
    public int Descriptor;
    public short Events;
    public short Returned;
  }

  private const string _Sm = "libSM.so.6";
  private const string _Ice = "libICE.so.6";

  [LibraryImport(_Sm, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int SmsInitialize(string vendor, string release, delegate* unmanaged[Cdecl]<nint, nint, nuint*, nint*, nint*, int> newClient, nint data,
    delegate* unmanaged[Cdecl]<nint, int> authenticate, int errorLength, byte* error);

  [LibraryImport(_Sm, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int SmsRegisterClientReply(nint client, string id);

  [LibraryImport(_Sm)]
  private static partial void SmsSaveYourself(nint client, int type, int shutdown, int interact, int fast);

  [LibraryImport(_Sm)]
  private static partial void SmsInteract(nint client);

  [LibraryImport(_Sm)]
  private static partial void SmsSaveComplete(nint client);

  [LibraryImport(_Sm)]
  private static partial void SmsShutdownCancelled(nint client);

  [LibraryImport(_Sm)]
  private static partial void SmsDie(nint client);

  [LibraryImport(_Sm)]
  private static partial void SmsCleanUp(nint client);

  [LibraryImport(_Sm)]
  private static partial nint SmsGetIceConnection(nint client);

  [LibraryImport(_Ice)]
  private static partial int IceInitThreads();

  [LibraryImport(_Ice)]
  private static partial int IceListenForConnections(out int count, out nint* listeners, int errorLength, byte* error);

  [LibraryImport(_Ice)]
  private static partial void IceSetHostBasedAuthProc(nint listener, delegate* unmanaged[Cdecl]<nint, int> authenticate);

  [LibraryImport(_Ice)]
  private static partial nint IceComposeNetworkIdList(int count, nint* listeners);

  [LibraryImport(_Ice)]
  private static partial int IceGetListenConnectionNumber(nint listener);

  [LibraryImport(_Ice)]
  private static partial void IceFreeListenObjs(int count, nint* listeners);

  [LibraryImport(_Ice)]
  private static partial nint IceAcceptConnection(nint listener, out int status);

  [LibraryImport(_Ice)]
  private static partial int IceConnectionNumber(nint connection);

  [LibraryImport(_Ice)]
  private static partial int IceProcessMessages(nint connection, nint replyWait, nint replyReady);

  [LibraryImport(_Ice)]
  private static partial void IceSetShutdownNegotiation(nint connection, int negotiate);

  [LibraryImport(_Ice)]
  private static partial int IceCloseConnection(nint connection);

  [LibraryImport("libc")]
  private static partial int poll(PollRequest* requests, nuint count, int milliseconds);

  [LibraryImport("libc")]
  private static partial int shutdown(int descriptor, int how);
}
