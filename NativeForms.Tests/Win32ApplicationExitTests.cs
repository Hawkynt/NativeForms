using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #705 on a real Win32 loop: <see cref="Application.Exit()"/> from <see cref="Form.Load"/>, with owned forms open and
/// from a worker thread ends the application with the events Windows Forms raises. Ignored off Windows.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32ApplicationExitTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(20);

  private static void OnLoop(Action body) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Needs a Win32 message loop.");

    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        body();
      } catch (Exception exception) {
        failure = exception;
      }
    }) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Assert.That(thread.Join(_Limit), Is.True, "the loop did not end");
    Assert.That(failure, Is.Null);
  }

  private static Form Recording(string name, List<string> events) {
    var form = new Form { Text = name, Width = 240, Height = 120 };
    form.FormClosing += (_, e) => events.Add($"{name} closing {e.CloseReason}");
    form.FormClosed += (_, e) => events.Add($"{name} closed {e.CloseReason}");
    return form;
  }

  [Test]
  public void Given_a_main_form_whose_Load_calls_Exit_When_it_runs_Then_Run_returns_and_the_next_loop_runs() {
    var events = new List<string>();
    OnLoop(() => {
      var first = Recording("first", events);
      first.Load += (_, _) => Application.Exit();
      Application.Run(first, new Win32Backend());

      // A quit message left behind would end this loop before Shown.
      var second = Recording("second", events);
      second.Shown += (_, _) => {
        events.Add("second shown");
        second.Close();
      };
      Application.Run(second, new Win32Backend());
    });

    Assert.That(events, Is.EqualTo((string[])[
      "first closing ApplicationExitCall", "first closed ApplicationExitCall",
      "second shown", "second closing ProgrammaticClosing", "second closed ProgrammaticClosing"]));
  }

  [Test]
  public void Given_an_owned_form_When_a_worker_thread_calls_Exit_Then_each_form_closes_in_turn_with_the_exit_reason() {
    var events = new List<string>();
    OnLoop(() => {
      var main = Recording("main", events);
      var tool = Recording("tool", events);
      main.Shown += (_, _) => {
        tool.Show(main);
        new Thread(Application.Exit) { IsBackground = true }.Start();
      };
      Application.Run(main, new Win32Backend());
    });

    Assert.That(events, Is.EqualTo((string[])[
      "main closing ApplicationExitCall", "tool closing ApplicationExitCall",
      "main closed ApplicationExitCall", "tool closed ApplicationExitCall"]));
  }
}
