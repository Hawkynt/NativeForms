using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #62: a floating dock window is a real Win32 top-level window, and its pane has to fill the window's
/// client area — not the outer rectangle, which would leave the pane's bottom and right edges under the
/// frame.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32DockFloatClientAreaTests {
  private sealed record Observed(Size NativeClient, Rectangle PaneBounds, Size WindowSize, Size ResizedClient, Rectangle ResizedPane, string? Failure);

  private static Observed FloatOnRealWindow() {
    var form = new Form { Text = "dock host", Size = new Size(800, 600) };
    var dock = new DockPanel { Dock = DockStyle.Fill };
    var tool = new DockContent("Tool") { Name = "tool" };
    tool.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 22 });
    form.Controls.Add(dock);
    dock.AddDocument(new DockContent("Doc") { Name = "doc" });
    dock.Add(tool, DockState.Docked, DockEdge.Right);

    Observed? observed = null;
    var step = 0;
    var timer = new Timer { Interval = 150 };
    timer.Tick += (_, _) => {
      try {
        if (step++ == 0) {
          tool.Float();
          return;
        }

        timer.Stop();
        var window = (Form)tool.Parent!;
        var handle = ((WindowPeer)window.Peer!).Handle;
        NativeMethods.GetClientRect(handle, out var client);
        var nativeClient = new Size(client.right - client.left, client.bottom - client.top);
        var paneBounds = tool.Bounds;
        var windowSize = window.Size;

        // The user drags the float window bigger: the pane follows the new client area.
        NativeMethods.GetWindowRect(handle, out var outer);
        NativeMethods.SetWindowPos(
            handle, 0, outer.left, outer.top, outer.right - outer.left + 60, outer.bottom - outer.top + 40,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        NativeMethods.GetClientRect(handle, out client);
        observed = new(nativeClient, paneBounds, windowSize,
            new Size(client.right - client.left, client.bottom - client.top), tool.Bounds, null);
        window.Close();
      } catch (Exception ex) {
        timer.Stop();
        observed = new(Size.Empty, Rectangle.Empty, Size.Empty, Size.Empty, Rectangle.Empty, ex.ToString());
      }

      form.Close();
    };
    timer.Start();
    Application.Run(form, new Win32Backend());
    return observed!;
  }

  [Test]
  public void Given_a_floated_tool_window_then_its_pane_fills_the_client_area_and_no_more() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures a real Win32 frame.");

    var observed = FloatOnRealWindow();

    Assert.That(observed.Failure, Is.Null);
    TestContext.Out.WriteLine($"client {observed.NativeClient}, pane {observed.PaneBounds}, form {observed.WindowSize}");
    Assert.Multiple(() => {
      Assert.That(observed.WindowSize, Is.EqualTo(observed.NativeClient), "the form's size is its native client area");
      Assert.That(observed.PaneBounds.Right, Is.LessThanOrEqualTo(observed.NativeClient.Width), "the right edge is visible");
      Assert.That(observed.PaneBounds.Bottom, Is.LessThanOrEqualTo(observed.NativeClient.Height), "the bottom edge is visible");
      Assert.That(observed.PaneBounds.Size, Is.EqualTo(observed.NativeClient), "the pane fills the client area");
      Assert.That(observed.ResizedPane.Size, Is.EqualTo(observed.ResizedClient), "and still does after a native resize");
    });
  }
}
