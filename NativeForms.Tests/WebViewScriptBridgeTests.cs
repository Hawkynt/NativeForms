using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #544: the script bridge between a page and the host — <see cref="WebView.WebMessageReceived"/>,
/// <see cref="WebView.StatusText"/> and <see cref="WebView.ObjectForScripting"/> (<c>window.external</c>) — and
/// <see cref="WebView.EngineVersion"/>.
/// </summary>
[TestFixture]
internal sealed partial class WebViewScriptBridgeTests {
  private const string _Home = "https://example.org/";

  private static (HeadlessBackend Backend, HeadlessWebViewPeer Peer) Loaded(WebView view) {
    var backend = new HeadlessBackend { OfferWebView = true };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    var peer = backend.LastWebView!;
    view.Navigate(_Home);
    peer.SimulateNavigation(_Home);
    return (backend, peer);
  }

  [Test]
  public void Given_no_bridge_member_is_used_then_the_channel_stays_closed_and_pages_get_no_script() {
    var view = new WebView();
    var (_, peer) = Loaded(view);

    Assert.Multiple(() => {
      Assert.That(peer.EnableMessagesCalls, Is.Zero);
      Assert.That(peer.DocumentScripts, Is.Empty);
    });
  }

  [Test]
  public void Given_a_message_handler_then_pages_get_postMessage_and_their_messages_arrive() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var received = new List<string>();

    view.WebMessageReceived += (_, e) => received.Add(e.Message);
    peer.SimulateMessage("hello");
    peer.SimulateMessage("{\"a\":1}");

    Assert.Multiple(() => {
      Assert.That(peer.EnableMessagesCalls, Is.EqualTo(1));
      Assert.That(peer.DocumentScripts.Last(), Does.Contain("w.nativeForms={postMessage:"));
      Assert.That(peer.Scripts.Last().Script, Does.Contain("w.nativeForms={postMessage:"), "the current document gets it too");
      Assert.That(received, Is.EqualTo(new[] { "hello", "{\"a\":1}" }));
    });
  }

  [Test]
  public void Given_a_handler_before_realization_then_the_channel_opens_as_the_engine_attaches() {
    var view = new WebView();
    view.WebMessageReceived += (_, _) => { };

    var (_, peer) = Loaded(view);

    Assert.Multiple(() => {
      Assert.That(peer.EnableMessagesCalls, Is.EqualTo(1));
      Assert.That(peer.DocumentScripts.Single(), Does.Contain("postMessage"));
    });
  }

  [Test]
  public void Given_the_document_restrictions_and_the_bridge_then_every_document_gets_both() {
    var view = new WebView { ContextMenuEnabled = false };
    var (_, peer) = Loaded(view);

    view.WebMessageReceived += (_, _) => { };

    Assert.That(peer.DocumentScripts.Last(), Does.Contain("__nativeForms").And.Contain("w.nativeForms={postMessage:"));
  }

  [Test]
  public void StatusText_follows_what_the_page_reports_and_clears_on_navigation() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var changes = new List<string>();
    view.StatusTextChanged += (_, _) => changes.Add(view.StatusText);

    peer.SimulateMessage("\u0001nf:s:https://example.org/next");
    peer.SimulateMessage("\u0001nf:s:https://example.org/next");
    peer.SimulateMessage("\u0001nf:s:Saving...");
    peer.SimulateNavigating("https://example.org/next");

    Assert.Multiple(() => {
      Assert.That(peer.DocumentScripts.Last(), Does.Contain("mouseover").And.Contain("'status'"));
      Assert.That(changes, Is.EqualTo(new[] { "https://example.org/next", "Saving...", "" }));
    });
  }

  [Test]
  public void The_views_own_messages_do_not_reach_WebMessageReceived() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var received = new List<string>();
    view.WebMessageReceived += (_, e) => received.Add(e.Message);
    _ = view.StatusText;

    peer.SimulateMessage("\u0001nf:s:x");
    peer.SimulateMessage("mine");

    Assert.That(received, Is.EqualTo(new[] { "mine" }));
  }

  [Test]
  public void A_call_to_window_external_runs_the_scripting_object_and_settles_the_promise() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var host = new Calculator();
    view.ObjectForScripting = host;

    peer.SimulateMessage("\u0001nf:x:[7,\"Add\",[2,\"3\"]]");
    peer.SimulateMessage("\u0001nf:x:[8,\"Greet\",[\"Ann \\\"A\\\"\"]]");
    peer.SimulateMessage("\u0001nf:x:[9,\"Remember\",[true]]");

    Assert.Multiple(() => {
      Assert.That(peer.DocumentScripts.Last(), Does.Contain("'external'"));
      Assert.That(peer.Scripts.Select(s => s.Script), Does.Contain("window.nativeForms&&window.nativeForms._settle&&window.nativeForms._settle(7,true,5);"));
      Assert.That(peer.Scripts.Select(s => s.Script), Does.Contain("window.nativeForms&&window.nativeForms._settle&&window.nativeForms._settle(8,true,\"Hello Ann \\\"A\\\"\");"));
      Assert.That(peer.Scripts.Select(s => s.Script), Does.Contain("window.nativeForms&&window.nativeForms._settle&&window.nativeForms._settle(9,true,null);"));
      Assert.That(host.Remembered, Is.True);
    });
  }

  [Test]
  public void A_call_that_fails_rejects_the_promise_with_the_message() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    view.ObjectForScripting = new Calculator();

    peer.SimulateMessage("\u0001nf:x:[1,\"Missing\",[]]");
    peer.SimulateMessage("\u0001nf:x:[2,\"Fail\",[]]");
    view.ObjectForScripting = new object();
    peer.SimulateMessage("\u0001nf:x:[3,\"Add\",[1,2]]");

    var settled = peer.Scripts.Select(s => s.Script).Where(s => s.Contains("_settle(", StringComparison.Ordinal)).ToList();
    Assert.Multiple(() => {
      Assert.That(settled[0], Does.Contain("_settle(1,false,"));
      Assert.That(settled[1], Does.Contain("_settle(2,false,\"nope\")"));
      Assert.That(settled[2], Does.Contain("_settle(3,false,\"The host's object for scripting has no members a page can call.\")"));
    });
  }

  [Test]
  public void Channel_messages_reach_their_receiver_and_stay_out_of_WebMessageReceived() {
    var view = new WebView();
    var (_, peer) = Loaded(view);
    var received = new List<string>();
    var channel = new List<string>();
    view.WebMessageReceived += (_, e) => received.Add(e.Message);
    view.SetMessageChannel("other", channel.Add);

    peer.SimulateMessage("\u0001nf:c:other\nx\ny");
    peer.SimulateMessage("\u0001nf:c:unknown\nz");
    view.SetMessageChannel("other", null);
    peer.SimulateMessage("\u0001nf:c:other\nlate");
    peer.SimulateMessage("page");

    Assert.Multiple(() => {
      Assert.That(channel, Is.EqualTo(new[] { "x\ny" }));
      Assert.That(received, Is.EqualTo(new[] { "page" }));
      Assert.That(peer.DocumentScripts.Last(), Does.Contain("postChannel:"));
    });
  }

  [Test]
  public void EngineVersion_is_the_backends() {
    var backend = new HeadlessBackend { OfferWebView = true, EngineVersion = "2.44.1" };
    var form = new Form();
    string? version = null;
    backend.RunAction = () => version = WebView.EngineVersion;
    Application.Run(form, backend);

    Assert.That(version, Is.EqualTo("2.44.1"));
  }

  [ScriptObject]
  internal sealed partial class Calculator {
    public bool Remembered { get; private set; }

    public int Add(int a, int b) => a + b;

    public string Greet(string name) => "Hello " + name;

    public void Remember(bool flag) => this.Remembered = flag;

    public void Fail() => throw new InvalidOperationException("nope");
  }
}
