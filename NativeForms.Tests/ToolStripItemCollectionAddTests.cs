using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <see cref="ToolStripItemCollection"/> Add overloads of Windows Forms: a text, an image and a click handler
/// make the item the owning strip creates by default (a button on a tool strip, a menu item on a menu or a menu
/// drop-down, a status label on a status strip), and "-" makes a separator.
/// </summary>
[TestFixture]
public sealed class ToolStripItemCollectionAddTests {
  private static readonly IImage Image = new HeadlessBackend().CreateImage(2, 2, new int[4]);

  [Test]
  public void Given_a_context_menu_When_text_image_and_a_handler_are_added_Then_a_menu_item_that_clicks_is_returned() {
    var menu = new ContextMenuStrip();
    var clicks = 0;

    var item = menu.Items.Add("Exit", Image, (_, _) => ++clicks);
    item.PerformClick();

    Assert.Multiple(() => {
      Assert.That(item, Is.TypeOf<ToolStripMenuItem>());
      Assert.That((item.Text, item.Image), Is.EqualTo(("Exit", Image)));
      Assert.That(menu.Items, Is.EqualTo(new[] { item }));
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_each_strip_When_text_is_added_Then_its_default_item_kind_is_created() {
    var menuItem = new ToolStripMenuItem("File");
    Assert.Multiple(() => {
      Assert.That(new ToolStrip().Items.Add("t"), Is.TypeOf<ToolStripButton>());
      Assert.That(new MenuStrip().Items.Add("m"), Is.TypeOf<ToolStripMenuItem>());
      Assert.That(new StatusStrip().Items.Add("s"), Is.TypeOf<ToolStripStatusLabel>());
      Assert.That(menuItem.DropDownItems.Add("d"), Is.TypeOf<ToolStripMenuItem>());
      Assert.That(new ToolStripDropDown().Items.Add("b"), Is.TypeOf<ToolStripButton>());
      Assert.That(new ContextMenuStrip().Items.Add("-"), Is.TypeOf<ToolStripSeparator>());
      Assert.That(new ToolStrip().Items.Add("-"), Is.TypeOf<ToolStripSeparator>());
    });
  }

  [Test]
  public void Given_an_image_or_text_and_image_When_added_Then_the_item_carries_them() {
    var strip = new ToolStrip();

    var image = strip.Items.Add(Image);
    var both = strip.Items.Add("Save", Image);

    Assert.Multiple(() => {
      Assert.That((image.Text, image.Image), Is.EqualTo(((string?)null, Image)).Or.EqualTo(("", Image)));
      Assert.That((both.Text, both.Image), Is.EqualTo(("Save", Image)));
      Assert.That(strip.Items.Count, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_an_item_When_added_Then_its_index_is_returned() {
    var strip = new ToolStrip();
    strip.Items.Add(new ToolStripButton("a"));

    Assert.That(strip.Items.Add(new ToolStripButton("b")), Is.EqualTo(1));
  }

  [Test]
  public void Given_the_items_of_another_strip_When_AddRange_takes_that_collection_Then_they_move_over_in_order() {
    var source = new ContextMenuStrip();
    var a = source.Items.Add("a");
    var b = source.Items.Add("b");
    var target = new ContextMenuStrip();

    target.Items.AddRange(source.Items);

    Assert.Multiple(() => {
      Assert.That(target.Items, Is.EqualTo(new[] { a, b }));
      Assert.That(source.Items, Is.Empty);
    });
  }
}
