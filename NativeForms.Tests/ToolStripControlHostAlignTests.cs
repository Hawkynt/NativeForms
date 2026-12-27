using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStripControlHost.ControlAlign</c> and <c>OnHostedControlResize</c> (#761): a hosted control that will not take
/// its whole slot sits where <c>ControlAlign</c> says, and a control resizing itself is reported to the host.
/// </summary>
[TestFixture]
internal sealed class ToolStripControlHostAlignTests {
  private sealed class ProbeHost(Control control) : ToolStripControlHost(control) {
    public int Resizes;

    protected override void OnHostedControlResize(EventArgs e) {
      ++this.Resizes;
      base.OnHostedControlResize(e);
    }
  }

  private static (ToolStrip Strip, T Host) Host<T>(T host) where T : ToolStripControlHost {
    var strip = new ToolStrip { Bounds = new(0, 0, 400, 30) };
    strip.Items.Add(host);
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    return (strip, host);
  }

  [Test]
  public void ControlAlign_defaults_to_the_middle_and_rejects_a_non_alignment() {
    var host = new ToolStripControlHost(new CheckBox());

    Assert.Multiple(() => {
      Assert.That(host.ControlAlign, Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(() => host.ControlAlign = (ContentAlignment)99, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void A_control_that_stays_smaller_than_its_slot_sits_at_ControlAlign() {
    var box = new CheckBox { MaximumSize = new(40, 10) };
    var (_, host) = Host(new ToolStripControlHost(box) { HostWidth = 120 });
    var centered = box.Bounds;
    var slot = host.Bounds;

    host.ControlAlign = ContentAlignment.BottomRight;
    var corner = box.Bounds;

    Assert.Multiple(() => {
      Assert.That(centered.Size, Is.EqualTo(new Size(40, 10)));
      Assert.That(centered.X + (centered.Width / 2), Is.EqualTo(slot.X + (slot.Width / 2)).Within(1));
      Assert.That(corner.Size, Is.EqualTo(new Size(40, 10)));
      Assert.That(corner.Right, Is.LessThanOrEqualTo(slot.Right));
      Assert.That(corner.Right, Is.GreaterThan(centered.Right));
      Assert.That(corner.Bottom, Is.GreaterThan(centered.Bottom));
    });
  }

  [Test]
  public void A_control_that_resizes_itself_is_reported_but_the_strip_placing_it_is_not() {
    var box = new CheckBox();
    var (_, host) = Host(new ProbeHost(box));
    var placed = host.Resizes;

    box.Size = new(10, 10);

    Assert.Multiple(() => {
      Assert.That(placed, Is.Zero, "placing the control is the strip's doing");
      Assert.That(host.Resizes, Is.EqualTo(1));
    });
  }
}
