using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #162 (Could) on real GTK, driven by real pointer input through XTest: a pane's caption dragged out of the
/// panel tears off into a window that follows the pointer for the rest of the same drag, and releasing that
/// drag over the document well docks it back. What this proves beyond the headless tests is that the panel
/// keeps the pointer — the implicit grab of the press — after the new window maps under it, so the carry
/// sees every move and the release.
///
/// The CI display has no window manager, so a window sits exactly where it is asked to and the read-back of
/// its X position is meaningful. Without a display, with GDK on Wayland (<c>WAYLAND_DISPLAY</c> set),
/// without libXtst or on a screen too small for the form, it reports itself ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class GtkDockTearOffCarryTests {
  private const string X11 = "libX11.so.6";
  private const string XTest = "libXtst.so.6";

  [LibraryImport(X11)]
  private static partial nint XOpenDisplay(nint name);

  [LibraryImport(X11)]
  private static partial int XCloseDisplay(nint display);

  [LibraryImport(X11)]
  private static partial int XFlush(nint display);

  [LibraryImport(X11)]
  private static partial int XDefaultScreen(nint display);

  [LibraryImport(X11)]
  private static partial int XDisplayWidth(nint display, int screen);

  [LibraryImport(X11)]
  private static partial int XDisplayHeight(nint display, int screen);

  [LibraryImport(XTest)]
  private static partial int XTestFakeMotionEvent(nint display, int screen, int x, int y, nuint delay);

  [LibraryImport(XTest)]
  private static partial int XTestFakeButtonEvent(nint display, uint button, int isPress, nuint delay);

  [Test]
  public void Given_a_caption_dragged_out_with_real_input_then_its_window_follows_and_the_same_drag_docks_it_back() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: this needs a real GTK display.");

    var backend = new GtkBackend();
    if (!GtkBackend.IsX11)
      Assert.Ignore("GDK is not on X11 (WAYLAND_DISPLAY is set): XTest cannot drive a Wayland pointer.");

    nint x;
    try {
      x = XOpenDisplay(0);
      if (x != 0)
        XTestFakeMotionEvent(x, -1, 0, 0, 0);
    } catch (DllNotFoundException) {
      Assert.Ignore("libXtst is not installed.");
      return;
    }

    if (x == 0)
      Assert.Ignore("The X display could not be opened.");

    // XTest clamps the pointer to the screen: on a smaller one (xvfb-run's default is 640 × 480) the press
    // misses the tool's caption, so the drag tears off whatever lies under the clamped pointer instead.
    var bounds = new Rectangle(400, 150, 600, 400);
    var screen = new Size(XDisplayWidth(x, XDefaultScreen(x)), XDisplayHeight(x, XDefaultScreen(x)));
    if (!new Rectangle(Point.Empty, screen).Contains(bounds)) {
      XCloseDisplay(x);
      Assert.Ignore($"The screen ({screen.Width} × {screen.Height}) does not hold the form at {bounds}; run it on a larger display.");
    }

    BackendRegistry.Register(backend);
    var form = new Form { Text = "dock host", Bounds = bounds };
    var dock = new DockPanel { Dock = DockStyle.Fill };
    var doc = new DockContent("Doc") { Name = "doc" };
    var tool = new DockContent("Tool") { Name = "tool" };
    form.Controls.Add(dock);
    dock.AddDocument(doc);
    dock.Add(tool, DockState.Docked, DockEdge.Right);

    void Move(Point screen) {
      XTestFakeMotionEvent(x, -1, screen.X, screen.Y, 0);
      XFlush(x);
    }

    void Button(bool press) {
      XTestFakeButtonEvent(x, 1, press ? 1 : 0, 0);
      XFlush(x);
    }

    Point NativeOrigin(Form window) {
      NativeMethods.gdk_window_get_origin(NativeMethods.gtk_widget_get_window(window.Handle), out var left, out var top);
      return new(left, top);
    }

    static Point Expected(Point pointer) => new(pointer.X - DockPanel.TearOffGrab.Width, pointer.Y - DockPanel.TearOffGrab.Height);

    var grab = Point.Empty;
    var outside = Point.Empty;
    var further = Point.Empty;
    Point? tornAt = null;
    Point? followedTo = null;
    var floatedWhileHeld = false;
    string? failure = null;
    var step = 0;
    var timer = new Timer { Interval = 150 };
    timer.Tick += (_, _) => {
      try {
        switch (step++) {
          case 0: {
            var caption = dock.GroupOf(tool)!.CaptionBounds;
            grab = dock.PointToScreen(new(caption.X + 10, caption.Y + (caption.Height / 2)));
            Move(grab);
            return;
          }
          case 1:
            Button(press: true);
            return;
          case 2:
            Move(grab with { X = grab.X - 20 });
            return;
          case 3:
            outside = dock.PointToScreen(new(-150, 120));
            Move(outside);
            return;
          case 4: {
            floatedWhileHeld = tool.DockState == DockState.Floating;
            if (floatedWhileHeld)
              tornAt = NativeOrigin((Form)tool.Parent!);

            further = new(outside.X - 60, outside.Y + 90);
            Move(further);
            return;
          }
          case 5: {
            if (tool.DockState == DockState.Floating)
              followedTo = NativeOrigin((Form)tool.Parent!);

            var group = dock.GroupOf(doc)!.Bounds;
            Move(dock.PointToScreen(new(group.X + (group.Width / 2), group.Y + (group.Height / 2))));
            return;
          }
          case 6:
            Button(press: false);
            return;
          default:
            timer.Stop();
            form.Close();
            return;
        }
      } catch (Exception ex) {
        failure = ex.ToString();
        timer.Stop();
        form.Close();
      }
    };
    timer.Start();

    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      failure ??= "The GTK loop never finished the drag.";
      form.Close();
    };
    watchdog.Start();

    try {
      Application.Run(form);
    } finally {
      watchdog.Stop();
      XTestFakeButtonEvent(x, 1, 0, 0);
      XCloseDisplay(x);
    }

    Assert.That(failure, Is.Null, failure);
    Assert.Multiple(() => {
      Assert.That(floatedWhileHeld, Is.True, "the pane floats as soon as the drag leaves the panel");
      Assert.That(tornAt, Is.EqualTo(Expected(outside)), "the window opens with its caption under the pointer");
      Assert.That(followedTo, Is.EqualTo(Expected(further)), "the window follows the rest of the drag");
      Assert.That(tool.DockState, Is.EqualTo(DockState.Document), "released over the document well");
      Assert.That(dock.GroupOf(tool), Is.SameAs(dock.GroupOf(doc)));
      Assert.That(dock.FloatingWindowCount, Is.Zero);
    });
  }
}
