using System.Diagnostics;
using System.Globalization;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <c>Application</c> members WinForms code calls beyond the toolkit's own (#769): the data folders, culture and
/// input language, <c>Restart</c>, the modal events, the message loop callback, the filter and idle raisers, the DPI
/// mode, <c>SetSuspendState</c> and the constant answers.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationWinFormsMembersTests {
  // The suite runs once per target framework, side by side: each process has data folders of its own to create and delete.
  private static readonly string _Company = $"Acme {Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture)}";

  private string? _home;

  [SetUp]
  public void Names() {
    Application.CompanyName = _Company;
    Application.ProductName = "Rocket";
    Application.ProductVersion = "1.2.3";
  }

  [TearDown]
  public void Reset() {
    Application.CompanyName = null!;
    Application.ProductName = null!;
    Application.ProductVersion = null!;
    Application.UnregisterMessageLoop();
    Application.ProcessStarter = null;
    if (_home is not null && Directory.Exists(_home))
      Directory.Delete(_home, recursive: true);
  }

  [Test]
  public void The_data_paths_are_the_folders_under_company_product_and_version_and_exist() {
    var user = Application.UserAppDataPath;
    var local = Application.LocalUserAppDataPath;
    _home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), _Company);

    Assert.Multiple(() => {
      Assert.That(user, Is.EqualTo(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), _Company, "Rocket", "1.2.3")));
      Assert.That(local, Is.EqualTo(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _Company, "Rocket", "1.2.3")));
      Assert.That(Directory.Exists(user) && Directory.Exists(local), Is.True);
    });

    var localHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _Company);
    if (localHome != _home && Directory.Exists(localHome))
      Directory.Delete(localHome, recursive: true);

    // The shared folder is the machine's (/usr/share on Linux and macOS): a user may not create in it, and the exception says so.
    var commonHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), _Company);
    var existed = Directory.Exists(commonHome);
    try {
      Assert.That(Application.CommonAppDataPath, Is.EqualTo(Path.Join(commonHome, "Rocket", "1.2.3")));
    } catch (Exception e) when (e is UnauthorizedAccessException or IOException) {
      // Linux denies the user; macOS answers with a read-only file system (System Integrity Protection).
      Assert.Pass("the shared application-data folder is not writable for this user");
    } finally {
      if (!existed && Directory.Exists(commonHome))
        Directory.Delete(commonHome, recursive: true);
    }
  }

  [Test]
  public void CurrentCulture_is_the_threads_culture() {
    var before = CultureInfo.CurrentCulture;
    try {
      // A culture object of its own: the tests run with invariant globalization, where no named culture exists.
      var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
      Application.CurrentCulture = culture;

      Assert.Multiple(() => {
        Assert.That(CultureInfo.CurrentCulture, Is.SameAs(culture));
        Assert.That(Application.CurrentCulture, Is.SameAs(culture));
      });
    } finally {
      CultureInfo.CurrentCulture = before;
    }
  }

  [Test]
  public void CurrentInputLanguage_is_InputLanguages()
    => Assert.That(Application.CurrentInputLanguage, Is.EqualTo(InputLanguage.CurrentInputLanguage));

  [Test]
  public void The_constant_answers_are_those_of_a_themed_desktop_application() => Assert.Multiple(() => {
    Assert.That(Application.AllowQuit, Is.True);
    Assert.That(Application.UseVisualStyles, Is.True);
    Assert.That(Application.HighDpiMode, Is.EqualTo(HighDpiMode.PerMonitorV2));
    Assert.That(Application.SafeTopLevelCaptionFormat, Is.EqualTo("{1} - {0} - {2}"));
  });

  [Test]
  public void SafeTopLevelCaptionFormat_keeps_what_is_set_and_reads_null_as_empty() {
    var before = Application.SafeTopLevelCaptionFormat;
    try {
      Application.SafeTopLevelCaptionFormat = "{0}";
      Assert.That(Application.SafeTopLevelCaptionFormat, Is.EqualTo("{0}"));
      Application.SafeTopLevelCaptionFormat = null!;
      Assert.That(Application.SafeTopLevelCaptionFormat, Is.Empty);
    } finally {
      Application.SafeTopLevelCaptionFormat = before;
    }
  }

  [Test]
  public void Restart_exits_and_starts_the_executable_again_with_the_arguments() {
    var backend = new HeadlessBackend();
    ProcessStartInfo? started = null;
    Application.ProcessStarter = info => started = info;
    backend.RunAction = Application.Restart;

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(backend.DidQuit, Is.True);
      Assert.That(started!.FileName, Is.EqualTo(Application.ExecutablePath));
#if NETFRAMEWORK
      Assert.That(started.Arguments, Is.EqualTo(CommandLine.Join(Environment.GetCommandLineArgs().Skip(1))));
#else
      Assert.That(started.ArgumentList, Is.EqualTo(Environment.GetCommandLineArgs()[1..]));
#endif
    });
  }

  [Test]
  public void A_restart_a_closing_form_cancels_starts_nothing() {
    var backend = new HeadlessBackend();
    var started = false;
    Application.ProcessStarter = _ => started = true;
    var form = new Form();
    form.FormClosing += (_, e) => e.Cancel = true;
    backend.RunAction = Application.Restart;

    Application.Run(form, backend);

    Assert.That(started, Is.False);
  }

  [Test]
  public void The_modal_events_bracket_the_outermost_modal_loop() {
    var backend = new HeadlessBackend();
    var seen = new List<string>();
    EventHandler enter = (s, _) => seen.Add($"enter:{ReferenceEquals(s, Thread.CurrentThread)}");
    EventHandler leave = (_, _) => seen.Add("leave");
    Application.EnterThreadModal += enter;
    Application.LeaveThreadModal += leave;
    try {
      var outer = new Form();
      var inner = new Form();
      backend.ModalAction = window => {
        if (seen.Count == 1) {
          seen.Add("outer runs");
          inner.ShowDialog(outer, backend);
        } else
          seen.Add("inner runs");
      };

      outer.ShowDialog(null, backend);
    } finally {
      Application.EnterThreadModal -= enter;
      Application.LeaveThreadModal -= leave;
    }

    Assert.That(seen, Is.EqualTo(new[] { "enter:True", "outer runs", "inner runs", "leave" }));
  }

  [Test]
  public void A_platform_message_box_is_modal_too() {
    var backend = new HeadlessBackend();
    var seen = 0;
    EventHandler enter = (_, _) => ++seen;
    Application.EnterThreadModal += enter;
    try {
      MessageBox.Show(backend, "x", "y", MessageBoxButtons.OK, MessageBoxIcon.None);
    } finally {
      Application.EnterThreadModal -= enter;
    }

    Assert.That(seen, Is.EqualTo(1));
  }

  [Test]
  public void A_registered_message_loop_callback_answers_MessageLoop_outside_Run() {
    Assert.That(Application.MessageLoop, Is.False);

    Application.RegisterMessageLoop(() => true);
    Assert.That(Application.MessageLoop, Is.True);

    Application.UnregisterMessageLoop();
    Assert.That(Application.MessageLoop, Is.False);
  }

  private sealed class Swallow(int msg) : IMessageFilter {
    public bool PreFilterMessage(ref Message m) => m.Msg == msg;
  }

  [Test]
  public void FilterMessage_runs_the_installed_filters() {
    var filter = new Swallow(0x0100);
    Application.AddMessageFilter(filter);
    try {
      var keyDown = Message.Create(0, 0x0100, 0, 0);
      var other = Message.Create(0, 0x0200, 0, 0);

      Assert.Multiple(() => {
        Assert.That(Application.FilterMessage(ref keyDown), Is.True);
        Assert.That(Application.FilterMessage(ref other), Is.False);
      });
    } finally {
      Application.RemoveMessageFilter(filter);
    }
  }

  [Test]
  public void RaiseIdle_raises_Idle_with_the_arguments() {
    var backend = new HeadlessBackend();
    EventArgs? seen = null;
    var args = new EventArgs();
    EventHandler idle = (_, e) => seen = e;
    backend.RunAction = () => {
      Application.Idle += idle;
      Application.RaiseIdle(args);
      Application.Idle -= idle;
    };

    Application.Run(new Form(), backend);

    Assert.That(seen, Is.SameAs(args));
  }

  [Test]
  public void SetSuspendState_asks_the_backend() {
    var backend = new HeadlessBackend { SuspendResult = true };
    bool result = false;
    backend.RunAction = () => result = Application.SetSuspendState(PowerState.Hibernate, force: true, disableWakeEvent: false);

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(result, Is.True);
      Assert.That(backend.SuspendRequests, Is.EqualTo(new[] { (true, true, false) }));
      Assert.That((int)PowerState.Suspend, Is.Zero);
    });
  }
}
