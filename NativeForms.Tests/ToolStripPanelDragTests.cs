using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #349: a tool strip in a <see cref="ToolStripPanel"/> is moved by its grip — along its row, into another row, into
/// another panel. Pointers are given in form coordinates and reported to the strip relative to where it is now, as a
/// platform reports them. A 400 × 300 form.
/// </summary>
[TestFixture]
internal sealed class ToolStripPanelDragTests {
  private static (Form Form, ToolStripPanel Panel) PanelScene() {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var panel = new ToolStripPanel { Dock = DockStyle.Top };
    form.Controls.Add(panel);
    form.RealizeWindow(new HeadlessBackend());
    return (form, panel);
  }

  private static ToolStripContainer ContainerScene() {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var container = new ToolStripContainer { Dock = DockStyle.Fill };
    form.Controls.Add(container);
    form.RealizeWindow(new HeadlessBackend());
    return container;
  }

  private static ToolStrip Strip() => new(new ToolStripButton("B1"), new ToolStripButton("B2"));

  /// <summary>Where <paramref name="control"/>'s client origin sits on the form.</summary>
  private static Point InForm(Control control) {
    var at = Point.Empty;
    for (var c = control; c.Parent is not null; c = c.Parent)
      at.Offset(c.Location);

    return at;
  }

  private static HeadlessCanvasPeer PeerOf(ToolStrip strip) => (HeadlessCanvasPeer)strip.Peer!;

  /// <summary>The middle of the strip's grip, on the form.</summary>
  private static Point GripOnForm(ToolStrip strip) {
    var grip = strip.GripRectangle;
    var origin = InForm(strip);
    return new(origin.X + grip.X + grip.Width / 2, origin.Y + grip.Y + grip.Height / 2);
  }

  private static void Press(ToolStrip strip, Point onForm) {
    var origin = InForm(strip);
    PeerOf(strip).RaiseMouseDown(onForm.X - origin.X, onForm.Y - origin.Y);
  }

  private static void Move(ToolStrip strip, Point onForm) {
    var origin = InForm(strip);
    PeerOf(strip).RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, onForm.X - origin.X, onForm.Y - origin.Y, 0));
  }

  private static void Release(ToolStrip strip, Point onForm) {
    var origin = InForm(strip);
    PeerOf(strip).RaiseMouseUp(onForm.X - origin.X, onForm.Y - origin.Y);
  }

  /// <summary>Presses the grip, moves by <paramref name="by"/> in two steps and releases.</summary>
  private static void DragGrip(ToolStrip strip, Size by) {
    var from = GripOnForm(strip);
    Press(strip, from);
    Move(strip, from + new Size(by.Width / 2, by.Height / 2));
    Move(strip, from + by);
    Release(strip, from + by);
  }

  [Test]
  public void Given_a_strip_in_a_panel_when_its_grip_is_dragged_along_then_the_strip_follows_and_reports_the_drag() {
    var (_, panel) = PanelScene();
    var strip = Strip();
    panel.Join(strip);
    var (begun, ended, clicked) = (0, 0, 0);
    strip.BeginDrag += (_, _) => ++begun;
    strip.EndDrag += (_, _) => ++ended;
    strip.ItemClicked += (_, _) => ++clicked;
    var start = strip.Location;

    DragGrip(strip, new(60, 0));

    Assert.Multiple(() => {
      Assert.That(strip.Location, Is.EqualTo(new Point(start.X + 60, start.Y)));
      Assert.That(panel.Rows, Has.Length.EqualTo(1));
      Assert.That((begun, ended, clicked), Is.EqualTo((1, 1, 0)));
    });
  }

  [Test]
  public void Given_two_strips_in_a_row_when_one_is_dragged_below_the_row_then_it_starts_a_row_of_its_own() {
    var (_, panel) = PanelScene();
    var (first, second) = (Strip(), Strip());
    panel.Join(first);
    panel.Join(second, 0);
    var height = panel.Height;

    DragGrip(second, new(0, height - GripOnForm(second).Y + 4));

    Assert.Multiple(() => {
      Assert.That(panel.Rows, Has.Length.EqualTo(2));
      Assert.That(panel.Rows[0].Controls, Is.EqualTo(new ToolStripBase[] { first }));
      Assert.That(panel.Rows[1].Controls, Is.EqualTo(new ToolStripBase[] { second }));
      Assert.That(second.Top, Is.EqualTo(panel.Rows[1].Bounds.Top));
    });
  }

  [Test]
  public void Given_two_strips_in_a_row_when_the_first_is_dragged_into_the_second_then_it_pushes_it_and_past_its_middle_they_swap() {
    var (_, panel) = PanelScene();
    var (first, second) = (Strip(), Strip());
    panel.Join(first);
    panel.Join(second, 0);
    var secondStart = second.Left;

    DragGrip(first, new(20, 0));
    var pushed = (FirstLeft: first.Left, SecondLeft: second.Left, Order: panel.Rows[0].Controls);

    DragGrip(first, new(first.Width + second.Width, 0));

    Assert.Multiple(() => {
      Assert.That(pushed.FirstLeft, Is.EqualTo(3 + 20));
      Assert.That(pushed.SecondLeft, Is.EqualTo(first.Width + 23), "pushed along by the first");
      Assert.That(pushed.Order, Is.EqualTo(new ToolStripBase[] { first, second }));
      Assert.That(panel.Rows[0].Controls, Is.EqualTo(new ToolStripBase[] { second, first }), "past its middle the two swap");
      Assert.That(second.Left, Is.LessThanOrEqualTo(secondStart), "the second springs back to the offset it asked for");
    });
  }

  [Test]
  public void A_press_on_the_grip_that_does_not_travel_is_no_drag() {
    var (_, panel) = PanelScene();
    var strip = Strip();
    panel.Join(strip);
    var begun = 0;
    strip.BeginDrag += (_, _) => ++begun;
    var start = strip.Location;

    DragGrip(strip, new(2, 1));

    Assert.Multiple(() => {
      Assert.That(strip.Location, Is.EqualTo(start));
      Assert.That(begun, Is.Zero);
    });
  }

  [Test]
  public void Given_a_locked_panel_then_the_grip_moves_nothing() {
    var (_, panel) = PanelScene();
    var strip = Strip();
    panel.Join(strip);
    panel.Locked = true;
    var begun = 0;
    strip.BeginDrag += (_, _) => ++begun;
    var start = strip.Location;

    DragGrip(strip, new(60, 0));

    Assert.Multiple(() => {
      Assert.That(strip.Location, Is.EqualTo(start));
      Assert.That(begun, Is.Zero);
    });
  }

  [Test]
  public void Given_a_container_when_a_strip_is_dragged_from_the_top_panel_onto_the_left_edge_then_it_docks_there_on_release() {
    var container = ContainerScene();
    var strip = Strip();
    container.TopToolStripPanel.Join(strip);
    var (begun, ended) = (0, 0);
    strip.BeginDrag += (_, _) => ++begun;
    strip.EndDrag += (_, _) => ++ended;
    var from = GripOnForm(strip);
    var to = new Point(3, 150);

    Press(strip, from);
    Move(strip, new(from.X + 20, from.Y + 40));
    Move(strip, to);
    var parentWhileMoving = strip.Parent;
    Release(strip, to);

    Assert.Multiple(() => {
      Assert.That(parentWhileMoving, Is.SameAs(container.TopToolStripPanel), "the strip changes panels on release, not under the pointer");
      Assert.That(strip.Parent, Is.SameAs(container.LeftToolStripPanel));
      Assert.That(strip.IsVertical, Is.True);
      Assert.That(container.TopToolStripPanel.Height, Is.Zero);
      Assert.That(container.LeftToolStripPanel.Width, Is.EqualTo(strip.Width));
      Assert.That((begun, ended), Is.EqualTo((1, 1)));
    });
  }

  [Test]
  public void Given_a_container_when_a_strip_is_released_over_the_content_then_it_stays_where_it_was() {
    var container = ContainerScene();
    var strip = Strip();
    container.TopToolStripPanel.Join(strip);
    var start = strip.Location;
    var from = GripOnForm(strip);

    Press(strip, from);
    Move(strip, new(200, 150));
    Release(strip, new(200, 150));

    Assert.Multiple(() => {
      Assert.That(strip.Parent, Is.SameAs(container.TopToolStripPanel));
      Assert.That(strip.Location, Is.EqualTo(start));
    });
  }

  [Test]
  public void Given_a_locked_panel_then_no_strip_is_dropped_into_it() {
    var container = ContainerScene();
    var strip = Strip();
    container.TopToolStripPanel.Join(strip);
    container.LeftToolStripPanel.Locked = true;

    DragGrip(strip, new(3 - GripOnForm(strip).X, 150 - GripOnForm(strip).Y));

    Assert.That(strip.Parent, Is.SameAs(container.TopToolStripPanel));
  }

  [Test]
  public void The_grip_of_a_strip_in_a_panel_shows_the_move_cursor() {
    var (_, panel) = PanelScene();
    var strip = Strip();
    panel.Join(strip);
    var grip = GripOnForm(strip);

    Move(strip, grip);
    var overGrip = PeerOf(strip).Cursor;
    Move(strip, new(grip.X + 30, grip.Y));
    var overItem = PeerOf(strip).Cursor;

    Assert.Multiple(() => {
      Assert.That(overGrip, Is.SameAs(Cursors.SizeAll));
      Assert.That(overItem, Is.Not.SameAs(Cursors.SizeAll));
    });
  }
}
