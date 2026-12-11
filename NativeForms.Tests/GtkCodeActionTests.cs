using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <see cref="CodeTextBox"/> code-action menu on real GTK: it is a light-dismiss popup holding the
/// pointer and keyboard grab, so whether Ctrl+. opens it without typing a period, whether arrow keys
/// and Enter reach it rather than the editor or the form's accept button, and whether the editor gets
/// the keyboard back afterwards are platform questions the headless backend cannot answer. Input is
/// injected in-process as genuine <c>GdkEvent</c>s through <c>gtk_main_do_event</c>; without a display
/// the fixture reports itself ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkCodeActionTests {
  private const uint _KeyReturn = 0xFF0D;
  private const uint _KeyDown = 0xFF54;
  private const uint _ControlMask = 1 << 2;

  private static Observations? _observed;
  private static string? _skipReason;

  /// <summary>Everything the run on the GTK loop recorded; the tests only assert against it.</summary>
  private sealed class Observations {
    public string? Failure;
    public bool LightbulbBeforeCtrlPeriod;
    public bool MenuOpenAfterCtrlPeriod;
    public string TextAfterCtrlPeriod = "<not run>";
    public string TextAfterEnter = "<not run>";
    public bool MenuOpenAfterEnter = true;
    public string TextAfterTyping = "<not run>";
    public int AcceptClicks;
  }

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsLinux()) {
      _skipReason = "GTK is only exercised on Linux.";
      return;
    }

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))) {
      _skipReason = "No DISPLAY: these assertions need a real GTK display.";
      return;
    }

    BackendRegistry.Register(new GtkBackend());
    var observations = new Observations();

    var form = new Form { Text = "gtk code actions", Width = 640, Height = 320 };
    var code = new CodeTextBox { Bounds = new Rectangle(10, 10, 600, 200), Text = "var x = 1;" };
    IReadOnlyList<CodeAction> actions = [
      new("Use explicit type", CodeActionKind.Refactor) { GetEdits = _ => ValueTask.FromResult<IReadOnlyList<TextEdit>?>([new TextEdit(0, 3, "int")]) },
      new("Rename x to count") { GetEdits = _ => ValueTask.FromResult<IReadOnlyList<TextEdit>?>([new TextEdit(4, 1, "count")]) },
    ];
    code.CodeActionsSource = (_, _) => ValueTask.FromResult<IReadOnlyList<CodeAction>?>(actions);
    var accept = new Button { Bounds = new Rectangle(10, 220, 90, 28), Text = "OK" };
    accept.Click += (_, _) => ++observations.AcceptClicks;
    form.Controls.AddRange(code, accept);
    form.AcceptButton = accept;

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Exercise(observations, code);
      } catch (Exception exception) {
        observations.Failure = exception.ToString();
      } finally {
        Application.Exit();
      }
    };
    timer.Start();

    // A watchdog, so a machine where the window never maps ends the loop instead of hanging.
    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      observations.Failure ??= "The GTK loop never reached the exercise tick.";
      Application.Exit();
    };
    watchdog.Start();

    Application.Run(form);
    watchdog.Stop();
    _observed = observations;
  }

  /// <summary>Runs on the GTK loop with the form on screen: waits for the lightbulb, opens the menu, picks the second entry.</summary>
  private static void Exercise(Observations observations, CodeTextBox code) {
    Pump();
    var top = FindToplevel();
    Assert.That(top, Is.Not.Zero, "no GtkWindow toplevel");
    gtk_test_widget_wait_for_draw(top);
    Pump();

    var window = gtk_widget_get_window(top);
    Assert.That(window, Is.Not.Zero, "the toplevel has no GdkWindow");

    code.Focus();
    code.Select(5, 0);
    Pump();
    // The debounce (300 ms) runs on the real loop.
    var until = DateTime.UtcNow.AddSeconds(5);
    while (!code.LightbulbVisible && DateTime.UtcNow < until) {
      gtk_main_iteration_do(0);
      Thread.Sleep(10);
    }

    observations.LightbulbBeforeCtrlPeriod = code.LightbulbVisible;

    Key(window, '.', _ControlMask);
    Pump();
    observations.MenuOpenAfterCtrlPeriod = code.CodeActionsVisible;
    observations.TextAfterCtrlPeriod = code.Text;

    Key(window, _KeyDown);
    Pump();
    Key(window, _KeyReturn);
    Pump();
    observations.MenuOpenAfterEnter = code.CodeActionsVisible;
    observations.TextAfterEnter = code.Text;

    Type(window, "z");
    Pump();
    observations.TextAfterTyping = code.Text;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void The_lightbulb_shows_and_ctrl_period_opens_the_menu_without_typing() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.LightbulbBeforeCtrlPeriod, Is.True);
      Assert.That(observed.MenuOpenAfterCtrlPeriod, Is.True);
      Assert.That(observed.TextAfterCtrlPeriod, Is.EqualTo("var x = 1;"), "no period was typed");
    });
  }

  [Test]
  public void Down_and_enter_reach_the_menu_and_apply_the_second_action() {
    var observed = Result();
    Assert.Multiple(() => {
      // Fixes are listed before refactorings: Down moves from "Rename x to count" to "Use explicit type".
      Assert.That(observed.TextAfterEnter, Is.EqualTo("int x = 1;"));
      Assert.That(observed.MenuOpenAfterEnter, Is.False);
      Assert.That(observed.AcceptClicks, Is.Zero);
    });
  }

  [Test]
  public void After_applying_the_keyboard_is_back_in_the_text() {
    var observed = Result();
    Assert.That(observed.TextAfterTyping, Does.Contain("z"));
  }

  // --- GTK plumbing ----------------------------------------------------------------------------

  /// <summary>Types each character as a key press/release pair aimed at the focused widget.</summary>
  private static void Type(nint window, string text) {
    foreach (var c in text) {
      Key(window, c);
      Pump();
    }
  }

  /// <summary>Sends one press and one release of a key symbol, with a GDK modifier state, to the toplevel's GdkWindow.</summary>
  private static void Key(nint window, uint keyval, uint state = 0) {
    KeyEvent(window, _GdkKeyPress, keyval, state);
    KeyEvent(window, _GdkKeyRelease, keyval, state);
  }

  private static void KeyEvent(nint window, int type, uint keyval, uint state) {
    var display = gdk_display_get_default();
    var keyboard = display == 0 ? 0 : gdk_seat_get_keyboard(gdk_display_get_default_seat(display));

    var evt = gdk_event_new(type);
    unsafe {
      ref var key = ref Unsafe.AsRef<GdkKeyEvent>((void*)evt);
      key.Window = g_object_ref(window);
      key.SendEvent = 1;
      key.Time = _clock += 16;
      key.KeyVal = keyval;
      key.State = state;
      key.HardwareKeycode = KeycodeFor(keyval);
    }

    if (keyboard != 0)
      gdk_event_set_device(evt, keyboard);

    gtk_main_do_event(evt);
    gdk_event_free(evt);
  }

  /// <summary>The hardware keycode the live keymap maps a symbol to; input methods consult it
  /// alongside the symbol, so leaving it at zero can make a key look synthetic.</summary>
  private static ushort KeycodeFor(uint keyval) {
    var keymap = gdk_keymap_get_for_display(gdk_display_get_default());
    if (keymap == 0 || !gdk_keymap_get_entries_for_keyval(keymap, keyval, out var keys, out var count) || count <= 0)
      return 0;

    unsafe {
      var keycode = (ushort)Unsafe.AsRef<GdkKeymapKey>((void*)keys).Keycode;
      g_free(keys);
      return keycode;
    }
  }

  private static void Pump() {
    for (var i = 0; i < 400 && gtk_events_pending() != 0; ++i)
      gtk_main_iteration_do(0);
  }

  private static nint FindToplevel() {
    var toplevels = gtk_window_list_toplevels();
    var count = g_list_length(toplevels);
    var found = (nint)0;
    for (var i = 0u; i < count; ++i) {
      var candidate = g_list_nth_data(toplevels, i);
      if (Marshal.PtrToStringUTF8(gtk_widget_get_name(candidate)) == "GtkWindow")
        found = candidate;
    }

    g_list_free(toplevels);
    return found;
  }

  private static uint _clock = 3000;

  private const int _GdkKeyPress = 8;
  private const int _GdkKeyRelease = 9;

  /// <summary>The C layout of <c>GdkEventKey</c> up to the keyboard group.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct GdkKeyEvent {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public uint Time;
    public uint State;
    public uint KeyVal;
    public int Length;
    public nint String;
    public ushort HardwareKeycode;
    public byte Group;
    public uint IsModifier;
  }

  /// <summary>One entry of the array <c>gdk_keymap_get_entries_for_keyval</c> fills.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct GdkKeymapKey {
    public uint Keycode;
    public int Group;
    public int Level;
  }

  private const string Gtk = "libgtk-3.so.0";
  private const string Gdk = "libgdk-3.so.0";
  private const string GLib = "libglib-2.0.so.0";
  private const string GObject = "libgobject-2.0.so.0";

  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_window(nint widget);
  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_name(nint widget);
  [LibraryImport(Gtk)] private static partial nint gtk_window_list_toplevels();
  [LibraryImport(Gtk)] private static partial int gtk_test_widget_wait_for_draw(nint widget);
  [LibraryImport(Gtk)] private static partial int gtk_events_pending();
  [LibraryImport(Gtk)] private static partial int gtk_main_iteration_do(int blocking);
  [LibraryImport(Gtk)] private static partial void gtk_main_do_event(nint @event);

  [LibraryImport(Gdk)] private static partial nint gdk_event_new(int type);
  [LibraryImport(Gdk)] private static partial void gdk_event_free(nint @event);
  [LibraryImport(Gdk)] private static partial void gdk_event_set_device(nint @event, nint device);
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default();
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default_seat(nint display);
  [LibraryImport(Gdk)] private static partial nint gdk_seat_get_keyboard(nint seat);
  [LibraryImport(Gdk)] private static partial nint gdk_keymap_get_for_display(nint display);

  [LibraryImport(Gdk)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool gdk_keymap_get_entries_for_keyval(nint keymap, uint keyval, out nint keys, out int count);

  [LibraryImport(GLib)] private static partial uint g_list_length(nint list);
  [LibraryImport(GLib)] private static partial nint g_list_nth_data(nint list, uint n);
  [LibraryImport(GLib)] private static partial void g_list_free(nint list);
  [LibraryImport(GLib)] private static partial void g_free(nint memory);
  [LibraryImport(GObject)] private static partial nint g_object_ref(nint instance);
}
