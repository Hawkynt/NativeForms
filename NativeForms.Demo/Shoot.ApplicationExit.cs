namespace Hawkynt.NativeForms.Demo;

// Applications that end their first loop before the gallery's starts (#705): a login that gives up in Load, one that
// exits from a worker thread with an owned window open, and a dialog in the loop after those. Each is a loop of its
// own, so a platform that keeps a quit for the next loop, or never sees it, fails here instead of in an application.
internal static partial class Shoot {
  private const int _ExitLimitMilliseconds = 20_000;

  /// <summary>Runs the short applications, notes what each did and counts the failures.</summary>
  public static void ApplicationExits(Action<string> note, ref int failures) {
    // A loop that does not end cannot be asked to end: the process gives up instead, with the reason in the log.
    using var hung = new System.Threading.Timer(_ => {
      note("application exit: FAILED, a loop did not end");
      Environment.Exit(1);
    }, null, _ExitLimitMilliseconds, System.Threading.Timeout.Infinite);

    var events = new List<string>();
    var login = Recorded("login", events);
    login.Load += (_, _) => Application.Exit();
    Application.Run(login);
    Verdict("from Load", events, ["login closing ApplicationExitCall", "login closed ApplicationExitCall"], note, ref failures);

    events.Clear();
    var main = Recorded("main", events);
    var tool = Recorded("tool", events);
    main.Shown += (_, _) => {
      tool.Show(main);
      new Thread(Application.Exit) { IsBackground = true }.Start();
    };
    Application.Run(main);
    Verdict("from a worker thread", events, [
      "main closing ApplicationExitCall", "tool closing ApplicationExitCall",
      "main closed ApplicationExitCall", "tool closed ApplicationExitCall"], note, ref failures);

    events.Clear();
    var next = Recorded("next", []);
    var dialog = Recorded("dialog", []);
    var close = new Timer { Interval = 100 };
    close.Tick += (_, _) => {
      close.Stop();
      events.Add("dialog ran");
      dialog.DialogResult = DialogResult.OK;
    };
    dialog.Shown += (_, _) => close.Start();
    next.Shown += (_, _) => {
      events.Add("dialog answered " + dialog.ShowDialog(next));
      next.Close();
    };
    Application.Run(next);
    close.Dispose();
    Verdict("then a dialog in the next loop", events, ["dialog ran", "dialog answered OK"], note, ref failures);
  }

  private static Form Recorded(string name, List<string> events) {
    var form = new Form { Text = name, Width = 240, Height = 120, StartPosition = FormStartPosition.Manual, Location = new(40, 40) };
    form.FormClosing += (_, e) => events.Add($"{name} closing {e.CloseReason}");
    form.FormClosed += (_, e) => events.Add($"{name} closed {e.CloseReason}");
    return form;
  }

  private static void Verdict(string what, List<string> events, string[] expected, Action<string> note, ref int failures) {
    var passed = events.SequenceEqual(expected);
    if (!passed)
      ++failures;
    note($"application exit {what}: {(passed ? "as Windows Forms" : "FAILED")} [{string.Join(", ", events)}]");
  }
}
