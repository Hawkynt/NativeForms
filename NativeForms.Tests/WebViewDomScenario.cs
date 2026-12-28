using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544 on a real engine: WinForms' HTML document objects from the compatibility package read and change a page,
/// call its script and hear its events.
/// </summary>
internal static class WebViewDomScenario {
  internal sealed class Outcome {
    public readonly List<string> Facts = [];
    public Exception? Unexpected;
    public bool Finished;
  }

  private const string _Page = """
    <!doctype html><html><head><title>dom</title>
    <script>function add(a, b) { return a + b; }</script></head>
    <body><input id="name" name="who" value="Ann"><a id="link">go</a><ul id="list"><li>a</li><li>b</li></ul></body></html>
    """;

  /// <summary>Runs the scenario on <paramref name="backend"/>'s loop; gives up after 30 s.</summary>
  internal static Outcome Run(IPlatformBackend backend) {
    var outcome = new Outcome();
    var view = new WebView { Dock = DockStyle.Fill };
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);

    async Task Body() {
      try {
        var document = view.Document ?? throw new InvalidOperationException("no document");
        var name = document.GetElementById("name") ?? throw new InvalidOperationException("no #name");
        outcome.Facts.Add("title " + document.Title);
        outcome.Facts.Add("tag " + name.TagName);
        outcome.Facts.Add("value " + name.GetAttribute("value"));
        name.SetAttribute("value", "Bob");
        outcome.Facts.Add("set " + name.GetAttribute("value"));
        outcome.Facts.Add("items " + document.GetElementById("list")!.Children.Count);
        var item = document.CreateElement("li")!;
        item.InnerText = "c";
        document.GetElementById("list")!.AppendChild(item);
        outcome.Facts.Add("after " + document.GetElementById("list")!.Children.Count + " " + document.GetElementById("list")!.Children[2].InnerText);
        outcome.Facts.Add("sum " + document.InvokeScript("add", [2, 3]));
        outcome.Facts.Add("same " + (document.GetElementById("name") == name));
        outcome.Facts.Add("parent " + name.Parent!.TagName);

        var clicked = new TaskCompletionSource<HtmlElementEventArgs>();
        var link = document.GetElementById("link")!;
        link.Click += (_, e) => {
          outcome.Facts.Add("heard " + link.InnerText); // a handler asks the page as well
          clicked.TrySetResult(e);
        };
        link.InvokeMember("click");
        var e = await clicked.Task;
        outcome.Facts.Add("click " + e.EventType);
        outcome.Finished = true;
      } catch (Exception e) {
        outcome.Unexpected = e;
      } finally {
        Application.Exit();
      }
    }

    var started = false;
    view.DocumentCompleted += (_, _) => {
      if (started)
        return;

      started = true;
      _ = Body();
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
      Assert.That(outcome.Finished, Is.True, "stalled after: " + string.Join(" | ", outcome.Facts));
      Assert.That(outcome.Facts, Is.EqualTo(new[] {
        "title dom", "tag INPUT", "value Ann", "set Bob", "items 2", "after 3 c", "sum 5", "same True", "parent BODY", "heard go", "click click",
      }));
    });
  }
}
