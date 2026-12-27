using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544: the navigation state Windows Forms' <c>WebBrowser</c> reports — <see cref="WebView.IsBusy"/> while a
/// document loads, and <see cref="WebView.CanGoBackChanged"/> / <see cref="WebView.CanGoForwardChanged"/> as the
/// history changes.
/// </summary>
[TestFixture]
internal sealed class WebViewNavigationStateTests {
  private const string _Home = "https://example.org/";
  private const string _Next = "https://example.org/next";

  private static HeadlessWebViewPeer Realize(WebView view) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    return backend.LastWebView!;
  }

  [Test]
  public void Given_a_new_view_then_it_is_not_busy() {
    var view = new WebView();

    Assert.That(view.IsBusy, Is.False);
  }

  [Test]
  public void Given_a_navigation_when_it_is_requested_then_the_view_is_busy_until_it_loaded() {
    var view = new WebView();
    var peer = Realize(view);

    view.Navigate(_Home);
    var during = view.IsBusy;
    peer.SimulateNavigation(_Home);

    Assert.Multiple(() => {
      Assert.That(during, Is.True, "while loading");
      Assert.That(view.IsBusy, Is.False, "after Navigated");
    });
  }

  [Test]
  public void Given_the_pages_own_navigation_when_it_starts_then_the_view_is_busy() {
    var view = new WebView();
    var peer = Realize(view);
    peer.SimulateNavigation(_Home);

    var went = peer.SimulateNavigating(_Next);

    Assert.Multiple(() => {
      Assert.That(went, Is.True);
      Assert.That(view.IsBusy, Is.True);
    });
  }

  [Test]
  public void Given_a_cancelled_navigation_then_the_view_is_not_busy() {
    var view = new WebView();
    var peer = Realize(view);
    peer.SimulateNavigation(_Home);
    view.Navigating += (_, e) => e.Cancel = true;

    peer.SimulateNavigating(_Next);

    Assert.That(view.IsBusy, Is.False);
  }

  [Test]
  public void Given_a_load_when_it_fails_or_is_stopped_then_the_view_is_no_longer_busy() {
    var view = new WebView();
    var peer = Realize(view);

    view.Navigate(_Home);
    peer.SimulateFailure(_Home, WebViewError.HostNotFound);
    var afterFailure = view.IsBusy;
    view.Navigate(_Next);
    view.Stop();

    Assert.Multiple(() => {
      Assert.That(afterFailure, Is.False, "after NavigationFailed");
      Assert.That(view.IsBusy, Is.False, "after Stop");
    });
  }

  [Test]
  public void Given_the_placeholder_then_the_view_is_never_busy() {
    var view = new WebView();
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);

    view.Navigate(_Home);

    Assert.That(view.IsBusy, Is.False);
  }

  [Test]
  public void Given_a_second_page_when_it_loaded_then_CanGoBackChanged_is_raised_once() {
    var view = new WebView();
    var peer = Realize(view);
    var raised = new List<bool>();
    view.CanGoBackChanged += (_, _) => raised.Add(view.CanGoBack);

    peer.SimulateNavigation(_Home);
    peer.SimulateNavigation(_Next);
    peer.SimulateNavigation(_Home);

    Assert.That(raised, Is.EqualTo(new[] { true }), "raised only when the value changed");
  }

  [Test]
  public void Given_a_step_back_then_CanGoForwardChanged_and_CanGoBackChanged_report_the_new_values() {
    var view = new WebView();
    var peer = Realize(view);
    peer.SimulateNavigation(_Home);
    peer.SimulateNavigation(_Next);
    var back = new List<bool>();
    var forward = new List<bool>();
    view.CanGoBackChanged += (_, _) => back.Add(view.CanGoBack);
    view.CanGoForwardChanged += (_, _) => forward.Add(view.CanGoForward);

    view.GoBack();

    Assert.Multiple(() => {
      Assert.That(back, Is.EqualTo(new[] { false }));
      Assert.That(forward, Is.EqualTo(new[] { true }));
    });
  }

  [Test]
  public void Given_a_derived_view_then_the_history_events_go_through_their_protected_raisers() {
    var view = new CountingView();
    var peer = Realize(view);

    peer.SimulateNavigation(_Home);
    peer.SimulateNavigation(_Next);
    view.GoBack();

    Assert.That((view.Back, view.Forward), Is.EqualTo((2, 1)));
  }

  private sealed class CountingView : WebView {
    public int Back;
    public int Forward;

    protected override void OnCanGoBackChanged(EventArgs e) {
      ++this.Back;
      base.OnCanGoBackChanged(e);
    }

    protected override void OnCanGoForwardChanged(EventArgs e) {
      ++this.Forward;
      base.OnCanGoForwardChanged(e);
    }
  }
}
