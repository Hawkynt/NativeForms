using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544 on a real engine: a page posts a message, writes <c>window.status</c> and calls the host through
/// <c>window.external</c>, whose promise the host's answer settles.
/// </summary>
internal static partial class WebViewBridgeScenario {
  internal sealed class Outcome {
    public readonly List<string> Messages = [];
    public readonly List<string> Statuses = [];
    public string? EngineVersion;
    public Exception? Unexpected;
    public bool Finished;
  }

  [ScriptObject]
  internal sealed partial class Host {
    public int Add(int a, int b) => a + b;
  }

  private const string _Page = """
    <!doctype html><title>bridge</title>
    <script>
      function go() {
        window.nativeForms.postMessage('hello');
        window.status = 'busy';
        window.external.Add(2, 3).then(
          function (r) { window.nativeForms.postMessage('sum:' + r); },
          function (e) { window.nativeForms.postMessage('error:' + e.message); });
      }
    </script>
    """;

  /// <summary>Runs the scenario on <paramref name="backend"/>'s loop; gives up after 30 s.</summary>
  internal static Outcome Run(IPlatformBackend backend) {
    var outcome = new Outcome();
    var view = new WebView { Dock = DockStyle.Fill, ObjectForScripting = new Host() };
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);
    view.StatusTextChanged += (_, _) => outcome.Statuses.Add(view.StatusText);
    view.WebMessageReceived += (_, e) => {
      outcome.Messages.Add(e.Message);
      if (!e.Message.StartsWith("sum:", StringComparison.Ordinal) && !e.Message.StartsWith("error:", StringComparison.Ordinal))
        return;

      outcome.Finished = true;
      Application.Exit();
    };
    var started = false;
    view.Navigated += (_, _) => {
      if (started)
        return;

      started = true;
      outcome.EngineVersion = WebView.EngineVersion;
      _ = view.ExecuteScriptAsync("go(); 0").ContinueWith(t => outcome.Unexpected ??= t.Exception, TaskContinuationOptions.OnlyOnFaulted);
    };
    view.NavigateToString(_Page);

    var watchdog = new Timer { Interval = 30_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      Application.Exit();
    };
    watchdog.Start();
    Application.Run(form, backend);
    watchdog.Stop();
    return outcome;
  }

  internal static void Verify(Outcome outcome) {
    Assert.Multiple(() => {
      Assert.That(outcome.Unexpected, Is.Null, outcome.Unexpected?.ToString());
      Assert.That(outcome.Finished, Is.True, "no answer from window.external; messages: " + string.Join(" | ", outcome.Messages));
      Assert.That(outcome.Messages, Is.EqualTo(new[] { "hello", "sum:5" }), "the view's own messages stay out of WebMessageReceived");
      Assert.That(outcome.Statuses, Is.EqualTo(new[] { "busy" }));
      Assert.That(outcome.EngineVersion, Does.Match(@"^\d+(\.\d+)+"));
    });
  }
}
