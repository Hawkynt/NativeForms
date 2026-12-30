using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544: Windows Forms' <c>WebBrowser</c> members the compatibility package adds to <see cref="WebView"/> — the
/// ready state, the encryption level, the home and search pages, navigating into a new window or a named frame,
/// and the print, page setup, properties and save dialogs.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsWebBrowserTests {
  private const string _Home = "https://example.org/";
  private const string _Next = "https://example.org/next";

  [TearDown]
  public void Reset() {
    WebBrowserCompat.HomePage = null;
    WebBrowserCompat.SearchPage = null;
  }

  private static (HeadlessBackend Backend, HeadlessWebViewPeer Peer, Form Form) Realize(WebView view) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form { Text = "Host" };
    form.Controls.Add(view);
    Application.Run(form, backend);
    return (backend, backend.LastWebView!, form);
  }

  /// <summary>Runs <paramref name="body"/> inside the loop, with <see cref="_Home"/> loaded: dialogs and new windows need a running loop.</summary>
  private static void WhileRunning(WebView view, Action<HeadlessBackend, HeadlessWebViewPeer, Form> body) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form { Text = "Host" };
    form.Controls.Add(view);
    backend.RunAction = () => {
      var peer = backend.LastWebView!;
      view.Navigate(_Home);
      peer.SimulateNavigation(_Home);
      body(backend, peer, form);
    };
    Application.Run(form, backend);
  }

  private static (HeadlessBackend Backend, HeadlessWebViewPeer Peer, Form Form) Loaded(WebView view, string url = _Home) {
    var realized = Realize(view);
    view.Navigate(url);
    realized.Peer.SimulateNavigation(url);
    return realized;
  }

  [Test]
  public void ReadyState_follows_the_load() {
    var view = new WebView();
    var before = view.ReadyState;
    var (_, peer, _) = Realize(view);
    var attached = view.ReadyState;
    view.Navigate(_Home);
    var loading = view.ReadyState;
    peer.SimulateNavigation(_Home);

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(WebBrowserReadyState.Uninitialized), "no engine yet");
      Assert.That(attached, Is.EqualTo(WebBrowserReadyState.Uninitialized), "no document yet");
      Assert.That(loading, Is.EqualTo(WebBrowserReadyState.Loading));
      Assert.That(view.ReadyState, Is.EqualTo(WebBrowserReadyState.Complete));
    });
  }

  [TestCase("https://example.org/", WebBrowserEncryptionLevel.Bit128)]
  [TestCase("http://example.org/", WebBrowserEncryptionLevel.Insecure)]
  [TestCase("file:///tmp/page.htm", WebBrowserEncryptionLevel.Insecure)]
  public void EncryptionLevel_follows_the_documents_scheme(string url, WebBrowserEncryptionLevel expected) {
    var view = new WebView();
    Loaded(view, url);

    Assert.That(view.EncryptionLevel, Is.EqualTo(expected));
  }

  [Test]
  public void EncryptionLevel_is_unknown_without_a_document() => Assert.That(new WebView().EncryptionLevel, Is.EqualTo(WebBrowserEncryptionLevel.Unknown));

  [TestCase(null, "0.0")]
  [TestCase("", "0.0")]
  [TestCase("120.0.2210.91", "120.0.2210.91")]
  [TestCase("2.44.1", "2.44.1")]
  [TestCase("19618", "19618.0")]
  [TestCase("17.4.1.2.9", "17.4.1.2")]
  [TestCase("121.0.2277.4 beta", "121.0.2277")]
  public void Version_is_the_engines_leading_numbers(string? engine, string expected) {
    var backend = new HeadlessBackend { OfferWebView = true, EngineVersion = engine };
    Version? version = null;
    backend.RunAction = () => version = new WebView().Version;
    Application.Run(new Form(), backend);

    Assert.That(version, Is.EqualTo(Version.Parse(expected)));
  }

  [Test]
  public void IsOffline_is_false_as_the_engines_have_no_offline_mode() => Assert.That(new WebView().IsOffline, Is.False);

  [Test]
  public void GoHome_and_GoSearch_load_the_configured_pages() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);
    WebBrowserCompat.HomePage = "https://example.org/home";
    WebBrowserCompat.SearchPage = "https://example.org/search";

    view.GoHome();
    view.GoSearch();

    Assert.That(peer.Requested, Is.EqualTo(new[] { _Home, "https://example.org/home", "https://example.org/search" }));
  }

  [Test]
  public void GoHome_without_a_home_page_shows_a_blank_page() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);
    WebBrowserCompat.HomePage = string.Empty;

    view.GoHome();

    Assert.That(peer.RequestedHtml, Is.EqualTo(new[] { string.Empty }));
  }

  [Test]
  public void Navigate_into_a_new_window_opens_a_form_with_its_own_view() {
    var view = new WebView();
    WhileRunning(view, (backend, peer, host) => {
      var before = Application.OpenForms.Count;

      view.Navigate(_Next, true);

      var opened = Application.OpenForms[Application.OpenForms.Count - 1];
      var other = opened.Controls.OfType<WebView>().Single();
      Assert.Multiple(() => {
        Assert.That(Application.OpenForms.Count, Is.EqualTo(before + 1));
        Assert.That(opened, Is.Not.SameAs(host));
        Assert.That(other, Is.Not.SameAs(view));
        Assert.That(backend.LastWebView, Is.Not.SameAs(peer), "the new window has an engine of its own");
        Assert.That(backend.LastWebView!.Requested, Is.EqualTo(new[] { _Next }));
        Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }), "this view stays where it is");
      });
      opened.Close();
    });
  }

  [Test]
  public void Navigate_without_a_new_window_or_into_the_top_frame_loads_here() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);

    view.Navigate(_Next, false);
    view.Navigate(new Uri(_Home), "");
    view.Navigate(_Next, "_top");

    Assert.That(peer.Requested, Is.EqualTo(new[] { _Home, _Next, _Home, _Next }));
  }

  [Test]
  public void Navigate_into_a_named_frame_loads_it_there_when_the_page_has_it() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);
    peer.ImmediateScriptResult = "true";

    view.Navigate(_Next, "content");

    Assert.Multiple(() => {
      Assert.That(peer.Scripts.Select(s => s.Script).Last(), Does.Contain("\"content\"").And.Contain("\"" + _Next + "\""));
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Home }), "the frame loads it, not the view");
    });
  }

  [Test]
  public void Navigate_into_a_missing_frame_opens_a_new_window_as_Windows_Forms_does() {
    var view = new WebView();
    WhileRunning(view, (backend, peer, _) => {
      peer.ImmediateScriptResult = "false";
      var before = Application.OpenForms.Count;

      view.Navigate(_Next, "nowhere");

      var opened = Application.OpenForms[Application.OpenForms.Count - 1];
      Assert.Multiple(() => {
        Assert.That(Application.OpenForms.Count, Is.EqualTo(before + 1));
        Assert.That(backend.LastWebView!.Requested, Is.EqualTo(new[] { _Next }));
      });
      opened.Close();
    });
  }

  [Test]
  public void Navigate_with_a_body_and_headers_sends_them_here() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);
    var body = new byte[] { (byte)'a', (byte)'=', (byte)'1' };

    view.Navigate(_Next, "", body, "Content-Type: application/x-www-form-urlencoded\r\n");
    peer.ImmediateScriptResult = "true";
    view.Navigate(new Uri(_Home), "content", null!, null!);

    Assert.Multiple(() => {
      Assert.That(peer.RequestedWith.Single(), Is.EqualTo((_Next, (byte[]?)body, (string?)"Content-Type: application/x-www-form-urlencoded\r\n")));
      Assert.That(peer.Scripts.Last().Script, Does.Contain("\"content\""), "without a request it is the frame navigation");
    });
  }

  [Test]
  public void Navigate_with_a_body_into_a_blank_target_opens_a_new_window_with_the_request() {
    var view = new WebView();
    WhileRunning(view, (backend, _, _) => {
      view.Navigate(_Next, "_blank", [1, 2], "X-Test: 1");

      var opened = Application.OpenForms[Application.OpenForms.Count - 1];
      Assert.That(backend.LastWebView!.RequestedWith.Single(), Is.EqualTo((_Next, (byte[]?)new byte[] { 1, 2 }, (string?)"X-Test: 1")));
      opened.Close();
    });
  }

  [Test]
  public void The_print_dialogs_open_the_engines_print_UI() {
    var view = new WebView();
    var (_, peer, _) = Loaded(view);

    view.ShowPrintDialog();
    view.ShowPrintPreviewDialog();
    view.ShowPageSetupDialog();

    Assert.That(peer.PrintCalls, Is.EqualTo(3));
  }

  [Test]
  public void ShowPropertiesDialog_names_the_title_address_and_connection() {
    var view = new WebView();
    WhileRunning(view, (backend, peer, _) => {
      peer.SimulateTitle("Example");

      view.ShowPropertiesDialog();

      var box = backend.MessageBoxes.Last();
      Assert.Multiple(() => {
        Assert.That(box.Caption, Is.EqualTo("Properties"));
        Assert.That(box.Text, Does.Contain("Example").And.Contain(_Home).And.Contain("HTTPS"));
      });
    });
  }

  [Test]
  public void ShowSaveAsDialog_saves_the_documents_markup_where_the_user_chose() {
    var view = new WebView();
    var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "save-as-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    var file = Path.Combine(folder, "page.htm");
    try {
      WhileRunning(view, (backend, peer, _) => {
        backend.FileDialogResult = [file];
        peer.ImmediateScriptResult = "\"<!DOCTYPE html><html><body>Hi \\u00e4</body></html>\"";

        view.ShowSaveAsDialog();
      });

      Assert.That(File.ReadAllText(file), Is.EqualTo("<!DOCTYPE html><html><body>Hi \u00e4</body></html>"));
    } finally {
      Directory.Delete(folder, true);
    }
  }

  [Test]
  public void ShowSaveAsDialog_writes_nothing_when_the_user_cancels() {
    var view = new WebView();
    WhileRunning(view, (backend, peer, _) => {
      backend.FileDialogResult = null;
      var scripts = peer.Scripts.Count;

      view.ShowSaveAsDialog();

      Assert.That(peer.Scripts, Has.Count.EqualTo(scripts), "the document is not even read");
    });
  }
}
