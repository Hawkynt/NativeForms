using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544: WinForms' HTML document objects from the compatibility package — <see cref="HtmlDocument"/>,
/// <see cref="HtmlElement"/>, <see cref="HtmlWindow"/> and their collections and events — over a page's scripts. The
/// headless engine answers the scripts by what they ask; the real engines run them in the GTK and WebView2 scenarios.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsHtmlDocumentTests {
  private const string _Home = "https://example.org/";

  private static (HeadlessWebViewPeer Peer, List<string> Asked) Loaded(WebView view, Func<string, string?> answer) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    var peer = backend.LastWebView!;
    view.Navigate(_Home);
    peer.SimulateNavigation(_Home);
    var asked = new List<string>();
    peer.ScriptResponder = script => {
      asked.Add(script);
      return answer(script) ?? "null";
    };
    return (peer, asked);
  }

  /// <summary>Answers the registry number of the document, and the scripts the test cares about.</summary>
  private static Func<string, string?> Page(params (string Contains, string Answer)[] answers) => script => {
    foreach (var (contains, answer) in answers)
      if (script.Contains(contains, StringComparison.Ordinal))
        return answer;

    return script.Contains("return D.id(document);", StringComparison.Ordinal) ? "1" : null;
  };

  [Test]
  public void Document_is_null_before_a_document_loaded() {
    var view = new WebView();
    Assert.That(view.Document, Is.Null);
  }

  [Test]
  public void An_element_is_found_and_read_through_scripts() {
    var view = new WebView();
    var (_, asked) = Loaded(view, Page(("getElementById(\"name\")", "7"), ("return o.innerText;", "\"Ann\""), ("return o.tagName;", "\"INPUT\"")));

    var document = view.Document!;
    var element = document.GetElementById("name")!;

    Assert.Multiple(() => {
      Assert.That(element.InnerText, Is.EqualTo("Ann"));
      Assert.That(element.TagName, Is.EqualTo("INPUT"));
      Assert.That(asked, Has.Some.Contains("var o=D.o(7);").And.Contains("return o.innerText;"));
      Assert.That(asked, Has.All.Contains("window.__nfDom"), "every script brings the registry along");
      Assert.That(document.GetElementById("name"), Is.EqualTo(element), "the same element twice is equal");
      Assert.That(document.GetElementById("name") == element, Is.True);
    });
  }

  [Test]
  public void Setting_a_member_writes_it_as_a_literal() {
    var view = new WebView();
    var (_, asked) = Loaded(view, Page(("getElementById(\"x\")", "4")));

    var element = view.Document!.GetElementById("x")!;
    element.InnerHtml = "<b>\"hi\"</b>";
    element.SetAttribute("data-a", "1");

    Assert.Multiple(() => {
      Assert.That(asked, Has.Some.Contains("o.innerHTML=\"\\u003cb>\\\"hi\\\"\\u003c/b>\""));
      Assert.That(asked, Has.Some.Contains("o.setAttribute(\"data-a\",\"1\")"));
    });
  }

  [Test]
  public void An_element_of_an_earlier_document_is_detached() {
    var view = new WebView();
    var (peer, asked) = Loaded(view, Page(("getElementById(\"x\")", "4"), ("return o.id;", "\"x\"")));
    var element = view.Document!.GetElementById("x")!;

    peer.SimulateNavigation("https://example.org/next");
    asked.Clear();

    Assert.Multiple(() => {
      Assert.That(element.Id, Is.Empty);
      Assert.That(asked, Is.Empty, "nothing is asked of the new document");
    });
  }

  [Test]
  public void Collections_hold_the_elements_the_page_listed() {
    var view = new WebView();
    Loaded(view, Page(("o.getElementsByTagName(\"a\")", "[3,5]"), ("var o=D.o(3);if(!o)return null;return o.id;", "\"first\""),
      ("var o=D.o(5);if(!o)return null;return o.id;", "\"second\""), ("getAttribute('name')", "\"\"")));

    var links = view.Document!.GetElementsByTagName("a");

    Assert.Multiple(() => {
      Assert.That(links, Has.Count.EqualTo(2));
      Assert.That(links[1].Id, Is.EqualTo("second"));
      Assert.That(links["first"], Is.EqualTo(links[0]));
      Assert.That(links["none"], Is.Null);
      Assert.That(links.Select(l => l.Id), Is.EqualTo(new[] { "first", "second" }));
    });
  }

  [Test]
  public void Colors_and_addresses_convert() {
    var view = new WebView();
    var (_, asked) = Loaded(view, Page(("return o.bgColor;", "\"#ff0000\""), ("return o.linkColor;", "\"rgb(0, 128, 255)\""), ("return o.URL;", "\"https://example.org/\"")));
    var document = view.Document!;

    document.ForeColor = Color.FromArgb(1, 2, 3);

    Assert.Multiple(() => {
      Assert.That(document.BackColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(document.LinkColor, Is.EqualTo(Color.FromArgb(0, 128, 255)));
      Assert.That(document.Url, Is.EqualTo(new Uri(_Home)));
      Assert.That(asked, Has.Some.Contains("o.fgColor='#010203'"));
    });
  }

  [Test]
  public void InvokeScript_passes_values_and_elements_and_reads_the_answer() {
    var view = new WebView();
    var (_, asked) = Loaded(view, Page(("getElementById(\"x\")", "4"), ("\"sum\"", "5"), ("\"find\"", "{\"__nfElement\":9}")));
    var document = view.Document!;
    var element = document.GetElementById("x")!;

    var sum = document.InvokeScript("sum", [2, "a", true, null, element]);
    var found = document.InvokeScript("find");

    Assert.Multiple(() => {
      Assert.That(sum, Is.EqualTo(5d));
      Assert.That(asked, Has.Some.Contains("f.apply(t,[2,\"a\",true,null,D.o(4)])"));
      Assert.That(found, Is.InstanceOf<HtmlElement>());
    });
  }

  [Test]
  public void Element_events_arrive_over_the_dom_channel() {
    var view = new WebView();
    var (peer, asked) = Loaded(view, Page(("getElementById(\"go\")", "4")));
    var element = view.Document!.GetElementById("go")!;
    var seen = new List<HtmlElementEventArgs>();
    object? sender = null;
    EventHandler<HtmlElementEventArgs> handler = (s, e) => {
      sender = s;
      seen.Add(e);
    };

    element.Click += handler;
    peer.SimulateMessage("\u0001nf:c:dom\n{\"i\":4,\"t\":\"click\",\"y\":\"click\",\"a\":false,\"c\":true,\"s\":false,\"k\":0,\"cx\":10,\"cy\":20,\"ox\":1,\"oy\":2,\"px\":10,\"py\":120,\"b\":1,\"f\":0,\"to\":4}");
    element.Click -= handler;
    peer.SimulateMessage("\u0001nf:c:dom\n{\"i\":4,\"t\":\"click\",\"y\":\"click\"}");

    Assert.Multiple(() => {
      Assert.That(peer.EnableMessagesCalls, Is.EqualTo(1));
      Assert.That(asked.Concat(peer.Scripts.Select(s => s.Script)), Has.Some.Contains("D.on(4,\"click\");"));
      Assert.That(peer.Scripts.Select(s => s.Script), Has.Some.Contains("D.off(4,\"click\");"));
      Assert.That(seen, Has.Count.EqualTo(1));
      Assert.That(sender, Is.SameAs(element));
      Assert.That(seen[0].EventType, Is.EqualTo("click"));
      Assert.That(seen[0].CtrlKeyPressed, Is.True);
      Assert.That(seen[0].ClientMousePosition, Is.EqualTo(new Point(10, 20)));
      Assert.That(seen[0].OffsetMousePosition, Is.EqualTo(new Point(1, 2)));
      Assert.That(seen[0].MousePosition, Is.EqualTo(new Point(10, 120)));
      Assert.That(seen[0].MouseButtonsPressed, Is.EqualTo(MouseButtons.Left));
      Assert.That(seen[0].ToElement, Is.EqualTo(element));
      Assert.That(seen[0].FromElement, Is.Null);
    });
  }

  [Test]
  public void Attached_handlers_and_window_errors_arrive_too() {
    var view = new WebView();
    var (peer, _) = Loaded(view, Page(("D.id(o.defaultView)", "2")));
    var window = view.Document!.Window!;
    var loads = 0;
    HtmlElementErrorEventArgs? error = null;

    window.AttachEventHandler("onload", (_, _) => ++loads);
    window.Error += (_, e) => error = e;
    peer.SimulateMessage("\u0001nf:c:dom\n{\"i\":2,\"t\":\"load\",\"y\":\"load\"}");
    peer.SimulateMessage("\u0001nf:c:dom\n{\"i\":2,\"t\":\"error\",\"y\":\"error\",\"m\":\"boom\",\"u\":\"https://example.org/a.js\",\"l\":3}");

    Assert.Multiple(() => {
      Assert.That(loads, Is.EqualTo(1));
      Assert.That(error?.Description, Is.EqualTo("boom"));
      Assert.That(error?.LineNumber, Is.EqualTo(3));
      Assert.That(error?.Url, Is.EqualTo(new Uri("https://example.org/a.js")));
    });
  }

  [Test]
  public void DocumentText_DocumentStream_and_DocumentType_read_the_page() {
    var view = new WebView();
    var (peer, _) = Loaded(view, Page(("outerHTML", "\"<html><body>x</body></html>\""), ("document.contentType", "\"text/html\"")));

    using var reader = new StreamReader(view.DocumentStream!);
    var stream = reader.ReadToEnd();
    view.DocumentText = "<p>new</p>";

    Assert.Multiple(() => {
      Assert.That(stream, Is.EqualTo("<html><body>x</body></html>"));
      Assert.That(view.DocumentType, Is.EqualTo("HTML Document"));
      Assert.That(peer.RequestedHtml.Last(), Is.EqualTo("<p>new</p>"));
    });
  }
}
