using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #609 on real message loops: an exception thrown by a Load handler, by a timer's Tick and by a posted
/// action reaches <see cref="Application.ThreadException"/> through the backend's own callbacks (a
/// window or timer procedure on Win32, a signal or source handler on GTK), and the loop goes on. Without
/// a subscriber the <see cref="ThreadExceptionDialog"/> runs its nested modal loop from inside the
/// timer callback, and Continue lets the application carry on. Runs on Win32 under Windows and on GTK
/// under Linux with a display; elsewhere it reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class NativeThreadExceptionTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(30);

  private sealed class Observations {
    public readonly List<string> Received = [];
    public int Ticks;
    public bool Closed;
    public ThreadExceptionDialog? Dialog;
    public DialogResult DialogResult;
    public Exception? Failure;
  }

  [TearDown]
  public void ResetApplicationState() => Application.ResetThreadExceptionStateForTest();

  [Test]
  public void Given_a_subscriber_Then_Load_Tick_and_posted_exceptions_reach_it_and_the_loop_goes_on() {
    var observed = RunOnNativeLoop(subscribe: true);

    Assert.Multiple(() => {
      Assert.That(observed.Failure, Is.Null, observed.Failure?.ToString());
      Assert.That(observed.Received, Is.EqualTo(new[] { "load", "tick", "posted" }));
      Assert.That(observed.Ticks, Is.EqualTo(3), "the timer kept ticking after its handler threw");
      Assert.That(observed.Closed, Is.True, "the form closed normally and Run returned");
    });
  }

  [Test]
  public void Given_no_subscriber_Then_the_dialog_runs_modally_from_the_callback_and_Continue_goes_on() {
    var observed = RunOnNativeLoop(subscribe: false);

    Assert.Multiple(() => {
      Assert.That(observed.Failure, Is.Null, observed.Failure?.ToString());
      Assert.That(observed.Dialog, Is.Not.Null, "the exception dialog appeared");
      Assert.That(observed.DialogResult, Is.EqualTo(DialogResult.Cancel), "Continue answered");
      Assert.That(observed.Ticks, Is.EqualTo(3), "the timer kept ticking after the dialog");
      Assert.That(observed.Closed, Is.True);
    });
  }

  [Test]
  public void Given_ThrowException_Then_a_Tick_exception_ends_the_native_loop_and_leaves_Run_with_its_stack() {
    var observed = RunOnNativeLoop(subscribe: false, (backend, observed) => {
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
      var form = new Form { Text = "thread exception", ClientSize = new(320, 120) };
      var thrower = new Timer { Interval = 100 };
      thrower.Tick += (_, _) => {
        ++observed.Ticks;
        ThrowFromTick();
      };
      var watchdog = new Timer { Interval = 20_000 };
      watchdog.Tick += (_, _) => {
        watchdog.Stop();
        observed.Failure ??= new TimeoutException("the loop did not end");
        Application.Exit();
      };
      thrower.Start();
      watchdog.Start();
      try {
        Application.Run(form, backend);
      } catch (InvalidOperationException exception) when (exception.Message == "tick") {
        observed.Received.Add(exception.StackTrace ?? "");
      } finally {
        thrower.Stop();
        watchdog.Stop();
      }
    });

    Assert.Multiple(() => {
      Assert.That(observed.Failure, Is.Null, observed.Failure?.ToString());
      Assert.That(observed.Ticks, Is.EqualTo(1), "the loop ended at the first exception");
      Assert.That(observed.Received, Has.Count.EqualTo(1), "Run rethrew it");
      Assert.That(observed.Received[0], Does.Contain(nameof(ThrowFromTick)), "with the stack it was thrown with");
    });
  }

  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  private static void ThrowFromTick() => throw new InvalidOperationException("tick");

  private static Observations RunOnNativeLoop(bool subscribe, Action<IPlatformBackend, Observations>? exercise = null) {
    Func<IPlatformBackend>? create = null;
    if (OperatingSystem.IsWindows())
      create = static () => new Win32Backend();
    else if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      create = static () => new GtkBackend();

    if (create is null)
      Assert.Ignore("Needs Win32 or a GTK display.");

    var observed = new Observations();
    void Run() {
      try {
        if (exercise is not null)
          exercise(create!(), observed);
        else
          Exercise(create!(), subscribe, observed);
      } catch (Exception exception) {
        observed.Failure = exception;
      }
    }

    if (OperatingSystem.IsWindows()) {
      // A fresh STA thread with a bounded wait, so a loop that never ends fails instead of hanging.
      var thread = new Thread(Run) { IsBackground = true };
      thread.SetApartmentState(ApartmentState.STA);
      thread.Start();
      if (!thread.Join(_Limit))
        Assert.Fail($"the loop did not end within {_Limit.TotalSeconds} s");
    } else
      Run();

    return observed;
  }

  private static void Exercise(IPlatformBackend backend, bool subscribe, Observations observed) {
    if (subscribe)
      Application.ThreadException += (_, e) => observed.Received.Add(e.Exception.Message);
    else
      ThreadExceptionDialog.ConfiguredForTest = dialog => observed.Dialog = dialog;

    var form = new Form { Text = "thread exception", ClientSize = new(320, 120) };
    if (subscribe)
      form.Load += (_, _) => throw new InvalidOperationException("load");

    var thrower = new Timer { Interval = 150 };
    thrower.Tick += (_, _) => {
      // Win32 dispatches this timer again inside the dialog's loop; the user answers first.
      if (observed.Dialog is not null && observed.DialogResult == DialogResult.None)
        return;

      switch (++observed.Ticks) {
        case 1:
          throw new InvalidOperationException("tick");
        case 2:
          if (subscribe)
            form.BeginInvoke(static () => throw new InvalidOperationException("posted"));
          break;
        default:
          thrower.Stop();
          form.Close();
          break;
      }
    };

    // A second timer plays the user in front of the dialog: a source of its own, so it fires inside
    // the dialog's nested loop while the first timer's callback is still on the stack.
    var user = new Timer { Interval = 50 };
    user.Tick += (_, _) => {
      if (observed.Dialog is { } dialog && dialog.IsHandleCreated) {
        user.Stop();
        dialog.ContinueButton.PerformClick();
        observed.DialogResult = dialog.DialogResult;
      }
    };

    var watchdog = new Timer { Interval = 20_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      observed.Failure ??= new TimeoutException("the loop never finished the exercise");
      Application.Exit();
    };

    thrower.Start();
    if (!subscribe)
      user.Start();
    watchdog.Start();

    Application.Run(form, backend);
    watchdog.Stop();
    user.Stop();
    thrower.Stop();
    observed.Closed = observed.Ticks >= 3;
  }
}
