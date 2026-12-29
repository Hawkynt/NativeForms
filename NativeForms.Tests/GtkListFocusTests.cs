using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1130: a real GTK list with nothing selected selects nothing when it gets the focus, although GTK's own tree view
/// would select its first row. Without a display the fixture is ignored.
/// </summary>
[TestFixture]
public sealed partial class GtkListFocusTests {
  [Test]
  public void Given_a_native_list_with_nothing_selected_When_it_gets_the_focus_Then_nothing_is_selected_until_an_arrow_key([Values] bool cleared) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    var form = new Form { ClientSize = new(240, 200) };
    var other = new Button { Bounds = new(10, 150, 100, 28) };
    var list = new ListBox { Bounds = new(10, 10, 160, 120) };
    form.Controls.AddRange([other, list]);
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var log = new List<string>();
    list.SelectedIndexChanged += (_, _) => log.Add($"changed {list.SelectedIndex}");

    var step = 0;
    bool native = false;
    var timer = new Timer { Interval = 60 };
    timer.Tick += (_, _) => {
      switch (step++) {
        case 0:
          form.Activate();
          other.Focus();
          if (cleared) {
            // Filled and cleared while it is shown: the rows are new and nothing is selected again.
            list.SelectedIndex = 0;
            list.SelectedIndex = -1;
            list.Items.Add("delta");
            log.Clear();
          }
          return;
        case 1:
          list.Focus();
          return;
        case 4:
          log.Add($"focused {list.Focused} {list.SelectedIndex}");
          Application.Current!.SendKeys([new(Keys.Down, true), new(Keys.Down, false)]);
          return;
        case 8:
          native = list.IsNativeWidget;
          timer.Stop();
          form.Close();
          return;
      }
    };
    timer.Start();
    Application.Run(form, new GtkBackend());

    Assert.Multiple(() => {
      Assert.That(native, Is.True);
      Assert.That(log, Is.EqualTo(new[] { "focused True -1", "changed 0" }));
    });
  }

  /// <summary>GTK's tree view takes the focus before it handles the press, so the first row would be reported as well.</summary>
  [Test]
  public void Given_a_native_list_with_nothing_selected_When_a_row_is_clicked_Then_only_that_row_is_reported() {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    var form = new Form { ClientSize = new(240, 200) };
    var other = new Button { Bounds = new(10, 150, 100, 28) };
    var list = new ListBox { Bounds = new(10, 10, 160, 120) };
    form.Controls.AddRange([other, list]);
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var changed = new List<int>();
    list.SelectedIndexChanged += (_, _) => changed.Add(list.SelectedIndex);

    var step = 0;
    var focused = false;
    var timer = new Timer { Interval = 60 };
    timer.Tick += (_, _) => {
      switch (step++) {
        case 0:
          form.Activate();
          other.Focus();
          return;
        case 2:
          Click(gtk_bin_get_child(((GtkControlPeer)list.Peer!).WidgetHandle), 2);
          return;
        case 5:
          focused = list.Focused;
          timer.Stop();
          form.Close();
          return;
      }
    };
    timer.Start();
    Application.Run(form, new GtkBackend());

    Assert.Multiple(() => {
      Assert.That(focused, Is.True);
      Assert.That(changed, Is.EqualTo(new[] { 2 }));
    });
  }

  /// <summary>Presses and releases the left button in the middle of a row, as events of the row's own window.</summary>
  private static void Click(nint treeView, int row) {
    var path = gtk_tree_path_new_from_indicesv([row], 1);
    gtk_tree_view_get_background_area(treeView, path, 0, out var area);
    gtk_tree_path_free(path);
    var window = gtk_tree_view_get_bin_window(treeView);
    gdk_window_get_origin(window, out var rootX, out var rootY);
    foreach (var type in new[] { _GdkButtonPress, _GdkButtonRelease }) {
      var e = gdk_event_new(type);
      unsafe {
        ref var button = ref *(GdkButtonEvent*)e;
        button.Window = g_object_ref(window);
        button.SendEvent = 1;
        button.Time = 9000;
        button.X = 20;
        button.Y = area.Y + area.Height / 2;
        button.State = type == _GdkButtonRelease ? 1u << 8 : 0;
        button.Button = 1;
        button.Device = gdk_seat_get_pointer(gdk_display_get_default_seat(gdk_display_get_default()));
        button.XRoot = rootX + button.X;
        button.YRoot = rootY + button.Y;
      }

      gtk_main_do_event(e);
      gdk_event_free(e);
    }
  }

  private const int _GdkButtonPress = 4;
  private const int _GdkButtonRelease = 7;

  [StructLayout(LayoutKind.Sequential)]
  private struct GdkRectangle {
    public int X;
    public int Y;
    public int Width;
    public int Height;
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

  private const string Gtk = "libgtk-3.so.0";
  private const string Gdk = "libgdk-3.so.0";

  [LibraryImport(Gtk)] private static partial nint gtk_bin_get_child(nint bin);
  [LibraryImport(Gtk)] private static partial nint gtk_tree_path_new_from_indicesv([In] int[] indices, nuint length);
  [LibraryImport(Gtk)] private static partial void gtk_tree_path_free(nint path);
  [LibraryImport(Gtk)] private static partial void gtk_tree_view_get_background_area(nint treeView, nint path, nint column, out GdkRectangle area);
  [LibraryImport(Gtk)] private static partial nint gtk_tree_view_get_bin_window(nint treeView);
  [LibraryImport(Gtk)] private static partial void gtk_main_do_event(nint @event);
  [LibraryImport(Gdk)] private static partial nint gdk_event_new(int type);
  [LibraryImport(Gdk)] private static partial void gdk_event_free(nint @event);
  [LibraryImport(Gdk)] private static partial void gdk_window_get_origin(nint window, out int x, out int y);
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default();
  [LibraryImport(Gdk)] private static partial nint gdk_display_get_default_seat(nint display);
  [LibraryImport(Gdk)] private static partial nint gdk_seat_get_pointer(nint seat);
  [LibraryImport("libgobject-2.0.so.0")] private static partial nint g_object_ref(nint instance);
}
