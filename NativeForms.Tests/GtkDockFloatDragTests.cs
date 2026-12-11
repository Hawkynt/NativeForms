using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #162 on real GTK: a user's move of a floating dock window reaches the form as
/// <see cref="Form.ResizeBegin"/>/<see cref="Control.LocationChanged"/>/<see cref="Form.ResizeEnd"/>, inferred
/// from its <c>configure-event</c>s while the primary button is held, so the pane docks back when its window
/// is released over the centre guide.
///
/// The CI display has no window manager, so the test plays its part: it holds the button through the peer's
/// probe seam and moves the window with <c>gtk_window_move</c> on the native handle — not through
/// <see cref="Control.Location"/>, which the peer would attribute to the application. The pointer is not
/// moved: the main window is placed so the guide sits under it. Without a display, or when GDK picks a Wayland
/// compositor (<c>WAYLAND_DISPLAY</c> set, as in a desktop session), it reports itself ignored: run it as
/// <c>env -u WAYLAND_DISPLAY xvfb-run -a dotnet test ...</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkDockFloatDragTests {
  private static bool _held;

  [TearDown]
  public void ReleaseTheProbe() => GtkWindowPeer.PrimaryButtonProbe = null;

  [Test]
  public void Given_a_floating_pane_when_its_window_is_dragged_and_released_over_the_centre_guide_then_it_docks_back() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: this needs a real GTK display.");

    var backend = new GtkBackend();
    if (!GtkBackend.IsX11)
      Assert.Ignore("GDK is not on X11 (WAYLAND_DISPLAY is set): a Wayland compositor neither reports nor honours window positions.");

    BackendRegistry.Register(backend);
    GtkWindowPeer.PrimaryButtonProbe = static () => _held;
    _held = false;

    var form = new Form { Text = "dock host", Size = new Size(600, 400) };
    var dock = new DockPanel { Dock = DockStyle.Fill };
    var doc = new DockContent("Doc") { Name = "doc" };
    var tool = new DockContent("Tool") { Name = "tool" };
    form.Controls.Add(dock);
    dock.AddDocument(doc);
    dock.Add(tool, DockState.Docked, DockEdge.Right);

    var events = new List<string>();
    var programmaticBegins = -1;
    string? failure = null;
    var step = 0;
    // Each step waits out GtkMoveSizeGesture.ProgrammaticGraceMs after the programmatic moves before it.
    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      try {
        switch (step++) {
          case 0: {
            tool.Float();
            var window = (Form)tool.Parent!;
            window.ResizeBegin += (_, _) => events.Add("ResizeBegin");
            window.ResizeEnd += (_, _) => events.Add("ResizeEnd");

            // Put the document well's centre — the centre guide — under the pointer.
            var cursor = backend.GetCursorPosition() ?? throw new InvalidOperationException("no pointer");
            var group = dock.GroupOf(doc)!.Bounds;
            var center = dock.PointToScreen(new(group.X + (group.Width / 2), group.Y + (group.Height / 2)));
            form.Location = new(form.Left + cursor.X - center.X, form.Top + cursor.Y - center.Y);
            return;
          }
          case 1: {
            // The application moves the window while the button happens to be held: not a user gesture.
            _held = true;
            var window = (Form)tool.Parent!;
            window.Location = new(window.Left + 3, window.Top + 3);
            return;
          }
          case 2: {
            programmaticBegins = events.Count;
            _held = false;
            return;
          }
          case 3: {
            // The window manager moves the window under the held button.
            var window = (Form)tool.Parent!;
            window.LocationChanged += (_, _) => {
              if (events.Count == 0 || events[^1] != "LocationChanged")
                events.Add("LocationChanged");
            };
            _held = true;
            NativeMethods.gtk_window_move(window.Handle, window.Left + 7, window.Top + 5);
            return;
          }
          case 4:
            _held = false;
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

    Application.Run(form);
    watchdog.Stop();

    Assert.That(failure, Is.Null, failure);
    Assert.Multiple(() => {
      Assert.That(programmaticBegins, Is.Zero, "a programmatic move with the button held is not the user's gesture");
      Assert.That(events, Is.EqualTo(new[] { "ResizeBegin", "LocationChanged", "ResizeEnd" }));
      Assert.That(tool.DockState, Is.EqualTo(DockState.Document), "released on the centre guide of the document well");
      Assert.That(dock.GroupOf(tool), Is.SameAs(dock.GroupOf(doc)));
      Assert.That(dock.FloatingWindowCount, Is.Zero);
    });
  }
}
