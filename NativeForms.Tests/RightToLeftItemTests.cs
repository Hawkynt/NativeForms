using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #456: the right-to-left members of strip items and the error provider —
/// <see cref="ToolStripProgressBarItem.RightToLeftLayout"/> fills a gauge from the right,
/// <see cref="ToolStripItem.RightToLeftAutoMirrorImage"/> flips an icon, and
/// <see cref="ErrorProvider.RightToLeft"/> moves the icons to the other side.
/// </summary>
[TestFixture]
internal sealed class RightToLeftItemTests {
  private static (StatusStrip Strip, HeadlessCanvasPeer Canvas, HeadlessBackend Backend) StatusStrip(RightToLeft direction) {
    var strip = new StatusStrip { Bounds = new(0, 0, 300, 24), RightToLeft = direction };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return (strip, backend.Created.OfType<HeadlessCanvasPeer>().Single(), backend);
  }

  [Test]
  public void A_status_strip_gauge_with_RightToLeftLayout_fills_from_the_right_in_a_right_to_left_strip() {
    var (strip, canvas, _) = StatusStrip(RightToLeft.Yes);
    var gauge = new ToolStripProgressBarItem { Value = 50 };
    strip.Items.Add(gauge);
    var raised = 0;
    gauge.RightToLeftLayoutChanged += (_, _) => ++raised;
    var unmirrored = canvas.RaisePaint().Operations;

    gauge.RightToLeftLayout = true;
    var mirrored = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(unmirrored, Does.Contain("fill #FF0078D4 3,4,47,16"), "off: from the left, as before");
      Assert.That(mirrored, Does.Contain("fill #FF0078D4 50,4,47,16"), "on: the 47 px fill ends at the gauge's right border (2 + 96 - 1)");
      Assert.That(mirrored, Does.Contain("fill #FFFFFFFF 2,3,96,18"), "the track stays where it is");
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_status_strip_gauge_with_RightToLeftLayout_in_a_left_to_right_strip_fills_from_the_left() {
    var (strip, canvas, _) = StatusStrip(RightToLeft.No);
    strip.Items.Add(new ToolStripProgressBarItem { Value = 50, RightToLeftLayout = true });

    Assert.That(canvas.RaisePaint().Operations, Does.Contain("fill #FF0078D4 3,4,47,16"));
  }

  [Test]
  public void RightToLeftAutoMirrorImage_flips_an_item_icon_in_a_right_to_left_strip_only() {
    var (strip, canvas, backend) = StatusStrip(RightToLeft.Yes);
    var label = new ToolStripStatusLabel("Back") { Image = backend.CreateImage(16, 16, new int[256]) };
    strip.Items.Add(label);
    var plain = canvas.RaisePaint().Operations;

    label.RightToLeftAutoMirrorImage = true;
    var flipped = canvas.RaisePaint().Operations;
    strip.RightToLeft = RightToLeft.No;
    var leftToRight = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(plain.Exists(o => o.StartsWith("image 16x16 @4,4,", StringComparison.Ordinal)), Is.True, "off: drawn as it is");
      Assert.That(flipped.Exists(o => o.StartsWith("imagemirror 16x16 @4,4,", StringComparison.Ordinal)), Is.True, "on: drawn flipped, in the same box");
      Assert.That(leftToRight.Exists(o => o.StartsWith("image 16x16 @4,4,", StringComparison.Ordinal)), Is.True, "a left-to-right strip never flips it");
    });
  }

  [Test]
  public void A_tool_strip_button_flips_its_icon_too() {
    var backend = new HeadlessBackend();
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25), RightToLeft = RightToLeft.Yes };
    strip.Items.Add(new ToolStripButton("Back") { Image = backend.CreateImage(16, 16, new int[256]), RightToLeftAutoMirrorImage = true });
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);

    var g = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("imagemirror 16x16", StringComparison.Ordinal)), Is.True);
  }

  [Test]
  public void ErrorProvider_RightToLeft_puts_the_icon_on_the_other_side() {
    var field = new TextBox { Bounds = new(30, 10, 100, 20) };
    var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(field);
    Application.Run(form, new HeadlessBackend());
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
    var raised = 0;
    errors.RightToLeftChanged += (_, _) => ++raised;
    errors.SetError(field, "Required");
    errors.SetError(new TextBox(), "unparented");
    var icon = form.Controls.OfType<ErrorProviderIcon>().Single();
    var right = icon.Bounds;

    errors.RightToLeft = true;
    var left = icon.Bounds;
    errors.SetIconAlignment(field, ErrorIconAlignment.TopLeft);
    var topLeft = icon.Bounds;
    errors.RightToLeft = true;

    Assert.Multiple(() => {
      Assert.That(right, Is.EqualTo(new Rectangle(130, 12, 16, 16)), "MiddleRight, left to right");
      Assert.That(left, Is.EqualTo(new Rectangle(14, 12, 16, 16)), "MiddleRight under RightToLeft shows at the middle left");
      Assert.That(topLeft, Is.EqualTo(new Rectangle(130, 10, 16, 16)), "TopLeft under RightToLeft shows at the top right");
      Assert.That(raised, Is.EqualTo(1));
    });
  }
}
