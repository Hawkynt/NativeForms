using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #134 behaviour 8: the Win32 peer drives a real WebView2 runtime. Ignored where no runtime is installed;
/// everywhere else it loads a local page and checks the engine reported it, its title and its history.
/// </summary>
[TestFixture]
[NonParallelizable]
[Apartment(ApartmentState.STA)]
public sealed partial class Win32WebViewTests {
  private const uint _PmRemove = 0x0001;

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool PeekMessageW(NativeMethods.MSG* msg, nint hwnd, uint min, uint max, uint remove);

  private string _folder = null!;
  private Win32PopupPeer _surface = null!;

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts the real WebView2 engine.");

    if (!new Win32Backend().IsWebViewAvailable)
      Assert.Ignore("No WebView2 runtime is installed.");

    _folder = Path.Combine(Path.GetTempPath(), "nf-webview-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
    WebViewEnvironment.UserDataFolder = Path.Combine(_folder, "profile");
    _surface = new Win32PopupPeer(0);
    _surface.ShowAt(new Point(100, 100), new Size(400, 300));
  }

  [TearDown]
  public void Close() {
    _surface?.Dispose();
    WebViewEnvironment.UserDataFolder = null;
  }

  /// <summary>Pumps this thread's messages until <paramref name="done"/> holds or the time runs out.</summary>
  private static unsafe bool PumpUntil(Func<bool> done, int milliseconds = 30_000) {
    var clock = Stopwatch.StartNew();
    while (!done()) {
      if (clock.ElapsedMilliseconds > milliseconds)
        return false;

      NativeMethods.MSG msg;
      while (PeekMessageW(&msg, 0, 0, 0, _PmRemove)) {
        NativeMethods.TranslateMessage(in msg);
        NativeMethods.DispatchMessageW(in msg);
      }

      Thread.Sleep(5);
    }

    return true;
  }

  private string Page(string name, string title) {
    var path = Path.Combine(_folder, name);
    File.WriteAllText(path, $"<!doctype html><html><head><title>{title}</title></head><body>{title}</body></html>");
    return new Uri(path).AbsoluteUri;
  }

  [Test]
  public void Given_a_local_page_when_navigated_then_Navigated_fires_and_DocumentTitle_follows_the_title_element() {
    var url = this.Page("one.htm", "First page");
    var peer = (WebViewPeer)new Win32Backend().CreateWebView()!;
    var navigated = new List<string>();
    WebViewNavigationFailedEventArgs? failure = null;
    peer.Navigated += (_, e) => navigated.Add(e.Url);
    peer.NavigationFailed += (_, e) => failure = e;
    _surface.AddChild(peer);
    peer.SetBounds(new Rectangle(0, 0, 400, 300));

    peer.Navigate(url); // buffered: the controller is still being created
    var loaded = PumpUntil(() => navigated.Count > 0 && peer.DocumentTitle == "First page" || failure is not null);

    try {
      Assert.Multiple(() => {
        Assert.That(failure, Is.Null, () => $"{failure!.Error} 0x{failure.NativeStatus:X8}");
        Assert.That(loaded, Is.True, "the engine reported the page within the time limit");
        Assert.That(peer.IsEngineReady, Is.True);
        Assert.That(navigated, Is.EqualTo(new[] { url }));
        Assert.That(peer.DocumentTitle, Is.EqualTo("First page"));
        Assert.That(peer.CanGoBack, Is.False);
      });
    } finally {
      peer.Dispose();
    }
  }

  [Test]
  public void Given_two_pages_then_the_history_goes_back_and_a_cancelled_navigation_stays_put() {
    var first = this.Page("a.htm", "A");
    var second = this.Page("b.htm", "B");
    var blocked = this.Page("c.htm", "C");
    var peer = (WebViewPeer)new Win32Backend().CreateWebView()!;
    var navigated = new List<string>();
    peer.Navigated += (_, e) => navigated.Add(e.Url);
    peer.Navigating += (_, e) => e.Cancel = e.Url == blocked;
    _surface.AddChild(peer);
    peer.SetBounds(new Rectangle(0, 0, 400, 300));

    try {
      peer.Navigate(first);
      Assert.That(PumpUntil(() => navigated.Count == 1), Is.True, "first page");
      peer.Navigate(second);
      Assert.That(PumpUntil(() => navigated.Count == 2), Is.True, "second page");
      Assert.That(peer.CanGoBack, Is.True);

      peer.Navigate(blocked);
      PumpUntil(() => false, 1500); // nothing may arrive for the cancelled one
      Assert.That(navigated, Has.Count.EqualTo(2), "a cancelled navigation reports nothing");

      peer.GoBack();
      Assert.That(PumpUntil(() => navigated.Count == 3), Is.True, "back");
      Assert.Multiple(() => {
        Assert.That(navigated[^1], Is.EqualTo(first));
        Assert.That(peer.CanGoForward, Is.True);
      });
    } finally {
      peer.Dispose();
    }
  }

  [Test]
  public void Given_a_WebView_on_a_shown_form_then_it_loads_its_Url_and_reports_the_title_through_the_control() {
    var url = this.Page("form.htm", "On a form");
    var view = new WebView { Dock = DockStyle.Fill, Url = url };
    var form = new Form { Size = new Size(500, 400) };
    form.Controls.Add(view);
    var navigated = new List<string>();
    // The title can arrive before or after the load completes; the form closes once both are in.
    void CloseWhenLoaded() {
      if (navigated.Count > 0 && view.DocumentTitle == "On a form")
        form.Close();
    }

    view.Navigated += (_, e) => {
      navigated.Add(e.Url);
      CloseWhenLoaded();
    };
    view.DocumentTitleChanged += (_, _) => CloseWhenLoaded();
    using var guard = new Timer { Interval = 30_000 };
    guard.Tick += (_, _) => form.Close();
    guard.Start();

    Application.Run(form, new Win32Backend());

    Assert.Multiple(() => {
      Assert.That(view.DocumentTitle, Is.EqualTo("On a form"));
      Assert.That(navigated, Is.EqualTo(new[] { url }));
      Assert.That(view.Url, Is.EqualTo(url));
    });
  }

  [Test]
  public void Given_html_then_the_engine_shows_it() {
    var peer = (WebViewPeer)new Win32Backend().CreateWebView()!;
    _surface.AddChild(peer);
    peer.SetBounds(new Rectangle(0, 0, 400, 300));

    try {
      peer.NavigateToString("<html><head><title>Generated</title></head><body>x</body></html>");

      Assert.That(PumpUntil(() => peer.DocumentTitle == "Generated"), Is.True);
    } finally {
      peer.Dispose();
    }
  }

  [Test]
  public void Disposing_before_the_engine_is_ready_is_harmless() {
    var peer = (WebViewPeer)new Win32Backend().CreateWebView()!;
    _surface.AddChild(peer);
    peer.Navigate(this.Page("late.htm", "Late"));

    Assert.DoesNotThrow(peer.Dispose);
    Assert.DoesNotThrow(() => PumpUntil(() => false, 2000), "the late controller callback finds no peer");
  }

  [Test]
  public void Given_a_loaded_page_then_scripts_answer_JSON_a_throw_faults_and_the_zoom_reaches_the_layout()
      => WebViewEngineScenario.Verify(WebViewEngineScenario.Run(new Win32Backend()));

  [Test]
  public void Given_the_Windows_Forms_options_then_the_document_script_navigation_control_and_load_events_work_on_the_engine()
      => WebViewOptionsScenario.Verify(WebViewOptionsScenario.Run(new Win32Backend()));

  [Test]
  public void Given_a_request_with_a_body_and_headers_then_the_server_receives_them()
      => WebViewRequestScenario.Verify(WebViewRequestScenario.Run(new Win32Backend()));

  [Test]
  public void Given_the_script_bridge_then_messages_status_and_window_external_reach_the_host()
      => WebViewBridgeScenario.Verify(WebViewBridgeScenario.Run(new Win32Backend()));

  [Test]
  public void Given_the_HTML_document_objects_then_they_read_change_and_hear_the_page()
      => WebViewDomScenario.Verify(WebViewDomScenario.Run(new Win32Backend()));

  [TestCase(13, WebViewError.HostNotFound)]
  [TestCase(7, WebViewError.Timeout)]
  [TestCase(1, WebViewError.Certificate)]
  [TestCase(5, WebViewError.Certificate)]
  [TestCase(6, WebViewError.CannotConnect)]
  [TestCase(12, WebViewError.CannotConnect)]
  [TestCase(10, WebViewError.ConnectionLost)]
  [TestCase(14, WebViewError.Aborted)]
  [TestCase(0, WebViewError.Unknown)]
  [TestCase(99, WebViewError.Unknown)]
  public void WebView2_error_statuses_fold_into_the_toolkit_kinds(int status, WebViewError expected)
      => Assert.That(WebViewPeer.MapStatus(status), Is.EqualTo(expected));
}
