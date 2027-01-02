using System.Diagnostics;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #566: work posted to the Win32 loop must reach the thread that runs it, also when an earlier loop thread
/// ended and the runtime handed its managed id to the new one — the way a test runner's apartment threads
/// come and go. The ended thread took its dispatcher window with it.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32DispatcherTests {
  private const uint _PmRemove = 0x0001;

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool PeekMessageW(NativeMethods.MSG* msg, nint hwnd, uint min, uint max, uint remove);

  [SetUp]
  public void RequireWindows() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Drives the Win32 message queue.");
  }

  private static T OnNewThread<T>(Func<T> body) {
    T result = default!;
    var thread = new Thread(() => result = body());
    if (OperatingSystem.IsWindows())
      thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    return result;
  }

  private static unsafe bool PumpUntil(Func<bool> done, int milliseconds) {
    var clock = Stopwatch.StartNew();
    while (!done()) {
      if (clock.ElapsedMilliseconds > milliseconds)
        return false;

      NativeMethods.MSG msg;
      while (PeekMessageW(&msg, 0, 0, 0, _PmRemove)) {
        NativeMethods.TranslateMessage(in msg);
        NativeMethods.DispatchMessageW(in msg);
      }

      Thread.Sleep(5);
    }

    return true;
  }

  [Test]
  public void Given_the_loop_thread_ended_when_a_thread_with_its_reused_id_starts_a_loop_then_posted_work_runs_there() {
    var ended = OnNewThread(() => {
      Win32Dispatcher.EnsureCreated();
      return Environment.CurrentManagedThreadId;
    });

    for (var attempt = 0; attempt < 100; ++attempt) {
      // A dead thread's managed id returns to the pool once its Thread object is collected.
      GC.Collect();
      GC.WaitForPendingFinalizers();
      GC.Collect();
      var outcome = OnNewThread<bool?>(() => {
        if (Environment.CurrentManagedThreadId != ended)
          return null;

        Win32Dispatcher.EnsureCreated();
        var ran = false;
        Win32Dispatcher.Post(() => ran = true);
        return PumpUntil(() => ran, 5_000);
      });

      if (outcome is { } ran) {
        Assert.That(ran, Is.True, "the post reached the loop thread that reused the ended thread's id");
        return;
      }
    }

    Assert.Inconclusive("The runtime never reused the ended thread's managed id.");
  }

  [Test]
  public void Given_the_loop_moved_to_another_thread_then_posted_work_runs_on_the_new_one() {
    OnNewThread(() => {
      Win32Dispatcher.EnsureCreated();
      return 0;
    });

    var (ran, thread, loop) = OnNewThread(() => {
      Win32Dispatcher.EnsureCreated();
      var on = -1;
      Win32Dispatcher.Post(() => on = Environment.CurrentManagedThreadId);
      return (PumpUntil(() => on != -1, 5_000), on, Environment.CurrentManagedThreadId);
    });

    Assert.Multiple(() => {
      Assert.That(ran, Is.True);
      Assert.That(thread, Is.EqualTo(loop));
    });
  }
}
