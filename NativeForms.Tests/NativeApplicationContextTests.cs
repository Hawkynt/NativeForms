using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #733 on real message loops: <see cref="Application.Run()"/> without a form runs until
/// <see cref="Application.ExitThread"/>, and an <see cref="ApplicationContext"/> that moves its
/// <see cref="ApplicationContext.MainForm"/> keeps the loop running until its last form closes. Runs on Win32
/// under Windows and on GTK where a display is available; otherwise the tests report themselves ignored.
/// A guard timer ends a loop that would not end, so a regression fails instead of hanging.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class NativeApplicationContextTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(20);

  private static void OnNativeLoop(Action<IPlatformBackend> exercise) {
    Func<IPlatformBackend>? create = null;
    if (OperatingSystem.IsWindows())
      create = static () => new Win32Backend();
    else if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      create = static () => new GtkBackend();
    if (create is null)
      Assert.Ignore("Needs Win32 or a GTK display.");

    Exception? failure = null;
    void Run() {
      try {
        exercise(create!());
      } catch (Exception exception) {
        failure = exception;
      }
    }

    if (OperatingSystem.IsWindows()) {
      var thread = new Thread(Run) { IsBackground = true };
      thread.SetApartmentState(ApartmentState.STA);
      thread.Start();
      if (!thread.Join(_Limit))
        Assert.Fail($"the loop did not end within {_Limit.TotalSeconds} s");
    } else
      Run();

    if (failure is not null)
      Assert.Fail(failure.ToString());
  }

  // Ends a loop that should have ended by itself, and says so.
  private static Timer Guard(List<string> events) {
    var guard = new Timer { Interval = (int)_Limit.TotalMilliseconds / 2 };
    guard.Tick += (_, _) => {
      guard.Stop();
      events.Add("guard ended the loop");
      Application.Exit();
      Application.ExitThread();
    };
    guard.Start();
    return guard;
  }

  [Test]
  public void Given_Run_without_a_form_When_a_timer_calls_ExitThread_Then_the_loop_ends_and_ThreadExit_follows() {
    var events = new List<string>();
    OnNativeLoop(backend => {
      using var guard = Guard(events);
      using var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        timer.Stop();
        events.Add("tick");
        Application.ExitThread();
      };
      timer.Start();
      EventHandler threadExit = (_, _) => events.Add("thread exit");
      Application.ThreadExit += threadExit;
      try {
        Application.Run(backend);
      } finally {
        Application.ThreadExit -= threadExit;
      }
    });

    Assert.That(events, Is.EqualTo((string[])["tick", "thread exit"]));
  }

  // Only the context's own forms count, so forms other fixtures left open cannot keep the loop alive.
  private sealed class LastFormContext(Form main, params Form[] others) : ApplicationContext(main) {
    protected override void OnMainFormClosed(object? sender, EventArgs e) {
      foreach (Form form in Application.OpenForms)
        if (!ReferenceEquals(form, sender) && Array.IndexOf(others, form) >= 0) {
          this.MainForm = form;
          return;
        }
      base.OnMainFormClosed(sender, e);
    }
  }

  [Test]
  public void Given_a_context_that_moves_MainForm_When_its_forms_close_one_by_one_Then_the_loop_ends_with_the_last() {
    var events = new List<string>();
    OnNativeLoop(backend => {
      using var guard = Guard(events);
      var main = new Form { Text = "context main", Width = 240, Height = 120 };
      var other = new Form { Text = "context other", Width = 240, Height = 120 };
      main.FormClosed += (_, _) => events.Add("main closed");
      other.FormClosed += (_, _) => events.Add("other closed");
      var step = 0;
      using var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        switch (step++) {
          case 0:
            other.Show();
            break;
          case 1:
            main.Close();
            break;
          case 2:
            events.Add("loop still running");
            timer.Stop();
            other.Close();
            break;
        }
      };
      main.Load += (_, _) => timer.Start();
      using var context = new LastFormContext(main, other);
      context.ThreadExit += (_, _) => events.Add("context thread exit");

      Application.Run(context, backend);
    });

    Assert.That(events, Is.EqualTo((string[])["main closed", "loop still running", "other closed", "context thread exit"]));
  }
}
