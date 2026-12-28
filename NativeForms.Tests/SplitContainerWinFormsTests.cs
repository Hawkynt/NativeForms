using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #454: the <see cref="SplitContainer"/> members WinForms code relies on — <see cref="SplitContainer.BorderStyle"/>,
/// <see cref="SplitContainer.IsSplitterFixed"/>, <see cref="SplitContainer.SplitterIncrement"/>, the cancelable
/// <see cref="SplitContainer.SplitterMoving"/>, and <see cref="SplitContainer.SplitterMoved"/> carrying the
/// position in <see cref="SplitterEventArgs"/>.
/// </summary>
[TestFixture]
internal sealed class SplitContainerWinFormsTests {
  private static HeadlessCanvasPeer Realize(SplitContainer split) {
    var form = new Form();
    form.Controls.Add(split);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  private static SplitContainer Make() => new() { Bounds = new(0, 0, 300, 100), SplitterDistance = 100 };

  [Test]
  public void SplitterMoved_carries_the_pointer_and_the_bar_position() {
    var split = Make();
    SplitterEventArgs? moved = null;
    split.SplitterMoved += (_, e) => moved = e;
    var canvas = Realize(split);

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(152, 40);
    canvas.RaiseMouseUp(152, 40);

    Assert.That(moved, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That((moved!.X, moved.Y), Is.EqualTo((152, 40)));
      Assert.That((moved.SplitX, moved.SplitY), Is.EqualTo((150, 0)));
    });
  }

  [Test]
  public void Setting_the_distance_in_code_raises_SplitterMoved_with_the_centre_and_corner_of_the_bar() {
    var split = Make();
    var moved = new List<(int X, int Y, int SplitX, int SplitY, int Distance)>();
    var moving = 0;
    split.SplitterMoving += (_, _) => ++moving;
    split.SplitterMoved += (_, e) => moved.Add((e.X, e.Y, e.SplitX, e.SplitY, split.Panel1.Width));

    split.SplitterDistance = 150;

    Assert.That(moved, Is.EqualTo(new[] { (152, 50, 150, 0, 150) }), "raised once, after the panels moved");
    Assert.That(moving, Is.Zero, "only a user's move asks first");
  }

  [Test]
  public void Setting_the_same_distance_raises_nothing() {
    var split = Make();
    var moved = 0;
    split.SplitterMoved += (_, _) => ++moved;

    split.SplitterDistance = 100;

    Assert.That(moved, Is.Zero);
  }

  [Test]
  public void A_distance_beyond_the_limits_raises_SplitterMoved_at_the_limit() {
    var split = Make();
    var moved = new List<int>();
    split.SplitterMoved += (_, e) => moved.Add(e.SplitX);

    split.SplitterDistance = 5000;

    Assert.That(moved, Is.EqualTo(new[] { 300 - split.SplitterWidth - split.Panel2MinSize }));
  }

  [Test]
  public void A_minimum_size_that_pushes_the_bar_raises_SplitterMoved() {
    var split = Make();
    var moved = new List<int>();
    split.SplitterMoved += (_, e) => moved.Add(e.SplitX);

    split.Panel1MinSize = 80;
    split.Panel1MinSize = 120;

    Assert.That(moved, Is.EqualTo(new[] { 120 }), "the first minimum leaves the bar where it is");
  }

  [Test]
  public void Resizing_the_container_raises_no_SplitterMoved() {
    var split = Make();
    var moved = 0;
    split.SplitterMoved += (_, _) => ++moved;

    split.Width = 600;

    Assert.Multiple(() => {
      Assert.That(split.SplitterDistance, Is.EqualTo(200));
      Assert.That(moved, Is.Zero);
    });
  }

  [Test]
  public void A_negative_distance_throws_and_changes_nothing() {
    var split = Make();

    Assert.Multiple(() => {
      Assert.That(() => split.SplitterDistance = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(split.SplitterDistance, Is.EqualTo(100));
    });
  }

  [Test]
  public void SplitterMoving_is_raised_with_the_proposed_position_before_each_live_step() {
    var split = Make();
    var proposals = new List<(int X, int Distance)>();
    split.SplitterMoving += (_, e) => proposals.Add((e.SplitX, split.SplitterDistance));
    var canvas = Realize(split);

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(132, 50);

    Assert.That(proposals, Is.EqualTo(new[] { (130, 100) }), "raised before the distance changes");
    Assert.That(split.SplitterDistance, Is.EqualTo(130));
  }

  [Test]
  public void Canceling_SplitterMoving_keeps_the_bar_where_it_is() {
    var split = Make();
    var moved = 0;
    split.SplitterMoving += (_, e) => e.Cancel = e.SplitX > 115;
    split.SplitterMoved += (_, _) => ++moved;
    var canvas = Realize(split);

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(112, 50);
    canvas.RaiseMouseMove(152, 50);

    Assert.That(split.SplitterDistance, Is.EqualTo(110), "the vetoed step is not applied, the earlier one stays");

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(split.SplitterDistance, Is.EqualTo(110), "a vetoed keyboard nudge does not move either");
  }

  [Test]
  public void A_SplitterMoving_handler_can_move_the_bar_elsewhere() {
    var split = Make();
    split.SplitterMoving += (_, e) => e.SplitX = 200;
    var canvas = Realize(split);

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(132, 50);

    Assert.That(split.SplitterDistance, Is.EqualTo(200));
  }

  [Test]
  public void IsSplitterFixed_ignores_a_drag_and_keeps_the_arrow_cursor() {
    var split = Make();
    split.IsSplitterFixed = true;
    var moved = 0;
    split.SplitterMoved += (_, _) => ++moved;
    var canvas = Realize(split);

    canvas.RaiseMouseMove(102, 50);
    Assert.That(canvas.Cursor, Is.Null.Or.SameAs(Cursors.Arrow), "no sizing cursor over a fixed bar");

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(152, 50);
    canvas.RaiseMouseUp(152, 50);
    canvas.RaiseKeyDown(Keys.Right);

    Assert.Multiple(() => {
      Assert.That(split.SplitterDistance, Is.EqualTo(100));
      Assert.That(moved, Is.Zero);
      Assert.That(canvas.Cursor, Is.Null.Or.SameAs(Cursors.Arrow));
    });
  }

  [Test]
  public void Fixing_the_splitter_while_the_sizing_cursor_shows_releases_it() {
    var split = Make();
    var canvas = Realize(split);
    canvas.RaiseMouseMove(102, 50);
    Assert.That(canvas.Cursor, Is.SameAs(Cursors.SizeWE));

    split.IsSplitterFixed = true;

    Assert.That(canvas.Cursor, Is.SameAs(Cursors.Arrow));
  }

  [Test]
  public void A_fixed_splitter_still_takes_a_programmatic_distance() {
    var split = Make();
    split.IsSplitterFixed = true;
    Realize(split);

    split.SplitterDistance = 140;

    Assert.That(split.SplitterDistance, Is.EqualTo(140));
  }

  [Test]
  public void SplitterIncrement_snaps_a_drag_to_whole_increments() {
    var split = Make();
    split.SplitterIncrement = 20;
    var canvas = Realize(split);

    canvas.RaiseMouseDown(102, 50);
    canvas.RaiseMouseMove(139, 50);
    Assert.That(split.SplitterDistance, Is.EqualTo(120), "37 px is one whole 20 px step");

    canvas.RaiseMouseMove(143, 50);
    Assert.That(split.SplitterDistance, Is.EqualTo(140));

    canvas.RaiseMouseMove(85, 50);
    Assert.That(split.SplitterDistance, Is.EqualTo(100), "17 px back from the start is no whole step");

    canvas.RaiseMouseMove(82, 50);
    Assert.That(split.SplitterDistance, Is.EqualTo(80));
  }

  [TestCase(1, 108)]
  [TestCase(5, 110)]
  [TestCase(20, 120)]
  public void Arrow_keys_move_by_whole_increments_of_at_least_eight_pixels(int increment, int expected) {
    var split = Make();
    split.SplitterIncrement = increment;
    var canvas = Realize(split);

    canvas.RaiseKeyDown(Keys.Right);

    Assert.That(split.SplitterDistance, Is.EqualTo(expected));
  }

  [Test]
  public void SplitterIncrement_rejects_less_than_one() {
    var split = Make();

    Assert.Multiple(() => {
      Assert.That(split.SplitterIncrement, Is.EqualTo(1));
      Assert.That(() => split.SplitterIncrement = 0, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void BorderStyle_insets_the_panels_and_the_bar_by_the_border() {
    var split = Make();
    split.BorderStyle = BorderStyle.FixedSingle;
    Realize(split);

    Assert.Multiple(() => {
      Assert.That(split.Panel1.Bounds, Is.EqualTo(new Rectangle(1, 1, 100, 98)));
      Assert.That(split.Panel2.Bounds, Is.EqualTo(new Rectangle(105, 1, 194, 98)));
    });

    split.BorderStyle = BorderStyle.Fixed3D;
    Assert.That(split.Panel2.Bounds, Is.EqualTo(new Rectangle(106, 2, 192, 96)));
  }

  [Test]
  public void BorderStyle_paints_the_frame() {
    var split = Make();
    split.BorderStyle = BorderStyle.FixedSingle;
    var canvas = Realize(split);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("rect ", StringComparison.Ordinal) && o.EndsWith(" 0,0,300,100", StringComparison.Ordinal)), Is.True);
  }

  [Test]
  public void A_bordered_container_drags_in_its_inner_coordinates() {
    var split = Make();
    split.BorderStyle = BorderStyle.FixedSingle;
    SplitterEventArgs? moved = null;
    split.SplitterMoved += (_, e) => moved = e;
    var canvas = Realize(split);

    canvas.RaiseMouseDown(103, 50); // the bar runs from 101 to 105
    canvas.RaiseMouseMove(133, 50);
    canvas.RaiseMouseUp(133, 50);

    Assert.Multiple(() => {
      Assert.That(split.SplitterDistance, Is.EqualTo(130));
      Assert.That(moved!.SplitX, Is.EqualTo(131), "client coordinates of the bar, border included");
    });
  }

  [Test]
  public void SplitterRectangle_is_the_bar_between_the_panels() {
    var split = new SplitContainer { Bounds = new(0, 0, 300, 100), SplitterWidth = 4 };
    Realize(split);
    split.SplitterDistance = 120;

    Assert.That(split.SplitterRectangle, Is.EqualTo(new Rectangle(120, 0, 4, 100)));

    split.Orientation = Orientation.Horizontal;
    split.SplitterDistance = 40;

    Assert.That(split.SplitterRectangle, Is.EqualTo(new Rectangle(0, 40, 300, 4)));
  }

  [Test]
  public void SplitterRectangle_is_empty_while_a_panel_is_collapsed() {
    var split = Make();
    Realize(split);

    split.Panel1Collapsed = true;

    Assert.That(split.SplitterRectangle, Is.EqualTo(Rectangle.Empty));
  }

  [Test]
  public void The_splitter_events_can_be_raised_from_outside_as_in_WinForms() {
    var split = Make();
    var raised = new List<string>();
    split.SplitterMoving += (_, _) => raised.Add("moving");
    split.SplitterMoved += (_, _) => raised.Add("moved");

    split.OnSplitterMoving(new(1, 2, 3, 4));
    split.OnSplitterMoved(new(1, 2, 3, 4));

    Assert.That(raised, Is.EqualTo(new[] { "moving", "moved" }));
  }
}
