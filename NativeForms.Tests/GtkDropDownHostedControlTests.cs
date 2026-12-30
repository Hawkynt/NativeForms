using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Controls hosted in a drop-down on real GTK (#1037). The popup is a window the display server never gives the keyboard:
/// these tests press genuine <c>GdkEventButton</c>s on the hosted widgets' own windows and send keys to the form's window,
/// where the server sends them, and read what the controls got. Without a display the fixture reports itself as ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkDropDownHostedControlTests {
  private const int _GdkMotionNotify = 3;
  private const int _GdkButtonPress = 4;
  private const int _GdkButtonRelease = 7;

  private static readonly Dictionary<string, object?> _seen = [];
  private static string? _failure;
  private static string? _skipReason;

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
    var form = new Form { Text = "hosted drop-down", Width = 520, Height = 420 };
    var editor = new TextBox { Bounds = new(20, 20, 200, 28), Text = "owner" };
    var other = new TextBox { Bounds = new(20, 60, 200, 28) };
    form.Controls.Add(editor);
    form.Controls.Add(other);

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      var previous = CountCriticals();
      try {
        Pump();
        form.Activate();
        Settle();
        Popup(editor, other);
        Completion(form, editor, other);
        Kinds(editor);
        ClosedByTheFocus(editor);
        ClosedUntouched(editor);
      } catch (Exception exception) {
        _failure = exception.ToString();
      } finally {
        StopCounting(previous);
        _seen["criticals"] = _criticals;
        form.Close();
      }
    };
    timer.Start();

    var watchdog = new Timer { Interval = 60_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      _failure ??= "The GTK loop never finished the observations.";
      form.Close();
    };
    watchdog.Start();
    Application.Run(form);
    watchdog.Stop();
  }

  /// <summary>A drop-down that closes itself: a text box, a combo box and a panel with a button.</summary>
  private static void Popup(TextBox editor, TextBox other) {
    var box = new TextBox { Size = new(140, 28) };
    var combo = new ComboBox { Size = new(140, 28), DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.AddRange(["one", "two", "three"]);
    var clicks = 0;
    var button = new Button { Text = "Go", Bounds = new(10, 5, 60, 28) };
    button.Click += (_, _) => ++clicks;
    var panel = new Panel { Size = new(140, 40) };
    panel.Controls.Add(button);

    var dropDown = new ToolStripDropDown();
    foreach (var control in new Control[] { box, combo, panel })
      dropDown.Items.Add(new ToolStripControlHost(control));

    editor.Focus();
    Settle();
    dropDown.Show(editor, 0, 30);
    Settle();
    _seen["opens"] = (dropDown.IsOpen, IsMapped(box), IsMapped(combo), IsMapped(button));
    _seen["focus stays"] = (editor.Focused, box.Focused);

    Press(box);
    Settle();
    _seen["click focuses"] = (editor.Focused, box.Focused);
    Type("abc");
    _seen["typed"] = (editor.Text, box.Text);

    SendKeys.SendWait("{TAB}");
    Settle();
    _seen["tab"] = (box.Focused, combo.Focused);

    Press(combo);
    Settle();
    var listed = combo.DroppedDown;
    SendKeys.SendWait("{ESC}");
    Settle();
    _seen["combo"] = (listed, combo.DroppedDown, dropDown.IsOpen);

    Press(button);
    Settle();
    _seen["button"] = (clicks, dropDown.IsOpen);

    box.Size = new(200, 60);
    Settle();
    var popup = Toplevel(box);
    _seen["resized"] = (gtk_widget_get_allocated_width(popup), box.Width);

    box.Focus();
    Settle();
    SendKeys.SendWait("{ESC}");
    Settle();
    _seen["escape"] = (dropDown.IsOpen, editor.Focused);
    Type("!");
    _seen["typed after"] = (editor.Text.Contains('!'), box.Text);

    dropDown.Show(editor, 0, 90);
    Settle();
    box.Focus();
    Settle();
    var again = box.Focused;
    Press(other);
    Settle();
    _seen["outside press"] = (again, dropDown.IsOpen, other.Focused);
  }

  /// <summary>A completion list: it stays open and leaves the keyboard in the text box below which it hangs.</summary>
  private static void Completion(Form form, TextBox editor, TextBox other) {
    var list = new ListBox { Size = new(140, 90) };
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var filter = new TextBox { Size = new(140, 28) };
    var popup = new ToolStripDropDown { AutoClose = false };
    popup.Items.Add(new ToolStripControlHost(list));
    popup.Items.Add(new ToolStripControlHost(filter));
    editor.Text = string.Empty;
    editor.Focus();
    Settle();

    popup.Show(editor, 0, 90);
    Settle();
    Type("al");
    SendKeys.SendWait("{ESC}");
    Settle();
    _seen["completion"] = (popup.IsOpen, editor.Focused, editor.Text);

    Press(filter);
    Settle();
    Type("x");
    _seen["completion filter"] = (editor.Focused, filter.Focused, editor.Text, filter.Text);

    Press(editor);
    Settle();
    Type("y");
    _seen["completion back"] = (editor.Focused, filter.Focused, editor.Text.Contains('y'), filter.Text, popup.IsOpen);

    Press(list, new(20, 30));
    Settle();
    _seen["completion pick"] = list.SelectedIndex >= 0;
    editor.Focus();
    Settle();
    popup.Close();
    Settle();
    _seen["completion closed"] = (popup.IsOpen, editor.Focused);
  }

  private static void Kinds(TextBox editor) {
    var tree = new TreeView { Size = new(120, 60) };
    tree.Nodes.Add(new TreeNode("root"));
    var calendar = new MonthCalendar { Size = new(220, 180) };
    var hidden = new TextBox { Size = new(120, 28), Visible = false };
    var entry = new TextBox { Size = new(120, 28) };
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    menu.Items.Add(new ToolStripControlHost(entry));
    foreach (var control in new Control[] { tree, calendar, hidden })
      menu.Items.Add(new ToolStripControlHost(control));

    menu.Show(editor, 0, 30);
    Settle();
    _seen["kinds"] = (IsMapped(tree), IsMapped(calendar), IsMapped(hidden));
    Send(entry, new(40, 10), _GdkMotionNotify); // the first row's place, counted from the entry
    Settle();
    _seen["hover"] = menu.Items[0].Selected;
    menu.Close();
    Settle();
    _seen["kinds closed"] = (menu.IsOpen, tree.IsHandleCreated);
  }

  private static nint WidgetOf(Control control) => ((GtkControlPeer)control.Peer!).WidgetHandle;

  private static bool IsMapped(Control control) => gtk_widget_get_mapped(WidgetOf(control)) != 0;

  private static nint Toplevel(Control control) => gtk_widget_get_toplevel(WidgetOf(control));

  private static int _criticals;

  /// <summary>A drop-down its owner closes when the focus leaves it, by a click on the list in it: gone while the focus arrives.</summary>
  private static void ClosedByTheFocus(TextBox editor) {
    var list = new ListBox { Size = new(120, 80) };
    list.Items.AddRange(["one", "two"]);
    var dropDown = new ToolStripDropDown { AutoClose = false };
    dropDown.Items.Add(new ToolStripControlHost(list));
    EventHandler close = (_, _) => dropDown.Close();
    editor.LostFocus += close;
    editor.Focus();
    Settle();
    dropDown.Show(editor, 0, 30);
    Settle();
    var opened = dropDown.IsOpen;

    Press(list, new(20, 10));
    Settle();
    editor.LostFocus -= close;
    _seen["closed by the focus"] = (opened, dropDown.IsOpen);
  }

  /// <summary>Closed by code, the focus never having left the owner, as a completion list is by Enter.</summary>
  private static void ClosedUntouched(TextBox editor) {
    for (var i = 0; i < 3; ++i) {
      var dropDown = new ToolStripDropDown { AutoClose = false };
      dropDown.Items.Add(new ToolStripControlHost(new ListBox { Size = new(120, 80) }));
      dropDown.Show(editor, 0, 30);
      Settle();
      dropDown.Close();
      Settle();
    }
  }

  private static unsafe nint CountCriticals() => (nint)g_log_set_default_handler(&OnLog, 0);

  private static unsafe void StopCounting(nint previous)
    => g_log_set_default_handler((delegate* unmanaged[Cdecl]<nint, int, nint, nint, void>)previous, 0);

  [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
  private static void OnLog(nint domain, int level, nint message, nint data) {
    if ((level & 8) == 0) // G_LOG_LEVEL_CRITICAL
      return;

    ++_criticals;
    Console.Error.WriteLine(Marshal.PtrToStringUTF8(message));
  }

  private static void Type(string text) {
    SendKeys.SendWait(text);
    Settle();
  }

  private static void Press(Control target) => Press(target, new(target.Width / 2, target.Height / 2));

  /// <summary>Presses and releases the left button at a point of the control, on the window a real press lands on.</summary>
  internal static void Press(Control target, Point at) => Send(target, at, _GdkButtonPress, _GdkButtonRelease);

  private static void Send(Control target, Point at, params ReadOnlySpan<int> types) {
    var widget = WidgetOf(target);
    var window = InputWindow(widget, gtk_widget_get_window(widget));
    var screen = target.PointToScreen(at);
    foreach (var type in types) {
      if (!target.IsHandleCreated)
        return; // the press took the control down

      gdk_window_get_origin(window, out var originX, out var originY);
      var e = gdk_event_new(type);
      unsafe {
        ref var button = ref *(GdkButtonEvent*)e;
        button.Window = g_object_ref(window);
        button.SendEvent = 1;
        button.Time = (uint)Environment.TickCount64;
        button.X = screen.X - originX;
        button.Y = screen.Y - originY;
        button.State = type == _GdkButtonRelease ? 1u << 8 : 0;
        var pointer = gdk_seat_get_pointer(gdk_display_get_default_seat(gdk_display_get_default()));
        if (type == _GdkMotionNotify) {
          ref var motion = ref *(GdkMotionEvent*)e;
          motion.Device = pointer;
          motion.XRoot = screen.X;
          motion.YRoot = screen.Y;
        } else {
          button.Button = 1;
          button.Device = pointer;
          button.XRoot = screen.X;
          button.YRoot = screen.Y;
        }
      }

      gtk_main_do_event(e);
      gdk_event_free(e);
      Pump();
    }
  }

  /// <summary>The input-only window an entry puts over its text, else the widget's own window.</summary>
  private static nint InputWindow(nint widget, nint window) {
    var children = gdk_window_peek_children(window);
    for (var i = 0u; i < g_list_length(children); ++i) {
      var child = g_list_nth_data(children, i);
      gdk_window_get_user_data(child, out var user);
      if (user == widget)
        return child;
    }

    return window;
  }

  private static void Expect(string what, object expected) {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_failure, Is.Null, _failure);
    Assert.That(_seen[what], Is.EqualTo(expected));
  }

  // --- A drop-down that closes itself ---------------------------------------------------------------

  [Test]
  public void The_hosted_controls_are_on_screen() => Expect("opens", (true, true, true, true));

  [Test]
  public void Opening_leaves_the_focus_in_the_form() => Expect("focus stays", (true, false));

  [Test]
  public void A_click_moves_the_focus_into_the_popup() => Expect("click focuses", (false, true));

  [Test]
  public void Typing_reaches_the_hosted_text_box_only() => Expect("typed", ("owner", "abc"));

  [Test]
  public void Tab_moves_to_the_next_hosted_control() => Expect("tab", (false, true));

  [Test]
  public void A_hosted_combo_box_opens_its_list_and_Escape_closes_only_that() => Expect("combo", (true, false, true));

  [Test]
  public void A_button_on_a_hosted_panel_clicks() => Expect("button", (1, true));

  [Test]
  public void The_popup_follows_the_hosted_controls_size() => Expect("resized", (202, 200));

  [Test]
  public void Escape_closes_and_gives_the_focus_back() => Expect("escape", (false, true));

  [Test]
  public void Typing_goes_to_the_form_again_afterwards() => Expect("typed after", (true, "abc"));

  [Test]
  public void A_press_outside_closes_and_reaches_what_it_was_aimed_at() => Expect("outside press", (true, false, true));

  // --- A completion list ------------------------------------------------------------------------------

  [Test]
  public void A_popup_that_stays_open_leaves_the_keyboard_in_the_owner() => Expect("completion", (true, true, "al"));

  [Test]
  public void Its_own_text_box_takes_the_keyboard_when_clicked() => Expect("completion filter", (false, true, "al", "x"));

  [Test]
  public void A_click_on_the_owner_takes_the_keyboard_back_and_the_popup_stays() => Expect("completion back", (true, false, true, "x", true));

  [Test]
  public void An_entry_is_picked_with_the_mouse() => Expect("completion pick", true);

  [Test]
  public void Closing_it_leaves_the_focus_in_the_owner() => Expect("completion closed", (false, true));

  // --- Kinds of controls ------------------------------------------------------------------------------

  [Test]
  public void A_menu_shows_a_tree_and_an_owner_drawn_control_and_no_hidden_one() => Expect("kinds", (true, true, false));

  [Test]
  public void The_pointer_over_a_hosted_control_selects_no_menu_row() => Expect("hover", false);

  [Test]
  public void Closing_takes_the_widgets_down() => Expect("kinds closed", (false, false));

  [Test]
  public void One_that_its_owner_closes_as_the_focus_arrives_closes() => Expect("closed by the focus", (true, false));

  [Test]
  public void GTK_warns_of_no_use_of_a_dead_widget() => Expect("criticals", 0);

  // --- GTK plumbing the fixture needs -------------------------------------------------------------------

  private static void Pump() {
    for (var i = 0; i < 400 && gtk_events_pending() != 0; ++i)
      gtk_main_iteration_do(0);
  }

  private static void Settle() {
    for (var round = 0; round < 20; ++round) {
      Pump();
      g_usleep(5000);
    }

    Pump();
  }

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

  [StructLayout(LayoutKind.Sequential)]
  private struct GdkMotionEvent {
    public int Type;
    public nint Window;
    public sbyte SendEvent;
    public uint Time;
    public double X;
    public double Y;
    public nint Axes;
    public uint State;
    public short IsHint;
    public nint Device;
    public double XRoot;
    public double YRoot;
  }

  private const string Gtk = "libgtk-3.so.0";
  private const string Gdk = "libgdk-3.so.0";
  private const string GLib = "libglib-2.0.so.0";

  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_window(nint widget);
  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_toplevel(nint widget);
  [LibraryImport(Gtk)] private static partial int gtk_widget_get_mapped(nint widget);
  [LibraryImport(Gtk)] private static partial int gtk_widget_get_allocated_width(nint widget);
  [LibraryImport(Gtk)] private static partial int gtk_events_pending();
  [LibraryImport(Gtk)] private static partial int gtk_main_iteration_do(int blocking);
  [LibraryImport(Gtk)] private static partial void gtk_main_do_event(nint @event);

  [LibraryImport(Gdk)] private static partial nint gdk_event_new(int type);
  [LibraryImport(Gdk)] private static partial void gdk_event_free(nint @event);
  [LibraryImport(Gdk)] private static partial void gdk_window_get_origin(nint window, out int x, out int y);
  [LibraryImport(Gdk)] private static partial nint gdk_window_peek_children(nint window);
  [LibraryImport(Gdk)] private static partial void gdk_window_get_user_data(nint window, out nint data);
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default();
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default_seat(nint display);
  [LibraryImport(Gdk)] private static partial nint gdk_seat_get_pointer(nint seat);

  [LibraryImport(GLib)] private static unsafe partial delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> g_log_set_default_handler(delegate* unmanaged[Cdecl]<nint, int, nint, nint, void> handler, nint data);
  [LibraryImport(GLib)] private static partial uint g_list_length(nint list);
  [LibraryImport(GLib)] private static partial nint g_list_nth_data(nint list, uint n);
  [LibraryImport(GLib)] private static partial void g_usleep(nuint microseconds);
  [LibraryImport("libgobject-2.0.so.0")] private static partial nint g_object_ref(nint instance);
}
