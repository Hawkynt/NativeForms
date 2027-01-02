using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Focus-change validation (#437) on real GTK widgets: the focus moves through <c>gtk_widget_grab_focus</c>
/// and GTK's own Tab handling, the peers report it through "focus-in-event"/"focus-out-event", and a
/// cancelled <see cref="Control.Validating"/> has to put the focus back on a native <c>GtkEntry</c> from
/// inside the arriving widget's focus-in handler. The headless fixture proves the logic; this one proves
/// GTK goes through it and accepts the nested focus change. The window is activated with a synthetic
/// focus-change event, since a display without a window manager never gives a toplevel the focus.
/// Without a display the fixture reports itself as ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkFocusValidationTests {
  private const uint _KeyTab = 0xFF09;

  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public bool FirstFocusedAtStart;
    public bool FirstKeptFocusOnGrab;
    public bool SecondFocusedAfterRefusedGrab;
    public int SecondEntersWhileInvalid;
    public bool FirstKeptFocusOnTab;
    public bool SecondFocusedOnceValid;
    public int Validated;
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
    var form = new Form { Text = "gtk focus validation", Width = 360, Height = 160 };
    var first = new TextBox { Bounds = new Rectangle(10, 10, 300, 26), TabIndex = 0 };
    var second = new TextBox { Bounds = new Rectangle(10, 50, 300, 26), TabIndex = 1 };
    form.Controls.AddRange(first, second);

    var valid = false;
    first.Validating += (_, e) => e.Cancel = !valid;
    first.Validated += (_, _) => ++observations.Validated;
    second.Enter += (_, _) => {
      if (!valid)
        ++observations.SecondEntersWhileInvalid;
    };

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Pump();
        var top = FindToplevel();
        Assert.That(top, Is.Not.Zero, "no GtkWindow toplevel");
        gtk_test_widget_wait_for_draw(top);
        var window = gtk_widget_get_window(top);
        Activate(window);
        Pump();

        first.Focus();
        Pump();
        observations.FirstFocusedAtStart = first.Focused;

        second.Focus();
        Pump();
        observations.FirstKeptFocusOnGrab = first.Focused;
        observations.SecondFocusedAfterRefusedGrab = second.Focused;

        Key(window, _KeyTab);
        Pump();
        observations.FirstKeptFocusOnTab = first.Focused && !second.Focused;

        valid = true;
        second.Focus();
        Pump();
        observations.SecondFocusedOnceValid = second.Focused && form.ActiveControl == second;
      } catch (Exception exception) {
        observations.Failure = exception.ToString();
      } finally {
        // A modeless form validates before it closes: an entry still invalid would veto the close.
        valid = true;
        form.Close();
      }
    };
    timer.Start();

    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      observations.Failure ??= "The GTK loop never reached the exercise tick.";
      valid = true;
      form.Close();
    };
    watchdog.Start();

    Application.Run(form);
    watchdog.Stop();
    _observed = observations;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    Assert.That(_observed.FirstFocusedAtStart, Is.True, "the first entry never reported the focus");
    return _observed;
  }

  [Test]
  public void A_refused_grab_puts_the_focus_back_on_the_entry() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.FirstKeptFocusOnGrab, Is.True);
      Assert.That(observed.SecondFocusedAfterRefusedGrab, Is.False);
      Assert.That(observed.SecondEntersWhileInvalid, Is.Zero);
    });
  }

  [Test]
  public void Tab_out_of_an_invalid_entry_keeps_the_focus()
      => Assert.That(Result().FirstKeptFocusOnTab, Is.True);

  [Test]
  public void A_valid_entry_lets_the_focus_go_and_raises_Validated_once() {
    var observed = Result();
    Assert.Multiple(() => {
      Assert.That(observed.SecondFocusedOnceValid, Is.True);
      Assert.That(observed.Validated, Is.EqualTo(1));
    });
  }

  // --- GTK plumbing ----------------------------------------------------------------------------

  /// <summary>Gives the toplevel the keyboard as a window manager would, so focus-in events flow.</summary>
  private static void Activate(nint window) {
    var evt = gdk_event_new(_GdkFocusChange);
    unsafe {
      ref var focus = ref Unsafe.AsRef<GdkEventFocus>((void*)evt);
      focus.Window = g_object_ref(window);
      focus.SendEvent = 1;
      focus.In = 1;
    }

    gtk_main_do_event(evt);
    gdk_event_free(evt);
  }

  private static void Key(nint window, uint keyval) {
    KeyEvent(window, _GdkKeyPress, keyval);
    KeyEvent(window, _GdkKeyRelease, keyval);
  }

  private static void KeyEvent(nint window, int type, uint keyval) {
    var display = gdk_display_get_default();
    var keyboard = display == 0 ? 0 : gdk_seat_get_keyboard(gdk_display_get_default_seat(display));
    var evt = gdk_event_new(type);
    unsafe {
      ref var key = ref Unsafe.AsRef<GdkKeyEvent>((void*)evt);
      key.Window = g_object_ref(window);
      key.SendEvent = 1;
      key.Time = _clock += 16;
      key.KeyVal = keyval;
      key.HardwareKeycode = KeycodeFor(keyval);
    }

    if (keyboard != 0)
      gdk_event_set_device(evt, keyboard);

    gtk_main_do_event(evt);
    gdk_event_free(evt);
  }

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
  private const int _GdkFocusChange = 12;

  [StructLayout(LayoutKind.Sequential)]
  private struct GdkEventFocus {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public short In;
  }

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
