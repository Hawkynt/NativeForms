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

  [Test]
  public void Given_a_main_form_whose_Load_calls_Exit_When_it_runs_Then_it_closes_unseen_and_no_loop_starts() {
    // #705: a login or licence check that gives up in Load.
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    main.Load += (_, _) => Application.Exit();
    main.Shown += (_, _) => events.Add("main shown");

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["main closing ApplicationExitCall", "main closed ApplicationExitCall"]));
    Assert.That(backend.DidRun, Is.False, "a loop that started now would never end");
    Assert.That(backend.DidQuit, Is.False, "a quit before the loop would end the next one");
    Assert.That(main.IsHandleCreated, Is.False);
  }

  [Test]
  public void Given_a_main_form_whose_Load_closes_it_When_it_runs_Then_no_loop_starts() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events);
    main.Load += (_, _) => main.Close();
    main.Shown += (_, _) => events.Add("main shown");

    Application.Run(main, backend);

    Assert.That(events, Is.EqualTo((string[])["main closing ProgrammaticClosing", "main closed ProgrammaticClosing"]));
    Assert.That(backend.DidRun, Is.False);
  }

  [Test]
  public void Given_a_main_form_that_refuses_to_exit_in_Load_When_it_runs_Then_the_loop_runs() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = Recording("main", events, cancel: true);
    main.Load += (_, _) => Application.Exit();

    Application.Run(main, backend);

    Assert.That(backend.DidRun, Is.True);
    Assert.That(main.IsHandleCreated, Is.True);
    main.FormClosing += (_, closing) => closing.Cancel = false;
    main.Close();
  }

  [TestCase(false, DialogResult.Cancel)]
  [TestCase(true, DialogResult.OK)]
  public void Given_a_dialog_that_ends_itself_in_Load_When_it_is_shown_Then_ShowDialog_returns_without_a_modal_loop(bool byResult, DialogResult expected) {
    var events = new List<string>();
    var backend = new HeadlessBackend { ModalAction = _ => events.Add("modal loop") };
    var main = new Form();
    var dialog = Recording("dialog", events);
    var modalInLoad = false;
    dialog.Load += (_, _) => {
      modalInLoad = dialog.Modal;
      if (byResult)
        dialog.DialogResult = DialogResult.OK;
      else
        dialog.Close();
    };
    var result = DialogResult.None;
    backend.RunAction = () => result = dialog.ShowDialog(main);

    Application.Run(main, backend);

    Assert.That(result, Is.EqualTo(expected));
    Assert.That(events, Is.EqualTo((string[])["dialog closing ProgrammaticClosing", "dialog closed ProgrammaticClosing"]));
    Assert.That(modalInLoad, Is.True, "Windows Forms marks the form modal before Load");
    Assert.That(dialog.Modal, Is.False);
    Assert.That(dialog.IsHandleCreated, Is.False);
    main.Close();
  }

  [Test]
  public void Given_a_verdict_that_FormClosing_refuses_When_the_dialog_is_then_closed_by_its_close_box_Then_ShowDialog_returns_Cancel() {
    // Windows Forms forgets a refused verdict; an application that saves on OK must not see it again.
    var refuse = true;
    var dialog = new Form();
    dialog.FormClosing += (_, e) => e.Cancel = refuse;
    var afterRefusal = DialogResult.OK;
    var backend = new HeadlessBackend {
      ModalAction = window => {
        dialog.DialogResult = DialogResult.OK;
        afterRefusal = dialog.DialogResult;
        refuse = false;
        window.Close();
      },
    };
    var result = DialogResult.None;
    backend.RunAction = () => result = dialog.ShowDialog();

    Application.Run(new ApplicationContext(), backend);

    Assert.That(afterRefusal, Is.EqualTo(DialogResult.None));
    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
  }

  [Test]
  public void Given_a_worker_thread_When_it_calls_Exit_Then_the_forms_close_on_the_loop_and_the_caller_hears_the_veto() {
    // The headless loop pumps nothing of its own: the test drains what the worker posted on the loop's thread.
    var events = new List<string>();
    var backend = new HeadlessBackend { PostQueue = new() };
    var main = Recording("main", events, cancel: true);
    var closingThread = 0;
    main.FormClosing += (_, _) => closingThread = Environment.CurrentManagedThreadId;
    var loopThread = Environment.CurrentManagedThreadId;
    var cancelled = false;
    backend.RunAction = () => {
      var worker = new Thread(() => {
        var e = new CancelEventArgs();
        Application.Exit(e);
        cancelled = e.Cancel;
      });
      worker.Start();
      while (!worker.Join(1))
        while (backend.PostQueue!.TryDequeue(out var action))
          action();
    };

    Application.Run(main, backend);

    Assert.That(closingThread, Is.EqualTo(loopThread));
    Assert.That(cancelled, Is.True);
    main.FormClosing += (_, closing) => closing.Cancel = false;
    main.Close();
  }

  [Test]
  public void Given_a_loop_that_ends_first_When_a_worker_thread_calls_Exit_Then_the_worker_goes_on() {
    var backend = new HeadlessBackend { PostQueue = new() };
    var main = new Form();
    Thread? worker = null;
    backend.RunAction = () => {
      var postedByShowing = backend.PostQueue!.Count;
      worker = new Thread(Application.Exit) { IsBackground = true };
      worker.Start();
      SpinWait.SpinUntil(() => backend.PostQueue!.Count > postedByShowing, 10_000);
      main.Close();
    };

    Application.Run(main, backend);

    Assert.That(worker!.Join(10_000), Is.True, "nobody runs what the worker posted any more");
  }
}
