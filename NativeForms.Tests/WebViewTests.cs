using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Headless behaviour of <see cref="WebView"/> (#134): buffered navigation, the cancelable
/// <see cref="WebView.Navigating"/>, history, the placeholder an engine-less backend shows, and disposal.
/// </summary>
[TestFixture]
internal sealed class WebViewTests {
  private const string _Example = "https://example.org/";

  [TearDown]
  public void ResetStrings() => Strings.Reset();

  private static (HeadlessBackend Backend, Form Form) Realize(WebView view, bool engine = true) {
    var backend = new HeadlessBackend { OfferWebView = engine };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    return (backend, form);
  }

  // --- Behaviour 1: no engine ---

  [Test]
  public void Given_a_backend_without_an_engine_when_a_WebView_is_realized_then_it_is_a_placeholder_reporting_EngineUnavailable_once() {
    var view = new WebView { Url = _Example };
    var failures = new List<WebViewNavigationFailedEventArgs>();
    view.NavigationFailed += (_, e) => failures.Add(e);
    bool? available = null;
    var backend = new HeadlessBackend { RunAction = () => available = WebView.IsAvailable };
    var form = new Form();
    form.Controls.Add(view);

    Assert.DoesNotThrow(() => Application.Run(form, backend));

    Assert.Multiple(() => {
      Assert.That(available, Is.False, "the running backend has no engine");
      Assert.That(view.IsNativeWidget, Is.False);
      Assert.That(backend.Created.OfType<HeadlessCanvasPeer>().Count(), Is.EqualTo(1), "realized as the painted placeholder");
      Assert.That(failures, Has.Count.EqualTo(1));
      Assert.That(failures[0].Error, Is.EqualTo(WebViewError.EngineUnavailable));
      Assert.That(failures[0].Url, Is.EqualTo(_Example));
      Assert.That(view.Url, Is.EqualTo(_Example), "the requested address is kept");
    });
  }

  [Test]
  public void Given_a_backend_with_an_engine_then_IsAvailable_is_true_while_it_runs() {
    bool? available = null;
    var backend = new HeadlessBackend { OfferWebView = true, RunAction = () => available = WebView.IsAvailable };

    Application.Run(new Form(), backend);

    Assert.That(available, Is.True);
  }

  [Test]
  public void Given_no_running_or_registered_backend_then_IsAvailable_is_false() {
    Backends.BackendRegistry.Clear();

    Assert.That(WebView.IsAvailable, Is.False);
  }

  [Test]
  public void The_placeholder_paints_the_unavailable_notice_and_the_address() {
    Strings.WebViewUnavailable = "Kein Browser";
    var view = new WebView { Bounds = new(0, 0, 300, 200), Url = _Example };
    var (backend, _) = Realize(view, engine: false);

    var g = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Kein Browser"), Is.True, "localisable notice");
      Assert.That(g.DrewText(_Example), Is.True, "the address the host asked for");
    });
  }

  [Test]
  public void Given_a_placeholder_when_navigated_then_Url_follows_and_each_navigation_fails_as_EngineUnavailable() {
    var view = new WebView();
    Realize(view, engine: false);
    var failures = new List<WebViewNavigationFailedEventArgs>();
    view.NavigationFailed += (_, e) => failures.Add(e);

    view.Navigate("https://other.example/");

    Assert.Multiple(() => {
      Assert.That(view.Url, Is.EqualTo("https://other.example/"));
      Assert.That(failures.Select(f => f.Error), Is.EqualTo(new[] { WebViewError.EngineUnavailable }));
    });
  }

  [Test]
  public void Given_an_engine_that_fails_to_start_then_the_view_falls_back_to_the_placeholder_and_reports_it_once() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    var failures = new List<WebViewError>();
    view.NavigationFailed += (_, e) => failures.Add(e.Error);

    peer.SimulateFailure(_Example, WebViewError.EngineUnavailable);

    Assert.Multiple(() => {
      Assert.That(view.IsNativeWidget, Is.False);
      Assert.That(peer.DisposeCount, Is.EqualTo(1), "the dead engine peer is released");
      Assert.That(backend.Created.OfType<HeadlessCanvasPeer>().Count(), Is.EqualTo(1), "the placeholder took its place");
      Assert.That(failures, Is.EqualTo(new[] { WebViewError.EngineUnavailable }));
      Assert.That(view.Url, Is.EqualTo(_Example));
    });
  }

  // --- Behaviour 2: buffered state ---

  [Test]
  public void Given_a_Url_set_before_realization_then_the_peer_receives_exactly_it_and_Url_reads_it_back() {
    var view = new WebView { Url = _Example };

    Assert.That(view.Url, Is.EqualTo(_Example), "buffered before realization");

    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(view.IsNativeWidget, Is.True);
      Assert.That(backend.LastWebView!.Requested, Is.EqualTo(new[] { _Example }));
      Assert.That(view.Url, Is.EqualTo(_Example));
    });
  }

  [Test]
  public void Given_no_Url_then_realization_navigates_nowhere() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(view.Url, Is.Null);
      Assert.That(backend.LastWebView!.Requested, Is.Empty);
      Assert.That(backend.LastWebView!.RequestedHtml, Is.Empty);
    });
  }

  [Test]
  public void Given_html_set_before_realization_then_the_peer_shows_the_html_instead_of_the_earlier_Url() {
    var view = new WebView { Url = _Example };
    view.NavigateToString("<p>hi</p>");

    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(backend.LastWebView!.RequestedHtml, Is.EqualTo(new[] { "<p>hi</p>" }));
      Assert.That(backend.LastWebView!.Requested, Is.Empty, "the later request wins");
    });
  }

  [Test]
  public void Given_a_realized_view_when_navigated_then_Url_changes_only_once_the_engine_reports_Navigated() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.SimulateNavigation(_Example);
    var navigated = new List<string>();
    view.Navigated += (_, e) => navigated.Add(e.Url);

    view.Navigate("https://next.example/");

    Assert.Multiple(() => {
      Assert.That(peer.Requested[^1], Is.EqualTo("https://next.example/"));
      Assert.That(view.Url, Is.EqualTo(_Example), "still loading");
    });

    peer.SimulateNavigation("https://next.example/");

    Assert.Multiple(() => {
      Assert.That(view.Url, Is.EqualTo("https://next.example/"));
      Assert.That(navigated, Is.EqualTo(new[] { "https://next.example/" }));
    });
  }

  [Test]
  public void Given_a_view_removed_and_readded_then_the_new_engine_reloads_the_current_address() {
    var view = new WebView { Url = _Example };
    var (backend, form) = Realize(view);
    backend.LastWebView!.SimulateNavigation("https://moved.example/");

    form.Controls.Remove(view);
    form.Controls.Add(view);

    Assert.That(backend.LastWebView!.Requested, Is.EqualTo(new[] { "https://moved.example/" }));
  }

  // --- Behaviour 3: Navigating ---

  [Test]
  public void Given_Navigating_cancelled_then_the_peer_is_told_to_cancel_and_neither_Navigated_nor_Url_changes() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.SimulateNavigation(_Example);
    var navigated = 0;
    view.Navigated += (_, _) => ++navigated;
    view.Navigating += (_, e) => e.Cancel = e.Url.StartsWith("https://other.example", StringComparison.Ordinal);

    var wentAhead = peer.SimulateNavigation("https://other.example/");

    Assert.Multiple(() => {
      Assert.That(wentAhead, Is.False);
      Assert.That(peer.Cancelled, Is.EqualTo(new[] { "https://other.example/" }));
      Assert.That(navigated, Is.Zero);
      Assert.That(view.Url, Is.EqualTo(_Example));
    });
  }

  [Test]
  public void Given_Navigating_not_cancelled_then_it_carries_the_address_and_the_navigation_goes_ahead() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    string? seen = null;
    view.Navigating += (_, e) => seen = e.Url;

    var wentAhead = backend.LastWebView!.SimulateNavigation(_Example);

    Assert.Multiple(() => {
      Assert.That(wentAhead, Is.True);
      Assert.That(seen, Is.EqualTo(_Example));
      Assert.That(view.Url, Is.EqualTo(_Example));
    });
  }

  // --- Behaviour 4: history ---

  [Test]
  public void Given_no_history_when_GoBack_or_GoForward_is_called_then_nothing_reaches_the_engine() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    view.GoBack();
    view.GoForward();

    Assert.Multiple(() => {
      Assert.That(view.CanGoBack, Is.False);
      Assert.That(view.CanGoForward, Is.False);
      Assert.That(backend.LastWebView!.GoBackCalls, Is.Zero);
      Assert.That(backend.LastWebView!.GoForwardCalls, Is.Zero);
    });
  }

  [Test]
  public void Given_an_unrealized_view_then_history_is_empty_and_its_commands_are_harmless() {
    var view = new WebView();

    Assert.Multiple(() => {
      Assert.That(view.CanGoBack, Is.False);
      Assert.That(view.CanGoForward, Is.False);
      Assert.That(view.DocumentTitle, Is.Empty);
      Assert.DoesNotThrow(view.GoBack);
      Assert.DoesNotThrow(view.GoForward);
      Assert.DoesNotThrow(view.Reload);
    });
  }

  [Test]
  public void Given_two_pages_then_GoBack_and_GoForward_walk_the_history() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.SimulateNavigation("https://one.example/");
    peer.SimulateNavigation("https://two.example/");

    Assert.That(view.CanGoBack, Is.True);
    view.GoBack();

    Assert.Multiple(() => {
      Assert.That(view.Url, Is.EqualTo("https://one.example/"));
      Assert.That(view.CanGoBack, Is.False);
      Assert.That(view.CanGoForward, Is.True);
    });

    view.GoForward();

    Assert.That(view.Url, Is.EqualTo("https://two.example/"));
  }

  [Test]
  public void Reload_reaches_the_engine() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    view.Reload();

    Assert.That(backend.LastWebView!.ReloadCalls, Is.EqualTo(1));
  }

  // --- Behaviour 5: address validation ---

  [TestCase("http://example.org")]
  [TestCase("https://example.org/path?q=1#frag")]
  [TestCase("HTTPS://EXAMPLE.ORG")]
  [TestCase("file:///tmp/page.htm")]
  public void Absolute_http_https_and_file_addresses_are_accepted(string url) {
    var view = new WebView();

    Assert.DoesNotThrow(() => view.Navigate(url));
    Assert.That(view.Url, Is.EqualTo(url));
  }

  [TestCase("")]
  [TestCase("   ")]
  [TestCase("page.htm")]
  [TestCase("/var/www/page.htm")]
  [TestCase("C:\\pages\\page.htm")]
  [TestCase("javascript:alert(1)")]
  [TestCase("JavaScript:alert(1)")]
  [TestCase("data:text/html,<p>hi</p>")]
  [TestCase("ftp://example.org/file")]
  [TestCase("mailto:someone@example.org")]
  [TestCase("about:blank")]
  [TestCase("http://")]
  public void Empty_relative_and_non_web_addresses_are_rejected(string url) {
    var view = new WebView { Url = _Example };

    Assert.Multiple(() => {
      Assert.That(() => view.Navigate(url), Throws.ArgumentException);
      Assert.That(() => view.Url = url, Throws.ArgumentException);
      Assert.That(view.Url, Is.EqualTo(_Example), "a rejected address changes nothing");
    });
  }

  [Test]
  public void A_null_address_or_html_is_rejected() {
    var view = new WebView();

    Assert.Multiple(() => {
      Assert.That(() => view.Navigate(null!), Throws.InstanceOf<ArgumentException>());
      Assert.That(() => view.NavigateToString(null!), Throws.InstanceOf<ArgumentException>());
    });
  }

  [Test]
  public void A_rejected_address_never_reaches_the_engine() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    Assert.That(() => view.Navigate("javascript:alert(1)"), Throws.ArgumentException);
    Assert.That(backend.LastWebView!.Requested, Is.Empty);
  }

  // --- Behaviour 6: Visible / Enabled ---

  [Test]
  public void Given_Visible_and_Enabled_false_then_the_engine_peer_is_hidden_and_disabled() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;

    view.Visible = false;
    view.Enabled = false;

    Assert.Multiple(() => {
      Assert.That(peer.Visible, Is.False);
      Assert.That(peer.Enabled, Is.False);
    });

    view.Visible = true;
    view.Enabled = true;

    Assert.Multiple(() => {
      Assert.That(peer.Visible, Is.True);
      Assert.That(peer.Enabled, Is.True);
    });
  }

  [Test]
  public void The_engine_peer_gets_the_control_bounds() {
    var view = new WebView { Bounds = new(10, 20, 300, 200) };
    var (backend, _) = Realize(view);

    Assert.That(backend.LastWebView!.Bounds, Is.EqualTo(new System.Drawing.Rectangle(10, 20, 300, 200)));
  }

  // --- Behaviour 7: Dispose ---

  [Test]
  public void Given_Dispose_then_the_peer_is_released_once_and_the_view_leaves_its_parent() {
    var view = new WebView { Url = _Example };
    var (backend, form) = Realize(view);
    var peer = backend.LastWebView!;

    view.Dispose();
    view.Dispose();

    Assert.Multiple(() => {
      Assert.That(peer.DisposeCount, Is.EqualTo(1));
      Assert.That(view.IsDisposed, Is.True);
      Assert.That(form.Controls.Contains(view), Is.False);
      Assert.That(view.IsHandleCreated, Is.False);
    });
  }

  [Test]
  public void Given_a_disposed_view_then_every_command_throws_ObjectDisposedException() {
    var view = new WebView();
    Realize(view);
    view.Dispose();

    Assert.Multiple(() => {
      Assert.That(() => view.Navigate(_Example), Throws.TypeOf<ObjectDisposedException>());
      Assert.That(() => view.Url = _Example, Throws.TypeOf<ObjectDisposedException>());
      Assert.That(() => view.NavigateToString("<p/>"), Throws.TypeOf<ObjectDisposedException>());
      Assert.That(view.GoBack, Throws.TypeOf<ObjectDisposedException>());
      Assert.That(view.GoForward, Throws.TypeOf<ObjectDisposedException>());
      Assert.That(view.Reload, Throws.TypeOf<ObjectDisposedException>());
    });
  }

  [Test]
  public void Disposing_an_unrealized_parentless_view_is_harmless() {
    var view = new WebView { Url = _Example };

    Assert.DoesNotThrow(view.Dispose);
    Assert.That(view.IsDisposed, Is.True);
  }

  // --- Failures and title ---

  [Test]
  public void Given_a_failed_navigation_then_NavigationFailed_carries_the_kind_and_status_and_Url_stays() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.SimulateNavigation(_Example);
    WebViewNavigationFailedEventArgs? failure = null;
    view.NavigationFailed += (_, e) => failure = e;

    peer.SimulateFailure("https://nowhere.invalid/", WebViewError.HostNotFound, 13);

    Assert.Multiple(() => {
      Assert.That(failure?.Url, Is.EqualTo("https://nowhere.invalid/"));
      Assert.That(failure?.Error, Is.EqualTo(WebViewError.HostNotFound));
      Assert.That(failure?.NativeStatus, Is.EqualTo(13));
      Assert.That(view.Url, Is.EqualTo(_Example));
      Assert.That(view.IsNativeWidget, Is.True, "an ordinary failure keeps the engine");
    });
  }

  [Test]
  public void Given_the_document_title_changes_then_DocumentTitle_follows_and_the_event_fires_once_per_change() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    var raised = 0;
    view.DocumentTitleChanged += (_, _) => ++raised;

    peer.SimulateTitle("Example Domain");
    peer.SimulateTitle("Example Domain");

    Assert.Multiple(() => {
      Assert.That(view.DocumentTitle, Is.EqualTo("Example Domain"));
      Assert.That(raised, Is.EqualTo(1), "an unchanged title is not a change");
    });
  }
}
