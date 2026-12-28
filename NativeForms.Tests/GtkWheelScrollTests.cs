using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #549 on real GTK with real wheel input through XTest: a turn over the bare form, over a <c>GtkButton</c> in it
/// and over one inside a panel scrolls the form or the panel once. Which <c>GdkWindow</c> an unhandled scroll
/// event reaches depends on the event masks along the way, which only a real display shows. Ignored without X11.
/// </summary>
[TestFixture]
public sealed partial class GtkWheelScrollTests {
  private const string X11 = "libX11.so.6";
  private const string XTest = "libXtst.so.6";
  private const uint _WheelDown = 5;

  [LibraryImport(X11)]
  private static partial nint XOpenDisplay(nint name);

  [LibraryImport(X11)]
  private static partial int XCloseDisplay(nint display);

  [LibraryImport(X11)]
  private static partial int XFlush(nint display);

  [LibraryImport(XTest)]
  private static partial int XTestFakeMotionEvent(nint display, int screen, int x, int y, nuint delay);

  [LibraryImport(XTest)]
  private static partial int XTestFakeButtonEvent(nint display, uint button, int isPress, nuint delay);

  [Test]
  public void Given_real_wheel_input_over_native_children_then_the_container_around_them_scrolls_once() {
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

    BackendRegistry.Register(backend);
    var form = new Form { Text = "wheel", Bounds = new(20, 20, 400, 300), AutoScroll = true, UseNativeWidget = true };
    var button = new Button { Bounds = new(10, 10, 100, 40), Text = "native" };
    var panel = new Panel { Bounds = new(150, 10, 200, 200), AutoScroll = true };
    var nested = new Button { Bounds = new(10, 10, 100, 40), Text = "nested" };
    panel.Controls.AddRange(nested, new Label { Bounds = new(0, 1500, 20, 20) });
    form.Controls.AddRange(button, panel, new Label { Bounds = new(0, 1500, 20, 20) });

    void WheelAt(Point screen) {
      XTestFakeMotionEvent(x, -1, screen.X, screen.Y, 0);
      XTestFakeButtonEvent(x, _WheelDown, 1, 0);
      XTestFakeButtonEvent(x, _WheelDown, 0, 0);
      XFlush(x);
    }

    var turns = new List<int>();
    var positions = new List<(int Form, int Panel)>();
    form.Scroll += (_, e) => turns.Add(e.NewValue - e.OldValue);
    string? failure = null;
    var step = 0;
    var timer = new Timer { Interval = 200 };
    timer.Tick += (_, _) => {
      try {
        positions.Add((-form.AutoScrollPosition.Y, -panel.AutoScrollPosition.Y));
        switch (step++) {
          case 0:
          case 1: // the first turn of a session only sets the device's scroll valuator
            WheelAt(form.PointToScreen(new(60, 250)));
            break;
          case 2:
          case 4: // GTK places the children again before the next turn
            form.AutoScrollPosition = Point.Empty;
            break;
          case 3:
            WheelAt(button.PointToScreen(new(50, 20)));
            break;
          case 5:
            WheelAt(nested.PointToScreen(new(50, 20)));
            break;
          default:
            timer.Stop();
            form.Close();
            break;
        }
      } catch (Exception exception) {
        failure = exception.ToString();
        timer.Stop();
        form.Close();
      }
    };
    form.Shown += (_, _) => timer.Start();
    try {
      Application.Run(form, backend);
    } finally {
      XCloseDisplay(x);
    }

    Assert.That(failure, Is.Null);
    var log = string.Join(" | ", positions);
    Assert.Multiple(() => {
      Assert.That(positions[2].Form, Is.Positive, $"over the bare form: {log}");
      Assert.That(positions[4].Form, Is.EqualTo(turns[0]), $"over a native button the form scrolls one step: {log}");
      Assert.That(positions[6].Panel, Is.Positive, $"over a button in the panel the panel scrolls: {log}");
      Assert.That(positions[6].Form, Is.Zero, $"and the form does not: {log}");
    });
  }
}
