using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The strip members a custom strip or layout uses (#761): <c>DefaultDock</c>, <c>MaxItemSize</c>, <c>ResetMinimumSize</c>,
/// <c>SetItemLocation</c> and the <c>SetDisplayedItems</c> hook.
/// </summary>
[TestFixture]
internal sealed class ToolStripLayoutMembersTests {
  private sealed class TopStrip : ToolStrip {
    protected override DockStyle DefaultDock => DockStyle.Top;
  }

  private sealed class ProbeStrip : ToolStrip {
    public int DisplayedPasses;
    public int ShownInLastPass = -1;

    public Size Max => this.MaxItemSize;

    public void MoveItem(ToolStripItem item, Point location) => this.SetItemLocation(item, location);

    protected override void SetDisplayedItems() {
      ++this.DisplayedPasses;
      this.ShownInLastPass = this.DisplayedItems.Count;
    }
  }

  private static T Host<T>(T strip) where T : ToolStrip {
    strip.Bounds = new(0, 0, 300, 25);
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    return strip;
  }

  [Test]
  public void A_strip_starts_undocked_and_a_derived_one_takes_its_DefaultDock() {
    Assert.Multiple(() => {
      Assert.That(new ToolStrip().Dock, Is.EqualTo(DockStyle.None));
      Assert.That(new MenuStrip().Dock, Is.EqualTo(DockStyle.None));
      Assert.That(new TopStrip().Dock, Is.EqualTo(DockStyle.Top));
    });
  }

  [Test]
  public void MaxItemSize_is_the_area_the_items_share_less_the_grip() {
    var strip = Host(new ProbeStrip { GripStyle = ToolStripGripStyle.Hidden });
    var plain = strip.Max;
    strip.GripStyle = ToolStripGripStyle.Visible;

    Assert.Multiple(() => {
      Assert.That(plain, Is.EqualTo(new Size(300, 25)));
      Assert.That(strip.Max.Height, Is.EqualTo(25));
      Assert.That(strip.Max.Width, Is.LessThan(300));
    });
  }

  [Test]
  public void ResetMinimumSize_clears_the_minimum() {
    var strip = new ToolStrip { MinimumSize = new(40, 20) };

    strip.ResetMinimumSize();

    Assert.That(strip.MinimumSize, Is.EqualTo(Size.Empty));
  }

  [Test]
  public void SetItemLocation_moves_an_own_item_and_refuses_another_strips() {
    var strip = Host(new ProbeStrip());
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);
    var size = button.Size;

    strip.MoveItem(button, new(100, 2));

    Assert.Multiple(() => {
      Assert.That(button.Bounds, Is.EqualTo(new Rectangle(new(100, 2), size)));
      Assert.That(() => strip.MoveItem(new ToolStripButton("Elsewhere"), Point.Empty), Throws.TypeOf<NotSupportedException>());
      Assert.That(() => strip.MoveItem(null!, Point.Empty), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void SetDisplayedItems_runs_after_each_layout_pass_with_the_placements_known() {
    var strip = Host(new ProbeStrip());
    strip.Items.Add(new ToolStripButton("A"));
    strip.Items.Add(new ToolStripButton("B"));

    _ = strip.DisplayedItems;
    var passes = strip.DisplayedPasses;
    _ = strip.DisplayedItems;

    Assert.Multiple(() => {
      Assert.That(passes, Is.GreaterThan(0));
      Assert.That(strip.ShownInLastPass, Is.EqualTo(2));
      Assert.That(strip.DisplayedPasses, Is.EqualTo(passes), "no pass, no call");
    });
  }
}
