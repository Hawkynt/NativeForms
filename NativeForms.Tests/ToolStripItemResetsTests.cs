using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The item members converted WinForms code calls around the settings (#761): the <c>Reset…</c> methods,
/// <c>DefaultMargin</c>/<c>DefaultPadding</c>, <see cref="ToolStripItem.CanSelect"/>,
/// <see cref="ToolStripItem.GetCurrentParent"/>, the parent-changed hook and <c>DismissWhenClicked</c>.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemResetsTests {
  [Test]
  public void The_Reset_methods_put_every_setting_back_to_its_default() {
    var item = new ToolStripButton("Go") {
      BackColor = Color.Red, ForeColor = Color.Blue, Font = new Font("Serif", 14), Image = new HeadlessImage(4, 4),
      DisplayStyle = ToolStripItemDisplayStyle.Text, Margin = new(3), Padding = new(4),
      RightToLeft = RightToLeft.Yes, TextDirection = ToolStripTextDirection.Vertical90,
    };
    var fresh = new ToolStripButton("Go");

    item.ResetBackColor();
    item.ResetForeColor();
    item.ResetFont();
    item.ResetImage();
    item.ResetDisplayStyle();
    item.ResetMargin();
    item.ResetPadding();
    item.ResetRightToLeft();
    item.ResetTextDirection();

    Assert.Multiple(() => {
      Assert.That(item.BackColor, Is.EqualTo(Color.Empty));
      Assert.That(item.ForeColor, Is.EqualTo(Color.Empty));
      Assert.That(item.Font, Is.Null);
      Assert.That(item.Image, Is.Null);
      Assert.That(item.DisplayStyle, Is.EqualTo(fresh.DisplayStyle));
      Assert.That(item.Margin, Is.EqualTo(fresh.Margin));
      Assert.That(item.Padding, Is.EqualTo(fresh.Padding));
      Assert.That(item.RightToLeft, Is.EqualTo(RightToLeft.Inherit));
      Assert.That(item.TextDirection, Is.EqualTo(ToolStripTextDirection.Inherit));
    });
  }

  private sealed class SpacedItem : ToolStripButton {
    public List<(ToolStripBase? Old, ToolStripBase? New)> Moves { get; } = [];
    protected override Padding DefaultMargin => new(5);
    protected override Padding DefaultPadding => new(2);
    protected override void OnParentChanged(ToolStripBase? oldParent, ToolStripBase? newParent) => this.Moves.Add((oldParent, newParent));
  }

  [Test]
  public void DefaultMargin_and_DefaultPadding_are_the_values_until_set_and_after_a_reset() {
    var item = new SpacedItem();

    var before = (item.Margin, item.Padding);
    item.Margin = new(1);
    item.Padding = new(1);
    item.ResetMargin();
    item.ResetPadding();

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo((new Padding(5), new Padding(2))));
      Assert.That((item.Margin, item.Padding), Is.EqualTo((new Padding(5), new Padding(2))));
    });
  }

  [Test]
  public void OnParentChanged_reports_the_old_and_new_strip_and_GetCurrentParent_follows() {
    var first = new ToolStrip();
    var second = new StatusStrip();
    var item = new SpacedItem();

    first.Items.Add(item);
    var on = item.GetCurrentParent();
    second.Items.Add(item);
    second.Items.Remove(item);

    Assert.Multiple(() => {
      Assert.That(on, Is.SameAs(first));
      Assert.That(item.GetCurrentParent(), Is.Null);
      // A move is a removal from the old strip and an add to the new one, each reported.
      Assert.That(item.Moves, Is.EqualTo(new (ToolStripBase?, ToolStripBase?)[] { (null, first), (first, null), (null, second), (second, null) }));
    });
  }

  [Test]
  public void A_separator_and_a_plain_label_cannot_be_selected_a_link_and_a_button_can() {
    Assert.Multiple(() => {
      Assert.That(new ToolStripSeparator().CanSelect, Is.False);
      Assert.That(new ToolStripLabel("x").CanSelect, Is.False);
      Assert.That(new ToolStripLabel("x") { IsLink = true }.CanSelect, Is.True);
      Assert.That(new ToolStripButton("x").CanSelect, Is.True);
    });
  }

  private sealed class StickyItem : ToolStripMenuItem {
    public StickyItem() : base("Sticky") { }
    protected internal override bool DismissWhenClicked => false;
  }

  [Test]
  public void A_click_on_an_item_that_does_not_dismiss_keeps_the_menu_open() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var bar = new MenuStrip { Bounds = new(0, 0, 400, 24) };
    var file = new ToolStripMenuItem("File");
    var sticky = new StickyItem();
    var clicks = 0;
    sticky.Click += (_, _) => ++clicks;
    file.DropDownItems.Add(sticky);
    bar.Items.Add(file);
    form.Controls.Add(bar);
    form.RealizeWindow(backend);

    bar.OpenDropDown(0);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    popup.RaiseKeyDown(Keys.Down);
    popup.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(file.DropDown.IsOpen, Is.True);
    });
  }
}
