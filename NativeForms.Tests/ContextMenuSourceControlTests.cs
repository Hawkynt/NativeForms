using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ContextMenuStrip.SourceControl"/>, the control a context menu last opened for, and
/// <see cref="ToolStripMenuItem.IsMdiWindowListEntry"/>, which tells the window list's own entries from the menu's items.
/// </summary>
[TestFixture]
internal sealed class ContextMenuSourceControlTests {
  private static (Panel First, Panel Second, HeadlessCanvasPeer FirstCanvas, ContextMenuStrip Menu) TwoPanels() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Copy"));
    var first = new Panel { Bounds = new(0, 0, 100, 100), ContextMenuStrip = menu };
    var second = new Panel { Bounds = new(100, 0, 100, 100), ContextMenuStrip = menu };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(first);
    form.Controls.Add(second);
    Application.Run(form, backend);
    return (first, second, (HeadlessCanvasPeer)first.Peer!, menu);
  }

  [Test]
  public void Given_a_menu_shared_by_two_panels_When_one_is_right_clicked_Then_it_is_the_source_control() {
    var (first, _, canvas, menu) = TwoPanels();
    Assert.That(menu.SourceControl, Is.Null, "never opened");

    canvas.RaiseMouseDown(10, 10, MouseButtons.Right);

    Assert.That(menu.SourceControl, Is.SameAs(first));
  }

  [Test]
  public void Given_a_menu_When_code_shows_it_for_a_control_Then_that_control_is_the_source_until_it_opens_for_another() {
    var (first, second, _, menu) = TwoPanels();

    menu.Show(second, 5, 5);
    var afterSecond = menu.SourceControl;
    menu.Close();
    menu.Show(first, new(5, 5));
    var afterFirst = menu.SourceControl;
    menu.Close();
    menu.Show(new System.Drawing.Point(300, 300));

    Assert.Multiple(() => {
      Assert.That(afterSecond, Is.SameAs(second));
      Assert.That(afterFirst, Is.SameAs(first));
      Assert.That(menu.SourceControl, Is.SameAs(first), "a show at a screen point keeps the last control");
    });
  }

  [Test]
  public void Given_an_MDI_window_list_Then_only_its_generated_entries_are_window_list_entries() {
    var window = new ToolStripMenuItem("&Window");
    var cascade = new ToolStripMenuItem("&Cascade");
    window.DropDownItems.Add(cascade);
    var bar = new MenuStrip { Dock = DockStyle.Top, MdiWindowListItem = window };
    bar.Items.Add(window);
    var container = new Form { Size = new(800, 600) };
    container.Controls.Add(bar);
    container.IsMdiContainer = true;
    Application.Run(container, new HeadlessBackend());
    var child = new Form { Text = "Alpha", ClientSize = new(300, 200) };
    child.MdiParent = container;
    child.Show();

    var entries = window.DropDownItems.OfType<ToolStripMenuItem>().Where(static i => i.IsMdiWindowListEntry).ToList();

    Assert.Multiple(() => {
      Assert.That(entries.Select(static e => e.Text), Is.EqualTo(new[] { "&1 Alpha" }));
      Assert.That(cascade.IsMdiWindowListEntry, Is.False);
      Assert.That(window.IsMdiWindowListEntry, Is.False);
    });
  }
}
