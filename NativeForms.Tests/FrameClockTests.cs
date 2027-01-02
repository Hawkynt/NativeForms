using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="FrameClock"/>: a public per-frame tick for animating control state, backed by one shared
/// timer that exists only while something animates.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class FrameClockTests {
  private TimeSpan _now;
  private Func<TimeSpan> _previousNow = null!;
  private readonly List<EventHandler<FrameEventArgs>> _subscribed = [];

  [SetUp]
  public void FakeTime() {
    _now = TimeSpan.FromSeconds(100);
    _previousNow = FrameClock.Now;
    FrameClock.Now = () => _now;
  }

  [TearDown]
  public void Restore() {
    foreach (var handler in _subscribed)
      FrameClock.Frame -= handler;

    _subscribed.Clear();
    FrameClock.Now = _previousNow;
  }

  private void Subscribe(EventHandler<FrameEventArgs> handler) {
    _subscribed.Add(handler);
    FrameClock.Frame += handler;
  }

  private void Unsubscribe(EventHandler<FrameEventArgs> handler) {
    _subscribed.Remove(handler);
    FrameClock.Frame -= handler;
  }

  /// <summary>Starts a (headless, immediately returning) loop so the clock's pending timer arms on it.</summary>
  private static HeadlessBackend RunLoop() {
    var backend = new HeadlessBackend();
    Application.Run(new Form(), backend);
    return backend;
  }

  [Test]
  public void Given_a_subscriber_then_one_frame_timer_runs_at_the_frame_interval() {
    this.Subscribe(static (_, _) => { });
    var backend = RunLoop();

    var timer = backend.Timers.Single();
    Assert.Multiple(() => {
      Assert.That(FrameClock.IsRunning, Is.True);
      Assert.That(timer.IsRunning, Is.True);
      Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { FrameClock.FrameIntervalMilliseconds }));
    });
  }

  [Test]
  public void Each_tick_delivers_one_frame_with_the_time_since_the_last_one_and_since_the_start() {
    var frames = new List<(TimeSpan Elapsed, TimeSpan Total)>();
    this.Subscribe((_, e) => frames.Add((e.Elapsed, e.Total)));
    var timer = RunLoop().Timers.Single();

    _now += TimeSpan.FromMilliseconds(16);
    timer.FireTick();
    _now += TimeSpan.FromMilliseconds(20);
    timer.FireTick();

    Assert.That(frames, Is.EqualTo(new[] {
      (TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16)),
      (TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(36)),
    }));
  }

  [Test]
  public void Two_subscribers_share_one_timer_and_both_get_every_frame() {
    var a = 0;
    var b = 0;
    this.Subscribe((_, _) => ++a);
    this.Subscribe((_, _) => ++b);
    var backend = RunLoop();

    backend.Timers.Single().FireTick();

    Assert.That((a, b), Is.EqualTo((1, 1)));
  }

  [Test]
  public void When_the_last_subscriber_leaves_the_timer_is_stopped_and_disposed() {
    EventHandler<FrameEventArgs> first = static (_, _) => { };
    EventHandler<FrameEventArgs> second = static (_, _) => { };
    this.Subscribe(first);
    this.Subscribe(second);
    var timer = RunLoop().Timers.Single();

    this.Unsubscribe(first);
    var runningWithOneLeft = timer.IsRunning;
    this.Unsubscribe(second);

    Assert.Multiple(() => {
      Assert.That(runningWithOneLeft, Is.True, "one subscriber still animates");
      Assert.That(timer.IsRunning, Is.False);
      Assert.That(timer.Disposed, Is.True, "no idle timer is kept");
      Assert.That(FrameClock.IsRunning, Is.False);
    });
  }

  [Test]
  public void A_subscriber_that_settles_can_leave_from_inside_its_frame() {
    var frames = 0;
    EventHandler<FrameEventArgs>? handler = null;
    handler = (_, _) => {
      ++frames;
      this.Unsubscribe(handler!);
    };
    this.Subscribe(handler);
    var timer = RunLoop().Timers.Single();

    timer.FireTick();

    Assert.Multiple(() => {
      Assert.That(frames, Is.EqualTo(1));
      Assert.That(timer.Disposed, Is.True);
      Assert.That(FrameClock.IsRunning, Is.False);
    });
  }

  [Test]
  public void A_new_subscription_after_a_stop_starts_a_fresh_clock() {
    EventHandler<FrameEventArgs> warmUp = static (_, _) => { };
    this.Subscribe(warmUp);
    RunLoop().Timers.Single().FireTick();
    this.Unsubscribe(warmUp);

    _now += TimeSpan.FromSeconds(5);
    var total = TimeSpan.MinValue;
    this.Subscribe((_, e) => total = e.Total);
    var timer = RunLoop().Timers.Single();
    _now += TimeSpan.FromMilliseconds(16);
    timer.FireTick();

    Assert.That(total, Is.EqualTo(TimeSpan.FromMilliseconds(16)), "the idle gap is not counted");
  }

  [Test]
  public void Removing_a_handler_that_was_never_added_or_adding_null_starts_nothing() {
    FrameClock.Frame -= static (_, _) => { };
    FrameClock.Frame += null;
    var backend = RunLoop();

    Assert.Multiple(() => {
      Assert.That(FrameClock.IsRunning, Is.False);
      Assert.That(backend.Timers, Is.Empty);
    });
  }

  [Test]
  public void A_warm_frame_allocates_nothing() {
    var frames = 0;
    this.Subscribe((_, _) => ++frames);
    var timer = RunLoop().Timers.Single();
    timer.FireTick();

    var ticks = 1;
    var allocated = AllocationMeter.Measure(() => {
      timer.FireTick();
      timer.FireTick();
      ticks += 2; // a step a collection paused runs again
    }, 1, warmups: 0);

    Assert.Multiple(() => {
      Assert.That(frames, Is.EqualTo(ticks));
      Assert.That(allocated, Is.Zero);
    });
  }
}
