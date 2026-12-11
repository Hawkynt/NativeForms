using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The #134 script and zoom checks against a real engine, shared by the WebView2 and WebKitGTK fixtures: a
/// generated page is shown on a form, then scripts run through <see cref="WebView.ExecuteScriptAsync"/> on the
/// running loop, the way an application awaits them.
/// </summary>
internal static class WebViewEngineScenario {
  internal sealed class Outcome {
    public readonly List<WebViewNavigationFailedEventArgs> Failures = [];
    public readonly Dictionary<string, string> Results = [];
    public Exception? Thrown;
    public Exception? Unexpected;
    public double WidthAtOne;
    public double WidthAtTwo;
    public bool Finished;
    public bool ResumedOnUiThread = true;
    public int Navigations;
    public string Title = string.Empty;
    public string Stage = "waiting for the page";
  }

  internal static readonly string[] Scripts = ["document.title", "1 + 1", "({ a: [1, 'x'] })", "undefined"];

  /// <summary>Runs the scenario on <paramref name="backend"/>'s loop; gives up after 30 s.</summary>
  internal static Outcome Run(IPlatformBackend backend) {
    var outcome = new Outcome();
    var view = new WebView { Dock = DockStyle.Fill };
    view.NavigateToString("<!doctype html><html><head><title>Scripted</title></head><body>x</body></html>");
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);
    var uiThread = Environment.CurrentManagedThreadId;
    var started = false;

    async Task Body() {
      try {
        foreach (var script in Scripts) {
          outcome.Stage = "running " + script;
          outcome.Results[script] = await view.ExecuteScriptAsync(script);
          outcome.ResumedOnUiThread &= Environment.CurrentManagedThreadId == uiThread;
        }

        outcome.Stage = "running a throwing script";
        try {
          await view.ExecuteScriptAsync("throw new Error('boom')");
        } catch (WebViewScriptException e) {
          outcome.Thrown = e;
        }

        outcome.Stage = "zooming";
        outcome.WidthAtOne = double.Parse(await view.ExecuteScriptAsync("window.innerWidth"), System.Globalization.CultureInfo.InvariantCulture);
        view.ZoomFactor = 2;
        for (var attempt = 0; attempt < 50; ++attempt) {
          // The engine applies the zoom on its own schedule; ask until the layout shows it.
          outcome.WidthAtTwo = double.Parse(await view.ExecuteScriptAsync("window.innerWidth"), System.Globalization.CultureInfo.InvariantCulture);
          if (outcome.WidthAtTwo < outcome.WidthAtOne * 0.75)
            break;

          await Task.Delay(100);
        }

        outcome.Finished = true;
      } catch (Exception e) {
        outcome.Unexpected = e;
      } finally {
        Application.Exit();
      }
    }

    view.DocumentTitleChanged += (_, _) => outcome.Title = view.DocumentTitle;
    view.Navigated += (_, _) => {
      ++outcome.Navigations;
      if (started)
        return;

      started = true;
      _ = Body();
    };
    view.NavigationFailed += (_, e) => {
      outcome.Failures.Add(e);
      Application.Exit();
    };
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

  /// <summary>The assertions every engine must pass.</summary>
  internal static void Verify(Outcome outcome) => Assert.Multiple(() => {
    Assert.That(outcome.Failures, Is.Empty, () => $"{outcome.Failures[0].Error} {outcome.Failures[0].NativeStatus}");
    Assert.That(outcome.Unexpected, Is.Null, () => outcome.Unexpected!.ToString());
    Assert.That(outcome.Finished, Is.True, () => $"stopped while {outcome.Stage}; {outcome.Navigations} navigation(s), title '{outcome.Title}'");
    Assert.That(outcome.Results.GetValueOrDefault("document.title"), Is.EqualTo("\"Scripted\""));
    Assert.That(outcome.Results.GetValueOrDefault("1 + 1"), Is.EqualTo("2"));
    Assert.That(outcome.Results.GetValueOrDefault("({ a: [1, 'x'] })")?.Replace(" ", string.Empty), Is.EqualTo("{\"a\":[1,\"x\"]}"));
    Assert.That(outcome.Results.GetValueOrDefault("undefined"), Is.EqualTo("null"));
    Assert.That(outcome.ResumedOnUiThread, Is.True, "every await resumed on the UI thread");
    Assert.That(outcome.Thrown?.Message, Does.Contain("boom"));
    Assert.That(outcome.WidthAtOne, Is.GreaterThan(0));
    Assert.That(outcome.WidthAtTwo, Is.LessThan(outcome.WidthAtOne * 0.75), "zoom 2 halves the CSS viewport");
  });
}
