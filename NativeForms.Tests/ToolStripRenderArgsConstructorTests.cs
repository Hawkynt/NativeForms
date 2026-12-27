using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The public render-argument constructors converted WinForms code calls to drive a renderer itself (#761):
/// each fills what the strip would, from the strip or item it is given.
/// </summary>
[TestFixture]
internal sealed class ToolStripRenderArgsConstructorTests {
  private static (ToolStrip Strip, RecordingGraphics Graphics) Realized(params ToolStripItem[] items) {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    foreach (var item in items)
      strip.Items.Add(item);
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());
    return (strip, new RecordingGraphics());
  }

  [Test]
  public void Strip_arguments_cover_the_whole_strip_in_its_background_colour() {
    var (strip, g) = Realized();
    strip.BackColor = Color.Teal;

    var e = new ToolStripRenderEventArgs(g, strip);
    var part = new ToolStripRenderEventArgs(g, strip, new(1, 2, 3, 4), Color.Red);

    Assert.Multiple(() => {
      Assert.That(e.AffectedBounds, Is.EqualTo(new Rectangle(0, 0, 300, 25)));
      Assert.That(e.BackColor, Is.EqualTo(Color.Teal));
      Assert.That(e.ToolStrip, Is.SameAs(strip));
      Assert.That(e.Theme, Is.Not.Null);
      Assert.That(e.ConnectedArea, Is.EqualTo(Rectangle.Empty));
      Assert.That((part.AffectedBounds, part.BackColor), Is.EqualTo((new Rectangle(1, 2, 3, 4), Color.Red)));
    });
  }

  [Test]
  public void Item_arguments_take_the_slot_and_state_of_the_item() {
    var button = new ToolStripButton("Go") { Checked = true };
    var (strip, g) = Realized(button);

    var e = new ToolStripItemRenderEventArgs(g, button);

    Assert.Multiple(() => {
      Assert.That(e.Item, Is.SameAs(button));
      Assert.That(e.ToolStrip, Is.SameAs(strip));
      Assert.That(e.ItemBounds, Is.EqualTo(button.Bounds));
      Assert.That(e.Checked, Is.True);
      Assert.That(e.Enabled, Is.True);
    });
  }

  [Test]
  public void Text_image_separator_arrow_and_grip_arguments_carry_their_parts() {
    var button = new ToolStripButton("Go") { Image = new HeadlessImage(16, 16) };
    var separator = new ToolStripSeparator();
    var (strip, g) = Realized(button, separator);
    var font = new Font("Serif", 11);

    var text = new ToolStripItemTextRenderEventArgs(g, button, "Go", new(1, 1, 30, 20), Color.Blue, font, ContentAlignment.MiddleLeft);
    var own = new ToolStripItemImageRenderEventArgs(g, button, new(2, 2, 16, 16));
    var other = new HeadlessImage(8, 8);
    var image = new ToolStripItemImageRenderEventArgs(g, button, other, new(3, 3, 8, 8));
    var line = new ToolStripSeparatorRenderEventArgs(g, separator, true);
    var arrow = new ToolStripArrowRenderEventArgs(g, button, new(4, 4, 5, 5), Color.Green, ArrowDirection.Down);
    var grip = new ToolStripGripRenderEventArgs(g, strip);

    Assert.Multiple(() => {
      Assert.That((text.Text, text.TextRectangle, text.TextColor, text.TextFont), Is.EqualTo(("Go", new Rectangle(1, 1, 30, 20), Color.Blue, font)));
      Assert.That(own.Image, Is.SameAs(button.Image));
      Assert.That((image.Image, image.ImageRectangle), Is.EqualTo(((IImage)other, new Rectangle(3, 3, 8, 8))));
      Assert.That(line.Vertical, Is.True);
      Assert.That((arrow.ArrowRectangle, arrow.ArrowColor, arrow.Direction), Is.EqualTo((new Rectangle(4, 4, 5, 5), Color.Green, ArrowDirection.Down)));
      Assert.That((grip.GripBounds, grip.GripStyle), Is.EqualTo((strip.GripRectangle, strip.GripStyle)));
    });
  }

  private sealed class PlainRenderer : ToolStripRenderer;

  private sealed class ShoutingRenderer : ToolStripRenderer {
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
      e.Text = e.Text.ToUpperInvariant();
      e.TextRectangle = e.TextRectangle with { X = e.TextRectangle.X + 3 };
      base.OnRenderItemText(e);
    }
  }

  [Test]
  public void A_renderer_can_change_the_caption_and_its_box_before_painting_it() {
    var renderer = new ShoutingRenderer();
    var button = new ToolStripButton("go") { DisplayStyle = ToolStripItemDisplayStyle.Text };
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25), Renderer = renderer };
    strip.Items.Add(button);
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());

    var painted = ((HeadlessCanvasPeer)strip.Peer!).RaisePaint().Operations;

    Assert.That(painted, Has.Some.Contains("GO"));
  }

  [Test]
  public void A_renderer_paints_from_arguments_built_in_code() {
    var (strip, g) = Realized();
    strip.BackColor = Color.Teal;
    g.Operations.Clear();

    new PlainRenderer().DrawToolStripBackground(new ToolStripRenderEventArgs(g, strip));

    Assert.That(g.Operations, Does.Contain($"fill #{Color.Teal.ToArgb():X8} 0,0,300,25"));
  }
}
