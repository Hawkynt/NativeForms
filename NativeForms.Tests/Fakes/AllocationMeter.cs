namespace Hawkynt.NativeForms.Tests.Fakes;

/// <summary>
/// Counts the managed bytes a repeated step allocates on the calling thread, for the zero-allocation
/// assertions.
/// </summary>
/// <remarks>
/// A step during which a garbage collection paused the thread is thrown away and run again.
/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> is not exact across such a pause: a background
/// collection's pause retires the thread's allocation context, and the counter then reports the context's
/// unused rest (anything up to the 8 KB allocation quantum) as allocated, although the step allocated
/// nothing. A step that really allocates still shows in every step no collection interrupts, and one that
/// allocates so much that every step collects runs out of retries and fails rather than pass unmeasured.
/// </remarks>
internal static class AllocationMeter {
  /// <summary>Runs <paramref name="step"/> <paramref name="warmups"/> times unmeasured (JIT, first-call caches),
  /// then returns what <paramref name="steps"/> uninterrupted runs allocated together.</summary>
  public static long Measure(Action step, int steps, int warmups = 2) {
    ArgumentNullException.ThrowIfNull(step);
    for (var i = 0; i < warmups; ++i)
      step();

    long bytes = 0;
    var interrupted = 0;
    for (var measured = 0; measured < steps;) {
      var pause = Pauses();
      var before = GC.GetAllocatedBytesForCurrentThread();
      step();
      var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
      if (Pauses() != pause) {
        if (++interrupted > steps)
          throw new InvalidOperationException($"A collection paused {interrupted} of the steps; too few ran uninterrupted to measure.");

        continue;
      }

      bytes += allocated;
      ++measured;
    }

    return bytes;
  }

  /// <summary>Changes with every collection: the time they took, or their number before .NET 7 told it.</summary>
  internal static long Pauses()
#if NET7_0_OR_GREATER
    => GC.GetTotalPauseDuration().Ticks;
#else
    => GC.CollectionCount(0);
#endif
}
