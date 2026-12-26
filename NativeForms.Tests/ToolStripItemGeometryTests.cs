using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The runtime members converted WinForms code sizes and places strip items and drop-downs with (#761):
/// <see cref="ToolStripItem.Width"/>, <see cref="ToolStripItem.Height"/>, <see cref="ToolStripItem.ContentRectangle"/>,
/// <see cref="ToolStripItem.IsOnDropDown"/>, <see cref="ToolStripItem.IsOnOverflow"/>, the screen-point
/// <see cref="ToolStripDropDown.Show(Point)"/> overloads and <see cref="ToolStripDropDown.Visible"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ToolStripItemGeometryTests {
  private static ToolStrip CreateStrip(out HeadlessBackend backend, int width = 300) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 25) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return strip;
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Last();

  [Test]
  public void Width_and_Height_are_the_slot_once_laid_out() {
    var strip = CreateStrip(out _);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    Assert.Multiple(() => {
      Assert.That(button.Width, Is.EqualTo(button.Bounds.Width).And.GreaterThan(0));
      Assert.That(button.Height, Is.EqualTo(button.Bounds.Height).And.GreaterThan(0));
    });
  }

  [Test]
  public void Width_and_Height_set_the_designed_size() {
    var button = new ToolStripButton("Go") { Width = 40, Height = 30 };

    Assert.Multiple(() => {
      Assert.That(button.Size, Is.EqualTo(new Size(40, 30)));
      Assert.That((button.Width, button.Height), Is.EqualTo((40, 30)), "a detached item reports its designed size");
    });
  }

  [Test]
  public void A_set_Width_is_the_slot_width_while_AutoSize_is_off() {
    var strip = CreateStrip(out _);
    var button = new ToolStripButton("Go") { AutoSize = false };
    strip.Items.Add(button);

    button.Width = 57;

    Assert.That(button.Bounds.Width, Is.EqualTo(57));
  }

  [Test]
  public void ContentRectangle_is_inside_the_two_pixel_edge_in_item_coordinates() {
    var strip = CreateStrip(out _);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    Assert.That(button.ContentRectangle, Is.EqualTo(new Rectangle(2, 2, button.Width - 4, button.Height - 4)));
  }

  [Test]
  public void IsOnDropDown_holds_for_menu_items_and_overflowed_items_only() {
    var strip = CreateStrip(out _, width: 60);
    var first = new ToolStripButton("First");
    var second = new ToolStripButton("Second");
    strip.Items.Add(first);
    strip.Items.Add(second);
    var menu = new ToolStripMenuItem("File");
    var open = new ToolStripMenuItem("Open");
    menu.DropDownItems.Add(open);

    Assert.Multiple(() => {
      Assert.That(first.IsOnDropDown, Is.False);
      Assert.That(second.IsOnOverflow, Is.True, "the 60-pixel strip has no room for the second button");
      Assert.That(second.IsOnDropDown, Is.True);
      Assert.That(open.IsOnDropDown, Is.True);
      Assert.That(menu.IsOnDropDown, Is.False);
    });
  }

  [Test]
  public void Show_at_a_screen_point_opens_on_the_active_form() {
    CreateStrip(out var backend);
    backend.Created.OfType<HeadlessWindowPeer>().Single().FireActivated();
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Cut"));

    menu.Show(new Point(320, 240));

    Assert.Multiple(() => {
      Assert.That(menu.Visible, Is.True);
      Assert.That(Popup(backend).ShowCalls.Single().Location, Is.EqualTo(new Point(320, 240)));
    });
  }

  [Test]
  public void Show_by_coordinates_and_Show_again_reopen_where_it_was() {
    CreateStrip(out var backend);
    backend.Created.OfType<HeadlessWindowPeer>().Single().FireActivated();
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Cut"));

    menu.Show(50, 60);
    menu.Visible = false;
    var closed = !menu.Visible;
    menu.Visible = true;

    Assert.Multiple(() => {
      Assert.That(closed, Is.True);
      Assert.That(menu.IsOpen, Is.True);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().SelectMany(p => p.ShowCalls).Select(c => c.Location).ToArray(), Is.EqualTo(new[] { new Point(50, 60), new Point(50, 60) }));
    });
  }

  [Test]
  public void Show_in_a_controls_client_space_by_coordinates() {
    var strip = CreateStrip(out var backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(100, 200);
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Cut"));

    menu.Show(strip, 5, 7);

    Assert.That(Popup(backend).ShowCalls.Single().Location, Is.EqualTo(new Point(105, 207)));
  }
}
