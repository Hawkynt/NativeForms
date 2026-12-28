using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #705 on a real GTK loop: an application that ends itself from <see cref="Form.Load"/>, from a dialog or from a
/// worker thread does end, and a window GTK is still tearing down calls no released peer. Without a display the
/// fixture reports itself ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkApplicationExitTests {
  /// <summary>Whether the toolkit's handlers were still connected behind the window's "destroy" signal; -1 when not seen.</summary>
  private static int _connectedAfterDestroy;

  private static nint _peerHandle;

  [SetUp]
  public void RequireGtk() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: this needs a real GTK display.");

    BackendRegistry.Register(new GtkBackend());
  }

  /// <summary>Runs <paramref name="main"/>; a loop still running after ten seconds is ended and reported.</summary>
  private static bool EndsByItself(Form main) {
    var ended = true;
    using var watchdog = new Timer { Interval = 10_000 };
    watchdog.Tick += (_, _) => {
      ended = false;
      watchdog.Stop();
      Application.ExitThread();
    };
    watchdog.Start();
    Application.Run(main);
    watchdog.Stop();
    return ended;
  }

  private static Form Recording(string name, List<string> events) {
    var form = new Form { Text = name, Width = 240, Height = 120 };
    form.Controls.Add(new Button { Text = "button", Width = 80, Height = 26 });
    form.FormClosing += (_, e) => events.Add(name + " closing " + e.CloseReason);
    form.FormClosed += (_, e) => events.Add(name + " closed " + e.CloseReason);
    return form;
  }

  [Test]
  public void Given_a_main_form_whose_Load_calls_Exit_When_it_runs_Then_Run_returns() {
    var events = new List<string>();
    var main = Recording("main", events);
    main.Load += (_, _) => Application.Exit();

    Assert.That(EndsByItself(main), Is.True);
    Assert.That(events, Is.EqualTo((string[])["main closing ApplicationExitCall", "main closed ApplicationExitCall"]));
  }

  [Test]
  public void Given_a_dialog_shown_in_Load_that_calls_Exit_When_the_main_form_runs_Then_Run_returns() {
    var events = new List<string>();
    var main = Recording("main", events);
    var login = Recording("login", events);
    login.Shown += (_, _) => Application.Exit();
    var result = DialogResult.None;
    main.Load += (_, _) => result = login.ShowDialog(main);

    Assert.That(EndsByItself(main), Is.True);
    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
    Assert.That(events, Is.EqualTo((string[])[
      "main closing ApplicationExitCall", "login closing ApplicationExitCall",
      "main closed ApplicationExitCall", "login closed ApplicationExitCall"]));
  }

  [Test]
  public void Given_a_dialog_that_closes_itself_in_Load_When_it_is_shown_Then_ShowDialog_returns() {
    var events = new List<string>();
    var main = Recording("main", events);
    var dialog = Recording("dialog", events);
    dialog.Load += (_, _) => dialog.Close();
    var result = DialogResult.None;
    main.Shown += (_, _) => {
      result = dialog.ShowDialog(main);
      main.Close();
    };

    Assert.That(EndsByItself(main), Is.True);
    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
    Assert.That(events, Does.Contain("dialog closed ProgrammaticClosing"));
  }

  [Test]
  public void Given_a_worker_thread_When_it_calls_Exit_Then_the_open_forms_close_on_the_loop() {
    var events = new List<string>();
    var main = Recording("main", events);
    var tool = Recording("tool", events);
    var closingThread = 0;
    main.FormClosing += (_, _) => closingThread = Environment.CurrentManagedThreadId;
    main.Shown += (_, _) => {
      tool.Show();
      new Thread(Application.Exit) { IsBackground = true }.Start();
    };

    Assert.That(EndsByItself(main), Is.True);
    Assert.That(closingThread, Is.EqualTo(Environment.CurrentManagedThreadId));
    Assert.That(events, Is.EqualTo((string[])[
      "main closing ApplicationExitCall", "tool closing ApplicationExitCall",
      "main closed ApplicationExitCall", "tool closed ApplicationExitCall"]));
  }

  [Test]
  public unsafe void Given_a_window_that_closes_When_its_form_let_the_peer_go_Then_no_handler_is_left_for_the_rest_of_the_teardown() {
    _connectedAfterDestroy = -1;
    var main = Recording("main", []);
    main.Shown += (_, _) => {
      var peer = (GtkWindowPeer)main.WindowPeer!;
      _peerHandle = peer.CallbackData;
      NativeMethods.g_signal_connect_data(
          peer.WidgetHandle, "destroy", (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&AfterDestroy, 0, 0, 0);
      main.Close();
    };

    Assert.That(EndsByItself(main), Is.True);
    Assert.That(_connectedAfterDestroy, Is.Zero, "GTK goes on with the window after this signal, and the peer's handle is free");
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void AfterDestroy(nint widget, nint userData)
    => _connectedAfterDestroy = NativeMethods.g_signal_handler_find(widget, NativeMethods.G_SIGNAL_MATCH_DATA, 0, 0, 0, 0, _peerHandle) == 0 ? 0 : 1;
}
