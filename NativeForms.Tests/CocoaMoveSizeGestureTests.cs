using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// How the macOS backend recognises a user's move or resize of a top-level window from its delegate's
/// <c>windowWillMove:</c> and live-resize notices, the left mouse-up and a poll of the button (#162), the
/// seam behind <c>Form.ResizeBegin</c>/<c>ResizeEnd</c> there. Pure state, so it runs on every runner.
/// </summary>
[TestFixture]
internal sealed class CocoaMoveSizeGestureTests {
  private static CocoaMoveSizeGesture Moving() {
    var gesture = new CocoaMoveSizeGesture();
    gesture.OnWillMove(buttonHeld: true);
    return gesture;
  }

  private static CocoaMoveSizeGesture Resizing() {
    var gesture = new CocoaMoveSizeGesture();
    gesture.OnWillStartLiveResize(buttonHeld: true);
    return gesture;
  }

  [Test]
  public void Given_no_gesture_when_the_window_will_move_with_the_button_held_then_a_move_starts() {
    var gesture = new CocoaMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnWillMove(buttonHeld: true), Is.True);
      Assert.That(gesture.IsActive, Is.True);
      Assert.That(gesture.IsResize, Is.False);
    });
  }

  [Test]
  public void Given_no_gesture_when_the_window_will_move_with_the_button_up_then_nothing_starts() {
    var gesture = new CocoaMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnWillMove(buttonHeld: false), Is.False);
      Assert.That(gesture.IsActive, Is.False);
    });
  }

  [Test]
  public void Given_no_gesture_when_a_live_resize_starts_with_the_button_held_then_a_resize_starts() {
    var gesture = new CocoaMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnWillStartLiveResize(buttonHeld: true), Is.True);
      Assert.That(gesture.IsResize, Is.True);
    });
  }

  [Test]
  public void Given_no_gesture_when_a_live_resize_starts_with_the_button_up_as_for_a_zoom_then_nothing_starts() {
    var gesture = new CocoaMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnWillStartLiveResize(buttonHeld: false), Is.False);
      Assert.That(gesture.OnDidEndLiveResize(), Is.False, "the end of a resize that never started is not reported");
    });
  }

  [Test]
  public void Given_a_move_when_will_move_or_a_live_resize_arrives_again_then_it_starts_only_once() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.OnWillMove(buttonHeld: true), Is.False);
      Assert.That(gesture.OnWillStartLiveResize(buttonHeld: true), Is.False);
      Assert.That(gesture.IsResize, Is.False);
    });
  }

  [Test]
  public void Given_a_move_when_the_left_mouse_up_arrives_then_it_ends_exactly_once() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.OnLeftMouseUp(), Is.True);
      Assert.That(gesture.IsActive, Is.False);
      Assert.That(gesture.OnLeftMouseUp(), Is.False);
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.False);
    });
  }

  [Test]
  public void Given_a_move_when_a_poll_finds_the_button_held_then_it_runs_on() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.OnPoll(buttonHeld: true), Is.False);
      Assert.That(gesture.IsActive, Is.True);
    });
  }

  [Test]
  public void Given_a_move_whose_release_never_arrives_as_an_event_when_a_poll_finds_the_button_up_then_it_ends() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.True);
      Assert.That(gesture.OnLeftMouseUp(), Is.False, "the late mouse-up does not end it a second time");
    });
  }

  [Test]
  public void Given_a_move_when_a_live_resize_ends_then_the_move_runs_on() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.OnDidEndLiveResize(), Is.False);
      Assert.That(gesture.IsActive, Is.True);
    });
  }

  [Test]
  public void Given_a_resize_when_the_live_resize_ends_then_it_ends_exactly_once() {
    var gesture = Resizing();

    Assert.Multiple(() => {
      Assert.That(gesture.OnDidEndLiveResize(), Is.True);
      Assert.That(gesture.OnDidEndLiveResize(), Is.False);
      Assert.That(gesture.IsActive, Is.False);
    });
  }

  [Test]
  public void Given_a_resize_whose_end_never_arrives_when_the_button_is_released_then_it_ends_and_the_late_end_is_ignored() {
    var gesture = Resizing();

    Assert.Multiple(() => {
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.True);
      Assert.That(gesture.OnDidEndLiveResize(), Is.False);
    });
  }

  [Test]
  public void Given_nothing_running_when_a_release_or_poll_arrives_then_nothing_ends() {
    var gesture = new CocoaMoveSizeGesture();

    Assert.Multiple(() => {
      Assert.That(gesture.OnLeftMouseUp(), Is.False);
      Assert.That(gesture.OnPoll(buttonHeld: false), Is.False);
      Assert.That(gesture.OnDidEndLiveResize(), Is.False);
    });
  }

  [Test]
  public void Given_an_ended_move_when_the_window_will_move_again_then_a_new_gesture_starts() {
    var gesture = Moving();
    gesture.OnLeftMouseUp();

    Assert.That(gesture.OnWillMove(buttonHeld: true), Is.True);
  }

  [Test]
  public void Given_a_running_gesture_when_the_window_goes_away_then_it_is_dropped_without_an_end() {
    var gesture = Moving();

    Assert.Multiple(() => {
      Assert.That(gesture.Abandon(), Is.True);
      Assert.That(gesture.IsActive, Is.False);
      Assert.That(gesture.OnLeftMouseUp(), Is.False);
      Assert.That(gesture.Abandon(), Is.False);
    });
  }
}
