using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #134 behaviour 9: the GTK peer drives a real WebKitGTK. Ignored off Linux, without a display, and where
/// WebKitGTK is not installed; otherwise a local page is loaded on a shown form and the engine's report checked.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkWebViewTests {
  [Test]
  public void Given_a_local_page_when_loaded_then_Navigated_fires_and_DocumentTitle_follows_the_title_element() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    var folder = Path.Combine(Path.GetTempPath(), "nf-webkit-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    var path = Path.Combine(folder, "page.htm");
    File.WriteAllText(path, "<!doctype html><html><head><title>WebKit page</title></head><body>hi</body></html>");
    var url = new Uri(path).AbsoluteUri;

    var view = new WebView { Dock = DockStyle.Fill, Url = url };
    var form = new Form { Width = 500, Height = 400 };
    form.Controls.Add(view);
    var navigated = new List<string>();
    var failures = new List<WebViewNavigationFailedEventArgs>();
    // Application.Exit closes the form, which releases the native widget: read it while the page shows.
    var nativeWidget = false;
    void ExitWhenLoaded() {
      if (navigated.Count > 0 && view.DocumentTitle == "WebKit page" || failures.Count > 0) {
        nativeWidget = view.IsNativeWidget;
        Application.Exit();
      }
    }

    view.Navigated += (_, e) => {
      navigated.Add(e.Url);
      ExitWhenLoaded();
    };
    view.DocumentTitleChanged += (_, _) => ExitWhenLoaded();
    view.NavigationFailed += (_, e) => {
      failures.Add(e);
      ExitWhenLoaded();
    };
    var watchdog = new Timer { Interval = 30_000 };
    watchdog.Tick += (_, _) => {
      watchdog.Stop();
      Application.Exit();
    };
    watchdog.Start();

    Application.Run(form, backend);
    watchdog.Stop();

    Assert.Multiple(() => {
      Assert.That(failures, Is.Empty, () => $"{failures[0].Error} {failures[0].NativeStatus}");
      Assert.That(nativeWidget, Is.True);
      Assert.That(navigated, Is.EqualTo(new[] { url }));
      Assert.That(view.DocumentTitle, Is.EqualTo("WebKit page"));
    });
  }

  [Test]
  public void Given_a_loaded_page_then_scripts_answer_JSON_a_throw_faults_and_the_zoom_reaches_the_layout() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    WebViewEngineScenario.Verify(WebViewEngineScenario.Run(backend));
  }

  [Test]
  public void Given_the_Windows_Forms_options_then_the_document_script_navigation_control_and_load_events_work_on_the_engine() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    WebViewOptionsScenario.Verify(WebViewOptionsScenario.Run(backend));
  }

  [Test]
  public void Given_a_request_with_a_body_and_headers_then_the_server_receives_them() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    WebViewRequestScenario.Verify(WebViewRequestScenario.Run(backend));
  }

  [Test]
  public void Given_the_script_bridge_then_messages_status_and_window_external_reach_the_host() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    WebViewBridgeScenario.Verify(WebViewBridgeScenario.Run(backend));
  }

  [Test]
  public void Given_the_HTML_document_objects_then_they_read_change_and_hear_the_page() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: WebKitGTK needs a real display.");

    var backend = new GtkBackend();
    if (!backend.IsWebViewAvailable)
      Assert.Ignore("WebKitGTK (libwebkit2gtk-4.1 or -4.0) is not installed.");

    WebViewDomScenario.Verify(WebViewDomScenario.Run(backend));
  }

  [TestCase("WebKitNetworkError", 302, WebViewError.Aborted)]
  [TestCase("WebKitNetworkError", 399, WebViewError.Unknown)]
  [TestCase("g-resolver-error-quark", 0, WebViewError.HostNotFound)]
  [TestCase("g-tls-error-quark", 3, WebViewError.Certificate)]
  [TestCase("", 0, WebViewError.Unknown)]
  public void GError_domains_fold_into_the_toolkit_kinds(string domain, int code, WebViewError expected)
      => Assert.That(GtkWebViewPeer.MapError(domain, code), Is.EqualTo(expected));
}
