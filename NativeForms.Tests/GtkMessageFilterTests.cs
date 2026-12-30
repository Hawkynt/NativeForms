using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Application.AddMessageFilter"/> on real GTK (#578): genuine <c>GdkEvent</c>s put on the GDK queue reach
/// the backend's event handler, which offers the synthesized Windows messages to the filters before GTK dispatches
/// them; a swallowed message keeps the event from the control. Without a display the fixture reports itself ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class GtkMessageFilterTests {
  private static Observations? _observed;
  private static string? _skipReason;

  /// <summary>An owner-drawn control that records the input it is given.</summary>
  private sealed class Pad : OwnerDrawnControl {
    public readonly List<string> Input = [];

    protected override bool Focusable => true;

    public Pad() {
      this.KeyDown += (_, e) => this.Input.Add("down " + e.KeyCode);
      this.KeyPress += (_, e) => this.Input.Add("press " + e.KeyChar);
      this.MouseDown += (_, e) => this.Input.Add($"mouse {e.Button} {e.X},{e.Y}");
    }
  }

  /// <summary>Records the messages it sees and swallows those of <see cref="Swallow"/>.</summary>
  private sealed class Recorder : IMessageFilter {
    public readonly List<Message> Seen = [];
    public int Swallow;

    public bool PreFilterMessage(ref Message m) {
      if (m.Msg is >= 0x0100 and <= 0x0106 or >= 0x0201 and <= 0x020E)
        this.Seen.Add(m);
      return m.Msg == this.Swallow;
    }
  }

  /// <summary>A native text box whose <c>WndProc</c> records its messages and swallows the key down of <see cref="Swallow"/>.</summary>
  private sealed class Box : TextBox {
    public readonly List<int> Seen = [];
    public Keys Swallow;

    protected override void WndProc(ref Message m) {
      if (m.Msg is >= 0x0100 and <= 0x0106)
        this.Seen.Add(m.Msg);
      if (m.Msg == InputMessages.WM_KEYDOWN && (Keys)m.WParam == this.Swallow)
        return;

      base.WndProc(ref m);
    }
  }

  private sealed class Observations {
    public string? Failure;
    public List<int> BoxSeen = [];
    public string? BoxTyped;
    public string? BoxAfterSwallow;
    public nint PadHandle;
    public List<Message> Typed = [];
    public List<string> TypedInput = [];
    public List<string> EditingInput = [];
    public List<Message> Swallowed = [];
    public List<string> SwallowedInput = [];
    public List<Message> Clicked = [];
    public List<string> ClickedInput = [];
    public List<string> SwallowedClickInput = [];
    public Point ClickAt;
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

    BackendRegistry.Clear();
    BackendRegistry.Register(new GtkBackend());
    var observations = new Observations();
    var form = new Form { Text = "gtk message filter", Width = 320, Height = 200 };
    var pad = new Pad { Bounds = new Rectangle(20, 20, 200, 100) };
    form.Controls.Add(pad);
    var box = new Box { Bounds = new Rectangle(20, 130, 200, 26) };
    form.Controls.Add(box);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Exercise(observations, pad, box);
      } catch (Exception exception) {
        observations.Failure = exception.ToString();
      } finally {
        form.Close();
      }
    };
    timer.Start();

    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      observations.Failure ??= "The GTK loop never reached the exercise tick.";
      form.Close();
    };
    watchdog.Start();

    Application.Run(form);
    watchdog.Stop();
    _observed = observations;
  }

  private static void Exercise(Observations observations, Pad pad, Box box) {
    Pump();
    var top = FindToplevel();
    Assert.That(top, Is.Not.Zero, "no GtkWindow toplevel");
    gtk_test_widget_wait_for_draw(top);
    Pump();
    var window = gtk_widget_get_window(top);
    Assert.That(window, Is.Not.Zero, "the toplevel has no GdkWindow");
    observations.PadHandle = pad.Handle;

    var recorder = new Recorder();
    Application.AddMessageFilter(recorder);
    try {
      // The click comes first: it also gives the pad the focus the keys need, as a user's would.
      observations.ClickAt = new Point(30, 40);
      var screen = pad.PointToScreen(observations.ClickAt);
      Button(window, _GdkButtonPress, screen, 0);
      Pump();
      Button(window, _GdkButtonRelease, screen, _Button1Mask);
      Pump();
      observations.Clicked = [.. recorder.Seen];
      observations.ClickedInput = [.. pad.Input];

      recorder.Seen.Clear();
      pad.Input.Clear();
      Key(window, 'a');
      Pump();
      observations.Typed = [.. recorder.Seen];
      observations.TypedInput = [.. pad.Input];

      pad.Input.Clear();
      Key(window, _GdkReturn);
      Key(window, _GdkBackSpace);
      Pump();
      observations.EditingInput = [.. pad.Input];

      recorder.Seen.Clear();
      pad.Input.Clear();
      recorder.Swallow = InputMessages.WM_KEYDOWN;
      Key(window, 'b');
      Pump();
      observations.Swallowed = [.. recorder.Seen];
      observations.SwallowedInput = [.. pad.Input];

      pad.Input.Clear();
      recorder.Swallow = InputMessages.WM_LBUTTONDOWN;
      Button(window, _GdkButtonPress, screen, 0);
      Pump();
      Button(window, _GdkButtonRelease, screen, _Button1Mask);
      Pump();
      observations.SwallowedClickInput = [.. pad.Input];
    } finally {
      Application.RemoveMessageFilter(recorder);
    }

    // No filter now: the native box's own WndProc gets the keys typed into it.
    box.Focus();
    Pump();
    Key(window, 'q');
    Pump();
    observations.BoxSeen = [.. box.Seen];
    observations.BoxTyped = box.Text;
    box.Swallow = Keys.Z;
    Key(window, 'z');
    Pump();
    observations.BoxAfterSwallow = box.Text;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void A_typed_key_is_WM_KEYDOWN_WM_CHAR_and_WM_KEYUP_for_the_focused_control_and_still_reaches_it() {
    var observed = Result();
    var h = observed.PadHandle;
    Assert.That(observed.Typed, Is.EqualTo(new[] {
      Message.Create(h, InputMessages.WM_KEYDOWN, (nint)Keys.A, 1),
      Message.Create(h, InputMessages.WM_CHAR, 'a', 1),
      Message.Create(h, InputMessages.WM_KEYUP, (nint)Keys.A, unchecked((nint)0xC0000001L)),
    }));
    Assert.That(observed.TypedInput, Is.EqualTo(new[] { "down A", "press a" }));
  }

  [Test]
  public void Enter_and_Backspace_type_their_control_characters_into_an_owner_drawn_control()
    => Assert.That(Result().EditingInput, Is.EqualTo(new[] { "down Return", "press \r", "down Back", "press \b" }));

  [Test]
  public void A_swallowed_WM_KEYDOWN_keeps_the_key_from_the_control() {
    var observed = Result();
    Assert.That(observed.Swallowed.Select(m => m.Msg), Is.EqualTo(new[] { InputMessages.WM_KEYDOWN, InputMessages.WM_KEYUP }));
    Assert.That(observed.SwallowedInput, Is.Empty);
  }

  [Test]
  public void A_click_is_WM_LBUTTONDOWN_and_WM_LBUTTONUP_at_the_client_point_and_still_reaches_the_control() {
    var observed = Result();
    var at = (nint)((observed.ClickAt.Y << 16) | observed.ClickAt.X);
    Assert.That(observed.Clicked, Is.EqualTo(new[] {
      Message.Create(observed.PadHandle, InputMessages.WM_LBUTTONDOWN, InputMessages.MK_LBUTTON, at),
      Message.Create(observed.PadHandle, InputMessages.WM_LBUTTONUP, 0, at),
    }));
    Assert.That(observed.ClickedInput, Is.EqualTo(new[] { $"mouse Left {observed.ClickAt.X},{observed.ClickAt.Y}" }));
  }

  [Test]
  public void A_swallowed_WM_LBUTTONDOWN_keeps_the_press_from_the_control()
      => Assert.That(Result().SwallowedClickInput, Is.Empty);

  [Test]
  public void A_native_text_box_gets_the_keys_typed_into_it_at_its_WndProc_and_base_types_them() {
    var observed = Result();
    Assert.That(observed.BoxSeen, Is.EqualTo(new[] { InputMessages.WM_KEYDOWN, InputMessages.WM_CHAR, InputMessages.WM_KEYUP }));
    Assert.That(observed.BoxTyped, Is.EqualTo("q"));
  }

  [Test]
  public void A_WndProc_that_swallows_a_key_down_keeps_the_key_from_the_native_text_box()
      => Assert.That(Result().BoxAfterSwallow, Is.EqualTo("q"));

  // --- GTK plumbing (as GtkToolTipClickThroughTests, through the GDK queue) ---------------------

  /// <summary>
  /// Descends the GDK window tree the way the X server picks a delivery window: the topmost visible
  /// child containing the point wins, recursively.
  /// </summary>
  private static (nint Window, Point Local) Resolve(nint root, Point screen) {
    gdk_window_get_origin(root, out var originX, out var originY);
    var window = root;
    var local = new Point(screen.X - originX, screen.Y - originY);

    for (var depth = 0; depth < 32; ++depth) {
      var children = gdk_window_get_children(window);
      if (children == 0)
        break;

      var count = g_list_length(children);
      var hit = (nint)0;
      var hitPoint = Point.Empty;
      for (var i = 0u; i < count; ++i) {
        var child = g_list_nth_data(children, i);
        if (child == 0 || gdk_window_is_visible(child) == 0)
          continue;

        gdk_window_get_position(child, out var childX, out var childY);
        var bounds = new Rectangle(childX, childY, gdk_window_get_width(child), gdk_window_get_height(child));
        if (!bounds.Contains(local))
          continue;

        hit = child;
        hitPoint = new Point(local.X - childX, local.Y - childY);
        break;
      }

      g_list_free(children);
      if (hit == 0)
        break;

      window = hit;
      local = hitPoint;
    }

    return (window, local);
  }

  private static void Button(nint root, int type, Point screen, uint state) {
    var (window, local) = Resolve(root, screen);
    var evt = gdk_event_new(type);
    unsafe {
      ref var press = ref Unsafe.AsRef<GdkButtonEvent>((void*)evt);
      press.Window = g_object_ref(window);
      press.SendEvent = 1;
      press.Time = _clock += 16;
      press.X = local.X;
      press.Y = local.Y;
      press.State = state;
      press.Button = 1;
      press.XRoot = screen.X;
      press.YRoot = screen.Y;
    }

    Dispatch(evt, Pointer());
  }

  /// <summary>Sends one press and one release of a key symbol to the toplevel's GdkWindow.</summary>
  private static void Key(nint window, uint keyval) {
    KeyEvent(window, _GdkKeyPress, keyval);
    KeyEvent(window, _GdkKeyRelease, keyval);
  }

  private static void KeyEvent(nint window, int type, uint keyval) {
    var evt = gdk_event_new(type);
    unsafe {
      ref var key = ref Unsafe.AsRef<GdkKeyEvent>((void*)evt);
      key.Window = g_object_ref(window);
      key.SendEvent = 1;
      key.Time = _clock += 16;
      key.KeyVal = keyval;
      key.HardwareKeycode = KeycodeFor(keyval);
    }

    Dispatch(evt, Keyboard());
  }

  private static void Dispatch(nint evt, nint device) {
    if (device != 0)
      gdk_event_set_device(evt, device);

    // Through the GDK queue, so the event reaches GDK's event handler as a real one does.
    gdk_event_put(evt);
    gdk_event_free(evt);
  }

  private static nint Pointer() {
    var display = gdk_display_get_default();
    return display == 0 ? 0 : gdk_seat_get_pointer(gdk_display_get_default_seat(display));
  }

  private static nint Keyboard() {
    var display = gdk_display_get_default();
    return display == 0 ? 0 : gdk_seat_get_keyboard(gdk_display_get_default_seat(display));
  }

  /// <summary>The hardware keycode the live keymap maps a symbol to.</summary>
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

  private static uint _clock = 7000;

  private const int _GdkButtonPress = 4;
  private const int _GdkButtonRelease = 7;
  private const int _GdkKeyPress = 8;
  private const int _GdkKeyRelease = 9;
  private const uint _Button1Mask = 1 << 8;
  private const uint _GdkBackSpace = 0xFF08;
  private const uint _GdkReturn = 0xFF0D;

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

  /// <summary>The C layout of <c>GdkEventButton</c> up to the root coordinates.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct GdkButtonEvent {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public uint Time;
    public double X;
    public double Y;
    public nint Axes;
    public uint State;
    public uint Button;
    public nint Device;
    public double XRoot;
    public double YRoot;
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

  [LibraryImport(Gdk)] private static partial nint gdk_event_new(int type);
  [LibraryImport(Gdk)] private static partial void gdk_event_free(nint @event);
  [LibraryImport(Gdk)] private static partial void gdk_event_put(nint @event);
  [LibraryImport(Gdk)] private static partial void gdk_event_set_device(nint @event, nint device);
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default();
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default_seat(nint display);
  [LibraryImport(Gdk)] private static partial nint gdk_seat_get_keyboard(nint seat);
  [LibraryImport(Gdk)] private static partial nint gdk_seat_get_pointer(nint seat);
  [LibraryImport(Gdk)] private static partial nint gdk_keymap_get_for_display(nint display);
  [LibraryImport(Gdk)] private static partial nint gdk_window_get_children(nint window);
  [LibraryImport(Gdk)] private static partial void gdk_window_get_position(nint window, out int x, out int y);
  [LibraryImport(Gdk)] private static partial int gdk_window_get_width(nint window);
  [LibraryImport(Gdk)] private static partial int gdk_window_get_height(nint window);
  [LibraryImport(Gdk)] private static partial int gdk_window_is_visible(nint window);
  [LibraryImport(Gdk)] private static partial void gdk_window_get_origin(nint window, out int x, out int y);

  [LibraryImport(Gdk)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool gdk_keymap_get_entries_for_keyval(nint keymap, uint keyval, out nint keys, out int count);

  [LibraryImport(GLib)] private static partial uint g_list_length(nint list);
  [LibraryImport(GLib)] private static partial nint g_list_nth_data(nint list, uint n);
  [LibraryImport(GLib)] private static partial void g_list_free(nint list);
  [LibraryImport(GLib)] private static partial void g_free(nint memory);
  [LibraryImport(GObject)] private static partial nint g_object_ref(nint instance);
}
