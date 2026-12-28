using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §12: a <see cref="LinkLabel"/> realizes onto a real platform hyperlink when the backend offers
/// one and the label is the plain case a widget can show — one enabled link over the whole text in the
/// default colours and underline. The visited flag reaches the widget, an activation raises the same
/// pair of events the painted mouse path does, and anything past the plain case moves the label to the
/// painter.
/// </summary>
[TestFixture]
internal sealed class NativeLinkLabelPromotionTests {
  private static HeadlessBackend Promoting() => new() { OfferNativeLinkLabel = true };

  private static LinkLabel Realize(LinkLabel link, IPlatformBackend backend) {
    var form = new Form();
    form.Controls.Add(link);
    Application.Run(form, backend);
    return link;
  }

  private static LinkLabel Link() => new() { Bounds = new(0, 0, 120, 20), Text = "Open the docs" };

  [TearDown]
  public void Restore() => Application.PreferNativeWidgets = true;

  [Test]
  public void A_backend_that_declines_leaves_the_link_owner_drawn()
      => Assert.That(Realize(Link(), new HeadlessBackend()).IsNativeWidget, Is.False);

  [Test]
  public void A_backend_that_offers_a_widget_promotes_the_link()
      => Assert.That(Realize(Link(), Promoting()).IsNativeWidget, Is.True);

  [Test]
  public void The_global_switch_turns_promotion_off() {
    Application.PreferNativeWidgets = false;

    Assert.That(Realize(Link(), Promoting()).IsNativeWidget, Is.False);
  }

  [Test]
  public void A_per_control_override_beats_the_global_switch() {
    Application.PreferNativeWidgets = false;
    var link = Link();
    link.UseNativeWidget = true;

    Realize(link, Promoting());

    Assert.That(link.IsNativeWidget, Is.True);
  }

  [Test]
  public void The_visited_flag_set_before_realization_reaches_the_widget() {
    var backend = Promoting();
    var link = Link();
    link.LinkVisited = true;

    Realize(link, backend);

    Assert.That(backend.LastLinkLabel!.Visited, Is.True);
  }

  [Test]
  public void The_visited_flag_set_after_realization_reaches_the_widget() {
    var backend = Promoting();
    var link = Realize(Link(), backend);

    link.LinkVisited = true;

    Assert.That(backend.LastLinkLabel!.Visited, Is.True);
  }

  [Test]
  public void The_legacy_Visited_spelling_still_drives_the_widget() {
    var backend = Promoting();
    var link = Realize(Link(), backend);

    link.Visited = true;

    Assert.That(backend.LastLinkLabel!.Visited, Is.True);
  }

  [Test]
  public void An_activation_raises_Click_and_LinkClicked_once_each() {
    var backend = Promoting();
    var link = Realize(Link(), backend);
    var clicks = 0;
    var linkClicks = 0;
    link.Click += (_, _) => ++clicks;
    link.LinkClicked += (_, _) => ++linkClicks;

    backend.LastLinkLabel!.RaiseUserActivate();

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1), "the owner-drawn mouse path raises both, so the widget must too");
      Assert.That(linkClicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_field_that_does_not_validate_when_the_link_is_clicked_then_it_raises_no_Click_and_follows_the_link() {
    var backend = Promoting();
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    var link = Link();
    link.TabIndex = 1;
    form.Controls.AddRange(field, link);
    Application.Run(form, backend);
    field.Validating += (_, e) => e.Cancel = true;
    var clicks = 0;
    var linkClicks = 0;
    link.Click += (_, _) => ++clicks;
    link.LinkClicked += (_, _) => ++linkClicks;
    field.Focus();

    backend.LastLinkLabel!.RaiseUserActivate();

    Assert.That((clicks, linkClicks, field.Focused), Is.EqualTo((0, 1, true)), "as in Windows Forms");
  }

  [Test]
  public void Text_assigned_after_realization_reaches_the_widget() {
    var backend = Promoting();
    var link = Realize(Link(), backend);

    link.Text = "Somewhere else";

    Assert.That(backend.LastLinkLabel!.Text, Is.EqualTo("Somewhere else"));
  }

  [Test]
  public void An_activation_passes_the_one_link() {
    var backend = Promoting();
    var link = Realize(Link(), backend);
    LinkLabel.Link? clicked = null;
    link.LinkClicked += (_, e) => clicked = e.Link;

    backend.LastLinkLabel!.RaiseUserActivate();

    Assert.That(clicked, Is.SameAs(link.Links[0]));
  }

  [Test]
  public void Several_links_keep_the_label_painted() {
    var link = Link();
    link.Links.Add(0, 4);
    link.Links.Add(9, 4);

    Assert.That(Realize(link, Promoting()).IsNativeWidget, Is.False);
  }

  [TestCase("LinkColor")]
  [TestCase("LinkBehavior")]
  [TestCase("LinkArea")]
  [TestCase("Disabled link")]
  [TestCase("AutoEllipsis")]
  [TestCase("BorderStyle")]
  [TestCase("Mnemonic")]
  public void Leaving_the_plain_case_moves_a_promoted_link_to_the_painter_and_back(string what) {
    var link = Realize(Link(), Promoting());
    Assert.That(link.IsNativeWidget, Is.True);

    Action undo;
    switch (what) {
      case "LinkColor":
        link.LinkColor = System.Drawing.Color.Red;
        undo = () => link.LinkColor = System.Drawing.Color.Empty;
        break;
      case "LinkBehavior":
        link.LinkBehavior = LinkBehavior.HoverUnderline;
        undo = () => link.LinkBehavior = LinkBehavior.SystemDefault;
        break;
      case "LinkArea":
        link.LinkArea = new LinkArea(5, 3);
        undo = () => link.LinkArea = new LinkArea(0, -1);
        break;
      case "Disabled link":
        link.Links[0].Enabled = false;
        undo = () => link.Links[0].Enabled = true;
        break;
      case "AutoEllipsis":
        link.AutoEllipsis = true;
        undo = () => link.AutoEllipsis = false;
        break;
      case "BorderStyle":
        link.BorderStyle = BorderStyle.FixedSingle;
        undo = () => link.BorderStyle = BorderStyle.None;
        break;
      default:
        link.Text = "&Open the docs";
        undo = () => link.Text = "Open the docs";
        break;
    }

    Assert.That(link.IsNativeWidget, Is.False, "painted");
    undo();
    Assert.That(link.IsNativeWidget, Is.True, "back on the widget");
  }
}
