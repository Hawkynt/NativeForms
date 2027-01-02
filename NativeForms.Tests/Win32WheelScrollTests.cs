using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #549 on a real desktop: a <c>WM_MOUSEWHEEL</c> a stock control has no use for climbs to the panel or form around it,
/// which scrolls one step, and <see cref="Control.MouseWheel"/> gets the message's screen point in client coordinates.
/// Off Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32WheelScrollTests {
  [Test]
  public void Given_a_turn_over_a_stock_button_then_the_container_around_it_scrolls() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 window.");

    var form = new Form { Bounds = new(40, 40, 400, 300), AutoScroll = true };
    var button = new Button { Bounds = new(10, 10, 100, 30), Text = "form", UseNativeWidget = true };
    var panel = new Panel { Bounds = new(150, 10, 200, 200), AutoScroll = true };
    var nested = new Button { Bounds = new(10, 10, 100, 30), Text = "panel", UseNativeWidget = true };
    panel.Controls.AddRange(nested, new Label { Bounds = new(0, 1500, 20, 20) });
    form.Controls.AddRange(button, panel, new Label { Bounds = new(0, 1500, 20, 20) });
    var heard = new List<Point>();
    form.MouseWheel += (_, e) => heard.Add(e.Location);
    var positions = new List<(int Form, int Panel)>();
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        Turn(button);
        positions.Add((form.AutoScrollPosition.Y, panel.AutoScrollPosition.Y));
        Turn(nested);
        positions.Add((form.AutoScrollPosition.Y, panel.AutoScrollPosition.Y));
      } catch (Exception exception) {
        failure = exception.ToString();
      } finally {
        form.Close();
      }
    };
    form.Shown += (_, _) => timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
    Assert.Multiple(() => {
      Assert.That(positions[0].Form, Is.Negative);
      Assert.That(positions[0].Panel, Is.Zero);
      Assert.That(positions[1].Form, Is.EqualTo(positions[0].Form), "the panel keeps the turn");
      Assert.That(positions[1].Panel, Is.Negative);
      Assert.That(heard, Is.EqualTo(new[] { new Point(15, 15) }));
    });
  }

  private static void Turn(Control control) {
    var at = control.PointToScreen(new(5, 5));
    NativeMethods.SendMessageW(control.Handle, NativeMethods.WM_MOUSEWHEEL, -120 << 16, (at.Y << 16) | (at.X & 0xFFFF));
  }
}
