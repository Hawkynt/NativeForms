using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #59: <see cref="Control.Move"/>/<see cref="Control.LocationChanged"/> on every control and
/// <see cref="Form.ResizeBegin"/>/<see cref="Form.ResizeEnd"/> around a user's move or resize of a window —
/// what an application needs to follow a window the user drags.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class MoveEventTests {
  private static List<string> Record(Control control) {
    var log = new List<string>();
    control.Move += (_, _) => log.Add("Move");
    control.LocationChanged += (_, _) => log.Add("LocationChanged");
    control.Resize += (_, _) => log.Add("Resize");
    return log;
  }

  [Test]
  public void Given_a_control_when_its_location_changes_then_Move_and_LocationChanged_are_raised_once_in_that_order() {
    var control = new Panel { Bounds = new(0, 0, 50, 50) };
    var log = Record(control);

    control.Location = new(10, 20);

    Assert.That(log, Is.EqualTo(new[] { "Move", "LocationChanged" }));
  }

  [Test]
  public void A_size_only_change_raises_no_move() {
    var control = new Panel { Bounds = new(5, 5, 50, 50) };
    var log = Record(control);

    control.Size = new(60, 70);

    Assert.That(log, Is.EqualTo(new[] { "Resize" }));
  }

  [Test]
  public void Assigning_the_same_bounds_raises_nothing() {
    var control = new Panel { Bounds = new(5, 5, 50, 50) };
    var log = Record(control);

    control.Bounds = new(5, 5, 50, 50);
    control.Left = 5;

    Assert.That(log, Is.Empty);
  }

  [Test]
  public void Moving_and_resizing_at_once_raises_the_location_events_before_the_size_events() {
    var control = new Panel { Bounds = new(0, 0, 50, 50) };
    var log = Record(control);

    control.Bounds = new(1, 1, 51, 51);

    Assert.That(log, Is.EqualTo(new[] { "Move", "LocationChanged", "Resize" }));
  }

  [TestCase(-1, 0)]
  [TestCase(0, -1)]
  [TestCase(int.MaxValue, int.MinValue)]
  public void Any_coordinate_change_counts_as_a_move(int x, int y) {
    var control = new Panel { Bounds = new(0, 0, 50, 50) };
    var moves = 0;
    control.LocationChanged += (_, _) => ++moves;

    control.Location = new(x, y);

    Assert.That(moves, Is.EqualTo(1));
  }

  [Test]
  public void An_unsubscribed_handler_is_not_called() {
    var control = new Panel();
    var moves = 0;
    EventHandler handler = (_, _) => ++moves;
    control.Move += handler;
    control.LocationChanged += handler;
    control.Move -= handler;
    control.LocationChanged -= handler;

    control.Location = new(3, 4);

    Assert.That(moves, Is.Zero);
  }

  [Test]
  public void A_derived_control_sees_OnMove_and_OnLocationChanged() {
    var control = new MoveProbe();

    control.Location = new(7, 7);

    Assert.That(control.Calls, Is.EqualTo(new[] { "OnMove", "OnLocationChanged" }));
  }

  private sealed class MoveProbe : Panel {
    public List<string> Calls { get; } = [];

    protected override void OnLocationChanged(EventArgs e) {
      base.OnLocationChanged(e);
      this.Calls.Add("OnLocationChanged");
    }

    protected override void OnMove(EventArgs e) {
      base.OnMove(e);
      this.Calls.Add("OnMove");
    }
  }

  // --- Forms: native moves and the move/size loop ---------------------------------------------------

  private static (Form Form, HeadlessWindowPeer Peer) ShownForm() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(100, 100, 300, 200) };
    Application.Run(form, backend);
    return (form, (HeadlessWindowPeer)form.WindowPeer!);
  }

  [Test]
  public void Given_a_shown_form_when_the_user_drags_it_then_LocationChanged_reports_the_new_place() {
    var (form, peer) = ShownForm();
    var seen = new List<Point>();
    form.LocationChanged += (_, _) => seen.Add(form.Location);

    peer.FireBoundsChanged(new(150, 120, 300, 200));
    peer.FireBoundsChanged(new(150, 120, 340, 200)); // a resize from the right edge: no move

    Assert.That(seen, Is.EqualTo(new[] { new Point(150, 120) }));
  }

  [Test]
  public void Given_a_shown_form_when_the_user_starts_and_ends_a_move_then_ResizeBegin_and_ResizeEnd_bracket_it() {
    var (form, peer) = ShownForm();
    var log = new List<string>();
    form.ResizeBegin += (_, _) => log.Add("ResizeBegin");
    form.LocationChanged += (_, _) => log.Add("LocationChanged");
    form.ResizeEnd += (_, _) => log.Add("ResizeEnd");

    peer.FireMoveSizeStarted();
    peer.FireBoundsChanged(new(110, 100, 300, 200));
    peer.FireMoveSizeEnded();

    Assert.That(log, Is.EqualTo(new[] { "ResizeBegin", "LocationChanged", "ResizeEnd" }));
    Assert.That(form.IsInMoveSizeLoop, Is.False);
  }

  [Test]
  public void While_the_user_drags_the_form_reports_it_is_in_the_move_size_loop() {
    var (form, peer) = ShownForm();
    var during = false;
    form.LocationChanged += (_, _) => during = form.IsInMoveSizeLoop;

    peer.FireMoveSizeStarted();
    peer.FireBoundsChanged(new(110, 100, 300, 200));

    Assert.That(during, Is.True);
    Assert.That(form.IsInMoveSizeLoop, Is.True);
  }

  [Test]
  public void An_unmatched_end_of_the_loop_raises_nothing() {
    var (form, peer) = ShownForm();
    var ends = 0;
    form.ResizeEnd += (_, _) => ++ends;

    peer.FireMoveSizeEnded();

    Assert.That(ends, Is.Zero);
  }

  [Test]
  public void A_programmatic_move_raises_LocationChanged_but_no_loop_events() {
    var (form, _) = ShownForm();
    var log = new List<string>();
    form.ResizeBegin += (_, _) => log.Add("ResizeBegin");
    form.LocationChanged += (_, _) => log.Add("LocationChanged");

    form.Location = new(0, 0);

    Assert.That(log, Is.EqualTo(new[] { "LocationChanged" }));
  }
}
