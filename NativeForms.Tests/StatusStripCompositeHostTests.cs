using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="StatusStrip"/> hosting a composite owner-drawn control — one with children of its own,
/// like a zoom slider with an input box — realizes it once, lays it out and shows the form (#426). The
/// hosts are placed by the layout pass, never by painting: on Win32 moving a child window invalidates its
/// parent, so a paint that moved a control which then resized itself queued the next paint, forever.
/// </summary>
[TestFixture]
internal sealed class StatusStripCompositeHostTests {
  /// <summary>A zoom control: owner-drawn, with a text box child it keeps at its right edge.</summary>
  private sealed class ZoomBox : OwnerDrawnControl {
    public ZoomBox(int keptHeight = 0) {
      this.Box = new TextBox { Text = "100%" };
      this.Controls.Add(this.Box);
      this.Resize += (_, _) => {
        ++this.Resizes;

        // A composite that keeps the height its text box wants, whatever slot it is handed.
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
      Assert.Fail("the form did not come up within 10 s: layout and realization kept re-entering each other");

    if (failure is not null)
      System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
  }

  private static (Form Form, StatusStrip Strip, HeadlessBackend Backend) Build(ToolStripControlHost? host) {
    var form = new Form { ClientSize = new(500, 300) };
    var strip = new StatusStrip { Dock = DockStyle.Bottom };
    strip.Items.Add(new ToolStripStatusLabel("Ready") { Spring = true });
    if (host is not null)
      strip.Items.Add(host);

    form.Controls.Add(strip);
    return (form, strip, new HeadlessBackend());
  }

  private static HeadlessCanvasPeer CanvasOf(StatusStrip strip) => (HeadlessCanvasPeer)strip.Peer!;

  [Test]
  public void A_composite_host_is_realized_once_and_placed_before_the_form_loads() {
    WithinTimeout(() => {
      var zoom = new ZoomBox();
      var (form, strip, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 150 });
      Rectangle atLoad = default;
      var realizedAtLoad = false;
      form.Load += (_, _) => {
        atLoad = zoom.Bounds;
        realizedAtLoad = zoom.IsHandleCreated && zoom.Box.IsHandleCreated;
      };

      Application.Run(form, backend);

      Assert.Multiple(() => {
        Assert.That(realizedAtLoad, Is.True, "the host and its child are realized when Load fires");
        Assert.That(atLoad, Is.EqualTo(new Rectangle(strip.Width - StatusStrip.GripSize - 150 + 2, 2, 150 - 4, strip.Height - 4)), "and already in their slot, with no paint yet");
        Assert.That(backend.Created.Count(p => ReferenceEquals(p, zoom.Peer)), Is.EqualTo(1), "the host is realized once");
        Assert.That(backend.Created.OfType<HeadlessTextBoxPeer>().Count(), Is.EqualTo(1), "and so is its child");
        Assert.That(zoom.Box.Bounds.Right, Is.EqualTo(zoom.Width), "the composite laid its child out");
      });
    });
  }

  [Test]
  public void A_zero_host_width_takes_the_width_of_the_control() {
    WithinTimeout(() => {
      var zoom = new ZoomBox();
      var (form, strip, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 0 });

      Application.Run(form, backend);
      CanvasOf(strip).RaisePaint();

      Assert.Multiple(() => {
        Assert.That(zoom.Width, Is.EqualTo(150), "the control's own width");
        Assert.That(strip.GetItemWidth(1), Is.EqualTo(150 + 4), "plus the inset on both sides");
        Assert.That(zoom.Bounds.Right, Is.EqualTo(strip.Width - StatusStrip.GripSize - 2));
      });
    });
  }

  [Test]
  public void A_composite_host_added_after_show_is_realized_and_placed() {
    WithinTimeout(() => {
      var (form, strip, backend) = Build(null);
      Application.Run(form, backend);
      var zoom = new ZoomBox();

      strip.Items.Add(new ToolStripControlHost(zoom) { HostWidth = 120 });

      Assert.Multiple(() => {
        Assert.That(zoom.Parent, Is.SameAs(strip));
        Assert.That(zoom.IsHandleCreated && zoom.Box.IsHandleCreated, Is.True);
        Assert.That(backend.Created.OfType<HeadlessTextBoxPeer>().Count(), Is.EqualTo(1));
        Assert.That(zoom.Bounds.Width, Is.EqualTo(120 - 4));
        Assert.That(zoom.Bounds.Right, Is.EqualTo(strip.Width - StatusStrip.GripSize - 2));
      });
    });
  }

  [Test]
  public void Painting_the_strip_never_moves_a_hosted_control() {
    var zoom = new ZoomBox(keptHeight: 30);
    var (form, strip, backend) = Build(new ToolStripControlHost(zoom) { HostWidth = 150 });
    Application.Run(form, backend);
    var settled = zoom.Bounds;
    zoom.Resizes = 0;

    for (var i = 0; i < 5; ++i)
      CanvasOf(strip).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(zoom.Resizes, Is.Zero, "a paint is no layout pass");
      Assert.That(zoom.Bounds, Is.EqualTo(settled));
    });
  }

  [Test]
  public void A_host_that_keeps_its_own_height_settles_in_one_pass() {
    WithinTimeout(() => {
      var zoom = new ZoomBox(keptHeight: 30);
      var host = new ToolStripControlHost(zoom) { HostWidth = 150 };
      var (form, strip, backend) = Build(host);
      Application.Run(form, backend);
      zoom.Resizes = 0;

      host.HostWidth = 170; // one layout trigger

      Assert.Multiple(() => {
        Assert.That(zoom.Height, Is.EqualTo(30), "the strip does not fight the size the control chose");
        Assert.That(zoom.Width, Is.EqualTo(170 - 4), "but it did take the new slot");
        Assert.That(zoom.Resizes, Is.LessThanOrEqualTo(2), "the slot, then the control's own answer, and no more");
      });
    });
  }

  [Test]
  public void Changing_a_panel_moves_the_hosts_behind_it_without_a_paint() {
    var zoom = new ZoomBox();
    var form = new Form { ClientSize = new(500, 300) };
    var strip = new StatusStrip { Dock = DockStyle.Bottom };
    var message = new ToolStripStatusLabel("Ready");
    strip.Items.AddRange(message, new ToolStripControlHost(zoom) { HostWidth = 100 });
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    var before = zoom.Left;

    message.Text = "Ready and waiting";

    Assert.That(zoom.Left, Is.GreaterThan(before));
  }
}
