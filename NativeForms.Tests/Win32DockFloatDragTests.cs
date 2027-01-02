using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #59 on a real Win32 window: the move loop's <c>WM_ENTERSIZEMOVE</c>/<c>WM_MOVE</c>/<c>WM_EXITSIZEMOVE</c>
/// reach the form as <see cref="Form.ResizeBegin"/>/<see cref="Control.LocationChanged"/>/<see cref="Form.ResizeEnd"/>,
/// and a floating pane released on the centre guide docks back — the float window closing from inside its own
/// move-loop message. The pointer is not moved: the main window is placed so the guide sits under it.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32DockFloatDragTests {
  [Test]
  public void Given_a_floating_pane_when_its_window_is_released_over_the_centre_guide_then_it_docks_back() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Drives a real Win32 move loop.");

    var form = new Form { Text = "dock host", Size = new Size(600, 400) };
    var dock = new DockPanel { Dock = DockStyle.Fill };
    var doc = new DockContent("Doc") { Name = "doc" };
    var tool = new DockContent("Tool") { Name = "tool" };
    form.Controls.Add(dock);
    dock.AddDocument(doc);
    dock.Add(tool, DockState.Docked, DockEdge.Right);

    var events = new List<string>();
    string? failure = null;
    var step = 0;
    var timer = new Timer { Interval = 150 };
    timer.Tick += (_, _) => {
      try {
        switch (step++) {
          case 0: {
            tool.Float();
            var window = (Form)tool.Parent!;
            window.ResizeBegin += (_, _) => events.Add("ResizeBegin");
            window.LocationChanged += (_, _) => events.Add("LocationChanged");
            window.ResizeEnd += (_, _) => events.Add("ResizeEnd");

            // Put the document well's centre — the centre guide — under the pointer.
            NativeMethods.GetCursorPos(out var cursor);
            var group = dock.GroupOf(doc)!.Bounds;
            var center = dock.PointToScreen(new(group.X + (group.Width / 2), group.Y + (group.Height / 2)));
            form.Location = new(form.Left + cursor.x - center.X, form.Top + cursor.y - center.Y);
            return;
          }
          case 1: {
            var window = (Form)tool.Parent!;
            var handle = ((WindowPeer)window.Peer!).Handle;
            NativeMethods.SendMessageW(handle, NativeMethods.WM_ENTERSIZEMOVE, 0, 0);
            NativeMethods.GetWindowRect(handle, out var outer);
            NativeMethods.SetWindowPos(handle, 0, outer.left + 7, outer.top + 5, outer.right - outer.left, outer.bottom - outer.top,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
            NativeMethods.SendMessageW(handle, NativeMethods.WM_EXITSIZEMOVE, 0, 0);
            return;
          }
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
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo(new[] { "ResizeBegin", "LocationChanged", "ResizeEnd" }));
      Assert.That(tool.DockState, Is.EqualTo(DockState.Document), "dropped on the centre guide of the document well");
      Assert.That(dock.GroupOf(tool), Is.SameAs(dock.GroupOf(doc)));
      Assert.That(dock.FloatingWindowCount, Is.Zero);
    });
  }
}
