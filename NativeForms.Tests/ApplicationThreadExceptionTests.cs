using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #609: an exception escaping an event handler on the UI thread goes through
/// <see cref="Application.ThreadException"/>, or without a subscriber through the
/// <see cref="ThreadExceptionDialog"/>, and the message loop goes on, as in Windows Forms; a form whose
/// Load throws still shows. <see cref="Application.SetUnhandledExceptionMode(UnhandledExceptionMode, bool)"/>
/// decides whether the exception is caught at all.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationThreadExceptionTests {
  [TearDown]
  public void ResetApplicationState() => Application.ResetThreadExceptionStateForTest();

  private static Form FormWhoseLoadThrows(Exception exception) {
    var form = new Form { Text = "orders" };
    form.Load += (_, _) => throw exception;
    return form;
  }

  [Test]
  public void Given_a_subscriber_When_Load_throws_Then_the_subscriber_receives_it_and_the_form_still_shows() {
    var thrown = new InvalidOperationException("no server");
    var received = new List<(object Sender, Exception Exception)>();
    Application.ThreadException += (sender, e) => received.Add((sender, e.Exception));
    var backend = new HeadlessBackend();
    var form = FormWhoseLoadThrows(thrown);

    Application.Run(form, backend);

    Assert.That(received, Has.Count.EqualTo(1));
    Assert.That(received[0].Exception, Is.SameAs(thrown));
    Assert.That(received[0].Sender, Is.SameAs(Thread.CurrentThread), "WinForms passes the UI thread as the sender");
    Assert.That(backend.DidRun, Is.True, "the message loop runs after the handler returned");
    Assert.That(((HeadlessWindowPeer)form.WindowPeer!).Shown, Is.True);
    Assert.That(backend.Created.OfType<HeadlessWindowPeer>().Count(w => w.WasModal), Is.Zero, "a subscriber means no dialog");
  }

  [Test]
  public void Given_no_subscriber_When_Load_throws_Then_the_exception_dialog_appears_and_Continue_keeps_the_form() {
    var backend = new HeadlessBackend();
    ThreadExceptionDialog? shown = null;
    ThreadExceptionDialog.ConfiguredForTest = dialog => shown = dialog;
    backend.ModalAction = _ => shown!.ContinueButton.PerformClick();
    var form = FormWhoseLoadThrows(new InvalidOperationException("A network-related error occurred."));

    Application.Run(form, backend);

    Assert.That(shown, Is.Not.Null, "the default handler shows the exception dialog");
    Assert.That(shown!.DialogResult, Is.EqualTo(DialogResult.Cancel), "Continue answers Cancel, as in WinForms");
    Assert.That(shown.Message, Does.StartWith("Unhandled exception has occurred in your application."));
    Assert.That(shown.Message, Does.EndWith("A network-related error occurred."), "the message loses its trailing dots and gets exactly one");
    Assert.That(backend.DidRun, Is.True);
    Assert.That(((HeadlessWindowPeer)form.WindowPeer!).Shown, Is.True);
  }

  [Test]
  public void Given_the_exception_dialog_When_Quit_is_pressed_Then_the_loop_is_asked_to_end_and_the_process_exits() {
    var backend = new HeadlessBackend();
    ThreadExceptionDialog? shown = null;
    int? exitCode = null;
    ThreadExceptionDialog.ConfiguredForTest = dialog => shown = dialog;
    Application.ProcessExitForTest = code => exitCode = code;
    backend.ModalAction = _ => shown!.QuitButton.PerformClick();

    Application.Run(FormWhoseLoadThrows(new InvalidOperationException("boom")), backend);

    Assert.That(shown!.DialogResult, Is.EqualTo(DialogResult.Abort));
    Assert.That(backend.DidQuit, Is.True);
    Assert.That(exitCode, Is.Zero);
  }

  [Test]
  public void Given_ThrowException_mode_When_Load_throws_Then_the_exception_leaves_Run() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var received = 0;
    Application.ThreadException += (_, _) => ++received;

    Assert.That(() => Application.Run(FormWhoseLoadThrows(new InvalidOperationException("boom")), new HeadlessBackend()),
        Throws.InvalidOperationException.With.Message.EqualTo("boom"));
    Assert.That(received, Is.Zero);
  }

  [Test]
  public void Given_a_thread_mode_Then_it_overrides_the_application_mode() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: false);
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, threadScope: true);
    Assert.That(Application.CatchesThreadExceptions, Is.True);

    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.Automatic, threadScope: true);
    Assert.That(Application.CatchesThreadExceptions, Is.False, "an automatic thread mode defers to the application mode");
  }

  [Test]
  public void Given_an_undefined_mode_Then_SetUnhandledExceptionMode_rejects_it()
      => Assert.That(() => Application.SetUnhandledExceptionMode((UnhandledExceptionMode)7), Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void Given_two_subscribers_Then_the_last_one_replaces_the_first_as_in_WinForms() {
    var first = 0;
    var second = 0;
    Application.ThreadException += (_, _) => ++first;
    Application.ThreadException += (_, _) => ++second;

    Application.OnThreadException(new InvalidOperationException());

    Assert.That((first, second), Is.EqualTo((0, 1)));
  }

  [Test]
  public void Given_a_handler_that_throws_into_OnThreadException_again_Then_the_nested_call_is_ignored() {
    var calls = 0;
    Application.ThreadException += (_, _) => {
      ++calls;
      Application.OnThreadException(new InvalidOperationException("nested"));
    };

    Application.OnThreadException(new InvalidOperationException("outer"));

    Assert.That(calls, Is.EqualTo(1));
  }

  [Test]
  public void Given_a_modal_dialog_whose_Load_throws_Then_the_subscriber_receives_it_and_the_dialog_still_runs() {
    var received = 0;
    Application.ThreadException += (_, _) => ++received;
    var backend = new HeadlessBackend();
    var dialog = FormWhoseLoadThrows(new InvalidOperationException("boom"));

    dialog.ShowDialog(null, backend);

    Assert.That(received, Is.EqualTo(1));
    Assert.That(backend.Created.OfType<HeadlessWindowPeer>().Single().WasModal, Is.True);
  }

  [Test]
  public void Given_an_exception_Then_the_dialog_shows_Details_Continue_and_Quit_and_Details_reveals_the_stack_trace() {
    var backend = new HeadlessBackend();
    Exception thrown;
    try {
      throw new InvalidOperationException("boom...");
    } catch (InvalidOperationException e) {
      thrown = e;
    }

    var dialog = new ThreadExceptionDialog(thrown);
    backend.ModalAction = _ => {
      var before = dialog.Height;
      Assert.That(dialog.DetailsBox.Visible, Is.False);
      dialog.DetailsButton.PerformClick();
      Assert.That(dialog.DetailsBox.Visible, Is.True);
      Assert.That(dialog.Height, Is.GreaterThan(before), "the dialog grows to show the details");
      dialog.ContinueButton.PerformClick();
    };

    var result = dialog.ShowDialog(null, backend);

    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
    Assert.That(dialog.DetailsButton.Text, Is.EqualTo("&Details"));
    Assert.That(dialog.ContinueButton.Text, Is.EqualTo("&Continue"));
    Assert.That(dialog.QuitButton.Text, Is.EqualTo("&Quit"));
    Assert.That(dialog.Message, Does.EndWith("boom."));
    Assert.That(dialog.DetailsBox.Text, Does.Contain(thrown.ToString()));
    Assert.That(dialog.AcceptButton, Is.SameAs(dialog.ContinueButton));
    Assert.That(dialog.CancelButton, Is.SameAs(dialog.ContinueButton));
  }

  [Test]
  public void Given_a_WarningException_Then_the_dialog_offers_only_Continue_and_shows_the_bare_message() {
    var dialog = new ThreadExceptionDialog(new System.ComponentModel.WarningException("Disk almost full"));

    Assert.That(dialog.Message, Is.EqualTo("Disk almost full."));
    Assert.That(dialog.Controls.OfType<Button>().Select(static b => b.Text), Is.EqualTo(new[] { "&Continue" }));
  }

  // ---- the native boundary (#578) ---------------------------------------------------------------

  /// <summary>Throws inside a stand-in for a native callback and hands the exception to the boundary, as every backend callback does.</summary>
  private static void NativeCallbackThrows(Exception exception) {
    try {
      throw exception;
    } catch (Exception caught) {
      Application.OnNativeCallbackException(caught);
    }
  }

  [Test]
  public void Given_a_catching_mode_When_a_native_callback_throws_Then_ThreadException_receives_it_and_the_loop_goes_on() {
    var thrown = new InvalidOperationException("signal");
    Exception? received = null;
    Application.ThreadException += (_, e) => received = e.Exception;
    var backend = new HeadlessBackend { RunAction = () => NativeCallbackThrows(thrown) };

    Application.Run(new Form(), backend);

    Assert.That(received, Is.SameAs(thrown));
    Assert.That(backend.DidQuit, Is.False, "the loop goes on");
  }

  [Test]
  public void Given_ThrowException_When_a_native_callback_throws_Then_the_loop_quits_and_Run_rethrows_it_with_its_stack() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var thrown = new InvalidOperationException("signal");
    Exception? received = null;
    Application.ThreadException += (_, e) => received = e.Exception;
    var backend = new HeadlessBackend { RunAction = () => NativeCallbackThrows(thrown) };

    var caught = Assert.Throws<InvalidOperationException>(() => Application.Run(new Form(), backend));

    Assert.That(caught, Is.SameAs(thrown));
    Assert.That(caught!.StackTrace, Does.Contain(nameof(NativeCallbackThrows)), "the stack it was thrown with");
    Assert.That(backend.DidQuit, Is.True, "the loop it was thrown in ends");
    Assert.That(received, Is.Null, "ThrowException does not report it");
  }

  [Test]
  public void Given_ThrowException_When_a_native_callback_throws_in_a_modal_dialog_Then_the_dialog_closes_and_ShowDialog_rethrows_it() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var thrown = new InvalidOperationException("in the dialog");
    var backend = new HeadlessBackend();
    var dialog = new Form();
    backend.ModalAction = _ => NativeCallbackThrows(thrown);

    var caught = Assert.Throws<InvalidOperationException>(() => dialog.ShowDialog(null, backend));

    Assert.That(caught, Is.SameAs(thrown));
    Assert.That(dialog.DialogResult, Is.EqualTo(DialogResult.Cancel), "the boundary closed the dialog");
    Assert.That(backend.DidQuit, Is.False, "only the dialog's loop ends");
  }

  [Test]
  public void Given_ThrowException_When_a_native_callback_throws_during_DoEvents_Then_DoEvents_rethrows_it() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var thrown = new InvalidOperationException("pumped");
    Exception? seen = null;
    var backend = new HeadlessBackend();
    backend.DoEventsAction = () => NativeCallbackThrows(thrown);
    backend.RunAction = () => {
      try {
        Application.DoEvents();
      } catch (Exception exception) {
        seen = exception;
      }
    };

    Application.Run(new Form(), backend);

    Assert.That(seen, Is.SameAs(thrown), "the code that pumped sees it");
  }

  [Test]
  public void Given_a_rethrown_exception_Then_the_next_run_starts_clean() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var first = new HeadlessBackend { RunAction = () => NativeCallbackThrows(new InvalidOperationException("once")) };
    Assert.Throws<InvalidOperationException>(() => Application.Run(new Form(), first));

    var second = new HeadlessBackend();

    Assert.DoesNotThrow(() => Application.Run(new Form(), second));
  }
}
