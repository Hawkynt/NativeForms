using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="StatusStrip"/> hosts real controls through <see cref="ToolStripControlHost"/> the way a
/// <see cref="ToolStrip"/> does — a zoom slider or an input box among the status panels.
/// </summary>
[TestFixture]
internal sealed class StatusStripHostTests {
  private static StatusStrip CreateStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, Action<StatusStrip>? before = null) {
    var strip = new StatusStrip { Bounds = new(0, 0, 300, 24) };
    before?.Invoke(strip);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => ReferenceEquals(c, strip.Peer));
    return strip;
  }

  [Test]
  public void A_hosted_control_is_parented_and_placed_after_the_fixed_panels() {
    var box = new TextBox();
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripStatusLabel("Ready"));          // 4 + 35 + 4 = 43 px
    strip.Items.Add(new ToolStripControlHost(box) { HostWidth = 60 });

    canvas.RaisePaint(); // placement runs in the paint pass, as on ToolStrip

    Assert.Multiple(() => {
      Assert.That(box.Parent, Is.SameAs(strip));
      Assert.That(box.Bounds.X, Is.EqualTo(43 + 2), "after the label, inset");
      Assert.That(box.Bounds.Width, Is.EqualTo(60 - 4));
      Assert.That(box.Bounds.Y, Is.EqualTo(2));
      Assert.That(box.Bounds.Height, Is.EqualTo(24 - 4));
      Assert.That(box.IsHandleCreated, Is.True, "realized with the strip");
    });
  }

  [Test]
  public void A_spring_label_pushes_the_hosted_control_to_the_right_edge_before_the_grip() {
    var box = new TextBox();
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripStatusLabel("Ready") { Spring = true });
    strip.Items.Add(new ToolStripControlHost(box) { HostWidth = 80 });

    canvas.RaisePaint();

    Assert.That(box.Bounds.Right, Is.EqualTo(300 - StatusStrip.GripSize - 2));
  }

  [Test]
  public void Hosted_widths_count_as_fixed_widths() {
    var strip = CreateStrip(out _, out _);
    strip.Items.Add(new ToolStripControlHost(new TextBox()) { HostWidth = 70 });

    Assert.That(strip.GetItemWidth(0), Is.EqualTo(70));
  }

  [Test]
  public void A_host_added_before_the_strip_is_shown_is_adopted_when_it_realizes() {
    var box = new TextBox();
    var strip = CreateStrip(out _, out _, s => s.Items.Add(new ToolStripControlHost(box)));

    Assert.Multiple(() => {
      Assert.That(box.Parent, Is.SameAs(strip));
      Assert.That(box.IsHandleCreated, Is.True);
    });
  }

  [Test]
  public void Hiding_the_host_item_hides_the_control_and_showing_it_brings_it_back() {
    var box = new TextBox();
    var strip = CreateStrip(out var canvas, out var backend);
    var host = new ToolStripControlHost(box);
    strip.Items.Add(host);
    canvas.RaisePaint();
    var peer = backend.Created.OfType<HeadlessTextBoxPeer>().Single();

    host.Visible = false;
    canvas.RaisePaint();
    var hiddenPeer = peer.Visible;
    host.Visible = true;
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(hiddenPeer, Is.False);
      Assert.That(peer.Visible, Is.True);
      Assert.That(box.Visible, Is.True);
    });
  }

  [Test]
  public void The_hosted_control_is_not_painted_as_a_panel() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripControlHost(new TextBox()) { Text = "ignored" });

    Assert.That(canvas.RaisePaint().DrewText("ignored"), Is.False);
  }
}
