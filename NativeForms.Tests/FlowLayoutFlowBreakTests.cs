using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>SetFlowBreak</c>/<c>GetFlowBreak</c>: a child that ends its row or column of a <see cref="FlowLayoutPanel"/>.</summary>
[TestFixture]
internal sealed class FlowLayoutFlowBreakTests {
  private static Button Child() => new() { Size = new(60, 20), Margin = new(0) };

  [Test]
  public void A_flow_break_starts_a_new_row_after_the_child() {
    var panel = new FlowLayoutPanel { Bounds = new(0, 0, 300, 100) };
    Button a = Child(), b = Child(), c = Child();
    panel.Controls.AddRange(a, b, c);

    panel.SetFlowBreak(a, true);

    Assert.Multiple(() => {
      Assert.That(panel.GetFlowBreak(a), Is.True);
      Assert.That(panel.GetFlowBreak(b), Is.False);
      Assert.That(a.Location, Is.EqualTo(new Point(0, 0)));
      Assert.That(b.Location, Is.EqualTo(new Point(0, 20)));
      Assert.That(c.Location, Is.EqualTo(new Point(60, 20)));
    });
  }

  [Test]
  public void A_flow_break_applies_without_wrapping_too_and_clearing_it_joins_the_row_again() {
    var panel = new FlowLayoutPanel { Bounds = new(0, 0, 300, 100), WrapContents = false, FlowDirection = FlowDirection.TopDown };
    Button a = Child(), b = Child();
    panel.Controls.AddRange(a, b);

    panel.SetFlowBreak(a, true);
    var broken = b.Location;
    panel.SetFlowBreak(a, false);

    Assert.Multiple(() => {
      Assert.That(broken, Is.EqualTo(new Point(60, 0)));
      Assert.That(b.Location, Is.EqualTo(new Point(0, 20)));
    });
  }

  [Test]
  public void The_preferred_size_counts_the_extra_row() {
    var panel = new FlowLayoutPanel { Bounds = new(0, 0, 300, 100) };
    Button a = Child(), b = Child();
    panel.Controls.AddRange(a, b);

    panel.SetFlowBreak(a, true);

    Assert.That(panel.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(60, 40)));
  }
}
