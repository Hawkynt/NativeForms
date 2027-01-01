using System.Net;
using System.Net.Sockets;
using System.Text;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544 on a real engine: <see cref="WebView.Navigate(string, byte[], string)"/> against a local HTTP server that
/// answers with the method, the body and a header it received, as the page's title.
/// </summary>
internal static class WebViewRequestScenario {
  internal sealed class Outcome {
    public readonly List<string> Titles = [];
    public readonly List<string> Navigated = [];
    public Exception? Unexpected;
    public bool Finished;
    public string Stage = "waiting for the page";
  }

  /// <summary>Runs the scenario on <paramref name="backend"/>'s loop; gives up after 30 s.</summary>
  internal static Outcome Run(IPlatformBackend backend) {
    var outcome = new Outcome();
    var probe = new TcpListener(IPAddress.Loopback, 0);
    probe.Start();
    var port = ((IPEndPoint)probe.LocalEndpoint).Port;
    probe.Stop();
    var root = $"http://127.0.0.1:{port}/";
    using var server = new HttpListener();
    server.Prefixes.Add(root);
    server.Start();
    _ = Task.Run(() => Serve(server));

    var view = new WebView { Dock = DockStyle.Fill };
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);
    view.NavigateToString("<!doctype html><title>start</title>");

    async Task<string> Load(Action navigate) {
      var loaded = new TaskCompletionSource<bool>();
      void Done(object? sender, WebViewNavigatedEventArgs e) => loaded.TrySetResult(true);
      view.DocumentCompleted += Done;
      navigate();
      await loaded.Task;
      view.DocumentCompleted -= Done;
      var title = await view.ExecuteScriptAsync("document.title");
      return System.Text.Json.JsonDocument.Parse(title).RootElement.GetString() ?? string.Empty;
    }

    async Task Body() {
      try {
        outcome.Stage = "a GET with a header";
        outcome.Titles.Add(await Load(() => view.Navigate(root + "get", null, "X-Test: yes\r\n")));
        outcome.Stage = "a POST of form fields";
        outcome.Titles.Add(await Load(() => view.Navigate(root + "post", Encoding.ASCII.GetBytes("a=1&b=x+y"), "Content-Type: application/x-www-form-urlencoded\r\n")));
        outcome.Finished = true;
      } catch (Exception e) {
        outcome.Unexpected = e;
      } finally {
        Application.Exit();
      }
    }

    // The start page's DocumentCompleted follows its Navigated: starting on Navigated, the first Load would take it.
    var started = false;
    view.Navigated += (_, e) => {
      if (started)
        outcome.Navigated.Add(e.Url);
    };
    void Start(object? sender, WebViewNavigatedEventArgs e) {
      view.DocumentCompleted -= Start;
      started = true;
      _ = Body();
    }

    view.DocumentCompleted += Start;
    view.NavigationFailed += (_, e) => {
      outcome.Unexpected = new InvalidOperationException($"{e.Url}: {e.Error} {e.NativeStatus}");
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
    server.Stop();
    return outcome;
  }

  /// <summary>Answers every request with a page titled by its method, its <c>X-Test</c> header and its body.</summary>
  private static async Task Serve(HttpListener server) {
    while (server.IsListening) {
      HttpListenerContext context;
      try {
        context = await server.GetContextAsync();
      } catch (Exception) {
        return;
      }

      string body;
      using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
        body = await reader.ReadToEndAsync();
      var title = $"{context.Request.HttpMethod} {context.Request.Headers["X-Test"]} {body}".Trim();
      var page = Encoding.UTF8.GetBytes($"<!doctype html><html><head><title>{WebUtility.HtmlEncode(title)}</title></head><body>ok</body></html>");
      context.Response.ContentType = "text/html; charset=utf-8";
      context.Response.ContentLength64 = page.Length;
      await context.Response.OutputStream.WriteAsync(page);
      context.Response.Close();
    }
  }

  internal static void Verify(Outcome outcome) {
    Assert.Multiple(() => {
      Assert.That(outcome.Unexpected, Is.Null, outcome.Unexpected?.ToString());
      Assert.That(outcome.Finished, Is.True, "stalled at: " + outcome.Stage);
      Assert.That(outcome.Titles, Is.EqualTo(new[] { "GET yes", "POST a=1&b=x+y" }));
      Assert.That(outcome.Navigated, Has.None.EqualTo("about:blank"), "the page that posts the body on WebKitGTK is not reported");
    });
  }
}
