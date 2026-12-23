using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>ToolStripLabel with link mode, and the status label's border (#461).</summary>
[TestFixture]
internal sealed class ToolStripLabelTests {
  private static ToolStrip CreateToolStrip(out HeadlessCanvasPeer canvas, params ToolStripItem[] items) {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 28) };
    strip.Items.AddRange(items);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  private static StatusStrip CreateStatusStrip(out HeadlessCanvasPeer canvas, params ToolStripItem[] items) {
    var strip = new StatusStrip { Bounds = new(0, 0, 300, 24), SizingGrip = false };
    strip.Items.AddRange(items);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  [Test]
  public void A_status_label_is_a_label() => Assert.That(new ToolStripStatusLabel(), Is.InstanceOf<ToolStripLabel>());

  [Test]
  public void A_plain_label_takes_no_hover_fill_and_paints_in_the_text_colour() {
    CreateToolStrip(out var canvas, new ToolStripLabel("Find:")); // width 8 + 35 = 43

    canvas.RaiseMouseMove(5, 5);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.StartsWith("fill #FFECECEC"), "no hover fill");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"Find:\" #FF1A1A1A"));
      Assert.That(g.Operations, Has.None.StartsWith("line #FF1A1A1A"), "no underline");
    });
  }

  [Test]
  public void A_link_paints_in_its_colour_with_an_underline_and_raises_Click() {
    var link = new ToolStripLabel("Help") { IsLink = true, LinkColor = Color.FromArgb(0, 0, 255) };
    var strip = CreateToolStrip(out var canvas, link);
    var clicks = 0;
    link.Click += (_, _) => ++clicks;

    var g = canvas.RaisePaint();
    canvas.RaiseMouseMove(5, 5);
    var cursor = strip.Cursor;
    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseUp(5, 5);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("text \"Help\" #FF0000FF"));
      Assert.That(g.Operations, Has.Some.StartsWith("line #FF0000FF 4,"), "underline from the caption's left edge");
      Assert.That(cursor, Is.SameAs(Cursors.Hand));
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void ActiveLinkColor_shows_while_pressed_and_VisitedLinkColor_once_visited() {
    var link = new ToolStripLabel("Help") { IsLink = true, ActiveLinkColor = Color.Red, VisitedLinkColor = Color.Purple };
    CreateToolStrip(out var canvas, link);

    canvas.RaiseMouseDown(5, 5);
    var pressed = canvas.RaisePaint();
    canvas.RaiseMouseUp(5, 5);
    link.LinkVisited = true;
    var visited = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(pressed.Operations, Has.Some.StartsWith("text \"Help\" #FFFF0000"));
      Assert.That(pressed.Operations, Has.None.StartsWith("fill #FF0078D4"), "a link has no pressed fill");
      Assert.That(visited.Operations, Has.Some.StartsWith("text \"Help\" #FF800080"));
    });
  }

  [TestCase(LinkBehavior.NeverUnderline, false, false)]
  [TestCase(LinkBehavior.HoverUnderline, false, true)]
  [TestCase(LinkBehavior.AlwaysUnderline, true, true)]
  [TestCase(LinkBehavior.SystemDefault, true, true)]
  public void LinkBehavior_decides_the_underline(LinkBehavior behavior, bool resting, bool hovered) {
    var link = new ToolStripLabel("Help") { IsLink = true, LinkBehavior = behavior, LinkColor = Color.Blue };
    CreateToolStrip(out var canvas, link);

    var away = canvas.RaisePaint().Operations.Exists(static o => o.StartsWith("line #FF0000FF"));
    canvas.RaiseMouseMove(5, 5);
    var over = canvas.RaisePaint().Operations.Exists(static o => o.StartsWith("line #FF0000FF"));

    Assert.That((away, over), Is.EqualTo((resting, hovered)));
  }

  [Test]
  public void A_status_link_clicks_and_shows_the_hand_cursor() {
    var link = new ToolStripStatusLabel("Updates") { IsLink = true };
    var strip = CreateStatusStrip(out var canvas, link);
    var clicks = 0;
    link.Click += (_, _) => ++clicks;

    canvas.RaiseMouseMove(5, 5);
    var cursor = strip.Cursor;
    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseUp(5, 5);
    canvas.RaiseMouseLeave();

    Assert.Multiple(() => {
      Assert.That(cursor, Is.SameAs(Cursors.Hand));
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(strip.Cursor, Is.SameAs(Cursors.Arrow), "the bar's own cursor comes back");
    });
  }

  [Test]
  public void BorderSides_draw_flat_edges_in_the_border_colour() {
    // "Ready" is 8 + 35 = 43 wide, spanning x = 0..42 of the 24 px high bar.
    CreateStatusStrip(out var canvas, new ToolStripStatusLabel("Ready") { BorderSides = ToolStripStatusLabelBorderSides.Left | ToolStripStatusLabelBorderSides.Right });

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 0,0-0,23"), "left edge");
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 42,0-42,23"), "right edge");
      Assert.That(g.Operations.Count(static o => o.StartsWith("line #FFC8C8C8")), Is.EqualTo(3), "the bar's own top line plus two edges");
    });
  }

  [Test]
  public void A_sunken_border_shades_the_top_left_and_lights_the_bottom_right_twice() {
    CreateStatusStrip(out var canvas, new ToolStripStatusLabel("Ready") { BorderSides = ToolStripStatusLabelBorderSides.All, BorderStyle = Border3DStyle.Sunken });

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 0,0-42,0"), "outer top, shaded");
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 1,1-41,1"), "inner top, shaded");
      Assert.That(g.Operations.Count(static o => o.StartsWith("line #FFFFFFFF")), Is.EqualTo(4), "two lit lines each at the bottom and the right");
    });
  }
}
