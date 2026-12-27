using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStrip.OverflowButton</c>, <c>ToolStripOverflowButton</c> and <c>ToolStripOverflow</c> (#761): the button the strip
/// shows when items do not fit is an item code can reach: its bounds, placement and drop-down follow the strip's overflow.
/// </summary>
[TestFixture]
internal sealed class ToolStripOverflowButtonTests {
  private static (ToolStrip Strip, HeadlessBackend Backend) Crowded(int width) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 25) };
    for (var i = 0; i < 12; ++i)
      strip.Items.Add(new ToolStripButton($"Button {i}"));

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return (strip, backend);
  }

  [Test]
  public void The_strip_hands_out_one_overflow_button_whose_drop_down_is_a_ToolStripOverflow() {
    var strip = new ToolStrip();
    var button = strip.OverflowButton;

    Assert.Multiple(() => {
      Assert.That(strip.OverflowButton, Is.SameAs(button));
      Assert.That(button, Is.InstanceOf<ToolStripDropDownButton>());
      Assert.That(button.DropDown, Is.InstanceOf<ToolStripOverflow>());
      Assert.That(button.DropDown.OwnerItem, Is.SameAs(button));
      Assert.That(strip.Items, Does.Not.Contain(button), "the button is the strip's own, not one of its items");
    });
  }

  [Test]
  public void The_button_sits_where_the_strip_draws_it_while_items_overflow() {
    var (strip, _) = Crowded(120);
    var button = strip.OverflowButton;

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.True);
      Assert.That(button.Bounds, Is.EqualTo(strip.OverflowButtonBounds));
      Assert.That(button.Placement, Is.EqualTo(ToolStripItemPlacement.Main));
    });
  }

  [Test]
  public void Without_overflow_the_button_is_nowhere() {
    var (strip, _) = Crowded(4000);
    var button = strip.OverflowButton;

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.False);
      Assert.That(button.Bounds, Is.EqualTo(Rectangle.Empty));
      Assert.That(button.Placement, Is.EqualTo(ToolStripItemPlacement.None));
    });
  }

  [Test]
  public void ShowDropDown_opens_the_overflow_like_a_click_on_the_button() {
    var (strip, backend) = Crowded(120);
    var before = backend.Created.Count;

    strip.OverflowButton.ShowDropDown();

    Assert.That(backend.Created.Count, Is.GreaterThan(before), "the overflow menu's popup came up");
  }

  [Test]
  public void The_renderer_paints_the_overflow_background_for_the_button_item() {
    var (strip, backend) = Crowded(120);
    ToolStripItem? painted = null;
    var renderer = new ToolStripProfessionalRenderer();
    renderer.RenderOverflowButtonBackground += (_, e) => painted = e.Item;
    strip.Renderer = renderer;

    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.That(painted, Is.SameAs(strip.OverflowButton));
  }
}
