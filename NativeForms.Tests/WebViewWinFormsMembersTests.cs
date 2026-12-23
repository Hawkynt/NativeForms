using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #465: the Windows Forms <c>WebBrowser</c> options and events on <see cref="WebView"/> — navigation control,
/// the document restrictions (context menu, external drop, script dialogs, scroll bars, shortcuts),
/// <see cref="WebView.DocumentCompleted"/>, <see cref="WebView.NewWindow"/>, <see cref="WebView.ProgressChanged"/>,
/// <see cref="WebView.DownloadStarting"/>, the target frame and <see cref="WebView.Stop"/>.
/// </summary>
[TestFixture]
internal sealed class WebViewWinFormsMembersTests {
  private const string _Home = "https://example.org/";
  private const string _Link = "https://example.org/next";

  private static (HeadlessBackend Backend, HeadlessWebViewPeer Peer) Realize(WebView view) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    return (backend, backend.LastWebView!);
  }

  /// <summary>Realizes <paramref name="view"/> with <see cref="_Home"/> loaded.</summary>
  private static (HeadlessBackend Backend, HeadlessWebViewPeer Peer) Loaded(WebView view) {
    view.Url = _Home;
    var realized = Realize(view);
    realized.Peer.SimulateNavigation(_Home);
    return realized;
  }

  [Test]
  public void Every_option_is_on_by_default_as_in_Windows_Forms() {
    var view = new WebView();

    Assert.Multiple(() => {
      Assert.That(view.AllowNavigation, Is.True);
      Assert.That(view.AllowExternalDrop, Is.True);
      Assert.That(view.ContextMenuEnabled, Is.True);
      Assert.That(view.ScriptDialogsEnabled, Is.True);
      Assert.That(view.ScrollBarsEnabled, Is.True);
      Assert.That(view.ShortcutsEnabled, Is.True);
    });
  }

  // --- AllowNavigation ---

  [Test]
  public void Given_AllowNavigation_false_when_a_link_is_clicked_then_no_navigation_happens() {
    var view = new WebView { AllowNavigation = false };
    var (_, peer) = Loaded(view);
    var navigating = new List<string>();
    view.Navigating += (_, e) => navigating.Add(e.Url);

    var went = peer.SimulateNavigation(_Link);

    Assert.Multiple(() => {
      Assert.That(went, Is.False, "the engine was told to cancel");
      Assert.That(peer.Cancelled, Is.EqualTo(new[] { _Link }));
      Assert.That(navigating, Is.Empty, "a refused page navigation is not announced");
      Assert.That(view.Url, Is.EqualTo(_Home));
    });
  }

  [Test]
  public void Given_AllowNavigation_false_then_the_controls_own_navigations_still_go_ahead() {
    var view = new WebView { AllowNavigation = false };
    var (_, peer) = Loaded(view);

    view.Navigate(_Link);
    var navigated = peer.SimulateNavigation(_Link);
    view.Reload();
    var reloaded = peer.SimulateNavigation(_Link);
    view.NavigateToString("<p>x</p>");
    var shown = peer.SimulateNavigation("about:blank");

    Assert.Multiple(() => {
      Assert.That(navigated, Is.True, "Navigate");
      Assert.That(reloaded, Is.True, "Reload");
      Assert.That(shown, Is.True, "NavigateToString");
      Assert.That(peer.SimulateNavigation(_Home), Is.False, "the page's next own navigation is refused again");
    });
  }

  [Test]
  public void Given_AllowNavigation_false_then_the_redirects_of_the_controls_navigation_go_ahead_until_it_loads() {
    var view = new WebView { AllowNavigation = false };
    var (_, peer) = Loaded(view);

    view.Navigate(_Link);
    Assert.Multiple(() => {
      Assert.That(peer.SimulateNavigating(_Link), Is.True, "the requested page");
      Assert.That(peer.SimulateNavigating(_Link + "/moved"), Is.True, "its redirect");
      Assert.That(peer.SimulateNavigating(_Link + "/frame", "frame"), Is.True, "a sub-frame of it");
      Assert.That(peer.SimulateNavigation(_Link + "/moved"), Is.True, "and it loads");
      Assert.That(peer.SimulateNavigating(_Home), Is.False, "after which the page may not navigate again");
    });
  }

  [Test]
  public void Given_AllowNavigation_true_then_page_navigations_are_announced_and_cancelable_as_before() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    view.Navigating += (_, e) => e.Cancel = e.Url == _Link;

    Assert.Multiple(() => {
      Assert.That(peer.SimulateNavigation(_Link), Is.False);
      Assert.That(peer.SimulateNavigation(_Home + "other"), Is.True);
    });
  }

  [Test]
  public void Navigating_passes_the_target_frame() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var frames = new List<string>();
    view.Navigating += (_, e) => frames.Add(e.TargetFrameName);

    peer.SimulateNavigation(_Link);
    peer.SimulateNavigation(_Link, "side");

    Assert.That(frames, Is.EqualTo(new[] { "", "side" }));
  }

  // --- DocumentCompleted ---

  [Test]
  public void Given_DocumentCompleted_then_it_fires_once_per_top_level_load_with_the_url() {
    var view = new WebView();
    var (_, peer) = Realize(view);
    var order = new List<string>();
    view.Navigated += (_, e) => order.Add("navigated " + e.Url);
    view.DocumentCompleted += (_, e) => order.Add("completed " + e.Url + " " + view.Url);

    peer.SimulateNavigation(_Home);
    peer.SimulateNavigation(_Link);

    Assert.That(order, Is.EqualTo(new[] {
      "navigated " + _Home, "completed " + _Home + " " + _Home,
      "navigated " + _Link, "completed " + _Link + " " + _Link,
    }));
  }

  [Test]
  public void DocumentCompleted_is_not_raised_for_a_failed_or_cancelled_navigation() {
    var view = new WebView();
    var (_, peer) = Realize(view);
    var completed = 0;
    view.DocumentCompleted += (_, _) => ++completed;
    view.Navigating += (_, e) => e.Cancel = e.Url == _Link;

    peer.SimulateNavigation(_Link);
    peer.SimulateFailure(_Home, WebViewError.HostNotFound);

    Assert.That(completed, Is.Zero);
  }

  [Test]
  public void A_handler_removed_from_DocumentCompleted_is_not_called() {
    var view = new WebView();
    var (_, peer) = Realize(view);
    var completed = 0;
    EventHandler<WebViewNavigatedEventArgs> handler = (_, _) => ++completed;
    view.DocumentCompleted += handler;
    view.DocumentCompleted -= handler;

    peer.SimulateNavigation(_Home);

    Assert.That(completed, Is.Zero);
  }

  // --- NewWindow ---

  [Test]
  public void Given_NewWindow_cancels_then_no_window_opens_and_the_view_stays() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var asked = new List<string>();
    view.NewWindow += (_, e) => {
      asked.Add(e.Url);
      e.Cancel = true;
    };

    peer.SimulateNewWindow(_Link);

    Assert.Multiple(() => {
      Assert.That(asked, Is.EqualTo(new[] { _Link }));
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }), "nothing else was loaded");
    });
  }

  [Test]
  public void Given_NewWindow_is_not_cancelled_then_the_address_loads_in_this_view_through_the_queue() {
    var view = new WebView();
    var (backend, peer) = Loaded(view);
    var posted = backend.PostedActions.Count;

    peer.SimulateNewWindow(_Link);

    Assert.Multiple(() => {
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home, _Link }));
      Assert.That(backend.PostedActions, Has.Count.EqualTo(posted + 1), "not from inside the engine's callback");
    });
  }

  [Test]
  public void Given_AllowNavigation_false_then_a_new_window_request_is_dropped_unannounced() {
    var view = new WebView { AllowNavigation = false };
    var (_, peer) = Loaded(view);
    var asked = 0;
    view.NewWindow += (_, _) => ++asked;

    peer.SimulateNewWindow(_Link);

    Assert.Multiple(() => {
      Assert.That(asked, Is.Zero);
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }));
    });
  }

  [TestCase("")]
  [TestCase("about:blank")]
  [TestCase("javascript:void(0)")]
  public void A_new_window_request_for_an_address_the_view_cannot_load_is_announced_but_not_followed(string url) {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var asked = new List<string>();
    view.NewWindow += (_, e) => asked.Add(e.Url);

    Assert.DoesNotThrow(() => peer.SimulateNewWindow(url));
    Assert.Multiple(() => {
      Assert.That(asked, Is.EqualTo(new[] { url }));
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }));
    });
  }

  // --- ProgressChanged, DownloadStarting, Stop ---

  [Test]
  public void ProgressChanged_passes_the_engines_progress_on() {
    var view = new WebView();
    var (_, peer) = Realize(view);
    var steps = new List<(long, long)>();
    view.ProgressChanged += (_, e) => steps.Add((e.CurrentProgress, e.MaximumProgress));

    peer.SimulateProgress(0);
    peer.SimulateProgress(40);
    peer.SimulateProgress(100);

    Assert.That(steps, Is.EqualTo(new[] { (0L, 100L), (40L, 100L), (100L, 100L) }));
  }

  [Test]
  public void DownloadStarting_announces_the_file_and_a_handler_can_refuse_it() {
    var view = new WebView();
    var (_, peer) = Realize(view);
    var seen = new List<string>();
    view.DownloadStarting += (_, e) => {
      seen.Add(e.Url + " " + e.SuggestedFileName);
      e.Cancel = e.SuggestedFileName.EndsWith(".exe", StringComparison.Ordinal);
    };

    Assert.Multiple(() => {
      Assert.That(peer.SimulateDownload("https://example.org/a.zip", "a.zip"), Is.True);
      Assert.That(peer.SimulateDownload("https://example.org/b.exe", "b.exe"), Is.False);
      Assert.That(seen, Is.EqualTo(new[] { "https://example.org/a.zip a.zip", "https://example.org/b.exe b.exe" }));
    });
  }

  [Test]
  public void Stop_reaches_the_engine_and_is_a_no_op_on_the_placeholder() {
    var view = new WebView();
    var (_, peer) = Realize(view);

    view.Stop();
    Assert.That(peer.StopCalls, Is.EqualTo(1));

    var placeholder = new WebView();
    var form = new Form();
    form.Controls.Add(placeholder);
    Application.Run(form, new HeadlessBackend());
    Assert.DoesNotThrow(placeholder.Stop);
  }

  [Test]
  public void Stop_after_Dispose_throws() {
    var view = new WebView();
    view.Dispose();

    Assert.Throws<ObjectDisposedException>(view.Stop);
  }

  // --- The document restrictions ---

  [Test]
  public void Given_no_restriction_then_the_engine_gets_no_document_script() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    view.AllowNavigation = false; // enforced by the core, not by the page

    Assert.Multiple(() => {
      Assert.That(peer.DocumentScripts, Is.Empty);
      Assert.That(peer.Scripts, Is.Empty);
    });
  }

  [Test]
  public void A_restriction_set_before_realization_is_in_place_before_the_first_document_loads() {
    var view = new WebView { ContextMenuEnabled = false, Url = _Home };
    var (_, peer) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(peer.DocumentScripts, Has.Count.EqualTo(1));
      Assert.That(peer.DocumentScripts[0], Does.Contain("m:true").And.Contain("d:false").And.Contain("s:false"));
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }));
      Assert.That(peer.Scripts, Is.Empty, "there is no document yet to run it in");
    });
  }

  [TestCase(nameof(WebView.ContextMenuEnabled), "m:true")]
  [TestCase(nameof(WebView.AllowExternalDrop), "d:true")]
  [TestCase(nameof(WebView.ScriptDialogsEnabled), "j:true")]
  [TestCase(nameof(WebView.ScrollBarsEnabled), "s:true")]
  [TestCase(nameof(WebView.ShortcutsEnabled), "k:true")]
  public void Turning_an_option_off_on_a_loaded_page_updates_the_document_script_and_the_current_document(string option, string flag) {
    var view = new WebView();
    var (_, peer) = Loaded(view);

    Set(view, option, false);

    Assert.Multiple(() => {
      Assert.That(Get(view, option), Is.False);
      Assert.That(peer.DocumentScripts, Has.Count.EqualTo(1));
      Assert.That(peer.DocumentScripts[0], Does.Contain(flag));
      Assert.That(peer.Scripts.Select(s => s.Script), Is.EqualTo(new[] { peer.DocumentScripts[0] }), "and run in the shown document");
    });
  }

  [Test]
  public void Turning_the_last_restriction_back_on_removes_the_document_script_and_resets_the_document() {
    var view = new WebView { ScrollBarsEnabled = false };
    var (_, peer) = Loaded(view);

    view.ScrollBarsEnabled = false; // unchanged: nothing to do
    view.ScrollBarsEnabled = true;

    Assert.Multiple(() => {
      Assert.That(peer.DocumentScripts, Has.Count.EqualTo(2));
      Assert.That(peer.DocumentScripts[1], Is.Null);
      Assert.That(peer.Scripts, Has.Count.EqualTo(1));
      Assert.That(peer.Scripts[0].Script, Does.Contain("s:false"), "the shown document gets its scroll bars back");
    });
  }

  [Test]
  public void The_document_script_reaches_every_option_at_once() {
    var view = new WebView {
      ContextMenuEnabled = false, AllowExternalDrop = false, ScriptDialogsEnabled = false, ScrollBarsEnabled = false, ShortcutsEnabled = false,
    };
    var (_, peer) = Realize(view);

    Assert.That(peer.DocumentScripts.Single(), Does.Contain("m:true,d:true,j:true,s:true,k:true"));
  }

  [Test]
  public void Options_survive_losing_the_engine_and_apply_to_the_next_one() {
    var view = new WebView { ShortcutsEnabled = false };
    var (backend, first) = Realize(view);
    var form = view.FindForm()!;

    form.Controls.Remove(view);
    form.Controls.Add(view);

    Assert.Multiple(() => {
      Assert.That(view.ShortcutsEnabled, Is.False);
      Assert.That(backend.LastWebView, Is.Not.SameAs(first), "a new engine");
      Assert.That(backend.LastWebView!.DocumentScripts.Single(), Does.Contain("k:true"));
    });
  }

  private static void Set(WebView view, string option, bool value) {
    switch (option) {
      case nameof(WebView.ContextMenuEnabled): view.ContextMenuEnabled = value; break;
      case nameof(WebView.AllowExternalDrop): view.AllowExternalDrop = value; break;
      case nameof(WebView.ScriptDialogsEnabled): view.ScriptDialogsEnabled = value; break;
      case nameof(WebView.ScrollBarsEnabled): view.ScrollBarsEnabled = value; break;
      case nameof(WebView.ShortcutsEnabled): view.ShortcutsEnabled = value; break;
      default: throw new ArgumentOutOfRangeException(nameof(option));
    }
  }

  private static bool Get(WebView view, string option) => option switch {
    nameof(WebView.ContextMenuEnabled) => view.ContextMenuEnabled,
    nameof(WebView.AllowExternalDrop) => view.AllowExternalDrop,
    nameof(WebView.ScriptDialogsEnabled) => view.ScriptDialogsEnabled,
    nameof(WebView.ScrollBarsEnabled) => view.ScrollBarsEnabled,
    nameof(WebView.ShortcutsEnabled) => view.ShortcutsEnabled,
    _ => throw new ArgumentOutOfRangeException(nameof(option)),
  };
}
