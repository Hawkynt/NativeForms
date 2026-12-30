using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// <c>--runtime-check FILE</c>: uses the runtime services of this machine's backend (event loop, screens, input state,
/// clipboard, <c>SendKeys</c>, message filters, <c>WndProc</c>, exceptions in callbacks, disposal) from inside a running
/// window and writes one line per check to that file, <c>ok NAME</c> or <c>failed NAME: reason</c>.
/// </summary>
/// <remarks>
/// <c>CocoaRuntimeServicesTests</c> starts this on macOS (#578), where AppKit works only on the process's main thread,
/// which a test runner's thread is not. It runs on GTK 3 as well.
/// </remarks>
internal static partial class RuntimeCheck {
  private const int WM_KEYDOWN = 0x0100;

  /// <summary>Every check, in the order it runs.</summary>
  public static IReadOnlyList<(string Name, Action<State> Run)> Checks { get; } = [
    ("loop: Idle is raised", static s => Expect(s.IdleCount > 0, "Idle was never raised")),
    ("loop: Activated is raised", static s => Expect(s.Activated > 0, "the form never became active")),
    ("loop: DoEvents runs posted work", static s => {
      var ran = false;
      s.Form.BeginInvoke(() => ran = true);
      Application.DoEvents();
      Expect(ran, "the posted action did not run");
    }),
    ("loop: Invoke from another thread runs on the UI thread", static s => {
      var ui = Environment.CurrentManagedThreadId;
      var seen = 0;
      var worker = Task.Run(() => s.Form.Invoke(() => seen = Environment.CurrentManagedThreadId));
      var deadline = Environment.TickCount64 + 10000;
      while (!worker.IsCompleted && Environment.TickCount64 < deadline)
        Application.DoEvents();
      Expect(worker.IsCompletedSuccessfully && seen == ui, $"ran on thread {seen}, the UI thread is {ui}");
    }),
    ("loop: a tick lets the waiting keys go first and does not pile up", static s => {
      s.Box.Text = "";
      s.Box.Focus();
      Application.DoEvents();
      List<string> order = [];
      using var timer = new Timer { Interval = 250 };
      timer.Tick += (_, _) => order.Add($"tick after \"{s.Box.Text}\"");
      timer.Start();
      SendKeys.Send("ab");
      Thread.Sleep(900);
      Application.DoEvents();
      // GTK handles its timeouts and events in turn, so there the tick may come between the keys.
      Expect(order.Count == 1 && (!OperatingSystem.IsMacOS() || order[0] == "tick after \"ab\""), string.Join(", ", order));
    }),
    ("screens: the primary screen holds its working area", static _ => {
      var primary = Screen.PrimaryScreen;
      Expect(Screen.AllScreens.Length > 0 && Screen.AllScreens[0].Primary, "the primary screen is not first");
      Expect(primary.WorkingArea is { Width: > 0, Height: > 0 } && primary.Bounds.Contains(primary.WorkingArea), $"{primary.WorkingArea} in {primary.Bounds}");
    }),
    ("screens: the form is on one", static s => Expect(Screen.FromControl(s.Form).Bounds.IntersectsWith(s.Form.Bounds), $"{s.Form.Bounds}")),
    ("input: the double-click time is known", static _ => Expect(SystemInformation.DoubleClickTime is > 0 and < 10000, $"{SystemInformation.DoubleClickTime}")),
    ("input: nothing is held down", static _ => Expect(Control.ModifierKeys == Keys.None && Control.MouseButtons == MouseButtons.None, $"{Control.ModifierKeys}, {Control.MouseButtons}")),
    ("input: Caps Lock is off", static _ => Expect(!Control.IsKeyLocked(Keys.CapsLock), "it reads as on")),
    ("input: the pointer is on a screen", static _ => Expect(Screen.AllScreens.Any(static s => Rectangle.Inflate(s.Bounds, 1, 1).Contains(Control.MousePosition)), $"{Control.MousePosition}")),
    ("input: the input language is known", static _ => Expect(InputLanguage.CurrentInputLanguage.Culture is not null, "no culture")),
    ("clipboard: text", static _ => {
      Clipboard.SetText("Grüße, 世界");
      Expect(Clipboard.GetText() == "Grüße, 世界", $"\"{Clipboard.GetText()}\"");
    }),
    ("clipboard: an image", static _ => {
      var pixels = new int[4 * 3];
      Array.Fill(pixels, unchecked((int)0xFF3366CC));
      using var image = Application.Current!.CreateImage(4, 3, pixels);
      Clipboard.SetImage(image);
      using var read = Clipboard.GetImage();
      Expect(read is { Width: 4, Height: 3 }, read is null ? "none came back" : $"{read.Width}x{read.Height}");
    }),
    ("clipboard: every part of a data object", static _ => {
      var data = new DataObject();
      data.SetText("plain");
      data.SetText(@"{\rtf1 rich}", TextDataFormat.Rtf);
      data.SetData("Custom", new byte[] { 1, 2, 3 });
      Clipboard.SetDataObject(data);
      Expect(Clipboard.GetText() == "plain", $"text \"{Clipboard.GetText()}\"");
      Expect(Clipboard.GetText(TextDataFormat.Rtf) == @"{\rtf1 rich}", $"RTF \"{Clipboard.GetText(TextDataFormat.Rtf)}\"");
      Expect(Application.Current!.GetClipboardFormat("Custom") is [1, 2, 3], "the custom format is missing");
    }),
    ("clipboard: files", static _ => {
      Clipboard.SetFileDropList(["/tmp/one file.txt", "/tmp/two.txt"]);
      var files = Application.Current!.GetClipboardFiles() ?? [];
      Expect(files is ["/tmp/one file.txt", "/tmp/two.txt"], string.Join(", ", files));
    }),
    ("clipboard: Clear empties it", static _ => {
      Clipboard.Clear();
      Expect(!Clipboard.ContainsText() && !Clipboard.ContainsImage(), "something is left");
    }),
    ("SendKeys: types into a native text box", static s => Expect(s.Type("ok") == "ok", $"\"{s.Box.Text}\"")),
    ("SendKeys: Shift types the capital", static s => Expect(s.Type("+ab") == "Ab", $"\"{s.Box.Text}\"")),
    ("SendKeys: Control+A selects all", static s => {
      s.Type("ab");
      SendKeys.SendWait("^a{DEL}");
      Expect(s.Box.Text.Length == 0, $"\"{s.Box.Text}\"");
    }),
    ("SendKeys: Control+C, X and V copy, cut and paste", static s => {
      Clipboard.Clear();
      s.Type("ab^a^c");
      Expect(Clipboard.GetText() == "ab", $"copied \"{Clipboard.GetText()}\"");
      SendKeys.SendWait("{RIGHT}^v"); // End scrolls on a Mac; Right leaves the selection at its end everywhere
      Expect(s.Box.Text == "abab", $"pasted to \"{s.Box.Text}\"");
      SendKeys.SendWait("^a^x");
      Expect(s.Box.Text.Length == 0 && Clipboard.GetText() == "abab", $"cut \"{Clipboard.GetText()}\" and left \"{s.Box.Text}\"");
    }),
    ("SendKeys: Control+Z undoes typing", static s => {
      s.Type("ab");
      SendKeys.SendWait("^z");
      Expect(s.Box.Text != "ab", "nothing was undone");
    }),
    ("SendKeys: a password is not copied", static s => {
      using var secret = new TextBox { Bounds = new(10, 100, 200, 24), UseSystemPasswordChar = true };
      s.Form.Controls.Add(secret);
      secret.Text = "secret";
      secret.Focus();
      Application.DoEvents();
      Clipboard.SetText("before");
      SendKeys.SendWait("^a^c^x");
      Expect(Clipboard.GetText() == "before" && secret.Text == "secret", $"\"{Clipboard.GetText()}\" on the clipboard, \"{secret.Text}\" left");
    }),
    ("messages: a filter sees and swallows a key", static s => {
      var filter = new Swallow();
      Application.AddMessageFilter(filter);
      try {
        s.Type("xy");
      } finally {
        Application.RemoveMessageFilter(filter);
      }
      Expect(filter.Seen > 0, "no WM_KEYDOWN arrived");
      Expect(s.Box.Text == "y", $"\"{s.Box.Text}\", the x should be swallowed");
    }),
    ("messages: WndProc of a native control sees its keys", static s => {
      s.Box.KeyDowns = 0;
      s.Type("z");
      Expect(s.Box.KeyDowns > 0, "no WM_KEYDOWN arrived");
    }),
    ("messages: WndProc of an owner-drawn control sees its keys", static s => {
      s.Canvas.Focus();
      Application.DoEvents();
      SendKeys.SendWait("q");
      Expect(s.Canvas.KeyDowns > 0, "no WM_KEYDOWN arrived");
    }),
    ("exceptions: ThreadException gets one thrown in a callback", static s => {
      var caught = 0;
      void OnException(object? sender, ThreadExceptionEventArgs e) => caught += e.Exception.Message == "thrown on purpose" ? 1 : 0;
      using var timer = new Timer { Interval = 20 };
      timer.Tick += (_, _) => {
        timer.Stop();
        throw new InvalidOperationException("thrown on purpose");
      };
      Application.ThreadException += OnException;
      try {
        timer.Start();
        Wait(() => caught > 0);
      } finally {
        Application.ThreadException -= OnException;
      }
      Expect(caught == 1, $"raised {caught} times");
    }),
    ("graphics: CreateGraphics measures", static s => {
      using var graphics = s.Canvas.CreateGraphics();
      var size = graphics.MeasureText("Measure", s.Canvas.Font);
      Expect(size is { Width: > 0, Height: > 0 }, $"{size}");
    }),
    ("cursor: Current can be set", static _ => {
      Cursor.Current = Cursors.WaitCursor;
      Application.DoEvents();
      Cursor.Current = Cursors.Default;
    }),
    ("dispose: a control leaves its form", static s => {
      var label = new Label { Text = "gone" };
      s.Form.Controls.Add(label);
      Application.DoEvents();
      label.Dispose();
      Expect(label.IsDisposed && !s.Form.Controls.Contains(label), "it is still there");
    }),
    .. Widgets,
    .. Views,
  ];

  /// <summary>What the checks work on.</summary>
  internal sealed class State {
    public readonly Form Form = new() { Text = "Runtime check", Width = 360, Height = 220 };
    public readonly KeyTextBox Box = new() { Bounds = new(10, 10, 200, 24) };
    public readonly KeyCanvas Canvas = new() { Bounds = new(10, 50, 200, 40) };
    public int IdleCount;
    public int Activated;

    /// <summary>The native box's text after <paramref name="keys"/> were typed into the emptied box.</summary>
    public string Type(string keys) {
      this.Box.Text = "";
      this.Box.Focus();
      Application.DoEvents();
      SendKeys.SendWait(keys);
      return this.Box.Text;
    }
  }

  /// <summary>A native text box that counts the <c>WM_KEYDOWN</c>s its <c>WndProc</c> gets.</summary>
  internal sealed class KeyTextBox : TextBox {
    public int KeyDowns;

    protected override void WndProc(ref Message m) {
      if (m.Msg == WM_KEYDOWN)
        ++this.KeyDowns;
      base.WndProc(ref m);
    }
  }

  /// <summary>An owner-drawn control that counts the <c>WM_KEYDOWN</c>s its <c>WndProc</c> gets.</summary>
  internal sealed class KeyCanvas : OwnerDrawnControl {
    public int KeyDowns;

    protected override bool Focusable => true;

    protected override void WndProc(ref Message m) {
      if (m.Msg == WM_KEYDOWN)
        ++this.KeyDowns;
      base.WndProc(ref m);
    }
  }

  private sealed class Swallow : IMessageFilter {
    public int Seen;

    public bool PreFilterMessage(ref Message m) => m.Msg == WM_KEYDOWN && ++this.Seen > 0 && (Keys)(int)m.WParam == Keys.X;
  }

  private static void Expect(bool condition, string detail) {
    if (!condition)
      throw new InvalidOperationException(detail);
  }

  private static void Wait(Func<bool> done) {
    var deadline = Environment.TickCount64 + 5000;
    while (!done() && Environment.TickCount64 < deadline) {
      Application.DoEvents();
      Thread.Sleep(5);
    }
  }

  /// <summary>Runs every check and writes its result to <paramref name="file"/>; the exit code is 1 when one failed.</summary>
  public static int Run(string file) {
    File.WriteAllText(file, string.Empty);
    var state = new State();
    var failures = 0;
    void Report(string name, Exception? failure) {
      if (failure is not null)
        ++failures;
      var line = failure is null ? "ok " + name : $"failed {name}: {failure.GetType().Name} {failure.Message.ReplaceLineEndings(" ")}";
      Console.WriteLine(line);
      File.AppendAllText(file, line + "\n");
    }

    void OnIdle(object? sender, EventArgs e) => ++state.IdleCount;
    state.Form.Controls.Add(state.Box);
    state.Form.Controls.Add(state.Canvas);
    state.Form.Activated += (_, _) => ++state.Activated;
    var exits = 0;
    Application.ApplicationExit += (_, _) => ++exits;

    // Once the platform has shown and activated the window and the loop has been idle, however long a busy machine
    // takes; the first two checks say which of them never came.
    var deadline = 0L;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      if ((state.IdleCount == 0 || state.Activated == 0) && Environment.TickCount64 < deadline) {
        if (state.Activated == 0)
          state.Form.Activate();
        return;
      }

      timer.Stop();
      foreach (var (name, run) in Checks)
        try {
          run(state);
          Report(name, null);
        } catch (Exception exception) {
          Report(name, exception);
        }

      Application.Idle -= OnIdle;
      state.Form.Close();
    };
    state.Form.Load += (_, _) => {
      Application.Idle += OnIdle;
      deadline = Environment.TickCount64 + 60000;
      timer.Start();
    };
    Application.Run(state.Form);
    Report(Exit, exits == 1 && Application.OpenForms.Count == 0 ? null : new InvalidOperationException($"ApplicationExit {exits} times, {Application.OpenForms.Count} forms open"));
    return failures == 0 ? 0 : 1;
  }

  /// <summary>The check after the loop ended.</summary>
  public const string Exit = "loop: closing the main form ends it";
}
