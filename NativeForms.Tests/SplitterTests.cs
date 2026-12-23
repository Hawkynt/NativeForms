using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #454: the classic <see cref="Splitter"/> — a bar docked next to a docked sibling that resizes that sibling
/// when dragged, clamped by <see cref="Splitter.MinSize"/> and <see cref="Splitter.MinExtra"/>, with
/// <see cref="Splitter.SplitPosition"/>, the move events and the keyboard.
/// </summary>
[TestFixture]
internal sealed class SplitterTests {
  /// <summary>A 400×200 form: a fill panel, the splitter, and the docked target, in the designer's add order
  /// (the last added docks first, so the target is outermost).</summary>
  private static (Form Form, Panel Target, Splitter Splitter, Panel Fill, HeadlessCanvasPeer Canvas) Build(DockStyle dock, int targetSize = 100) {
    var form = new Form { Bounds = new(0, 0, 400, 200) };
    var fill = new Panel { Dock = DockStyle.Fill };
    var splitter = new Splitter { Dock = dock };
    var target = new Panel { Dock = dock, Size = new(targetSize, targetSize) };
    form.Controls.AddRange(fill, splitter, target);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, splitter.Peer));
    return (form, target, splitter, fill, canvas);
  }

  [Test]
  public void Defaults_follow_WinForms() {
    var splitter = new Splitter();

    Assert.Multiple(() => {
      Assert.That(splitter.Dock, Is.EqualTo(DockStyle.Left));
      Assert.That(splitter.Width, Is.EqualTo(3));
      Assert.That(splitter.MinSize, Is.EqualTo(25));
      Assert.That(splitter.MinExtra, Is.EqualTo(25));
      Assert.That(splitter.BorderStyle, Is.EqualTo(BorderStyle.None));
      Assert.That(splitter.SplitPosition, Is.EqualTo(-1), "no target without a parent");
      Assert.That(splitter.TabStop, Is.False);
    });
  }

  [Test]
  public void It_docks_beside_its_target() {
    var (_, target, splitter, fill, _) = Build(DockStyle.Left);

    Assert.Multiple(() => {
      Assert.That(target.Bounds, Is.EqualTo(new Rectangle(0, 0, 100, 200)));
      Assert.That(splitter.Bounds, Is.EqualTo(new Rectangle(100, 0, 3, 200)));
      Assert.That(fill.Bounds, Is.EqualTo(new Rectangle(103, 0, 297, 200)));
      Assert.That(splitter.SplitPosition, Is.EqualTo(100));
    });
  }

  [Test]
  public void Dragging_a_left_splitter_by_40_px_widens_the_panel_by_40_px() {
    var (_, target, splitter, fill, canvas) = Build(DockStyle.Left);

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(41, 50);

    Assert.Multiple(() => {
      Assert.That(target.Width, Is.EqualTo(140));
      Assert.That(splitter.Left, Is.EqualTo(140), "the bar follows its target");
      Assert.That(fill.Bounds, Is.EqualTo(new Rectangle(143, 0, 257, 200)));
    });
  }

  [Test]
  public void The_drag_follows_the_pointer_after_the_bar_has_moved_under_it() {
    var (_, target, _, _, canvas) = Build(DockStyle.Left);

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(41, 50); // the bar is now at 140, so the pointer at 141 reads 1 again
    canvas.RaiseMouseMove(11, 50);

    Assert.That(target.Width, Is.EqualTo(150));
  }

  [TestCase(DockStyle.Right, -30, 0, 130)]
  [TestCase(DockStyle.Top, 0, 30, 130)]
  [TestCase(DockStyle.Bottom, 0, -30, 130)]
  public void Each_edge_grows_its_target_toward_the_fill(DockStyle dock, int dx, int dy, int expected) {
    var (_, target, splitter, _, canvas) = Build(dock);

    canvas.RaiseMouseDown(1, 1);
    canvas.RaiseMouseMove(1 + dx, 1 + dy);

    Assert.Multiple(() => {
      Assert.That(dock is DockStyle.Left or DockStyle.Right ? target.Width : target.Height, Is.EqualTo(expected));
      Assert.That(splitter.SplitPosition, Is.EqualTo(expected));
    });
  }

  [Test]
  public void MinSize_keeps_the_target_from_shrinking_further() {
    var (_, target, splitter, _, canvas) = Build(DockStyle.Left);
    splitter.MinSize = 60;

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(-90, 50);

    Assert.That(target.Width, Is.EqualTo(60));
  }

  [Test]
  public void MinExtra_keeps_room_for_the_rest_of_the_parent() {
    var (_, target, splitter, _, canvas) = Build(DockStyle.Left);
    splitter.MinExtra = 50;

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(400, 50);

    Assert.That(target.Width, Is.EqualTo(400 - 3 - 50));
  }

  [Test]
  public void SplitPosition_sets_the_target_size_within_the_limits_and_raises_SplitterMoved() {
    var (_, target, splitter, _, _) = Build(DockStyle.Left);
    var moved = 0;
    splitter.SplitterMoved += (_, _) => ++moved;

    splitter.SplitPosition = 180;
    Assert.Multiple(() => {
      Assert.That(target.Width, Is.EqualTo(180));
      Assert.That(moved, Is.EqualTo(1));
    });

    splitter.SplitPosition = 5;
    Assert.That(target.Width, Is.EqualTo(25), "MinSize");
  }

  [Test]
  public void SplitterMoving_reports_each_step_and_SplitterMoved_the_release() {
    var (_, _, splitter, _, canvas) = Build(DockStyle.Left);
    var moving = new List<int>();
    SplitterEventArgs? moved = null;
    splitter.SplitterMoving += (_, e) => moving.Add(e.SplitX);
    splitter.SplitterMoved += (_, e) => moved = e;

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(21, 50);
    canvas.RaiseMouseMove(11, 50);
    Assert.That(moved, Is.Null, "nothing is committed before the release");

    canvas.RaiseMouseUp(1, 50);

    Assert.Multiple(() => {
      Assert.That(moving, Is.EqualTo(new[] { 120, 130 }));
      Assert.That((moved!.SplitX, moved.SplitY), Is.EqualTo((130, 0)));
      Assert.That((moved.X, moved.Y), Is.EqualTo((1, 50)));
    });
  }

  [Test]
  public void A_SplitterMoving_handler_can_move_the_bar_elsewhere() {
    var (_, target, splitter, _, canvas) = Build(DockStyle.Left);
    splitter.SplitterMoving += (_, e) => e.SplitX = 160;

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(21, 50);

    Assert.That(target.Width, Is.EqualTo(160));
  }

  [Test]
  public void Escape_during_a_drag_restores_the_size_and_commits_nothing() {
    var (_, target, splitter, _, canvas) = Build(DockStyle.Left);
    var moved = 0;
    splitter.SplitterMoved += (_, _) => ++moved;

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(41, 50);
    canvas.RaiseKeyDown(Keys.Escape);
    canvas.RaiseMouseUp(1, 50);

    Assert.Multiple(() => {
      Assert.That(target.Width, Is.EqualTo(100));
      Assert.That(moved, Is.Zero);
    });
  }

  [TestCase(DockStyle.Left, Keys.Right, 108)]
  [TestCase(DockStyle.Left, Keys.Left, 92)]
  [TestCase(DockStyle.Right, Keys.Left, 108)]
  [TestCase(DockStyle.Top, Keys.Down, 108)]
  [TestCase(DockStyle.Bottom, Keys.Up, 108)]
  public void Arrow_keys_resize_the_target_and_commit(DockStyle dock, Keys key, int expected) {
    var (_, _, splitter, _, canvas) = Build(dock);
    var moved = 0;
    splitter.SplitterMoved += (_, _) => ++moved;

    canvas.RaiseKeyDown(key);

    Assert.Multiple(() => {
      Assert.That(splitter.SplitPosition, Is.EqualTo(expected));
      Assert.That(moved, Is.EqualTo(1));
    });
  }

  [Test]
  public void Arrow_keys_across_the_split_axis_do_nothing() {
    var (_, target, _, _, canvas) = Build(DockStyle.Left);

    canvas.RaiseKeyDown(Keys.Down);

    Assert.That(target.Width, Is.EqualTo(100));
  }

  [TestCase(DockStyle.Left, "SizeWE")]
  [TestCase(DockStyle.Top, "SizeNS")]
  public void The_bar_shows_the_sizing_cursor_until_the_pointer_leaves(DockStyle dock, string cursor) {
    var (_, _, _, _, canvas) = Build(dock);
    var expected = cursor == "SizeWE" ? Cursors.SizeWE : Cursors.SizeNS;

    canvas.RaiseMouseMove(1, 1);
    Assert.That(canvas.Cursor, Is.SameAs(expected));

    canvas.RaiseMouseLeave();
    Assert.That(canvas.Cursor, Is.Not.SameAs(expected));
  }

  [Test]
  public void Docking_to_another_edge_keeps_the_thickness() {
    var form = new Form { Bounds = new(0, 0, 400, 200) };
    var splitter = new Splitter();
    form.Controls.Add(splitter);
    Application.Run(form, new HeadlessBackend());
    Assert.That(splitter.Bounds, Is.EqualTo(new Rectangle(0, 0, 3, 200)));

    splitter.Dock = DockStyle.Top;

    Assert.That(splitter.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, 3)));
  }

  [Test]
  public void Without_a_docked_neighbour_a_drag_does_nothing() {
    var form = new Form { Bounds = new(0, 0, 400, 200) };
    var splitter = new Splitter();
    form.Controls.Add(splitter);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, splitter.Peer));

    canvas.RaiseMouseDown(1, 50);
    canvas.RaiseMouseMove(41, 50);

    Assert.Multiple(() => {
      Assert.That(splitter.SplitPosition, Is.EqualTo(-1));
      Assert.That(splitter.Left, Is.Zero);
    });
  }

  [Test]
  public void BorderStyle_paints_a_frame() {
    var (_, _, splitter, _, canvas) = Build(DockStyle.Left);
    splitter.BorderStyle = BorderStyle.FixedSingle;

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("rect ", StringComparison.Ordinal) && o.EndsWith(" 0,0,2,199", StringComparison.Ordinal)), Is.True);
  }
}
