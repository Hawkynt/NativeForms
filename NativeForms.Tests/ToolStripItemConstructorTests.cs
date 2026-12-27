using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Windows Forms constructors of the strip items: a caption with an icon, a click handler, a name, the
/// drop-down's items, a label's link flag; the hosts' name constructors, a tool strip made with its items, and a
/// collection that lists items without taking them off their strip.
/// </summary>
[TestFixture]
public sealed class ToolStripItemConstructorTests {
  private static readonly IImage Image = new HeadlessBackend().CreateImage(2, 2, new int[4]);

  private sealed class Item : ToolStripItem {
    public Item(string? text, IImage? image, EventHandler? onClick) : base(text, image, onClick) { }

    public Item(string? text, IImage? image, EventHandler? onClick, string? name) : base(text, image, onClick, name) { }
  }

  private sealed class DropItem : ToolStripDropDownItem {
    public DropItem(string? text, IImage? image, EventHandler? onClick) : base(text, image, onClick) { }

    public DropItem(string? text, IImage? image, EventHandler? onClick, string? name) : base(text, image, onClick, name) { }

    public DropItem(string? text, IImage? image, params ToolStripItem[]? dropDownItems) : base(text, image, dropDownItems) { }
  }

  [Test]
  public void Given_a_caption_and_an_icon_When_each_item_is_made_with_them_Then_it_shows_both() {
    ToolStripItem[] items = [
      new ToolStripButton("Open", Image), new ToolStripDropDownButton("Open", Image), new ToolStripSplitButton("Open", Image),
      new ToolStripLabel("Open", Image), new ToolStripStatusLabel("Open", Image),
    ];

    Assert.That(items.Select(static i => (i.Text, i.Image)), Is.All.EqualTo(("Open", Image)));
  }

  [Test]
  public void Given_a_handler_and_a_name_When_each_item_is_made_with_them_Then_a_click_reaches_the_handler_and_the_name_is_kept() {
    var clicks = 0;
    EventHandler onClick = (_, _) => ++clicks;
    ToolStripItem[] items = [
      new ToolStripButton("a", Image, onClick, "button"), new ToolStripDropDownButton("a", Image, onClick, "dropDown"),
      new ToolStripSplitButton("a", Image, onClick, "split"), new ToolStripStatusLabel("a", Image, onClick, "status"),
      new ToolStripLabel("a", Image, false, onClick, "label"), new Item("a", Image, onClick, "item"), new DropItem("a", Image, onClick, "drop"),
    ];

    foreach (var item in items)
      item.PerformClick();

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(items.Length));
      Assert.That(items.Select(static i => i.Name), Is.EqualTo(new[] { "button", "dropDown", "split", "status", "label", "item", "drop" }));
      Assert.That(items.Select(static i => (i.Text, i.Image)), Is.All.EqualTo(("a", Image)));
    });
  }

  [Test]
  public void Given_a_handler_without_a_name_When_the_three_argument_constructors_run_Then_they_click_through() {
    var clicks = 0;
    EventHandler onClick = (_, _) => ++clicks;
    ToolStripItem[] items = [new ToolStripDropDownButton("a", Image, onClick), new ToolStripSplitButton("a", Image, onClick), new Item("a", null, onClick), new DropItem(null, null, onClick)];

    foreach (var item in items)
      item.PerformClick();

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(items.Length));
      Assert.That(items[3].Text, Is.Empty, "a null caption is none");
    });
  }

  [Test]
  public void Given_drop_down_items_When_a_drop_down_item_is_made_with_them_Then_its_drop_down_lists_them_in_order() {
    var (a, b) = (new ToolStripMenuItem("a"), new ToolStripMenuItem("b"));
    var (c, d) = (new ToolStripMenuItem("c"), new ToolStripMenuItem("d"));
    var (e, f) = (new ToolStripMenuItem("e"), new ToolStripMenuItem("f"));

    var button = new ToolStripDropDownButton("Open", Image, a, b);
    var split = new ToolStripSplitButton("Open", Image, c, d);
    var drop = new DropItem("Open", Image, e, f);

    Assert.Multiple(() => {
      Assert.That(button.DropDownItems, Is.EqualTo(new[] { a, b }));
      Assert.That(split.DropDownItems, Is.EqualTo(new[] { c, d }));
      Assert.That(drop.DropDownItems, Is.EqualTo(new[] { e, f }));
      Assert.That((button.Text, button.Image), Is.EqualTo(("Open", Image)));
      Assert.That(new ToolStripDropDownButton("x", null, (ToolStripItem[]?)null).HasDropDownItems, Is.False);
    });
  }

  [Test]
  public void Given_the_link_flag_When_a_label_is_made_with_it_Then_the_label_is_a_link() {
    Assert.Multiple(() => {
      Assert.That(new ToolStripLabel("Help", Image, true).IsLink, Is.True);
      Assert.That(new ToolStripLabel("Help", Image, false).IsLink, Is.False);
      Assert.That(new ToolStripLabel("Help", null, true, null).IsLink, Is.True);
    });
  }

  [Test]
  public void Given_a_name_When_a_host_is_made_with_it_Then_the_host_is_named() {
    Assert.Multiple(() => {
      Assert.That(new ToolStripComboBox("zoom").Name, Is.EqualTo("zoom"));
      Assert.That(new ToolStripTextBox("find").Name, Is.EqualTo("find"));
      Assert.That(new ToolStripProgressBarItem("busy").Name, Is.EqualTo("busy"));
      var check = new CheckBox();
      var host = new ToolStripControlHost(check, "check");
      Assert.That((host.Name, host.Control), Is.EqualTo(("check", (Control)check)));
      Assert.That(new ToolStripTextBox("find").TextBox, Is.Not.Null, "the host still makes its control");
    });
  }

  [Test]
  public void Given_items_When_a_tool_strip_is_made_with_them_Then_it_holds_them() {
    var (a, b) = (new ToolStripButton("a"), new ToolStripButton("b"));

    var strip = new ToolStrip(a, b);

    Assert.Multiple(() => {
      Assert.That(strip.Items, Is.EqualTo(new[] { a, b }));
      Assert.That(a.Owner, Is.SameAs(strip));
      Assert.That(strip.AutoSize, Is.True, "made like the parameterless one");
    });
  }

  [Test]
  public void Given_items_on_a_strip_When_a_collection_is_made_over_them_Then_it_lists_them_and_they_stay_on_their_strip() {
    var (a, b) = (new ToolStripButton("a"), new ToolStripButton("b"));
    var strip = new ToolStrip(a, b);

    var view = new ToolStripItemCollection(strip, [b, a]);

    Assert.Multiple(() => {
      Assert.That(view, Is.EqualTo(new[] { b, a }));
      Assert.That(strip.Items, Is.EqualTo(new[] { a, b }), "the strip keeps its items");
      Assert.That(a.Owner, Is.SameAs(strip));
      Assert.That(b.Owner, Is.SameAs(strip));
      Assert.That(() => new ToolStripItemCollection(null!, []), Throws.ArgumentNullException);
      Assert.That(() => new ToolStripItemCollection(strip, null!), Throws.ArgumentNullException);
    });
  }
}
