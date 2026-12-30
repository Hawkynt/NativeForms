using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1009: when the desktop session ends, every open form hears <see cref="Form.FormClosing"/> with
/// <see cref="CloseReason.WindowsShutDown"/>; one cancel refuses, otherwise each form closes with that reason
/// and the loop ends. A close the platform says did not come from the user is <see cref="CloseReason.TaskManagerClosing"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SessionEndTests {
  private static Form Recording(string name, List<string> events, bool cancel = false) {
    var form = new Form { Text = name };
    form.FormClosing += (_, e) => {
      events.Add(name + " closing " + e.CloseReason);
      e.Cancel |= cancel;
    };
    form.FormClosed += (_, e) => events.Add(name + " closed " + e.CloseReason);
    return form;
  }

  [Test]
  public void Given_two_open_forms_When_the_session_asks_and_ends_Then_both_agree_first_and_close_only_at_the_end() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    var tool = Recording("tool", events);
    backend.RunAction = () => {
      tool.Show();
      events.Add("may end: " + Application.QuerySessionEnd());
      Application.EndSession();
    };

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])[
      "main closing WindowsShutDown", "tool closing WindowsShutDown", "may end: True",
      "main closed WindowsShutDown", "tool closed WindowsShutDown"]));
    Assert.That(backend.DidQuit, Is.True);
  }

  [Test]
  public void Given_a_form_that_cancels_When_the_session_asks_Then_it_is_refused_and_everything_stays_open() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events, cancel: true);
    var mayEnd = true;
    var shown = false;
    backend.RunAction = () => {
      mayEnd = Application.QuerySessionEnd();
      shown = ((HeadlessWindowPeer)main.WindowPeer!).Shown;
    };

    Application.Run(main, backend);

    Assert.That(mayEnd, Is.False);
    Assert.That(shown, Is.True);
    Assert.That(events, Is.EqualTo((string[])["main closing WindowsShutDown"]));
    Assert.That(backend.DidQuit, Is.False);
  }

  [Test]
  public void Given_a_form_that_refused_When_the_session_ends_anyway_Then_it_closes_without_being_asked_again() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events, cancel: true);
    backend.RunAction = () => {
      Application.QuerySessionEnd();
      Application.EndSession();
    };

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["main closing WindowsShutDown", "main closed WindowsShutDown"]));
    Assert.That(backend.DidQuit, Is.True);
  }

  [Test]
  public void Given_an_mdi_container_When_the_session_asks_Then_its_children_hear_MdiFormClosing_first() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var container = Recording("container", events);
    container.IsMdiContainer = true;
    var child = Recording("child", events, cancel: true);
    var mayEnd = true;
    backend.RunAction = () => {
      child.MdiParent = container;
      child.Show();
      mayEnd = Application.QuerySessionEnd();
    };

    Application.Run(container, backend);

    Assert.That(mayEnd, Is.False);
    Assert.That(events, Is.EqualTo((string[])["child closing MdiFormClosing", "container closing WindowsShutDown"]));
  }

  [Test]
  public void Given_a_field_that_does_not_validate_When_the_session_asks_Then_FormClosing_arrives_cancelled() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var field = new TextBox();
    var preset = false;
    main.Controls.Add(field);
    field.Validating += (_, e) => e.Cancel = true;
    main.FormClosing += (_, e) => preset = e.Cancel;
    var mayEnd = true;
    backend.RunAction = () => {
      field.Focus();
      mayEnd = Application.QuerySessionEnd();
    };

    Application.Run(main, backend);

    Assert.That(preset, Is.True);
    Assert.That(mayEnd, Is.False);
  }

  [Test]
  public void Given_a_handler_that_calls_Exit_or_is_asked_again_When_the_session_asks_Then_no_form_is_asked_twice() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    main.FormClosing += (_, _) => {
      Application.Exit();
      events.Add("asked inside: " + Application.QuerySessionEnd());
    };
    var mayEnd = false;
    backend.RunAction = () => mayEnd = Application.QuerySessionEnd();

    Application.Run(main, backend);

    Assert.That(mayEnd, Is.True);
    Assert.That(events, Is.EqualTo((string[])["main closing WindowsShutDown", "asked inside: False"]));
  }

  [Test]
  public void Given_no_running_loop_When_the_session_asks_Then_nothing_stands_in_its_way() {
    Assert.That(Application.QuerySessionEnd(), Is.True);
    Assert.DoesNotThrow(static () => Application.EndSession());
  }

  [Test]
  public void Given_a_platform_whose_loop_never_returns_When_the_session_ends_Then_ApplicationExit_is_raised_before() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    EventHandler exit = (_, _) => events.Add("application exit");
    backend.RunAction = () => {
      Application.QuerySessionEnd();
      Application.ApplicationExit += exit;
      try {
        Application.EndSession(loopReturns: false);
      } finally {
        Application.ApplicationExit -= exit;
      }
    };

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["main closing WindowsShutDown", "main closed WindowsShutDown", "application exit"]));
  }

  [Test]
  public void Given_a_close_the_platform_names_a_reason_for_When_it_asks_Then_the_form_reports_it_unless_code_closes_the_form() {
    var reasons = new List<CloseReason>();
    var backend = new HeadlessBackend();
    var main = new Form();
    main.FormClosing += (_, e) => {
      reasons.Add(e.CloseReason);
      e.Cancel = true;
    };
    backend.RunAction = () => {
      var peer = (HeadlessWindowPeer)main.WindowPeer!;
      peer.CloseReason = CloseReason.TaskManagerClosing;
      peer.RaiseCloseRequested();
      main.Close();
      peer.CloseReason = CloseReason.None;
      peer.RaiseCloseRequested();
    };

    Application.Run(main, backend);

    Assert.That(reasons, Is.EqualTo((CloseReason[])[CloseReason.TaskManagerClosing, CloseReason.ProgrammaticClosing, CloseReason.UserClosing]));
  }
}
