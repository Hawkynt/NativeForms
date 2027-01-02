using System.Text;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#544: <see cref="WebView.Navigate(string, byte[], string)"/> — a navigation with a body and headers of the caller's.</summary>
[TestFixture]
internal sealed class WebViewRequestTests {
  private const string _Url = "https://example.org/search";

  private static HeadlessWebViewPeer Realize(WebView view) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    return backend.LastWebView!;
  }

  [Test]
  public void Given_a_body_and_headers_then_the_engine_gets_them_with_the_address() {
    var view = new WebView();
    var peer = Realize(view);
    var body = Encoding.UTF8.GetBytes("q=cats&page=2");

    view.Navigate(_Url, body, "Content-Type: application/x-www-form-urlencoded\r\n");

    Assert.Multiple(() => {
      Assert.That(peer.RequestedWith, Has.Count.EqualTo(1));
      Assert.That(peer.RequestedWith[0].Url, Is.EqualTo(_Url));
      Assert.That(peer.RequestedWith[0].PostData, Is.EqualTo(body));
      Assert.That(peer.RequestedWith[0].Headers, Is.EqualTo("Content-Type: application/x-www-form-urlencoded\r\n"));
      Assert.That(view.IsBusy, Is.True);
    });
  }

  [Test]
  public void Given_neither_body_nor_headers_then_it_is_a_plain_navigation() {
    var view = new WebView();
    var peer = Realize(view);

    view.Navigate(_Url, null, null);
    view.Navigate(_Url, null, "");

    Assert.Multiple(() => {
      Assert.That(peer.RequestedWith, Is.Empty);
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Url, _Url }));
    });
  }

  [Test]
  public void Given_a_request_before_realization_then_it_is_sent_as_the_engine_attaches() {
    var view = new WebView();
    var body = new byte[] { 1, 2, 3 };
    view.Navigate(_Url, body, "X-Test: 1");

    var peer = Realize(view);

    Assert.Multiple(() => {
      Assert.That(view.Url, Is.EqualTo(_Url), "held like any buffered address");
      Assert.That(peer.RequestedWith.Single(), Is.EqualTo((_Url, (byte[]?)body, (string?)"X-Test: 1")));
    });
  }

  [Test]
  public void Given_a_later_plain_navigation_before_realization_then_the_request_is_forgotten() {
    var view = new WebView();
    view.Navigate(_Url, [1], null);
    view.Navigate("https://example.org/");

    var peer = Realize(view);

    Assert.Multiple(() => {
      Assert.That(peer.RequestedWith, Is.Empty);
      Assert.That(peer.Requested, Is.EqualTo(new[] { "https://example.org/" }));
    });
  }

  [Test]
  public void Given_an_invalid_address_then_it_throws_as_Navigate_does()
    => Assert.Throws<ArgumentException>(() => new WebView().Navigate("javascript:alert(1)", [1], null));
}

/// <summary>#544: how a request's headers and form body are taken apart for the engines that need it.</summary>
[TestFixture]
internal sealed class WebViewRequestPartsTests {
  [Test]
  public void Headers_are_the_named_lines_in_order() {
    var headers = WebViewRequest.Headers("Content-Type: text/plain\r\nX-A:1\nbroken line\r\n: no name\r\nX-B:  two words  ");

    Assert.That(headers, Is.EqualTo(new[] { ("Content-Type", "text/plain"), ("X-A", "1"), ("X-B", "two words") }));
  }

  [Test]
  public void Form_fields_are_decoded_from_the_url_encoding() {
    var fields = WebViewRequest.FormFields(System.Text.Encoding.ASCII.GetBytes("q=cats+%26+dogs&flag&empty=&%C3%A4=%E2%82%AC"));

    Assert.That(fields, Is.EqualTo(new[] { ("q", "cats & dogs"), ("flag", ""), ("empty", ""), ("\u00e4", "\u20ac") }));
  }

  [Test]
  public void The_GTK_posting_page_submits_the_fields_to_the_address_once() {
    var page = Hawkynt.NativeForms.Backends.Gtk.GtkWebViewPeer.PostPage("https://example.org/?a=1&b=2", System.Text.Encoding.ASCII.GetBytes("q=%22x%22&n=1"));

    Assert.Multiple(() => {
      Assert.That(page, Does.Contain("method=\"post\"").And.Contain("action=\"https://example.org/?a=1&amp;b=2\""));
      Assert.That(page, Does.Contain("name=\"q\" value=\"&quot;x&quot;\"").And.Contain("name=\"n\" value=\"1\""));
      Assert.That(page, Does.Contain("history.back()"), "stepping back onto it does not post again");
    });
  }
}
