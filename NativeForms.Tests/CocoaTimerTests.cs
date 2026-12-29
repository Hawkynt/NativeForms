using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The macOS timer behaves as <c>WM_TIMER</c> does (#1094): however long the loop was busy, one tick waits. What it
/// does not overtake is checked on a Mac by <c>CocoaRuntimeServicesTests</c>.
/// </summary>
[TestFixture]
public sealed class CocoaTimerTests {
  /// <summary>The managed half of a loop turn; the events are AppKit's.</summary>
  private static void Turn(CocoaBackend backend) {
    backend.RunPostedWork();
    backend.RunDueTicks();
  }

  /// <summary>
  /// Turns the loop until <paramref name="done"/>: a tick falls due on a pool thread, which a busy machine delays. A tick
  /// that never comes ends the wait, and the assertion fails.
  /// </summary>
  private static void TurnUntil(CocoaBackend backend, Func<bool> done)
    => SpinWait.SpinUntil(() => {
      Turn(backend);
      return done();
    }, TimeSpan.FromSeconds(20));

  [Test]
  public void Given_a_busy_loop_When_it_turns_again_Then_the_timer_ticks_once() {
    var backend = new CocoaBackend();
    using var timer = backend.CreateTimer();
    var ticks = 0;
    timer.Tick += (_, _) => ++ticks;

    timer.Start(200);
    Thread.Sleep(900);
    TurnUntil(backend, () => ticks != 0);
    var first = ticks;
    TurnUntil(backend, () => ticks != first);

    Assert.Multiple(() => {
      Assert.That(first, Is.EqualTo(1), "the ticks of the busy time are one");
      Assert.That(ticks, Is.EqualTo(2), "the next one comes all the same");
    });
  }

  [Test]
  public void Given_a_tick_handler_slower_than_its_interval_When_the_loop_turns_Then_the_turn_ends() {
    var backend = new CocoaBackend();
    using var timer = backend.CreateTimer();
    var ticks = 0;
    timer.Tick += (_, _) => {
      if (++ticks == 10)
        timer.Stop(); // a loop that never got out of the ticks would hang here
      Thread.Sleep(60);
    };

    timer.Start(5);
    TurnUntil(backend, () => ticks != 0);

    Assert.That(ticks, Is.EqualTo(1));
  }

  [Test]
  public void Given_a_waiting_tick_When_the_timer_is_stopped_Then_it_does_not_tick() {
    var backend = new CocoaBackend();
    using var timer = backend.CreateTimer();
    var ticks = 0;
    timer.Tick += (_, _) => ++ticks;

    timer.Start(20);
    Thread.Sleep(200);
    timer.Stop();
    Turn(backend);

    Assert.That(ticks, Is.Zero);
  }
}
