using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#354: <see cref="HelpProvider"/>, the F1 help request and <see cref="Help"/>.</summary>
[TestFixture]
internal sealed class HelpProviderTests {
  private static (Form Form, TextBox Box, Panel Panel, HeadlessBackend Backend) CreateForm() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var panel = new Panel { Bounds = new(10, 10, 300, 200) };
    var box = new TextBox { Bounds = new(20, 30, 150, 24) };
    panel.Controls.Add(box);
    form.Controls.Add(panel);
    Application.Run(form, backend);
    return (form, box, panel, backend);
  }

  private static HeadlessTextBoxPeer EditorOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessTextBoxPeer>().Single();

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessCanvasPeer>().Single(p => p is not HeadlessPopupPeer);

  private static HeadlessPopupPeer? PopupOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().SingleOrDefault();

  [Test]
  public void Given_NothingSet_Then_TheDefaultsAreWinFormsOnes() {
    using var provider = new HelpProvider();
    var box = new TextBox();

    Assert.Multiple(() => {
      Assert.That(provider.GetHelpString(box), Is.Null);
      Assert.That(provider.GetHelpKeyword(box), Is.Null);
      Assert.That(provider.GetHelpNavigator(box), Is.EqualTo(HelpNavigator.AssociateIndex));
      Assert.That(provider.GetShowHelp(box), Is.False);
      Assert.That(provider.HelpNamespace, Is.Null);
      Assert.That(provider.CanExtend(box), Is.True);
      Assert.That(provider.CanExtend("not a control"), Is.False);
    });
  }

  [Test]
  public void Given_AHelpStringKeywordOrNavigator_Then_ShowHelpTurnsOn() {
    using var provider = new HelpProvider();
    var a = new TextBox();
    var b = new TextBox();
    var c = new TextBox();

    provider.SetHelpString(a, "Your name");
    provider.SetHelpKeyword(b, "names.html");
    provider.SetHelpNavigator(c, HelpNavigator.Index);

    Assert.Multiple(() => {
      Assert.That(provider.GetHelpString(a), Is.EqualTo("Your name"));
      Assert.That(provider.GetHelpKeyword(b), Is.EqualTo("names.html"));
      Assert.That(provider.GetHelpNavigator(c), Is.EqualTo(HelpNavigator.Index));
      Assert.That(provider.GetShowHelp(a) && provider.GetShowHelp(b) && provider.GetShowHelp(c), Is.True);
    });
  }

  [Test]
  public void Given_SetShowHelpFalse_Then_TheSettingsStay_AndResetShowHelpForgetsTheValue() {
    using var provider = new HelpProvider();
    var box = new TextBox();
    provider.SetHelpString(box, "Your name");

    provider.SetShowHelp(box, false);
    Assert.Multiple(() => {
      Assert.That(provider.GetShowHelp(box), Is.False);
      Assert.That(provider.GetHelpString(box), Is.EqualTo("Your name"));
    });

    provider.SetShowHelp(box, true);
    provider.ResetShowHelp(box);
    Assert.That(provider.GetShowHelp(box), Is.False, "as in Windows Forms, a reset value reads as false");
  }

  [Test]
  public void Given_SetHelpStringOnATextBox_When_F1IsPressedInIt_Then_APopupShowsTheString() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");

    var handled = EditorOf(backend).SimulateKeyDown(Keys.F1);

    var popup = PopupOf(backend);
    Assert.Multiple(() => {
      Assert.That(handled, Is.True, "the editor never sees a key the help consumed");
      Assert.That(popup, Is.Not.Null);
      Assert.That(popup!.IsShown, Is.True);
      Assert.That(popup.LightDismiss, Is.True, "a click anywhere or Escape closes it");
      Assert.That(popup.ShowCalls.Single().Location, Is.EqualTo(box.PointToScreen(new(0, box.Height))), "just below the control");
      Assert.That(popup.RaisePaint().DrewText("Your name"), Is.True);
    });
  }

  [Test]
  public void Given_AHelpString_When_F1IsPressedInAnOwnerDrawnControl_Then_ThePopupShows() {
    var (_, _, panel, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(panel, "The order details");

    CanvasOf(backend).RaiseKeyDown(Keys.F1);

    Assert.That(PopupOf(backend)?.RaisePaint().DrewText("The order details"), Is.True);
  }

  [Test]
  public void Given_HelpOnlyOnTheParent_When_F1IsPressedInTheChild_Then_TheRequestBubblesUp() {
    var (_, box, panel, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(panel, "The order details");
    provider.SetHelpString(box, "Hidden");
    provider.SetShowHelp(box, false);

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.That(PopupOf(backend)?.RaisePaint().DrewText("The order details"), Is.True);
  }

  [Test]
  public void Given_ALongHelpString_Then_ThePopupWrapsItIntoSeveralLines() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    var text = string.Join(' ', Enumerable.Repeat("word", 40));
    provider.SetHelpString(box, text);

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    var popup = PopupOf(backend)!;
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Single().Size.Width, Is.LessThanOrEqualTo(HelpPopupMaxWidth + 20));
      Assert.That(g.TextDraws.Count, Is.GreaterThan(1));
      Assert.That(string.Join(' ', g.TextDraws.Select(t => t.Text)), Is.EqualTo(text));
    });
  }

  private const int HelpPopupMaxWidth = 320;

  [Test]
  public void Given_ShownHelp_When_AKeyOrAPressReachesThePopup_Then_ItCloses() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");
    EditorOf(backend).SimulateKeyDown(Keys.F1);
    var popup = PopupOf(backend)!;

    popup.RaiseKeyDown(Keys.A);
    Assert.That(popup.IsShown, Is.False);

    EditorOf(backend).SimulateKeyDown(Keys.F1);
    Assert.That(popup.IsShown, Is.True, "the same surface comes back");

    popup.RaiseMouseDown(3, 3);
    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void Given_AHelpNamespaceAndAKeyword_When_F1IsPressed_Then_TheTopicOpens_AndNoPopupShows() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider { HelpNamespace = "https://example.org/help/" };
    provider.SetHelpString(box, "Your name");
    provider.SetHelpKeyword(box, "names.html");
    provider.SetHelpNavigator(box, HelpNavigator.Topic);

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(backend.OpenedUris, Is.EqualTo(new[] { "https://example.org/help/names.html" }));
      Assert.That(PopupOf(backend), Is.Null);
    });
  }

  [Test]
  public void Given_AHelpNamespaceOnly_When_F1IsPressed_Then_TheHelpFileOpens() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider { HelpNamespace = "https://example.org/help/index.html" };
    provider.SetShowHelp(box, true);

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.That(backend.OpenedUris, Is.EqualTo(new[] { "https://example.org/help/index.html" }));
  }

  [Test]
  public void Given_AKeywordButNoNamespace_When_F1IsPressed_Then_TheHelpStringShows() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");
    provider.SetHelpKeyword(box, "names.html");

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(backend.OpenedUris, Is.Empty);
      Assert.That(PopupOf(backend)?.IsShown, Is.True);
    });
  }

  [Test]
  public void Given_NoHelpAnywhere_When_F1IsPressed_Then_TheKeyReachesTheControl() {
    var (_, box, _, backend) = CreateForm();
    var seen = new List<Keys>();
    box.KeyDown += (_, e) => seen.Add(e.KeyCode);

    var handled = EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(handled, Is.False);
      Assert.That(seen, Is.EqualTo(new[] { Keys.F1 }));
      Assert.That(PopupOf(backend), Is.Null);
    });
  }

  [Test]
  public void Given_AHelpRequestedHandler_Then_ItRunsFirst_AndStopsTheRequestThere() {
    var (form, box, panel, backend) = CreateForm();
    var requests = new List<(object? Sender, Point MousePos)>();
    panel.HelpRequested += (sender, e) => requests.Add((sender, e.MousePos));
    form.HelpRequested += (_, _) => Assert.Fail("a handled request does not reach the form");

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.That(requests, Is.EqualTo(new[] { ((object?)panel, box.PointToScreen(new(0, box.Height))) }));
  }

  [Test]
  public void Given_AControlClaimingF1_Then_NoHelpIsRequested() {
    var (_, _, panel, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(panel, "The order details");
    panel.PreviewKeyDown += (_, e) => e.IsInputKey = e.KeyCode == Keys.F1;
    var seen = new List<Keys>();
    panel.KeyDown += (_, e) => seen.Add(e.KeyCode);

    CanvasOf(backend).RaiseKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { Keys.F1 }));
      Assert.That(PopupOf(backend), Is.Null);
    });
  }

  [Test]
  public void Given_AnF1MenuShortcut_Then_TheShortcutWinsOverHelp() {
    var (form, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");
    var clicks = 0;
    var item = new ToolStripMenuItem("Contents") { ShortcutKeys = Keys.F1 };
    item.Click += (_, _) => ++clicks;
    var menu = new MenuStrip();
    var help = new ToolStripMenuItem("Help");
    help.DropDownItems.Add(item);
    menu.Items.Add(help);
    form.Controls.Add(menu);

    EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(PopupOf(backend), Is.Null);
    });
  }

  [Test]
  public void Given_TheWindowLevelHelpKey_Then_ItAsksTheActiveControl_OrTheFormWithoutOne() {
    var (form, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(form, "The whole form");
    provider.SetHelpString(box, "Your name");
    form.ActiveControl = null;

    Assert.That(form.ProcessHelpKey(), Is.True, "no focus: the form answers");
    Assert.That(PopupOf(backend)!.RaisePaint().DrewText("The whole form"), Is.True);

    form.NotifyFocusGained(box);
    Assert.That(form.ProcessHelpKey(), Is.True);
    Assert.That(PopupOf(backend)!.RaisePaint().DrewText("Your name"), Is.True);
  }

  [Test]
  public void Given_ADisposedProvider_When_F1IsPressed_Then_NothingShows() {
    var (_, box, _, backend) = CreateForm();
    var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");

    provider.Dispose();
    var handled = EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(handled, Is.False);
      Assert.That(PopupOf(backend), Is.Null);
      Assert.That(provider.GetHelpString(box), Is.Null);
    });
  }

  [Test]
  public void Given_ClearedSettings_Then_TheControlIsNoLongerObserved() {
    var (_, box, _, backend) = CreateForm();
    using var provider = new HelpProvider();
    provider.SetHelpString(box, "Your name");

    provider.SetHelpString(box, null);
    provider.SetShowHelp(box, false);
    var handled = EditorOf(backend).SimulateKeyDown(Keys.F1);

    Assert.That(handled, Is.False);
  }

  [Test]
  public void Given_AnUnrealizedControl_Then_HelpShowsNothing_AndDoesNotThrow() {
    var box = new TextBox();

    Assert.Multiple(() => {
      Assert.That(Help.ShowPopup(box, "Your name", Point.Empty), Is.False);
      Assert.That(Help.ShowHelp(box, "https://example.org/"), Is.False);
    });
  }

  [Test]
  public void Given_AHelpUrl_Then_ShowHelpOpensItThroughTheBackend_AndReportsTheVerdict() {
    var (_, box, _, backend) = CreateForm();

    Assert.That(Help.ShowHelp(box, "https://example.org/help/", "names.html"), Is.True);
    backend.OpenUriResult = false;
    Assert.That(Help.ShowHelpIndex(box, "https://example.org/help/index.html"), Is.False);

    Assert.That(backend.OpenedUris, Is.EqualTo(new[] { "https://example.org/help/names.html", "https://example.org/help/index.html" }));
  }

  [TestCase("https://example.org/help/index.html", HelpNavigator.TableOfContents, null, "https://example.org/help/index.html", TestName = "a web address opens as it is")]
  [TestCase("https://example.org/help/index.html", HelpNavigator.Topic, "names.html", "https://example.org/help/names.html", TestName = "a topic resolves against the help address")]
  [TestCase("https://example.org/help/index.html", HelpNavigator.Topic, "#names", "https://example.org/help/index.html#names", TestName = "a fragment topic is an anchor in the help page")]
  [TestCase("https://example.org/help/index.html", HelpNavigator.Topic, "https://other.example/x", "https://other.example/x", TestName = "an absolute topic address wins")]
  [TestCase("https://example.org/help/index.html", HelpNavigator.Find, "names", "https://example.org/help/index.html", TestName = "other navigators open the help itself")]
  [TestCase("mailto:help@example.org", HelpNavigator.AssociateIndex, null, "mailto:help@example.org", TestName = "any scheme the platform handles is passed through")]
  public void Given_AHelpTarget_Then_ItResolvesToTheAddressOpened(string url, HelpNavigator navigator, string? parameter, string expected)
    => Assert.That(Help.Resolve(url, navigator, parameter), Is.EqualTo(expected));

  [Test]
  public void Given_AHelpFilePath_Then_ItResolvesToAFileAddress_RelativeToTheApplication() {
    var relative = Help.Resolve(Path.Combine("help", "index.html"), HelpNavigator.TableOfContents, null);
    var topic = Help.Resolve(Path.Combine("help", "index.html"), HelpNavigator.Topic, "names.html");
    var absolute = Path.Combine(AppContext.BaseDirectory, "manual.html");

    Assert.Multiple(() => {
      Assert.That(relative, Is.EqualTo(new Uri(Path.Combine(AppContext.BaseDirectory, "help", "index.html")).AbsoluteUri));
      Assert.That(topic, Is.EqualTo(new Uri(Path.Combine(AppContext.BaseDirectory, "help", "names.html")).AbsoluteUri));
      Assert.That(Help.Resolve(absolute, HelpNavigator.AssociateIndex, null), Is.EqualTo(new Uri(absolute).AbsoluteUri));
    });
  }

  [Test]
  public void Given_ACompiledHelpFile_Then_ItOpensWhole_WithoutATopic() {
    var chm = Path.Combine(AppContext.BaseDirectory, "app.chm");

    Assert.That(Help.Resolve(chm, HelpNavigator.Topic, "names.htm"), Is.EqualTo(new Uri(chm).AbsoluteUri));
  }

  [TestCase("", TestName = "an empty help target opens nothing")]
  [TestCase("   ", TestName = "a blank help target opens nothing")]
  public void Given_NoHelpTarget_Then_NothingResolves(string url)
    => Assert.That(Help.Resolve(url, HelpNavigator.TableOfContents, null), Is.Null);
}
