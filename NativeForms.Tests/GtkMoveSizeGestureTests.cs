using System.Drawing;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// How the GTK backend infers a user's move or resize of a top-level window from <c>configure-event</c>s
/// and the pointer button (#162), the seam behind <c>Form.ResizeBegin</c>/<c>ResizeEnd</c> there. Pure
/// state, so it runs on every runner.
/// </summary>
[TestFixture]
internal sealed class GtkMoveSizeGestureTests {
  private static readonly Rectangle _Start = new(100, 100, 300, 200);
  private const long _Late = 10_000;

  /// <summary>A tracker that already knows where the window is, as after its first configure-event.</summary>
  private static GtkMoveSizeGesture Placed() {
    var gesture = new GtkMoveSizeGesture();
    gesture.OnConfigure(_Start, buttonHeld: false, now: 0);
    return gesture;
  }

  [Test]
  public void Given_a_placed_window_when_it_moves_with_the_button_held_then_a_gesture_starts() {
    var gesture = Placed();

    var started = gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);

    Assert.Multiple(() => {
      Assert.That(started, Is.True);
      Assert.That(gesture.IsActive, Is.True);
    });
  }

  [Test]
  public void Given_a_placed_window_when_it_is_resized_with_the_button_held_then_a_gesture_starts() {
    var gesture = Placed();

    Assert.That(gesture.OnConfigure(_Start with { Width = 360 }, buttonHeld: true, now: _Late), Is.True);
  }

  [Test]
  public void Given_a_placed_window_when_it_moves_with_the_button_up_then_no_gesture_starts() {
    var gesture = Placed();

    Assert.Multiple(() => {
      Assert.That(gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: false, now: _Late), Is.False);
      Assert.That(gesture.IsActive, Is.False);
    });
  }

  [Test]
  public void Given_a_placed_window_when_an_unchanged_configure_arrives_with_the_button_held_then_no_gesture_starts() {
    var gesture = Placed();

    Assert.That(gesture.OnConfigure(_Start, buttonHeld: true, now: _Late), Is.False);
  }

  [Test]
  public void Given_a_new_window_when_its_first_configure_arrives_with_the_button_held_then_it_only_records_the_place() {
    var gesture = new GtkMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnConfigure(_Start, buttonHeld: true, now: _Late), Is.False);
      Assert.That(gesture.OnConfigure(_Start with { Y = 140 }, buttonHeld: true, now: _Late), Is.True);
    });
  }

  [Test]
  public void Given_a_running_gesture_when_more_moves_arrive_then_it_starts_only_once() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);

    Assert.Multiple(() => {
      Assert.That(gesture.OnConfigure(_Start with { X = 160 }, buttonHeld: true, now: _Late + 30), Is.False);
      Assert.That(gesture.OnConfigure(_Start with { X = 190 }, buttonHeld: true, now: _Late + 60), Is.False);
      Assert.That(gesture.IsActive, Is.True);
    });
  }

  [Test]
  public void Given_a_running_gesture_when_a_poll_finds_the_button_still_held_then_it_goes_on() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);

    Assert.Multiple(() => {
      Assert.That(gesture.OnPoll(buttonHeld: true), Is.False);
      Assert.That(gesture.IsActive, Is.True);
    });
  }

  [Test]
  public void Given_a_running_gesture_when_a_poll_finds_the_button_released_then_it_ends_once() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);

    Assert.Multiple(() => {
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.True);
      Assert.That(gesture.IsActive, Is.False);
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.False);
    });
  }

  [Test]
  public void Given_no_gesture_when_a_poll_finds_the_button_released_then_nothing_ends() {
    var gesture = Placed();

    Assert.That(gesture.OnPoll(buttonHeld: false), Is.False);
  }

  [Test]
  public void Given_an_ended_gesture_when_the_user_drags_again_then_a_new_gesture_starts() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);
    gesture.OnPoll(buttonHeld: false);

    Assert.That(gesture.OnConfigure(_Start with { X = 200 }, buttonHeld: true, now: _Late + 1000), Is.True);
  }

  [TestCase(0, false)]
  [TestCase(GtkMoveSizeGesture.ProgrammaticGraceMs - 1, false)]
  [TestCase(GtkMoveSizeGesture.ProgrammaticGraceMs, true)]
  [TestCase(GtkMoveSizeGesture.ProgrammaticGraceMs + 500, true)]
  public void Given_a_programmatic_move_when_a_change_arrives_with_the_button_held_then_only_a_change_after_the_grace_starts_a_gesture(
      long elapsed, bool expected) {
    var gesture = Placed();
    gesture.RequestedBounds(now: _Late);

    Assert.That(gesture.OnConfigure(_Start with { X = 400 }, buttonHeld: true, now: _Late + elapsed), Is.EqualTo(expected));
  }

  [Test]
  public void Given_a_programmatic_move_answered_in_steps_when_they_arrive_with_the_button_held_then_none_starts_a_gesture() {
    var gesture = Placed();
    gesture.RequestedBounds(now: _Late);

    Assert.Multiple(() => {
      Assert.That(gesture.OnConfigure(_Start with { Width = 500 }, buttonHeld: true, now: _Late + 5), Is.False);
      Assert.That(gesture.OnConfigure(new Rectangle(40, 60, 500, 200), buttonHeld: true, now: _Late + 20), Is.False);
      Assert.That(gesture.IsActive, Is.False);
    });
  }

  [Test]
  public void Given_a_programmatic_move_during_a_gesture_when_the_button_is_released_then_the_gesture_still_ends() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);
    gesture.RequestedBounds(now: _Late + 10);

    Assert.That(gesture.OnPoll(buttonHeld: false), Is.True);
  }

  [Test]
  public void Given_a_running_gesture_when_the_window_goes_away_then_it_is_dropped_without_an_end() {
    var gesture = Placed();
    gesture.OnConfigure(_Start with { X = 130 }, buttonHeld: true, now: _Late);

    Assert.Multiple(() => {
      Assert.That(gesture.Abandon(), Is.True);
      Assert.That(gesture.IsActive, Is.False);
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.False);
      Assert.That(gesture.Abandon(), Is.False);
    });
  }
}
