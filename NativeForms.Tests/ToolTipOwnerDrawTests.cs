using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ToolTip.OwnerDraw"/> with the <see cref="ToolTip.Popup"/> and <see cref="ToolTip.Draw"/>
/// events: an application paints its own tip — a title, rows, a colour swatch — sized as it asks.
/// </summary>
[TestFixture]
internal sealed class ToolTipOwnerDrawTests {
  private static Panel CreatePanel(out ToolTip toolTip, out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 60);

    toolTip = new();
    toolTip.SetToolTip(panel, "hint");
    return panel;
  }

  private static void Hover(HeadlessCanvasPeer canvas, HeadlessBackend backend) {
    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();
  }

  private static HeadlessPopupPeer PopupOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void Popup_is_raised_with_the_control_and_the_default_size_before_the_tip_shows() {
    var panel = CreatePanel(out var toolTip, out var canvas, out var backend);
    PopupEventArgs? seen = null;
    toolTip.Popup += (_, e) => seen = e;

    Hover(canvas, backend);

    Assert.Multiple(() => {
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.AssociatedControl, Is.SameAs(panel));
      Assert.That(seen.ToolTipSize, Is.EqualTo(new Size(36, 24)), "\"hint\" plus padding");
    });
  }

  [Test]
  public void A_size_set_in_Popup_is_the_size_the_tip_is_shown_at() {
    CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.Popup += (_, e) => e.ToolTipSize = new Size(160, 90);

    Hover(canvas, backend);

    Assert.That(PopupOf(backend).ShowCalls.Single().Size, Is.EqualTo(new Size(160, 90)));
  }

  [TestCase(0, 10)]
  [TestCase(10, 0)]
  public void A_degenerate_size_from_Popup_is_clamped_to_one_pixel(int width, int height) {
    CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.Popup += (_, e) => e.ToolTipSize = new Size(width, height);

    Hover(canvas, backend);

    var size = PopupOf(backend).ShowCalls.Single().Size;
    Assert.That(Math.Min(size.Width, size.Height), Is.EqualTo(1));
  }

  [Test]
  public void Cancelling_Popup_shows_nothing() {
    CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.Popup += (_, e) => e.Cancel = true;

    Hover(canvas, backend);

    Assert.Multiple(() => {
      Assert.That(toolTip.Active, Is.False);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().SelectMany(p => p.ShowCalls), Is.Empty);
    });
  }

  [Test]
  public void With_OwnerDraw_the_Draw_handler_paints_instead_of_the_default() {
    var panel = CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.OwnerDraw = true;
    toolTip.Popup += (_, e) => e.ToolTipSize = new Size(120, 40);
    DrawToolTipEventArgs? seen = null;
    toolTip.Draw += (_, e) => {
      seen = e;
      e.Graphics.FillRectangle(Color.Navy, new Rectangle(4, 4, 10, 10)); // a colour swatch
    };
    Hover(canvas, backend);

    var g = PopupOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.AssociatedControl, Is.SameAs(panel));
      Assert.That(seen.ToolTipText, Is.EqualTo("hint"));
      Assert.That(seen.Bounds, Is.EqualTo(new Rectangle(0, 0, 120, 40)));
      Assert.That(g.Operations, Does.Contain("fill #FF000080 4,4,10,10"));
      Assert.That(g.DrewText("hint"), Is.False, "no default painting");
    });
  }

  [Test]
  public void The_default_drawing_helpers_paint_the_standard_tip_parts() {
    CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.OwnerDraw = true;
    toolTip.Draw += (_, e) => {
      e.DrawBackground();
      e.DrawBorder();
      e.DrawText();
    };
    Hover(canvas, backend);

    var g = PopupOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("fill #FFFFFFFF 0,0,36,24"));
      Assert.That(g.Operations, Does.Contain("rect #FFC8C8C8 0,0,35,23"));
      Assert.That(g.DrewText("hint"), Is.True);
    });
  }

  [Test]
  public void OwnerDraw_without_a_Draw_handler_falls_back_to_the_default_tip() {
    CreatePanel(out var toolTip, out var canvas, out var backend);
    toolTip.OwnerDraw = true;
    Hover(canvas, backend);

    Assert.That(PopupOf(backend).RaisePaint().DrewText("hint"), Is.True);
  }

  [Test]
  public void With_OwnerDraw_a_native_widget_gets_the_painted_popup_instead_of_the_platform_tip() {
    var button = new Button { Bounds = new(10, 10, 80, 24), Text = "Go" };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(button);
    Application.Run(form, backend);
    var peer = backend.Created.OfType<HeadlessButtonPeer>().Single();
    var toolTip = new ToolTip { OwnerDraw = true };
    toolTip.SetToolTip(button, "native hint");
    var drawn = 0;
    toolTip.Draw += (_, _) => ++drawn;

    peer.RaisePointerMove(20, 12);
    backend.Timers[0].FireTick();
    PopupOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(peer.ToolTipText, Is.Null.Or.Empty, "the platform tip is not raised");
      Assert.That(PopupOf(backend).LightDismiss, Is.False, "still a passive popup");
      Assert.That(drawn, Is.EqualTo(1));
    });
  }

  [Test]
  public void Without_OwnerDraw_a_native_widget_keeps_the_platform_tip_and_Popup_can_still_cancel_it() {
    var button = new Button { Bounds = new(10, 10, 80, 24), Text = "Go" };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(button);
    Application.Run(form, backend);
    var peer = backend.Created.OfType<HeadlessButtonPeer>().Single();
    var toolTip = new ToolTip();
    toolTip.SetToolTip(button, "native hint");
    toolTip.Popup += (_, e) => e.Cancel = true;

    peer.RaisePointerMove(20, 12);
    backend.Timers[0].FireTick();

    Assert.Multiple(() => {
      Assert.That(peer.ToolTipText, Is.Null.Or.Empty);
      Assert.That(toolTip.Active, Is.False);
    });
  }
}
