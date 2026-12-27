namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStrip.DefaultDropDownDirection</c> (#761): the side a strip's drop-down items open on unless an item says
/// otherwise, resolved from the dock, orientation and reading order as in Windows Forms.
/// </summary>
[TestFixture]
internal sealed class ToolStripDefaultDropDownDirectionTests {
  [Test]
  public void A_horizontal_strip_opens_below_and_one_docked_at_the_bottom_above() {
    Assert.Multiple(() => {
      Assert.That(new ToolStrip().DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowRight));
      Assert.That(new MenuStrip().DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowRight));
      Assert.That(new StatusStrip { Dock = DockStyle.Bottom }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.AboveRight));
      Assert.That(new ToolStrip { RightToLeft = RightToLeft.Yes }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowLeft));
      Assert.That(new ToolStrip { Dock = DockStyle.Bottom, RightToLeft = RightToLeft.Yes }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.AboveLeft));
    });
  }

  [Test]
  public void A_vertical_strip_opens_beside_and_one_docked_right_to_the_left() {
    Assert.Multiple(() => {
      Assert.That(new ToolStrip { Dock = DockStyle.Left }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.Right));
      Assert.That(new ToolStrip { Dock = DockStyle.Right }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.Left));
      Assert.That(new ToolStrip { Dock = DockStyle.Right, RightToLeft = RightToLeft.Yes }.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.Right));
    });
  }

  [Test]
  public void A_set_direction_wins_and_Default_goes_back_to_the_resolved_one() {
    var strip = new ToolStrip { DefaultDropDownDirection = ToolStripDropDownDirection.AboveLeft };
    var direction = strip.DefaultDropDownDirection;
    strip.DefaultDropDownDirection = ToolStripDropDownDirection.Default;

    Assert.Multiple(() => {
      Assert.That(direction, Is.EqualTo(ToolStripDropDownDirection.AboveLeft));
      Assert.That(strip.DefaultDropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowRight));
      Assert.That(() => strip.DefaultDropDownDirection = (ToolStripDropDownDirection)99, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void An_item_without_a_direction_of_its_own_opens_the_strips_way() {
    var strip = new ToolStrip { DefaultDropDownDirection = ToolStripDropDownDirection.AboveRight };
    var button = new ToolStripDropDownButton("Pick");
    var own = new ToolStripDropDownButton("Own") { DropDownDirection = ToolStripDropDownDirection.BelowLeft };
    strip.Items.Add(button);
    strip.Items.Add(own);

    Assert.Multiple(() => {
      Assert.That(button.DropDownDirection, Is.EqualTo(ToolStripDropDownDirection.AboveRight));
      Assert.That(own.DropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowLeft));
    });
  }
}
