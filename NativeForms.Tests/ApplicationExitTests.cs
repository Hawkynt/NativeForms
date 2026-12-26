using System.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #620: <see cref="Application.Exit()"/> closes the open forms as Windows Forms does — every form hears
/// <see cref="Form.FormClosing"/> with <see cref="CloseReason.ApplicationExitCall"/>, one cancel keeps them all,
/// otherwise each closes and the loop ends.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationExitTests {
  private static Form Recording(string name, List<string> events, bool cancel = false) {
    var form = new Form { Text = name };
    form.FormClosing += (_, e) => {
      events.Add(name + " closing " + e.CloseReason);
      e.Cancel = cancel;
    };
    form.FormClosed += (_, e) => events.Add(name + " closed " + e.CloseReason);
    return form;
  }

  [Test]
  public void Given_two_open_forms_When_Exit_is_called_Then_both_hear_closing_before_either_closes_and_the_loop_ends() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    var tool = Recording("tool", events);
    backend.RunAction = () => {
      tool.Show();
      Application.Exit();
    };

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])[
      "main closing ApplicationExitCall", "tool closing ApplicationExitCall",
      "main closed ApplicationExitCall", "tool closed ApplicationExitCall"]));
    Assert.That(Application.OpenForms, Has.No.Member(main).And.No.Member(tool));
    Assert.That(main.IsHandleCreated, Is.False, "a closed form releases its native peers, as after the user closed it");
    Assert.That(backend.DidQuit, Is.True);
  }

  [Test]
  public void Given_a_form_that_cancels_When_Exit_is_called_Then_no_form_closes_the_loop_goes_on_and_the_caller_is_told() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    var editor = Recording("editor", events, cancel: true);
    var e = new CancelEventArgs();
    backend.RunAction = () => {
      editor.Show();
      Application.Exit(e);
    };

    Application.Run(main, backend);

    Assert.That(e.Cancel, Is.True);
    Assert.That(events, Is.EqualTo((string[])["main closing ApplicationExitCall", "editor closing ApplicationExitCall"]));
    Assert.That(((HeadlessWindowPeer)main.WindowPeer!).Shown, Is.True);
    Assert.That(((HeadlessWindowPeer)editor.WindowPeer!).Shown, Is.True);
    Assert.That(backend.DidQuit, Is.False);

    editor.FormClosing += (_, closing) => closing.Cancel = false;
    editor.Close();
    main.Close();
  }

  [Test]
  public void Given_an_mdi_container_When_Exit_is_called_Then_its_children_hear_MdiFormClosing_first() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var container = Recording("container", events);
    container.IsMdiContainer = true;
    var child = Recording("child", events);
    backend.RunAction = () => {
      child.MdiParent = container;
      child.Show();
      Application.Exit();
    };

    Application.Run(container, backend);

    Assert.That(events, Is.EqualTo((string[])[
      "child closing MdiFormClosing", "container closing ApplicationExitCall",
      "child closed MdiFormClosing", "container closed ApplicationExitCall"]));
    Assert.That(backend.DidQuit, Is.True);
  }

  [Test]
  public void Given_handlers_that_call_Exit_again_When_Exit_is_called_Then_the_forms_close_once() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    main.FormClosing += (_, _) => Application.Exit();
    main.FormClosed += (_, _) => Application.Exit();
    backend.RunAction = Application.Exit;

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["main closing ApplicationExitCall", "main closed ApplicationExitCall"]));
  }

  [Test]
  public void Given_a_form_left_open_on_another_backend_that_cancels_When_Exit_is_called_Then_only_the_running_loop_ends() {
    // A form a finished loop left open belongs to no running loop; its veto must not keep this one going for ever.
    var events = new List<string>();
    var finished = new HeadlessBackend();
    var stale = Recording("stale", events, cancel: true);
    finished.RunAction = () => { };
    Application.Run(stale, finished);
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    backend.RunAction = Application.Exit;

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo((string[])["main closing ApplicationExitCall", "main closed ApplicationExitCall"]));
      Assert.That(backend.DidQuit, Is.True);
      Assert.That(((HeadlessWindowPeer)stale.WindowPeer!).Shown, Is.True, "the other loop's form stays as it was");
    });

    stale.FormClosing += (_, closing) => closing.Cancel = false;
    stale.Close();
  }

  [Test]
  public void Given_a_running_loop_When_another_form_is_shown_Then_only_the_main_form_ends_the_loop_when_it_closes() {
    // Windows Forms: Application.Run(main) runs until main closes; closing a form shown beside it closes only that form.
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = new Form();
    var other = new Form();
    backend.RunAction = () => {
      other.Show();
      other.Close();
      events.Add(backend.DidQuit ? "quit after other" : "running after other");
      main.Close();
      events.Add(backend.DidQuit ? "quit after main" : "running after main");
    };

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["running after other", "quit after main"]));
  }

  [Test]
  public void Given_a_form_that_clears_QuitsOnClose_When_it_is_the_main_form_Then_closing_it_does_not_end_the_loop() {
    var backend = new HeadlessBackend();
    var main = new Form { QuitsOnClose = false };
    var quitAfterClose = true;
    backend.RunAction = () => {
      main.Close();
      quitAfterClose = backend.DidQuit;
    };

    Application.Run(main, backend);

    Assert.That(quitAfterClose, Is.False);
  }

  [Test]
  public void Given_no_running_loop_When_Exit_is_called_Then_nothing_happens() {
    var e = new CancelEventArgs();

    Application.Exit(e);

    Assert.That(e.Cancel, Is.False);
  }
}
