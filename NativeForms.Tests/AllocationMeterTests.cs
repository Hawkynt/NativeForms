using System.Diagnostics;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="AllocationMeter"/>, which the zero-allocation assertions count with: it reports what a step
/// allocates and nothing the runtime adds while a collection pauses the thread.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class AllocationMeterTests {
  private static object? _sink;

  [Test]
  public void Given_a_step_that_allocates_then_every_measured_step_is_counted() {
    var bytes = AllocationMeter.Measure(static () => _sink = new byte[1000], steps: 10);

    Assert.That(bytes, Is.GreaterThanOrEqualTo(10 * 1000));
  }

  [Test]
  public void Given_a_step_that_allocates_nothing_then_it_measures_zero() {
    var bytes = AllocationMeter.Measure(static () => _sink = null, steps: 100);

    Assert.That(bytes, Is.Zero);
  }

  [Test]
  public void Given_a_background_collection_pauses_a_step_that_allocates_nothing_then_the_step_counts_nothing() {
    // Given a background collection under way while the thread holds an allocation context with room
    // left: its pause retires that context, and the thread's counter takes the unused rest as allocated.
    var calls = 0;
    void Step() {
      if (calls++ == 2)
        WaitForTheNextPause();
    }

    Action step = Step;
    GC.Collect(2, GCCollectionMode.Forced, blocking: false);
    _sink = new byte[100];

    // When the first measured step (after two warm-ups) sits through that pause without allocating.
    var bytes = AllocationMeter.Measure(step, steps: 10, warmups: 2);

    // Then nothing is counted.
    Assert.That(bytes, Is.Zero);
  }

  /// <summary>Spins, allocating nothing, until a collection pauses the thread or two seconds pass.</summary>
  private static void WaitForTheNextPause() {
    var pause = GC.GetTotalPauseDuration();
    var start = Stopwatch.GetTimestamp();
    while (GC.GetTotalPauseDuration() == pause && Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2))
      Thread.SpinWait(64);
  }
}
