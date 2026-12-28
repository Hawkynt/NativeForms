using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The runtime members WinForms code-behind calls (#471), on the headless backend: Application, MessageBox's
/// default button and options, the Control and Form members, the clipboard's images and data objects,
/// <see cref="Cursor.Current"/>, <see cref="Screen"/>, <see cref="SystemInformation"/> and <see cref="SendKeys"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class RuntimeApiTests {
  [SetUp]
  [TearDown]
  public void Reset() {
    BackendRegistry.Clear();
    MessageBox.ConfiguredForTest = null;
    MessageBox.UseOwnerDrawn = null;
    Application.ProductName = null!;
    Application.ProductVersion = null!;
  }

  // --- Application ---------------------------------------------------------------------------------

  [Test]
  public void StartupPath_is_the_application_folder_without_a_trailing_separator() {
    Assert.That(Application.StartupPath, Is.EqualTo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)));
    Assert.That(Application.StartupPath, Does.Not.EndWith(Path.DirectorySeparatorChar.ToString()));
  }

  [Test]
  public void ExecutablePath_is_the_process_executable() => Assert.That(Application.ExecutablePath, Is.EqualTo(Environment.ProcessPath));

  [Test]
  public void ProductName_and_version_can_be_set_and_fall_back_to_the_executable() {
    Assert.That(Application.ProductName, Is.Not.Empty);
    Assert.That(Application.ProductVersion, Is.Not.Empty);

    Application.ProductName = "Ledger";
    Application.ProductVersion = "2.1";

    Assert.That((Application.ProductName, Application.ProductVersion), Is.EqualTo(("Ledger", "2.1")));
  }

  [Test]
  public void OpenForms_follows_forms_opening_and_closing() {
    var backend = new HeadlessBackend();
    var main = new Form { Name = "main" };
    var tool = new Form { Name = "tool" };
    int before = -1, during = -1, afterClose = -1;
    Form? byName = null;
    backend.RunAction = () => {
      before = Application.OpenForms.Count;
      tool.Show();
      during = Application.OpenForms.Count;
      byName = Application.OpenForms["TOOL"];
      tool.Close();
      afterClose = Application.OpenForms.Count;
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(Application.OpenForms, Does.Not.Contain(tool));
      Assert.That(during, Is.EqualTo(before + 1));
      Assert.That(byName, Is.SameAs(tool));
      Assert.That(afterClose, Is.EqualTo(before));
    });
  }

  [Test]
  public void DoEvents_pumps_the_running_loop_and_is_a_no_op_without_one() {
    var backend = new HeadlessBackend();
    Application.DoEvents();
    backend.RunAction = Application.DoEvents;

    Application.Run(new Form(), backend);

    Assert.That(backend.DoEventsCount, Is.EqualTo(1));
  }

  [Test]
  public void Idle_is_raised_by_the_backend_loop_while_subscribed() {
    var backend = new HeadlessBackend();
    var raised = 0;
    void OnIdle(object? sender, EventArgs e) => ++raised;
    backend.RunAction = () => {
      backend.IdleHandler!();
      Application.Idle -= OnIdle;
    };
    Application.Idle += OnIdle;
    try {
      Application.Run(new Form(), backend);
    } finally {
      Application.Idle -= OnIdle;
    }

    Assert.That(raised, Is.EqualTo(1));
    Assert.That(backend.IdleHandler, Is.Null, "unsubscribing stops the loop's notification");
  }

  [Test]
  public void Idle_falls_back_to_a_timer_on_a_backend_without_a_loop_hook() {
    var backend = new HeadlessBackend { RaisesIdle = false };
    var raised = 0;
    void OnIdle(object? sender, EventArgs e) => ++raised;
    backend.RunAction = () => backend.Timers.Single(t => t.IsRunning).FireTick();
    Application.Idle += OnIdle;
    try {
      Application.Run(new Form(), backend);
    } finally {
      Application.Idle -= OnIdle;
    }

    Assert.That(raised, Is.EqualTo(1));
  }

  [Test]
  public void ThreadException_receives_what_a_timer_tick_or_posted_work_throws() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var timer = new Timer { Interval = 10 };
    timer.Tick += (_, _) => throw new InvalidOperationException("tick");
    var caught = new List<string>();
    void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e) => caught.Add(e.Exception.Message);
    backend.RunAction = () => {
      timer.Start();
      backend.Timers.Single(t => t.IsRunning).FireTick();
      form.BeginInvoke(() => throw new InvalidOperationException("posted"));
      timer.Stop();
    };
    Application.ThreadException += OnThreadException;
    try {
      Application.Run(form, backend);
    } finally {
      Application.ThreadException -= OnThreadException;
      timer.Dispose();
    }

    Assert.That(caught, Is.EqualTo(new[] { "tick", "posted" }));
  }

  [Test]
  public void Given_ThrowException_mode_When_a_tick_throws_Then_the_exception_leaves_Run() {
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    var backend = new HeadlessBackend();
    var timer = new Timer { Interval = 10 };
    timer.Tick += (_, _) => throw new InvalidOperationException("tick");
    backend.RunAction = () => {
      timer.Start();
      backend.Timers.Single(t => t.IsRunning).FireTick();
    };

    try {
      Assert.Throws<InvalidOperationException>(() => Application.Run(new Form(), backend));
    } finally {
      timer.Dispose();
      Application.ResetThreadExceptionStateForTest();
    }
  }

  [Test]
  public void ApplicationExit_is_raised_when_the_loop_ends() {
    var backend = new HeadlessBackend();
    var sequence = new List<string>();
    void OnExit(object? sender, EventArgs e) => sequence.Add("exit");
    backend.RunAction = () => sequence.Add("loop");
    Application.ApplicationExit += OnExit;
    try {
      Application.Run(new Form(), backend);
    } finally {
      Application.ApplicationExit -= OnExit;
    }

    Assert.That(sequence, Is.EqualTo(new[] { "loop", "exit" }));
  }

  // --- MessageBox ----------------------------------------------------------------------------------

  [Test]
  public void The_default_button_and_options_reach_the_platform_box() {
    var backend = new HeadlessBackend { MessageBoxResult = DialogResult.No };
    MessageBox.UseOwnerDrawn = false;

    var result = MessageBox.Show(backend, null, "Save?", "App", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
      MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading);

    Assert.That(result, Is.EqualTo(DialogResult.No));
    Assert.That(backend.ExtendedMessageBoxes.Single(), Is.EqualTo(("Save?", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading)));
  }

  [Test]
  public void Without_a_default_button_or_options_the_plain_platform_box_is_asked() {
    var backend = new HeadlessBackend();
    MessageBox.UseOwnerDrawn = false;

    MessageBox.Show(backend, null, "Hi", "App", MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1, MessageBoxOptions.None);

    Assert.That(backend.ExtendedMessageBoxes, Is.Empty);
    Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1));
  }

  [Test]
  public void The_owner_drawn_box_focuses_the_default_button() {
    var backend = new HeadlessBackend();
    MessageBox.UseOwnerDrawn = true;
    MessageBoxForm? shown = null;
    MessageBox.ConfiguredForTest = form => {
      shown = form;
      backend.ModalAction = _ => form.AcceptButton!.PerformClick();
    };

    var result = MessageBox.Show(backend, null, "Discard?", "App", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning,
      MessageBoxDefaultButton.Button3, MessageBoxOptions.None);

    Assert.That(result, Is.EqualTo(DialogResult.Cancel));
    Assert.That(shown!.AcceptButton, Is.SameAs(shown.Buttons[2]));
  }

  // --- Control and Form ----------------------------------------------------------------------------

  [Test]
  public void ModifierKeys_MouseButtons_and_MousePosition_read_the_backend() {
    BackendRegistry.Register(new HeadlessBackend { ModifierKeys = Keys.Shift | Keys.Control, MouseButtons = MouseButtons.Right, CursorPosition = new Point(5, 7) });

    Assert.Multiple(() => {
      Assert.That(Control.ModifierKeys, Is.EqualTo(Keys.Shift | Keys.Control));
      Assert.That(Control.MouseButtons, Is.EqualTo(MouseButtons.Right));
      Assert.That(Control.MousePosition, Is.EqualTo(new Point(5, 7)));
    });
  }

  [Test]
  public void GetChildAtPoint_returns_the_topmost_child_and_skips_on_request() {
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var below = new Button { Bounds = new(0, 0, 100, 50) };
    var above = new Button { Bounds = new(50, 0, 100, 50), Visible = false };
    panel.Controls.Add(below);
    panel.Controls.Add(above);

    Assert.Multiple(() => {
      Assert.That(panel.GetChildAtPoint(new Point(60, 10)), Is.SameAs(above));
      Assert.That(panel.GetChildAtPoint(new Point(60, 10), GetChildAtPointSkip.Invisible), Is.SameAs(below));
      Assert.That(panel.GetChildAtPoint(new Point(190, 90)), Is.Null);
    });
  }

  [Test]
  public void ClientRectangle_is_the_client_area_at_the_origin() {
    var panel = new Panel { Bounds = new(30, 40, 200, 100), Padding = new(5) };
    var form = new Form { ClientSize = new(320, 240) };

    Assert.Multiple(() => {
      Assert.That(panel.ClientRectangle, Is.EqualTo(new Rectangle(0, 0, 200, 100)));
      Assert.That(form.ClientRectangle, Is.EqualTo(new Rectangle(0, 0, 320, 240)));
    });
  }

  // --- InputLanguage (#578) ------------------------------------------------------------------------

  [Test]
  public void Without_a_backend_the_input_language_is_the_current_culture() {
    var current = InputLanguage.CurrentInputLanguage;

    Assert.Multiple(() => {
      Assert.That(current.Culture, Is.EqualTo(System.Globalization.CultureInfo.CurrentCulture));
      Assert.That(InputLanguage.DefaultInputLanguage, Is.EqualTo(current));
      Assert.That(InputLanguage.InstalledInputLanguages, Is.EqualTo(new[] { current }));
      Assert.That(InputLanguage.FromCulture(current.Culture), Is.EqualTo(current));
    });
  }

  [Test]
  public void The_input_languages_come_from_the_backend_and_switching_reaches_it() {
    var german = new InputLanguage(System.Globalization.CultureInfo.InvariantCulture, "German", 0x0407);
    var english = new InputLanguage(System.Globalization.CultureInfo.InvariantCulture, "US", 0x0409);
    var backend = new HeadlessBackend { InputLanguage = german, DefaultInputLanguage = english };
    backend.InputLanguages.AddRange([english, german]);
    BackendRegistry.Register(backend);

    InputLanguage.CurrentInputLanguage = english;

    Assert.Multiple(() => {
      Assert.That(InputLanguage.CurrentInputLanguage, Is.SameAs(english));
      Assert.That(InputLanguage.DefaultInputLanguage, Is.SameAs(english));
      Assert.That(InputLanguage.InstalledInputLanguages, Is.EqualTo(new[] { english, german }));
      Assert.That(new InputLanguage(System.Globalization.CultureInfo.InvariantCulture, "German", 0x0407), Is.EqualTo(german));
      Assert.That(english, Is.Not.EqualTo(german));
    });
  }

  [Test]
  public void BringToFront_and_SendToBack_restack_the_siblings_and_their_peers() {
    var backend = new HeadlessBackend();
    var form = new Form();
    Button a = new() { Name = "a" }, b = new() { Name = "b" }, c = new() { Name = "c" };
    form.Controls.AddRange(a, b, c);
    form.RealizeWindow(backend);
    var window = (HeadlessWindowPeer)form.WindowPeer!;

    a.BringToFront();
    var front = form.Controls.Select(x => x.Name).ToArray();
    var peersFront = window.Children.Select(p => ((HeadlessPeer)p).Text).ToArray();
    a.SendToBack();

    Assert.Multiple(() => {
      Assert.That(front, Is.EqualTo(new[] { "b", "c", "a" }));
      Assert.That(peersFront[^1], Is.EqualTo(a.Text), "the native child sits on top");
      Assert.That(form.Controls.Select(x => x.Name), Is.EqualTo(new[] { "a", "b", "c" }));
      Assert.That(window.Children, Has.Count.EqualTo(3));
      Assert.That(a.IsHandleCreated && b.IsHandleCreated && c.IsHandleCreated, Is.True);
    });
  }

  [Test]
  public void Controls_Find_searches_by_name_ignoring_case_and_optionally_deep() {
    var form = new Form();
    var panel = new Panel { Name = "panel" };
    var inner = new Label { Name = "status" };
    var top = new Label { Name = "Status" };
    panel.Controls.Add(inner);
    form.Controls.Add(panel);
    form.Controls.Add(top);

    Assert.Multiple(() => {
      Assert.That(form.Controls.Find("status", false), Is.EqualTo(new Control[] { top }));
      Assert.That(form.Controls.Find("STATUS", true), Is.EqualTo(new Control[] { top, inner }));
      Assert.Throws<ArgumentException>(() => form.Controls.Find("", true));
    });
  }

  [Test]
  public void BeginInvoke_returns_a_result_EndInvoke_waits_for() {
    var backend = new HeadlessBackend();
    var form = new Form();
    IAsyncResult? result = null;
    var ran = false;
    backend.RunAction = () => result = form.BeginInvoke(() => ran = true);

    Application.Run(form, backend);

    Assert.That(result!.IsCompleted, Is.True);
    Assert.That(form.EndInvoke(result), Is.Null);
    Assert.That(ran, Is.True);
  }

  [Test]
  public void EndInvoke_rethrows_what_the_work_threw_when_ThreadException_handled_it_too() {
    var backend = new HeadlessBackend();
    var form = new Form();
    IAsyncResult? result = null;
    void Ignore(object sender, System.Threading.ThreadExceptionEventArgs e) { }
    backend.RunAction = () => result = form.BeginInvoke(() => throw new FormatException("bad"));
    Application.ThreadException += Ignore;
    try {
      Application.Run(form, backend);
    } finally {
      Application.ThreadException -= Ignore;
    }

    Assert.Throws<FormatException>(() => form.EndInvoke(result!));
  }

  // --- The members the wide corpus calls (#578) ---------------------------------------------------

  [Test]
  public void Right_and_Bottom_are_the_far_edges() {
    var button = new Button { Bounds = new(10, 20, 75, 23) };
    Assert.Multiple(() => {
      Assert.That(button.Right, Is.EqualTo(85));
      Assert.That(button.Bottom, Is.EqualTo(43));
    });
  }

  [Test]
  public void InvokeAsync_runs_the_work_on_the_loop_and_completes_with_its_result() {
    var backend = new HeadlessBackend();
    var form = new Form();
    Task? plain = null;
    Task<int>? value = null;
    Task? asynchronous = null;
    Task<string>? asynchronousValue = null;
    var ran = 0;
    backend.RunAction = () => {
      plain = form.InvokeAsync(() => ++ran);
      value = form.InvokeAsync(() => 42);
      asynchronous = form.InvokeAsync(async token => { await Task.Yield(); ++ran; });
      asynchronousValue = form.InvokeAsync(token => ValueTask.FromResult("done"));
    };

    Application.Run(form, backend);
    Task.WaitAll([plain!, value!, asynchronous!, asynchronousValue!], TimeSpan.FromSeconds(5));

    Assert.Multiple(() => {
      Assert.That(ran, Is.EqualTo(2));
      Assert.That(value!.Result, Is.EqualTo(42));
      Assert.That(asynchronousValue!.Result, Is.EqualTo("done"));
    });
  }

  [Test]
  public void InvokeAsync_with_a_cancelled_token_does_not_run_the_work() {
    var ran = false;
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();

    var task = new Button().InvokeAsync(() => ran = true, cancelled.Token);

    Assert.Multiple(() => {
      Assert.That(task.IsCanceled, Is.True);
      Assert.That(ran, Is.False);
    });
  }

  [Test]
  public void Invoke_and_BeginInvoke_pass_their_arguments_evaluated_at_the_call() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var seen = new List<string>();
    backend.RunAction = () => {
      var i = 1;
      form.BeginInvoke((int n) => seen.Add($"begin {n}"), i);
      i = 2;
      form.Invoke((string a, int b) => seen.Add($"{a} {b}"), "invoke", i);
      form.EndInvoke(form.BeginInvoke((int a, int b, int c) => seen.Add($"{a + b + c}"), 1, 2, 3));
    };

    Application.Run(form, backend);

    Assert.That(seen, Is.EqualTo(new[] { "begin 1", "invoke 2", "6" }));
  }

  [Test]
  public void FromHandle_finds_the_realized_control_of_a_native_handle() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var button = new Button();
    form.Controls.Add(button);
    Control? found = null, child = null, none = null;
    backend.RunAction = () => {
      found = Control.FromHandle(button.Handle);
      child = Control.FromChildHandle(button.Handle);
      none = Control.FromHandle(0);
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(found, Is.SameAs(button));
      Assert.That(child, Is.SameAs(button));
      Assert.That(none, Is.Null);
    });
  }

  [Test]
  public void MessageLoop_is_true_on_the_loop_thread_while_Run_is_active() {
    var backend = new HeadlessBackend();
    var during = false;
    var other = true;
    backend.RunAction = () => {
      during = Application.MessageLoop;
      other = Task.Run(() => Application.MessageLoop).Result;
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(during, Is.True);
      Assert.That(other, Is.False);
      Assert.That(Application.MessageLoop, Is.False);
      Assert.That(Application.RenderWithVisualStyles, Is.True);
    });
  }

  [Test]
  public void DefaultFont_and_MenuFont_are_the_theme_font() {
    Assert.Multiple(() => {
      Assert.That(Control.DefaultFont, Is.EqualTo(Application.SystemTheme.DefaultFont));
      Assert.That(SystemInformation.MenuFont, Is.EqualTo(Application.SystemTheme.DefaultFont));
    });
  }

  [Test]
  public void Invoke_of_a_function_returns_its_result() => Assert.That(new Button().Invoke(() => 42), Is.EqualTo(42));

  [Test]
  public void Show_Hide_and_Select_drive_visibility_and_focus() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var box = new TextBox();
    form.Controls.Add(box);
    form.RealizeWindow(backend);

    box.Hide();
    var hidden = box.Visible;
    box.Show();
    box.Select();

    Assert.That(hidden, Is.False);
    Assert.That(box.Visible, Is.True);
    Assert.That(((HeadlessPeer)box.Peer!).FocusRequested, Is.True);
  }

  [Test]
  public void Activate_brings_the_window_forward_and_Dispose_releases_it() {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Activate();
    form.RealizeWindow(backend);
    var window = (HeadlessWindowPeer)form.WindowPeer!;

    form.Activate();
    using (form) { }

    Assert.That(window.ActivateCount, Is.EqualTo(1));
    Assert.That(form.IsHandleCreated, Is.False);
  }

  [TestCase(true, CloseReason.ProgrammaticClosing)]
  [TestCase(false, CloseReason.UserClosing)]
  public void FormClosed_carries_the_close_reason(bool byCode, CloseReason expected) {
    var backend = new HeadlessBackend();
    var form = new Form();
    CloseReason? reason = null;
    form.FormClosed += (_, e) => reason = e.CloseReason;
    form.RealizeWindow(backend);
    var window = (HeadlessWindowPeer)form.WindowPeer!;

    if (byCode)
      form.Close();
    else
      window.Close();

    Assert.That(reason, Is.EqualTo(expected));
  }

  // --- Clipboard -----------------------------------------------------------------------------------

  [Test]
  public void The_clipboard_clears_and_carries_images() {
    var backend = new HeadlessBackend { ClipboardText = "x" };
    var image = new HeadlessImage(3, 2);
    bool? before = null, after = null;
    IImage? read = null;
    backend.RunAction = () => {
      before = Clipboard.ContainsImage();
      Clipboard.SetImage(image);
      after = Clipboard.ContainsImage();
      read = Clipboard.GetImage();
      Clipboard.Clear();
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That((before, after), Is.EqualTo(((bool?)false, (bool?)true)));
      Assert.That(read, Is.SameAs(image));
      Assert.That(backend.ClipboardClears, Is.EqualTo(1));
      Assert.That(backend.ClipboardText, Is.Null);
    });
  }

  [Test]
  public void SetDataObject_and_GetDataObject_speak_text_and_images() {
    var backend = new HeadlessBackend();
    IDataObject? read = null;
    backend.RunAction = () => {
      Clipboard.SetDataObject("hello", true);
      backend.ClipboardText = backend.ClipboardTexts[^1];
      read = Clipboard.GetDataObject();
      var data = new DataObject();
      data.SetText("again");
      Clipboard.SetDataObject(data);
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(read!.GetDataPresent(DataFormats.Text), Is.True);
      Assert.That(read.GetData(DataFormats.Text), Is.EqualTo("hello"));
      Assert.That(read.GetDataPresent(DataFormats.Bitmap), Is.False);
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "hello", "again" }));
    });
  }

  // --- Cursor.Current ------------------------------------------------------------------------------

  [Test]
  public void Cursor_Current_shows_everywhere_and_Default_gives_each_control_its_own_back() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var link = new Button { Cursor = Cursors.Hand };
    form.Controls.Add(link);
    form.RealizeWindow(backend);
    var peer = (HeadlessPeer)link.Peer!;

    Cursor.Current = Cursors.WaitCursor;
    var during = (Cursor.Current, peer.Cursor, ((HeadlessPeer)form.Peer!).Cursor);
    Cursor.Current = Cursors.Default;
    form.Close();

    Assert.That(during, Is.EqualTo((Cursors.Wait, Cursors.Wait, Cursors.Wait)));
    Assert.That(peer.Cursor, Is.SameAs(Cursors.Hand));
    Assert.That(Cursor.Current, Is.SameAs(Cursors.Default));
  }

  // --- Screen and SystemInformation -----------------------------------------------------------------

  [Test]
  public void Screen_lists_the_backends_monitors_primary_first_and_finds_by_point_and_control() {
    var left = new ScreenInfo(new(-1280, 0, 1280, 1024), new(-1280, 0, 1280, 984), false, "LEFT");
    var main = new ScreenInfo(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), true, "MAIN");
    BackendRegistry.Register(new HeadlessBackend { Screens = [left, main] });
    var form = new Form { Bounds = new(-900, 100, 400, 300) };

    Assert.Multiple(() => {
      Assert.That(Screen.AllScreens.Select(s => s.DeviceName), Is.EqualTo(new[] { "MAIN", "LEFT" }));
      Assert.That(Screen.PrimaryScreen.WorkingArea, Is.EqualTo(new Rectangle(0, 0, 1920, 1040)));
      Assert.That(Screen.FromPoint(new Point(-5, 5)).DeviceName, Is.EqualTo("LEFT"));
      Assert.That(Screen.FromPoint(new Point(5000, 5)).DeviceName, Is.EqualTo("MAIN"), "a point off every screen takes the nearest");
      Assert.That(Screen.FromControl(form).DeviceName, Is.EqualTo("LEFT"));
      Assert.That(SystemInformation.MonitorCount, Is.EqualTo(2));
      Assert.That(SystemInformation.VirtualScreen, Is.EqualTo(new Rectangle(-1280, 0, 3200, 1080)));
      Assert.That(SystemInformation.WorkingArea, Is.EqualTo(new Rectangle(0, 0, 1920, 1040)));
    });
  }

  [Test]
  public void Without_monitor_enumeration_there_is_one_screen_of_the_backends_size() {
    BackendRegistry.Register(new HeadlessBackend { ScreenSize = new(1024, 768) });

    var screen = Screen.PrimaryScreen;

    Assert.That((screen.Bounds, screen.WorkingArea, screen.Primary, Screen.AllScreens.Length),
      Is.EqualTo((new Rectangle(0, 0, 1024, 768), new Rectangle(0, 0, 1024, 768), true, 1)));
  }

  [Test]
  public void SystemInformation_asks_the_backend_and_falls_back_to_the_Windows_defaults() {
    var backend = new HeadlessBackend();
    backend.Metrics[SystemMetric.DoubleClickTime] = 400;
    backend.Metrics[SystemMetric.MouseButtonsSwapped] = 1;
    backend.Metrics[SystemMetric.DragWidth] = 8;
    BackendRegistry.Register(backend);

    Assert.Multiple(() => {
      Assert.That(SystemInformation.DoubleClickTime, Is.EqualTo(400));
      Assert.That(SystemInformation.MouseButtonsSwapped, Is.True);
      Assert.That(SystemInformation.DragSize, Is.EqualTo(new Size(8, 4)));
      Assert.That(SystemInformation.VerticalScrollBarWidth, Is.EqualTo(17));
      Assert.That(SystemInformation.CaptionHeight, Is.EqualTo(23));
      Assert.That(SystemInformation.BorderSize, Is.EqualTo(new Size(1, 1)));
      Assert.That(SystemInformation.ComputerName, Is.EqualTo(Environment.MachineName));
      Assert.That(SystemInformation.UserName, Is.EqualTo(Environment.UserName));
    });
  }

  // --- SendKeys -------------------------------------------------------------------------------------

  [TestCase("ab", "a↓ a↑ b↓ b↑")]
  [TestCase("{TAB}", "Tab↓ Tab↑")]
  [TestCase("+{TAB}", "ShiftKey↓ Tab↓ Tab↑ ShiftKey↑")]
  [TestCase("^c", "ControlKey↓ C↓ C↑ ControlKey↑")]
  [TestCase("+(ab)c", "ShiftKey↓ A↓ A↑ B↓ B↑ ShiftKey↑ c↓ c↑")]
  [TestCase("{LEFT 2}~", "Left↓ Left↑ Left↓ Left↑ Return↓ Return↑")]
  [TestCase("{+}{{}{}}", "+↓ +↑ {↓ {↑ }↓ }↑")]
  [TestCase("%{F4}", "Menu↓ F4↓ F4↑ Menu↑")]
  public void SendKeys_syntax_becomes_presses_and_releases(string keys, string expected) {
    var strokes = SendKeys.Parse(keys).Select(s => (s.Key == Keys.None ? s.Character.ToString() : s.Key.ToString()) + (s.Down ? "↓" : "↑"));

    Assert.That(string.Join(' ', strokes), Is.EqualTo(expected));
  }

  [TestCase("{")]
  [TestCase("(a")]
  [TestCase("a)")]
  [TestCase("{NOSUCHKEY}")]
  public void Invalid_SendKeys_syntax_is_refused(string keys) => Assert.Throws<ArgumentException>(() => SendKeys.Parse(keys));

  [Test]
  public void SendKeys_types_into_the_focused_text_box_and_tabs_on() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var first = new TextBox { TabIndex = 0 };
    var second = new TextBox { TabIndex = 1 };
    form.Controls.AddRange(first, second);
    backend.RunAction = () => {
      first.Focus();
      SendKeys.Send("hi{TAB}");
    };

    Application.Run(form, backend);

    Assert.That(first.Text, Is.EqualTo("hi"));
    Assert.That(form.ActiveControl, Is.SameAs(second));
  }

  [Test]
  public void SendKeys_leaves_a_focused_form_of_another_backend_alone() {
    var strayBox = new TextBox();
    var stray = new Form { Controls = { strayBox } };
    var box = new TextBox();
    var form = new Form { Controls = { box } };
    var backend = new HeadlessBackend();
    var typedWithoutFocus = (Form?)null;
    backend.RunAction = () => {
      // Opened last and focused: what a loop that ended with its form still open leaves behind (#1076).
      stray.RealizeWindow(new HeadlessBackend());
      strayBox.Focus();
      typedWithoutFocus = SendKeys.TargetForm();
      box.Focus();
      strayBox.Focus();
      SendKeys.Send("hi");
    };

    try {
      Application.Run(form, backend);

      Assert.Multiple(() => {
        Assert.That(strayBox.Focused, Is.True, "the stray form has a focused control");
        Assert.That(typedWithoutFocus, Is.SameAs(form));
        Assert.That(box.Text, Is.EqualTo("hi"));
        Assert.That(strayBox.Text, Is.Empty);
      });
    } finally {
      stray.Close();
    }
  }

  [Test]
  public void A_backend_that_synthesizes_keys_gets_them_all() {
    var backend = new HeadlessBackend { SynthesizesKeys = true };
    backend.RunAction = () => SendKeys.SendWait("^a");

    Application.Run(new Form(), backend);

    Assert.That(backend.SentKeys, Has.Count.EqualTo(4));
    Assert.That(backend.DoEventsCount, Is.EqualTo(1), "SendWait processes what was sent");
  }
}
