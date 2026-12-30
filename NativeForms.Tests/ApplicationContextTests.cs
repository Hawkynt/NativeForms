using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ApplicationContext"/>, <see cref="Application.Run()"/>, <see cref="Application.ExitThread"/> and
/// <see cref="Application.ThreadExit"/> as Windows Forms defines them: the loop runs until the context's
/// <see cref="ApplicationContext.ThreadExit"/>, which closing the main form raises unless a context overrides
/// <c>OnMainFormClosed</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ApplicationContextTests {
  private sealed class Recorder(List<string> events) {
    public void Watch(ApplicationContext context, string name) => context.ThreadExit += (_, _) => events.Add(name + " thread exit");
  }

  [Test]
  public void Given_Run_without_a_form_When_ExitThread_is_called_Then_the_loop_ends_and_ThreadExit_follows() {
    var events = new List<string>();
    var backend = new HeadlessBackend { RunAction = () => { events.Add("running"); Application.ExitThread(); } };
    EventHandler threadExit = (_, _) => events.Add("application thread exit");
    Application.ThreadExit += threadExit;
    try {
      Application.Run(backend);
    } finally {
      Application.ThreadExit -= threadExit;
    }

    Assert.Multiple(() => {
      Assert.That(backend.DidQuit, Is.True);
      Assert.That(events, Is.EqualTo((string[])["running", "application thread exit"]));
    });
  }

  [Test]
  public void Given_a_context_with_a_main_form_When_the_main_form_closes_Then_the_context_raises_ThreadExit_and_the_loop_ends() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = new Form();
    main.FormClosed += (_, _) => events.Add("main closed");
    using var context = new ApplicationContext(main);
    new Recorder(events).Watch(context, "context");
    backend.RunAction = () => {
      events.Add(main.Visible ? "main shown" : "main hidden");
      main.Close();
    };

    Application.Run(context, backend);

    Assert.Multiple(() => {
      Assert.That(backend.DidQuit, Is.True);
      Assert.That(events, Is.EqualTo((string[])["main shown", "main closed", "context thread exit"]));
    });
  }

  [Test]
  public void Given_a_running_loop_When_any_window_peer_is_created_Then_the_peer_itself_never_ends_the_loop() {
    // The context ends the loop, so a form a context override keeps alive past its main form cannot quit it natively.
    var backend = new HeadlessBackend();
    var main = new Form();
    var other = new Form();
    backend.RunAction = () => {
      other.Show();
      Application.ExitThread();
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(((HeadlessWindowPeer)main.WindowPeer!).QuitsOnClose, Is.False);
      Assert.That(((HeadlessWindowPeer)other.WindowPeer!).QuitsOnClose, Is.False);
    });
    other.Close();
    main.Close();
  }

  private sealed class LastFormContext : ApplicationContext {
    private readonly Form[] _forms;

    public LastFormContext(Form main, params Form[] others) : base(main) => _forms = others;

    // The tray-and-several-windows pattern: the application lives until its last form closes. Only the
    // context's own forms count, so forms other fixtures left open cannot keep the loop alive.
    protected override void OnMainFormClosed(object? sender, EventArgs e) {
      foreach (Form form in Application.OpenForms)
        if (!ReferenceEquals(form, sender) && Array.IndexOf(_forms, form) >= 0) {
          this.MainForm = form;
          return;
        }
      base.OnMainFormClosed(sender, e);
    }
  }

  [Test]
  public void Given_a_context_that_moves_MainForm_When_the_first_main_form_closes_Then_the_loop_runs_until_the_new_main_form_closes() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = new Form();
    var other = new Form();
    using var context = new LastFormContext(main, other);
    new Recorder(events).Watch(context, "context");
    backend.RunAction = () => {
      other.Show();
      main.Close();
      events.Add(backend.DidQuit ? "quit after main" : "running after main");
      events.Add(ReferenceEquals(context.MainForm, other) ? "other is main" : "main unchanged");
      other.Close();
    };

    Application.Run(context, backend);

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo((string[])["running after main", "other is main", "context thread exit"]));
      Assert.That(backend.DidQuit, Is.True);
    });
  }

  [Test]
  public void Given_a_context_When_Application_Exit_closes_the_forms_Then_it_ends_the_loop_through_the_context() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = new Form();
    using var context = new ApplicationContext(main);
    new Recorder(events).Watch(context, "context");
    backend.RunAction = Application.Exit;

    Application.Run(context, backend);

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo((string[])["context thread exit"]));
      Assert.That(backend.DidQuit, Is.True);
    });
  }

  [Test]
  public void Given_a_main_form_that_clears_QuitsOnClose_When_it_closes_Then_the_loop_runs_on_until_ExitThread() {
    var events = new List<string>();
    var backend = new HeadlessBackend();
    var main = new Form { QuitsOnClose = false };
    using var context = new ApplicationContext(main);
    new Recorder(events).Watch(context, "context");
    backend.RunAction = () => {
      main.Close();
      events.Add(backend.DidQuit ? "quit after main" : "running after main");
      Application.ExitThread();
    };

    Application.Run(context, backend);

    Assert.That(events, Is.EqualTo((string[])["running after main", "context thread exit"]));
  }

  [Test]
  public void Given_MainForm_is_replaced_When_the_old_form_closes_Then_the_context_no_longer_hears_it() {
    var closed = 0;
    var first = new Form();
    var second = new Form();
    using var context = new TrackingContext(first, () => ++closed);
    context.MainForm = second;
    var backend = new HeadlessBackend();
    backend.RunAction = () => {
      first.Show();
      first.Close();
      Application.ExitThread();
    };

    Application.Run(context, backend);

    Assert.That(closed, Is.Zero);
    second.Close();
  }

  private sealed class TrackingContext(Form main, Action onClosed) : ApplicationContext(main) {
    protected override void OnMainFormClosed(object? sender, EventArgs e) => onClosed();
  }

  [Test]
  public void Given_a_context_When_it_is_disposed_Then_its_main_form_is_disposed_and_released() {
    var main = new Form();
    var context = new ApplicationContext(main) { Tag = "tag" };

    context.Dispose();

    Assert.Multiple(() => {
      Assert.That(main.IsDisposed, Is.True);
      Assert.That(context.MainForm, Is.Null);
      Assert.That(context.Tag, Is.EqualTo("tag"));
    });
  }
}
