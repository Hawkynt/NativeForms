using Hawkynt.NativeForms.Backends.Windows;
using Win32 = Hawkynt.NativeForms.Backends.Windows.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1009 on a real Win32 loop: a window handed <c>WM_QUERYENDSESSION</c>, <c>WM_ENDSESSION</c>, a bare
/// <c>WM_CLOSE</c> or <c>SC_CLOSE</c> reports the reason Windows Forms does. The messages are sent to the test's own
/// window; the session itself is never asked to end. Ignored off Windows.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32SessionEndTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(20);

  /// <summary>Runs a main and a second form on a Win32 loop and hands them to <paramref name="act"/> once both are open.</summary>
  private static List<string> Record(bool cancel, Action<Form, Form, List<string>> act) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Needs a Win32 message loop.");

    var events = new List<string>();
    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        var refuse = cancel;
        var main = new Form { Text = "main", Width = 240, Height = 120 };
        var tool = new Form { Text = "tool", Width = 240, Height = 120 };
        foreach (var form in (Form[])[main, tool]) {
          form.FormClosing += (_, e) => {
            events.Add($"{form.Text} closing {e.CloseReason}");
            e.Cancel = refuse;
          };
          form.FormClosed += (_, e) => events.Add($"{form.Text} closed {e.CloseReason}");
        }

        using var timer = new Timer { Interval = 100 };
        timer.Tick += (_, _) => {
          timer.Stop();
          tool.Show();
          act(main, tool, events);
          refuse = false;
          Application.ExitThread();
        };
        main.Load += (_, _) => timer.Start();
        Application.Run(main, new Win32Backend());
        tool.Close();
        main.Close();
      } catch (Exception exception) {
        failure = exception;
      }
    }) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Assert.That(thread.Join(_Limit), Is.True, "the loop did not end");
    Assert.That(failure, Is.Null);
    return events;
  }

  private static nint Send(Form form, uint message, nint wParam = 0) => Win32.SendMessageW(((WindowPeer)form.WindowPeer!).Handle, message, wParam, 0);

  [Test]
  public void Given_open_forms_When_Windows_asks_every_window_and_ends_the_session_Then_each_form_is_asked_and_closed_once() {
    var events = Record(cancel: false, static (main, tool, events) => {
      events.Add($"main answers {Send(main, Win32.WM_QUERYENDSESSION)}");
      events.Add($"tool answers {Send(tool, Win32.WM_QUERYENDSESSION)}");
      Send(main, Win32.WM_ENDSESSION, 1);
      events.Add($"tool gone {tool.WindowPeer is null}");
    });

    Assert.That(events, Is.EqualTo((string[])[
      "main closing WindowsShutDown", "tool closing WindowsShutDown", "main answers 1", "tool answers 1",
      "main closed WindowsShutDown", "tool closed WindowsShutDown", "tool gone True"]));
  }

  [Test]
  public void Given_a_form_that_cancels_When_Windows_asks_Then_the_window_refuses_and_stays_and_is_asked_afresh_next_time() {
    var events = Record(cancel: true, static (main, tool, events) => {
      for (var i = 0; i < 2; ++i) {
        events.Add($"main answers {Send(main, Win32.WM_QUERYENDSESSION)}");
        Send(main, Win32.WM_ENDSESSION, 0);
      }
      events.Add($"still open {Application.OpenForms.Contains(main) && Application.OpenForms.Contains(tool)}");
    });

    Assert.That(events.Take(5), Is.EqualTo((string[])[
      "main closing WindowsShutDown", "main answers 0", "main closing WindowsShutDown", "main answers 0", "still open True"]));
  }

  [Test]
  public void Given_forms_that_agreed_When_another_application_calls_the_end_off_Then_they_are_asked_again_next_time() {
    var events = Record(cancel: false, static (main, _, events) => {
      Send(main, Win32.WM_QUERYENDSESSION);
      Send(main, Win32.WM_ENDSESSION, 0);
      events.Add("called off");
      Send(main, Win32.WM_QUERYENDSESSION);
      Send(main, Win32.WM_ENDSESSION, 0);
      events.Add("called off");
    });

    Assert.That(events.Take(6), Is.EqualTo((string[])[
      "main closing WindowsShutDown", "tool closing WindowsShutDown", "called off",
      "main closing WindowsShutDown", "tool closing WindowsShutDown", "called off"]));
  }

  [Test]
  public void Given_a_window_When_closed_from_outside_by_the_user_or_by_code_Then_each_has_its_own_reason() {
    var events = Record(cancel: true, static (_, tool, _) => {
      Send(tool, Win32.WM_CLOSE);
      Send(tool, Win32.WM_SYSCOMMAND, Win32.SC_CLOSE);
      tool.Close();
      Send(tool, Win32.WM_CLOSE);
    });

    Assert.That(events.Take(4), Is.EqualTo((string[])[
      "tool closing TaskManagerClosing", "tool closing UserClosing", "tool closing ProgrammaticClosing", "tool closing TaskManagerClosing"]));
  }
}
