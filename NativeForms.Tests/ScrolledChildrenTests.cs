using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #549: scrolling an <see cref="Panel.AutoScroll"/> container moves its children as Windows Forms does. A child's
/// <see cref="Control.Location"/> and the corner of <see cref="Control.DisplayRectangle"/> follow the scroll position,
/// and every way of placing children keeps their place in the content while it is scrolled.
/// </summary>
[TestFixture]
internal sealed class ScrolledChildrenTests {
  private const int _Bar = 16;

  private static HeadlessBackend Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessBackend Host(Control control) {
    var form = new Form { Size = new(800, 600) };
    form.Controls.Add(control);
    return Realize(form);
  }

  private static Rectangle PeerOf(Control control) => ((HeadlessPeer)control.Peer!).Bounds;

  private static Label Block(int x, int y, int width, int height) => new() { Bounds = new(x, y, width, height), AutoSize = false };

  /// <summary>A 100 x 100 panel over 1000 px of content, not yet scrolled.</summary>
  private static Panel Tall(params Control[] children) {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.AddRange(children);
    panel.Controls.Add(Block(0, 980, 10, 20));
    return panel;
  }

  [Test]
  public void Given_a_panel_scrolled_down_then_the_child_reads_its_moved_location_and_returns_with_the_content() {
    var child = Block(5, 300, 20, 20);
    var panel = Tall(child);
    Host(panel);
    var moves = new List<Point>();
    child.LocationChanged += (_, _) => moves.Add(child.Location);

    panel.AutoScrollPosition = new(0, 200);
    var peer = PeerOf(child).Location;
    var corner = panel.DisplayRectangle.Location;
    panel.AutoScrollPosition = Point.Empty;

    Assert.Multiple(() => {
      Assert.That(moves, Is.EqualTo(new[] { new Point(5, 100), new Point(5, 300) }));
      Assert.That(peer, Is.EqualTo(new Point(5, 100)));
      Assert.That(corner, Is.EqualTo(new Point(0, -200)));
      Assert.That(panel.DisplayRectangle.Location, Is.EqualTo(Point.Empty));
    });
  }

  [Test]
  public void Given_a_form_scrolled_down_then_its_children_and_display_rectangle_move() {
    var child = Block(5, 300, 20, 20);
    var form = new Form { ClientSize = new(200, 200), AutoScroll = true };
    form.Controls.AddRange(child, Block(0, 980, 10, 20));
    Realize(form);

    form.AutoScrollPosition = new(0, 250);

    Assert.Multiple(() => {
      Assert.That(child.Location, Is.EqualTo(new Point(5, 50)));
      Assert.That(PeerOf(child).Location, Is.EqualTo(new Point(5, 50)));
      Assert.That(form.DisplayRectangle.Location, Is.EqualTo(new Point(0, -250)));
    });
  }

  [Test]
  public void Given_code_that_adds_AutoScrollPosition_when_it_places_a_child_then_the_child_lands_there_in_the_content() {
    var panel = Tall();
    Host(panel);
    panel.AutoScrollPosition = new(0, 200);

    var row = Block(5 + panel.AutoScrollPosition.X, 240 + panel.AutoScrollPosition.Y, 20, 20);
    panel.Controls.Add(row);
    var scrolled = PeerOf(row).Location;
    var position = panel.AutoScrollPosition;
    panel.AutoScrollPosition = Point.Empty;

    Assert.Multiple(() => {
      Assert.That(position, Is.EqualTo(new Point(0, -200)), "adding a child does not scroll");
      Assert.That(scrolled, Is.EqualTo(new Point(5, 40)));
      Assert.That(row.Location, Is.EqualTo(new Point(5, 240)));
    });
  }

  [Test]
  public void Given_a_scrolled_panel_when_a_child_is_moved_then_the_extent_is_measured_in_the_content() {
    var last = Block(0, 380, 10, 20);
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(last);
    Host(panel);
    panel.AutoScrollPosition = new(0, 200);

    last.Top += 100;

    Assert.Multiple(() => {
      Assert.That(panel.AutoScrollPosition.Y, Is.EqualTo(-200));
      Assert.That(panel.VerticalScroll.Maximum, Is.EqualTo(499));
    });
  }

  [Test]
  public void Given_docked_and_anchored_children_when_a_scrolled_panel_is_resized_then_they_keep_their_place_in_the_content() {
    var header = Block(0, 0, 10, 30);
    header.Dock = DockStyle.Top;
    var right = Block(40, 400, 20, 20);
    right.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    var wide = Block(5, 450, 60, 20);
    wide.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
    var panel = Tall(header, right, wide);
    Host(panel);
    var before = (right.Bounds, wide.Bounds);

    panel.AutoScrollPosition = new(0, 200);
    panel.Width += 50;
    var scrolledHeader = header.Bounds;
    panel.AutoScrollPosition = Point.Empty;

    Assert.Multiple(() => {
      Assert.That(scrolledHeader.Location, Is.EqualTo(new Point(0, -200)));
      Assert.That(scrolledHeader.Width, Is.EqualTo(panel.DisplayRectangle.Width));
      Assert.That(right.Bounds, Is.EqualTo(before.Item1 with { X = before.Item1.X + 50 }));
      Assert.That(wide.Bounds, Is.EqualTo(before.Item2 with { Width = before.Item2.Width + 50 }));
    });
  }

  [Test]
  public void Given_a_scrolled_flow_or_table_when_it_lays_out_again_then_nothing_moves() {
    var flow = new FlowLayoutPanel { AutoScroll = true };
    var table = new TableLayoutPanel { AutoScroll = true, ColumnCount = 1, RowCount = 12 };
    for (var i = 0; i < 12; ++i)
      table.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

    Assert.Multiple(() => {
      foreach (var panel in new Panel[] { flow, table }) {
        panel.Bounds = new(0, 0, 100, 100);
        for (var i = 0; i < 12; ++i)
          panel.Controls.Add(Block(0, 0, 60, 30));

        Host(panel);
        panel.AutoScrollPosition = new(0, 50);
        var before = panel.Controls.Select(static c => c.Bounds).ToArray();
        panel.PerformLayout();

        Assert.That(panel.AutoScrollPosition.Y, Is.EqualTo(-50), panel.GetType().Name);
        Assert.That(before[0].Y, Is.Negative, panel.GetType().Name);
        Assert.That(panel.Controls.Select(static c => c.Bounds), Is.EqualTo(before), panel.GetType().Name);
      }
    });
  }

  [Test]
  public void Given_a_mirrored_form_when_it_scrolls_sideways_then_the_peers_move_against_the_content() {
    var child = Block(10, 10, 30, 20);
    var form = new Form { ClientSize = new(200, 200), AutoScroll = true, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    form.Controls.AddRange(child, Block(480, 10, 20, 20));
    Realize(form);
    var before = PeerOf(child);

    form.AutoScrollPosition = new(100, 0);

    Assert.Multiple(() => {
      Assert.That(child.Location, Is.EqualTo(new Point(-90, 10)));
      Assert.That(PeerOf(child).X, Is.EqualTo(before.X + 100));
    });
  }

  [Test]
  public void Given_a_scrolled_panel_when_it_is_scaled_then_children_and_scroll_position_scale_together() {
    var child = Block(10, 300, 20, 20);
    var panel = Tall(child);
    Host(panel);
    panel.AutoScrollPosition = new(0, 200);

    panel.Scale(new SizeF(2, 2));

    Assert.Multiple(() => {
      Assert.That(panel.AutoScrollPosition.Y, Is.EqualTo(-400));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(20, 200, 40, 40)));
    });
  }

  [Test]
  public void Given_a_background_image_then_it_lies_under_the_content_and_scrolls_with_it() {
    var panel = Tall();
    panel.BackgroundImage = new HeadlessImage(50, 50);
    panel.BackgroundImageLayout = ImageLayout.Stretch;
    Host(panel);
    panel.AutoScrollPosition = new(0, 200);

    var image = ((HeadlessCanvasPeer)panel.Peer!).RaisePaint().Operations.Single(static o => o.StartsWith("image ", StringComparison.Ordinal));

    Assert.That(image, Is.EqualTo($"image 50x50 @0,-200,{panel.DisplayRectangle.Width},1000"));
  }

  [Test]
  public void Given_a_background_image_on_a_form_then_the_window_gets_the_scrolled_area() {
    var form = new Form { ClientSize = new(200, 200), AutoScroll = true, BackgroundImage = new HeadlessImage(50, 50) };
    form.Controls.Add(Block(0, 980, 10, 20));
    var window = Realize(form).Created.OfType<HeadlessWindowPeer>().Single();

    form.AutoScrollPosition = new(0, 250);
    var scrolled = window.BackgroundImageArea;
    form.AutoScroll = false;

    Assert.Multiple(() => {
      Assert.That(scrolled, Is.EqualTo(new Rectangle(0, -250, form.ClientSize.Width - _Bar, 1000)));
      Assert.That(window.BackgroundImageArea, Is.EqualTo(Rectangle.Empty));
    });
  }

  [Test]
  public void Given_code_that_scrolls_then_Scroll_is_not_raised() {
    var panel = Tall();
    Host(panel);
    var raised = 0;
    panel.Scroll += (_, _) => ++raised;

    panel.AutoScrollPosition = new(0, 200);
    panel.VerticalScroll.Value = 100;

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(panel.AutoScrollPosition.Y, Is.EqualTo(-100));
    });
  }
}
