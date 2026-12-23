using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The #465 options and events against a real engine, shared by the WebView2 and WebKitGTK fixtures: two local
/// pages, the document script applied before the first loads and on change, a page navigation refused while
/// <see cref="WebView.AllowNavigation"/> is off, and <see cref="WebView.DocumentCompleted"/> and
/// <see cref="WebView.ProgressChanged"/> as each page loads.
/// </summary>
internal static class WebViewOptionsScenario {
  internal sealed class Outcome {
    public readonly List<WebViewNavigationFailedEventArgs> Failures = [];
    public readonly List<string> Completed = [];
    public readonly List<long> Progress = [];
    public readonly Dictionary<string, string> Results = [];
    public string First = string.Empty;
    public string Second = string.Empty;
    public string UrlAfterRefusedNavigation = string.Empty;
    public int CompletedAfterRefusedNavigation;
    public Exception? Unexpected;
    public bool Finished;
    public string Stage = "waiting for the first page";
  }

  /// <summary>Runs the scenario on <paramref name="backend"/>'s loop; gives up after 60 s.</summary>
  internal static Outcome Run(IPlatformBackend backend) {
    var outcome = new Outcome();
    var folder = Path.Combine(Path.GetTempPath(), "nf-webview-options-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    string Page(string name) {
      var path = Path.Combine(folder, name + ".htm");
      File.WriteAllText(path, $"<!doctype html><html><head><title>{name}</title></head><body><div style=\"height:5000px\">{name}</div></body></html>");
      return new Uri(path).AbsoluteUri;
    }

    outcome.First = Page("first");
    outcome.Second = Page("second");
    var view = new WebView { Dock = DockStyle.Fill, ScrollBarsEnabled = false, Url = outcome.First };
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);
    var started = false;

    async Task WaitFor(Func<bool> done) {
      for (var attempt = 0; attempt < 200 && !done(); ++attempt)
        await Task.Delay(50);
    }

    async Task Body() {
      try {
        outcome.Stage = "reading the first page's overflow";
        outcome.Results["overflow 1"] = await view.ExecuteScriptAsync("getComputedStyle(document.documentElement).overflow");

        outcome.Stage = "turning the script dialogs off on the shown page";
        view.ScriptDialogsEnabled = false;
        outcome.Results["confirm 1"] = await view.ExecuteScriptAsync("confirm('shown?')");

        outcome.Stage = "letting the page navigate while it may not";
        view.AllowNavigation = false;
        await view.ExecuteScriptAsync($"location.href = '{outcome.Second}'; 1");
        await Task.Delay(1500);
        outcome.UrlAfterRefusedNavigation = view.Url ?? string.Empty;
        outcome.CompletedAfterRefusedNavigation = outcome.Completed.Count;

        outcome.Stage = "navigating from the control";
        view.Navigate(outcome.Second);
        await WaitFor(() => outcome.Completed.Count >= 2);

        outcome.Stage = "reading the second page";
        outcome.Results["overflow 2"] = await view.ExecuteScriptAsync("getComputedStyle(document.documentElement).overflow");
        outcome.Results["confirm 2"] = await view.ExecuteScriptAsync("confirm('shown?')");
        outcome.Finished = true;
      } catch (Exception e) {
        outcome.Unexpected = e;
      } finally {
        Application.Exit();
      }
    }

    view.ProgressChanged += (_, e) => outcome.Progress.Add(e.CurrentProgress);
    view.DocumentCompleted += (_, e) => {
      outcome.Completed.Add(e.Url);
      if (started)
        return;

      started = true;
      _ = Body();
    };
    view.NavigationFailed += (_, e) => {
      outcome.Failures.Add(e);
      Application.Exit();
    };
    var watchdog = new Timer { Interval = 60_000 };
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
    Assert.That(outcome.Finished, Is.True, () => $"stopped while {outcome.Stage}; completed {string.Join(", ", outcome.Completed)}");
    Assert.That(outcome.Results.GetValueOrDefault("overflow 1"), Is.EqualTo("\"hidden\""), "the document script ran before the first page");
    Assert.That(outcome.Results.GetValueOrDefault("confirm 1"), Is.EqualTo("false"), "the shown page lost its dialogs");
    Assert.That(outcome.UrlAfterRefusedNavigation, Is.EqualTo(outcome.First), "the page's own navigation was refused");
    Assert.That(outcome.CompletedAfterRefusedNavigation, Is.EqualTo(1));
    Assert.That(outcome.Completed, Is.EqualTo(new[] { outcome.First, outcome.Second }), "once per top-level load");
    Assert.That(outcome.Results.GetValueOrDefault("overflow 2"), Is.EqualTo("\"hidden\""), "the document script ran in the next document");
    Assert.That(outcome.Results.GetValueOrDefault("confirm 2"), Is.EqualTo("false"));
    Assert.That(outcome.Progress, Is.Not.Empty);
    Assert.That(outcome.Progress[0], Is.Zero, "a load starts at 0");
    Assert.That(outcome.Progress[^1], Is.EqualTo(100), "and ends at 100");
  });
}
