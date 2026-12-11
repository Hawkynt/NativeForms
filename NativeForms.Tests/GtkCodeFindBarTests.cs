using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <see cref="CodeTextBox"/> find bar on real GTK: its search box is a native <c>GtkEntry</c> hosted
/// inside the owner-drawn editor, so whether Ctrl+F puts the keyboard there, whether typed characters
/// arrive, and whether Enter and Escape reach the bar instead of the form's accept and cancel buttons
/// are platform questions the headless backend cannot answer. Input is injected in-process as genuine
/// <c>GdkEvent</c>s through <c>gtk_main_do_event</c>; without a display the fixture reports itself ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkCodeFindBarTests {
  private const uint _KeyReturn = 0xFF0D;
  private const uint _KeyEscape = 0xFF1B;
  private const uint _ControlMask = 1 << 2;

  private static Observations? _observed;
  private static string? _skipReason;

  /// <summary>Everything the run on the GTK loop recorded; the tests only assert against it.</summary>
  private sealed class Observations {
    public string? Failure;
    public bool BarOpenedByCtrlF;
    public string FindTextAfterTyping = "<not run>";
    public int MatchesAfterTyping = -1;
    public int SelectionAfterTyping = -1;
    public int SelectionAfterEnter = -1;
    public bool BarOpenAfterEscape = true;
    public int AcceptClicks, CancelClicks;
    public string TextAtEnd = "<not run>";
    public string TextAfterTypingPastEscape = "<not run>";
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

    var form = new Form { Text = "gtk code find bar", Width = 640, Height = 320 };
    var code = new CodeTextBox { Bounds = new Rectangle(10, 10, 600, 200), Text = "foo bar foo\nfoo" };
    var accept = new Button { Bounds = new Rectangle(10, 220, 90, 28), Text = "OK" };
    var cancel = new Button { Bounds = new Rectangle(110, 220, 90, 28), Text = "Cancel" };
    accept.Click += (_, _) => ++observations.AcceptClicks;
    cancel.Click += (_, _) => ++observations.CancelClicks;
    form.Controls.AddRange(code, accept, cancel);
    form.AcceptButton = accept;
    form.CancelButton = cancel;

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

  /// <summary>Runs on the GTK loop with the form on screen: opens the bar, types, navigates, closes.</summary>
  private static void Exercise(Observations observations, CodeTextBox code) {
    Pump();
    var top = FindToplevel();
    Assert.That(top, Is.Not.Zero, "no GtkWindow toplevel");
    gtk_test_widget_wait_for_draw(top);
    Pump();

    var window = gtk_widget_get_window(top);
    Assert.That(window, Is.Not.Zero, "the toplevel has no GdkWindow");

    code.Focus();
    Pump();
    Key(window, 'f', _ControlMask);
    Pump();
    observations.BarOpenedByCtrlF = code.FindBarVisible;

    Type(window, "foo");
    Pump();
    observations.FindTextAfterTyping = code.FindText;
    observations.MatchesAfterTyping = code.FindBarResult.Matches.Count;
    observations.SelectionAfterTyping = code.SelectionStart;

    Key(window, _KeyReturn);
    Pump();
    observations.SelectionAfterEnter = code.SelectionStart;

    Key(window, _KeyEscape);
    Pump();
    observations.BarOpenAfterEscape = code.FindBarVisible;
    observations.TextAtEnd = code.Text;
    Type(window, "z");
    Pump();
    observations.TextAfterTypingPastEscape = code.Text;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void Ctrl_f_opens_the_bar_and_typing_lands_in_its_search_box() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.BarOpenedByCtrlF, Is.True);
      Assert.That(observed.FindTextAfterTyping, Is.EqualTo("foo"));
      Assert.That(observed.MatchesAfterTyping, Is.EqualTo(3));
      Assert.That(observed.SelectionAfterTyping, Is.EqualTo(0), "search as you type selects the first match");
      Assert.That(observed.TextAtEnd, Is.EqualTo("foo bar foo\nfoo"), "nothing typed reached the document");
    });
  }

  [Test]
  public void Enter_in_the_search_box_goes_to_the_next_match_not_to_the_accept_button() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.SelectionAfterEnter, Is.EqualTo(8));
      Assert.That(observed.AcceptClicks, Is.Zero);
    });
  }

  [Test]
  public void Escape_closes_the_bar_and_returns_the_keyboard_to_the_text() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.BarOpenAfterEscape, Is.False);
      Assert.That(observed.TextAfterTypingPastEscape, Is.EqualTo("foo bar z\nfoo"), "the keyboard is back in the text: typing replaces the selected match");
      Assert.That(observed.CancelClicks, Is.Zero);
    });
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
