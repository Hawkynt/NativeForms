using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Every control raises <see cref="Control.Resize"/> then <see cref="Control.SizeChanged"/> — and
/// runs the overridable <see cref="Control.OnResize"/> — whenever its size changes, after the layout
/// pass, so a custom control can re-measure when it is docked or anchored.
/// </summary>
[TestFixture]
internal sealed class ResizeEventTests {
  private sealed class Measuring : OwnerDrawnControl {
    public readonly List<Size> Seen = [];

    protected override void OnResize(EventArgs e) {
      base.OnResize(e);
      this.Seen.Add(this.Size);
    }
  }

  [Test]
  public void A_docked_custom_control_hears_its_container_resize() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var control = new Measuring { Dock = DockStyle.Fill };
    form.Controls.Add(control);
    form.RealizeWindow(new HeadlessBackend());
    control.Seen.Clear();

    form.Size = new(500, 400);

    Assert.That(control.Seen, Is.EqualTo(new[] { control.Size }));
    Assert.That(control.Size.Width, Is.GreaterThan(300));
  }

  [Test]
  public void Resize_comes_before_SizeChanged() {
    var control = new Button();
    var order = new List<string>();
    control.Resize += (_, _) => order.Add("Resize");
    control.SizeChanged += (_, _) => order.Add("SizeChanged");

    control.Size = new(40, 20);

    Assert.That(order, Is.EqualTo(new[] { "Resize", "SizeChanged" }));
  }

  [Test]
  public void A_move_or_a_repeated_size_raises_nothing() {
    var control = new Button { Bounds = new(0, 0, 40, 20) };
    var raised = 0;
    control.Resize += (_, _) => ++raised;
    control.SizeChanged += (_, _) => ++raised;

    control.Location = new(10, 10);
    control.Size = new(40, 20);
    control.Bounds = new(10, 10, 40, 20);

    Assert.That(raised, Is.Zero);
  }

  [TestCase(1, 0)]
  [TestCase(0, 1)]
  [TestCase(-40, -20)]
  public void A_change_in_either_dimension_raises_once(int dw, int dh) {
    var control = new Button { Bounds = new(0, 0, 40, 20) };
    var raised = 0;
    control.Resize += (_, _) => ++raised;

    control.Size = new(40 + dw, 20 + dh);

    Assert.That(raised, Is.EqualTo(1));
  }

  [Test]
  public void Unsubscribing_stops_the_event() {
    var control = new Button();
    var raised = 0;
    EventHandler handler = (_, _) => ++raised;
    control.Resize += handler;
    control.Resize -= handler;

    control.Width = 99;

    Assert.That(raised, Is.Zero);
  }
}
