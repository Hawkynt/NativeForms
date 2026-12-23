using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="ToolStrip"/> places its hosted controls in its layout pass, never while painting (#459).
/// On Win32 moving a child window invalidates its parent, so a paint that moved a control which then
/// resized itself queued the next paint, and the strip repainted without end.
/// </summary>
[TestFixture]
internal sealed class ToolStripSelfSizingHostTests {
  /// <summary>A composite: owner-drawn, with a text box child at its right edge, optionally keeping
  /// the height that box wants whatever slot it is handed.</summary>
  private sealed class ZoomBox : OwnerDrawnControl {
    public ZoomBox(int keptHeight = 0) {
      this.Box = new TextBox { Text = "100%" };
      this.Controls.Add(this.Box);
      this.Resize += (_, _) => {
        ++this.Resizes;
        if (keptHeight > 0 && this.Height != keptHeight)
          this.Height = keptHeight;

        this.Box.Bounds = new(Math.Max(0, this.Width - 40), 0, Math.Min(40, this.Width), this.Height);
      };
    }

    public TextBox Box { get; }

    public int Resizes { get; set; }

    protected override Size DefaultSize => new(150, 22);
  }

  /// <summary>Runs <paramref name="body"/> on its own thread and fails instead of hanging the run.</summary>
  private static void WithinTimeout(Action body) {
    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        body();
      } catch (Exception e) {
        failure = e;
      }
    }) { IsBackground = true };
    thread.Start();
    if (!thread.Join(TimeSpan.FromSeconds(10)))
      Assert.Fail("the form did not come up within 10 s: the strip and its host kept re-placing each other");

    if (failure is not null)
      System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
  }

  private static (Form Form, ToolStrip Strip, ToolStripButton Button, HeadlessBackend Backend) Build(ToolStripControlHost? host) {
    var form = new Form { ClientSize = new(500, 300) };
    var strip = new ToolStrip { Dock = DockStyle.Top };
    var button = new ToolStripButton("Open");
    strip.Items.Add(button);
    if (host is not null)
      strip.Items.Add(host);

    form.Controls.Add(strip);
    return (form, strip, button, new HeadlessBackend());
  }

  private static HeadlessCanvasPeer CanvasOf(ToolStrip strip) => (HeadlessCanvasPeer)strip.Peer!;

  /// <summary>The slot the strip gives the host after the button: inset by the button padding, 2 px
  /// from the top and bottom.</summary>
  private static Rectangle SlotOf(ToolStrip strip, int hostWidth)
      => new(strip.MeasureItemWidth(0) + ToolStrip.ButtonPadding, 2, hostWidth - (2 * ToolStrip.ButtonPadding), strip.Height - 4);

  [Test]
  public void A_host_is_placed_before_the_form_loads() {
    WithinTimeout(() => {
      var zoom = new ZoomBox();
      var (form, strip, _, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 150 });
      Rectangle atLoad = default;
      form.Load += (_, _) => atLoad = zoom.Bounds;

      Application.Run(form, backend);

      Assert.Multiple(() => {
        Assert.That(atLoad, Is.EqualTo(SlotOf(strip, 150)), "in its slot with no paint yet");
        Assert.That(zoom.Box.Bounds.Right, Is.EqualTo(zoom.Width), "and the composite laid its child out");
      });
    });
  }

  [Test]
  public void Painting_the_strip_never_moves_a_hosted_control() {
    WithinTimeout(() => {
      var zoom = new ZoomBox(keptHeight: 30);
      var (form, strip, _, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 150 });
      Application.Run(form, backend);
      var settled = zoom.Bounds;
      zoom.Resizes = 0;

      for (var i = 0; i < 5; ++i)
        CanvasOf(strip).RaisePaint();

      Assert.Multiple(() => {
        Assert.That(zoom.Resizes, Is.Zero, "a paint is no layout pass");
        Assert.That(zoom.Bounds, Is.EqualTo(settled));
      });
    });
  }

  [Test]
  public void A_host_that_keeps_its_own_height_settles_in_one_pass() {
    WithinTimeout(() => {
      var zoom = new ZoomBox(keptHeight: 30);
      var host = new ToolStripControlHost(zoom) { HostWidth = 150 };
      var (form, strip, _, backend) = Build(host);
      Application.Run(form, backend);
      zoom.Resizes = 0;

      host.HostWidth = 170; // one layout trigger

      Assert.Multiple(() => {
        Assert.That(zoom.Height, Is.EqualTo(30), "the strip does not fight the size the control chose");
        Assert.That(zoom.Width, Is.EqualTo(170 - (2 * ToolStrip.ButtonPadding)), "but it did take the new slot");
        Assert.That(zoom.Resizes, Is.LessThanOrEqualTo(2), "the slot, then the control's own answer, and no more");
      });
    });
  }

  [Test]
  public void A_host_added_after_show_is_placed_without_a_paint() {
    WithinTimeout(() => {
      var (form, strip, _, backend) = Build(null);
      Application.Run(form, backend);
      var zoom = new ZoomBox();

      strip.Items.Add(new ToolStripControlHost(zoom) { HostWidth = 120 });

      Assert.Multiple(() => {
        Assert.That(zoom.Parent, Is.SameAs(strip));
        Assert.That(zoom.IsHandleCreated && zoom.Box.IsHandleCreated, Is.True);
        Assert.That(zoom.Bounds, Is.EqualTo(SlotOf(strip, 120)));
      });
    });
  }

  [Test]
  public void Changing_a_button_moves_the_host_behind_it_without_a_paint() {
    var zoom = new ZoomBox();
    var (form, _, button, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 100 });
    Application.Run(form, backend);
    var before = zoom.Left;

    button.Text = "Open a recent file";

    Assert.That(zoom.Left, Is.GreaterThan(before));
  }

  [Test]
  public void Narrowing_the_strip_hides_an_overflowed_host_without_a_paint() {
    var zoom = new ZoomBox();
    var (form, strip, _, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 150 });
    Application.Run(form, backend);
    var peer = (HeadlessCanvasPeer)zoom.Peer!;
    Assert.That(peer.Visible, Is.True);

    form.ClientSize = new(120, 300);

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.True);
      Assert.That(peer.Visible, Is.False, "the overflowed host's peer is hidden by the layout pass");
    });

    form.ClientSize = new(500, 300);

    Assert.That(peer.Visible, Is.True, "room again brings it back");
  }
}
