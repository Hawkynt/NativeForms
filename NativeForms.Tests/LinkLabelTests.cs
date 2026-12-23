using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

[TestFixture]
internal sealed class LinkLabelTests {
  // DefaultTheme.Accent as the recording graphics formats it.
  private const string _Accent = "#FF0078D4";

  // DefaultTheme.DisabledText.
  private const string _Disabled = "#FF9A9A9A";

  private static HeadlessCanvasPeer Realize(LinkLabel link) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(link);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static void Click(HeadlessCanvasPeer canvas, int x, int y, MouseButtons button = MouseButtons.Left) {
    canvas.RaiseMouseDown(x, y, button);
    canvas.RaiseMouseUp(x, y, button);
  }

  private static bool DrewIn(RecordingGraphics g, string text, string color)
      => g.Operations.Exists(o => o.StartsWith($"text \"{text}\" {color}"));

  [Test]
  public void Paints_text_in_accent_color_with_underline() {
    // "Link" measures 28x16 in the headless backend; TopLeft, as in Windows Forms, puts it at y = 0.
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var canvas = Realize(link);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrewIn(g, "Link", _Accent), Is.True, "accent text");
      Assert.That(g.Operations, Does.Contain($"line {_Accent} 0,15-28,15"), "underline under the text extent");
    });
  }

  [Test]
  public void Defaults_match_Windows_Forms() {
    var link = new LinkLabel { Text = "Link" };

    Assert.Multiple(() => {
      Assert.That(link.TextAlign, Is.EqualTo(ContentAlignment.TopLeft));
      Assert.That(link.LinkBehavior, Is.EqualTo(LinkBehavior.SystemDefault));
      Assert.That(link.LinkColor, Is.EqualTo(Color.Empty), "empty means the theme decides");
      Assert.That(link.ActiveLinkColor, Is.EqualTo(Color.Empty));
      Assert.That(link.VisitedLinkColor, Is.EqualTo(Color.Empty));
      Assert.That(link.DisabledLinkColor, Is.EqualTo(Color.Empty));
      Assert.That(link.LinkArea, Is.EqualTo(new LinkArea(0, 4)), "one link over the whole text");
      Assert.That(link.Links, Has.Count.EqualTo(1));
      Assert.That(link.Links.LinksAdded, Is.False);
    });
  }

  [Test]
  public void Pressing_and_releasing_on_the_link_raises_LinkClicked_with_it() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    LinkLabelLinkClickedEventArgs? args = null;
    link.LinkClicked += (_, e) => args = e;
    var canvas = Realize(link);

    Click(canvas, 10, 8, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(args, Is.Not.Null);
      Assert.That(args!.Link, Is.SameAs(link.Links[0]));
      Assert.That(args.Button, Is.EqualTo(MouseButtons.Right));
    });
  }

  [Test]
  public void A_release_without_a_press_or_off_the_text_does_not_raise() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var clicks = 0;
    link.LinkClicked += (_, _) => ++clicks;
    var canvas = Realize(link);

    canvas.RaiseMouseUp(10, 8); // never pressed
    Click(canvas, 100, 8);      // right of the 28px text extent
    Click(canvas, 10, 25);      // below it
    canvas.RaiseMouseDown(10, 8);
    canvas.RaiseMouseUp(100, 8); // pressed on the link, released off it

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Two_links_clicking_the_second_passes_the_second() {
    // "Go home or away": "home" spans x 21..49, "away" x 77..105.
    var link = new LinkLabel { Text = "Go home or away", Bounds = new(0, 0, 200, 20) };
    var home = link.Links.Add(3, 4, "home");
    var away = link.Links.Add(11, 4, "away");
    LinkLabelLinkClickedEventArgs? args = null;
    link.LinkClicked += (_, e) => args = e;
    var canvas = Realize(link);

    Click(canvas, 90, 8);

    Assert.Multiple(() => {
      Assert.That(link.Links, Has.Count.EqualTo(2), "the first real link replaced the whole-text one");
      Assert.That(link.Links[0], Is.SameAs(home));
      Assert.That(args?.Link, Is.SameAs(away));
      Assert.That(args!.Link!.LinkData, Is.EqualTo("away"));
    });

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Go \" #FF") && !o.Contains(_Accent)), Is.True, "plain text in the fore colour");
      Assert.That(DrewIn(g, "home", _Accent), Is.True);
      Assert.That(DrewIn(g, "away", _Accent), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \" or \"") && !o.Contains(_Accent)), Is.True);
    });
  }

  [Test]
  public void Clicking_between_links_raises_Click_but_not_LinkClicked() {
    var link = new LinkLabel { Text = "Go home or away", Bounds = new(0, 0, 200, 20) };
    link.Links.Add(3, 4);
    link.Links.Add(11, 4);
    var clicks = 0;
    var linkClicks = 0;
    link.Click += (_, _) => ++clicks;
    link.LinkClicked += (_, _) => ++linkClicks;
    var canvas = Realize(link);

    Click(canvas, 60, 8); // over " or "

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(linkClicks, Is.Zero);
    });
  }

  [Test]
  public void Overlapping_links_throw_and_leave_the_collection_as_it_was() {
    var link = new LinkLabel { Text = "Go home or away" };
    var first = link.Links.Add(3, 4);

    Assert.Multiple(() => {
      Assert.That(() => link.Links.Add(5, 4), Throws.InvalidOperationException);
      Assert.That(link.Links, Is.EqualTo(new[] { first }));
    });
  }

  [Test]
  public void Links_are_kept_in_text_order_and_found_by_name() {
    var link = new LinkLabel { Text = "Go home or away" };
    var away = link.Links.Add(11, 4);
    var home = new LinkLabel.Link(3, 4) { Name = "Home" };
    var index = link.Links.Add(home);

    Assert.Multiple(() => {
      Assert.That(index, Is.Zero);
      Assert.That(link.Links[1], Is.SameAs(away));
      Assert.That(link.Links["home"], Is.SameAs(home), "names match in any case");
      Assert.That(link.Links.ContainsKey("HOME"), Is.True);
    });

    link.Links.RemoveByKey("home");
    Assert.That(link.Links, Is.EqualTo(new[] { away }));
  }

  [Test]
  public void LinkArea_replaces_the_links_and_an_empty_area_removes_them() {
    var link = new LinkLabel { Text = "Go home", Bounds = new(0, 0, 200, 20) };
    var canvas = Realize(link);

    link.LinkArea = new LinkArea(3, 4);
    Assert.Multiple(() => {
      Assert.That(link.Links, Has.Count.EqualTo(1));
      Assert.That(link.LinkArea, Is.EqualTo(new LinkArea(3, 4)));
      Assert.That(DrewIn(canvas.RaisePaint(), "home", _Accent), Is.True);
    });

    link.LinkArea = new LinkArea(0, 0);
    Assert.Multiple(() => {
      Assert.That(link.Links, Is.Empty);
      Assert.That(canvas.RaisePaint().Operations.Exists(o => o.Contains(_Accent)), Is.False, "no link left");
      Assert.That(() => link.LinkArea = new LinkArea(-1, 2), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => link.LinkArea = new LinkArea(0, -2), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Link_ranges_count_the_raw_text_and_skip_the_mnemonic_mark() {
    // Ranges count "&Open docs" as written; the stripped caption "Open docs" is what is drawn.
    var link = new LinkLabel { Text = "&Open docs", Bounds = new(0, 0, 200, 20), LinkArea = new LinkArea(6, 4) };
    var canvas = Realize(link);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Open \"") && !o.Contains(_Accent)), Is.True);
      Assert.That(DrewIn(g, "docs", _Accent), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith("line ") && o.EndsWith(" 0,15-6,15")), Is.True, "the mnemonic O is underlined");
    });
  }

  [Test]
  public void Enter_and_Space_activate_the_focused_link() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var clicks = 0;
    link.LinkClicked += (_, e) => {
      Assert.That(e.Link, Is.SameAs(link.Links[0]));
      ++clicks;
    };
    var canvas = Realize(link);

    Assert.That(canvas.Focusable, Is.True, "link labels take keyboard focus");

    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Space);

    Assert.That(clicks, Is.EqualTo(2));
  }

  [Test]
  public void Tab_moves_from_link_to_link_and_Enter_activates_the_one_focused() {
    var link = new LinkLabel { Text = "Go home or away", Bounds = new(0, 0, 200, 20) };
    link.Links.Add(3, 4);
    var away = link.Links.Add(11, 4);
    LinkLabel.Link? clicked = null;
    link.LinkClicked += (_, e) => clicked = e.Link;
    var canvas = Realize(link);
    canvas.RaiseGotFocus();

    Assert.That(canvas.RaisePaint().Operations, Does.Contain("rect #FF7EBAE8 21,0,28,16"), "the first link has the focus");

    canvas.RaiseKeyDown(Keys.Tab);

    Assert.That(canvas.RaisePaint().Operations, Does.Contain("rect #FF7EBAE8 77,0,28,16"), "Tab moved to the second");

    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That(clicked, Is.SameAs(away));

    canvas.RaiseKeyDown(Keys.Left);
    Assert.That(canvas.RaisePaint().Operations, Does.Contain("rect #FF7EBAE8 21,0,28,16"), "Left goes back");
  }

  [Test]
  public void Tab_on_the_last_link_leaves_the_label() {
    var link = new LinkLabel { Text = "Go home or away", Bounds = new(0, 0, 200, 20), TabIndex = 0 };
    link.Links.Add(3, 4);
    link.Links.Add(11, 4);
    var next = new Button { Text = "Next", Bounds = new(0, 30, 80, 24), TabIndex = 1 };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(link);
    form.Controls.Add(next);
    Application.Run(form, backend);
    var canvas = (HeadlessCanvasPeer)link.Peer!;
    link.Focus();

    canvas.RaiseKeyDown(Keys.Tab);
    Assert.That(link.Focused, Is.True, "the first Tab stays on the label, moving to the second link");

    canvas.RaiseKeyDown(Keys.Tab);
    Assert.That(next.Focused, Is.True, "the second leaves it");
  }

  [Test]
  public void Disabled_links_are_greyed_and_cannot_be_clicked() {
    var link = new LinkLabel { Text = "Go home", Bounds = new(0, 0, 200, 20), LinkArea = new LinkArea(3, 4) };
    link.Links[0].Enabled = false;
    var clicks = 0;
    link.LinkClicked += (_, _) => ++clicks;
    var canvas = Realize(link);

    Click(canvas, 30, 8);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.Zero);
      Assert.That(DrewIn(canvas.RaisePaint(), "home", _Disabled), Is.True, "the theme's disabled colour");
    });

    link.DisabledLinkColor = Color.Red;
    Assert.That(DrewIn(canvas.RaisePaint(), "home", "#FFFF0000"), Is.True);
  }

  [Test]
  public void The_link_colours_follow_their_properties() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30), LinkColor = Color.Green, ActiveLinkColor = Color.Red, VisitedLinkColor = Color.Blue };
    var canvas = Realize(link);

    Assert.That(DrewIn(canvas.RaisePaint(), "Link", "#FF008000"), Is.True, "at rest");

    canvas.RaiseMouseDown(10, 8);
    Assert.That(DrewIn(canvas.RaisePaint(), "Link", "#FFFF0000"), Is.True, "pressed");

    canvas.RaiseMouseUp(10, 8);
    link.LinkVisited = true;
    Assert.That(DrewIn(canvas.RaisePaint(), "Link", "#FF0000FF"), Is.True, "visited");
  }

  [Test]
  public void Visited_shifts_the_painted_color_away_from_accent() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var canvas = Realize(link);

    Assert.That(DrewIn(canvas.RaisePaint(), "Link", _Accent), Is.True);

    link.Visited = true; // the legacy alias forwards to LinkVisited
    Assert.Multiple(() => {
      Assert.That(link.LinkVisited, Is.True);
      Assert.That(link.Links[0].Visited, Is.True, "LinkVisited is the first link's flag");
    });

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("Link"), Is.True, "still paints the text");
      Assert.That(DrewIn(g, "Link", _Accent), Is.False, "no longer plain accent");
    });
  }

  [Test]
  public void HoverUnderline_underlines_only_the_link_under_the_pointer() {
    var link = new LinkLabel { Text = "Go home or away", Bounds = new(0, 0, 200, 20), LinkBehavior = LinkBehavior.HoverUnderline };
    link.Links.Add(3, 4);
    link.Links.Add(11, 4);
    var canvas = Realize(link);

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("line ")), Is.False, "nothing underlined at rest");

    canvas.RaiseMouseMove(90, 8);
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"line {_Accent} 77,15-105,15"), "the hovered link");
      Assert.That(g.Operations.Count(o => o.StartsWith("line ")), Is.EqualTo(1), "and only it");
      Assert.That(DrewIn(g, "away", _Accent), Is.True, "hovering keeps the colour, as in Windows Forms");
    });

    canvas.RaiseMouseLeave();
    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("line ")), Is.False, "leaving removes it");
  }

  [Test]
  public void NeverUnderline_draws_no_underline() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30), LinkBehavior = LinkBehavior.NeverUnderline };
    var canvas = Realize(link);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrewIn(g, "Link", _Accent), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith("line ")), Is.False);
    });
  }

  [Test]
  public void Focus_paints_the_ring_around_the_text_extent_and_blur_removes_it() {
    // "Link" measures 28x16 at the top left. The ring is the shared faint-accent primitive: accent
    // blended halfway toward the control background.
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var canvas = Realize(link);

    canvas.RaiseLostFocus();
    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("rect ")), Is.False, "no ring while unfocused");

    canvas.RaiseGotFocus();
    Assert.That(canvas.RaisePaint().Operations, Does.Contain("rect #FF7EBAE8 0,0,28,16"), "faint accent ring around the text");

    canvas.RaiseLostFocus();
    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("rect ")), Is.False, "blur removes the ring");
  }

  [Test]
  public void MouseUp_inside_the_link_raises_Click_and_LinkClicked() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30) };
    var order = new List<string>();
    link.Click += (_, _) => order.Add("Click");
    link.LinkClicked += (_, _) => order.Add("LinkClicked");
    var canvas = Realize(link);

    Click(canvas, 10, 8);

    Assert.That(order, Is.EqualTo(new[] { "Click", "LinkClicked" }), "Windows Forms raises the generic Click first");
  }

  [Test]
  public void TextAlign_places_the_links() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30), TextAlign = ContentAlignment.BottomRight };
    var canvas = Realize(link);

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("text \"Link\"") && o.EndsWith("@92,14")), Is.True);
  }

  [Test]
  public void An_image_sits_beside_the_link() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30), Image = new HeadlessImage(16, 16) };
    var canvas = Realize(link);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrawnImages, Has.Count.EqualTo(1));
      Assert.That(DrewIn(g, "Link", _Accent), Is.True);
    });
  }

  [Test]
  public void AutoEllipsis_cuts_the_link_with_an_ellipsis_in_its_colour() {
    var link = new LinkLabel { Text = "A rather long link", Bounds = new(0, 0, 70, 20), AutoEllipsis = true };
    var canvas = Realize(link);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith($"text \"A rather") && o.Contains("…\" " + _Accent)), Is.True);
      Assert.That(link.EllipsisToolTipText, Is.EqualTo("A rather long link"));
    });
  }

  [Test]
  public void BorderStyle_draws_a_frame() {
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 0, 120, 30), BorderStyle = BorderStyle.FixedSingle };
    var canvas = Realize(link);

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("rect ") && o.EndsWith(" 0,0,119,29")), Is.True);
  }
}
