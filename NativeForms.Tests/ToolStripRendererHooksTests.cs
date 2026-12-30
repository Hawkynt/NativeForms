using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The renderer hooks converted WinForms renderers override (#761): <see cref="ToolStripRenderer.Initialize"/> and
/// <see cref="ToolStripRenderer.InitializeItem"/>, the menu item, label, status label and sizing grip parts, and a
/// Render… event after each part.
/// </summary>
[TestFixture]
internal sealed class ToolStripRendererHooksTests {
  private sealed class Probe : ToolStripProfessionalRenderer {
    public readonly List<string> Calls = [];

    public static int ArrowOffsets => Offset2X + Offset2Y;

    protected internal override void Initialize(ToolStrip toolStrip) {
      this.Calls.Add("strip " + toolStrip.Name);
      toolStrip.BackColor = Color.DarkSlateGray;
    }

    protected internal override void InitializeItem(ToolStripItem item) => this.Calls.Add("item " + item.Text);

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
      this.Calls.Add($"menu {e.Item!.Text} {(e.Selected ? "hot" : "cold")}");
      base.OnRenderMenuItemBackground(e);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
      this.Calls.Add("text " + e.Text);
      base.OnRenderItemText(e);
    }

    protected override void OnRenderLabelBackground(ToolStripItemRenderEventArgs e) => this.Calls.Add("label " + e.Item!.Text);

    protected override void OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e) {
      this.Calls.Add("status " + e.Item!.Text);
      base.OnRenderToolStripStatusLabelBackground(e);
    }

    protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e) {
      this.Calls.Add("grip " + e.AffectedBounds.Width);
      base.OnRenderStatusStripSizingGrip(e);
    }
  }

  private static HeadlessCanvasPeer Show(Control strip, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  [Test]
  public void A_realized_strip_hands_itself_and_its_items_to_the_renderer() {
    var probe = new Probe();
    var strip = new ToolStrip { Name = "tools", Bounds = new(0, 0, 200, 25), Renderer = probe };
    strip.Items.Add(new ToolStripButton("A"));
    Show(strip, out _);

    strip.Items.Add(new ToolStripButton("B"));

    Assert.Multiple(() => {
      Assert.That(probe.Calls, Is.EqualTo(new[] { "strip tools", "item A", "item B" }));
      Assert.That(strip.BackColor, Is.EqualTo(Color.DarkSlateGray), "what Initialize sets sticks");
    });
  }

  [Test]
  public void Assigning_a_renderer_to_a_live_strip_initializes_it() {
    var strip = new ToolStrip { Name = "tools", Bounds = new(0, 0, 200, 25) };
    strip.Items.Add(new ToolStripButton("A"));
    Show(strip, out _);
    var probe = new Probe();

    strip.Renderer = probe;

    Assert.That(probe.Calls, Is.EqualTo(new[] { "strip tools", "item A" }));
  }

  [Test]
  public void A_menu_bar_paints_its_items_through_the_renderer() {
    var probe = new Probe();
    var menu = new MenuStrip { Bounds = new(0, 0, 300, 24), Renderer = probe };
    menu.Items.Add(new ToolStripMenuItem("File"));
    menu.Items.Add(new ToolStripMenuItem("Edit"));
    var canvas = Show(menu, out _);
    probe.Calls.Clear();

    canvas.RaiseMouseMove(5, 5);
    canvas.RaisePaint();

    Assert.That(probe.Calls, Is.EqualTo(new[] { "menu File hot", "text File", "menu Edit cold", "text Edit" }));
  }

  [Test]
  public void The_default_menu_item_background_fills_a_hot_item_with_the_selection() {
    var menu = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    menu.Items.Add(new ToolStripMenuItem("File"));
    var canvas = Show(menu, out var backend);

    canvas.RaiseMouseMove(5, 5);
    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith($"fill #{backend.Theme.SelectionBackground.ToArgb():X8} 0,0,", StringComparison.Ordinal)), Is.True);
  }

  [Test]
  public void A_status_bar_paints_its_labels_and_grip_through_the_renderer() {
    var probe = new Probe();
    var bar = new StatusStrip { Bounds = new(0, 0, 300, 22), Renderer = probe, SizingGrip = true };
    var ready = new ToolStripStatusLabel("Ready") { BackColor = Color.Gold };
    bar.Items.Add(ready);
    var canvas = Show(bar, out _);
    probe.Calls.Clear();

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(probe.Calls, Is.EqualTo(new[] { "status Ready", "grip 300" }));
      Assert.That(g.Operations, Does.Contain($"fill #{Color.Gold.ToArgb():X8} {ready.Bounds.X},{ready.Bounds.Y},{ready.Bounds.Width},{ready.Bounds.Height}"));
    });
  }

  [Test]
  public void A_tool_strip_label_gets_its_background_part() {
    var probe = new Probe();
    var strip = new ToolStrip { Bounds = new(0, 0, 200, 25), Renderer = probe };
    strip.Items.Add(new ToolStripLabel("Find"));
    var canvas = Show(strip, out _);
    probe.Calls.Clear();

    canvas.RaisePaint();

    Assert.That(probe.Calls, Does.Contain("label Find"));
  }

  [Test]
  public void Each_part_raises_its_render_event_after_painting() {
    var renderer = new ToolStripProfessionalRenderer();
    var strip = new ToolStrip { Bounds = new(0, 0, 200, 25), Renderer = renderer };
    strip.Items.Add(new ToolStripButton("A"));
    strip.Items.Add(new ToolStripSeparator());
    var canvas = Show(strip, out _);
    var seen = new List<string>();
    renderer.RenderToolStripBackground += (_, _) => seen.Add("background");
    renderer.RenderButtonBackground += (_, e) => seen.Add("button " + e.Item!.Text);
    renderer.RenderItemText += (_, e) => seen.Add("text " + e.Text);
    renderer.RenderSeparator += (_, _) => seen.Add("separator");
    renderer.RenderToolStripBorder += (_, _) => seen.Add("border");

    canvas.RaisePaint();

    Assert.That(seen, Is.EqualTo(new[] { "background", "button A", "text A", "separator", "border" }));
  }

  [Test]
  public void An_unsubscribed_render_event_stays_quiet() {
    var renderer = new ToolStripProfessionalRenderer();
    var calls = 0;
    EventHandler<ToolStripItemRenderEventArgs> handler = (_, _) => ++calls;
    renderer.RenderButtonBackground += handler;
    renderer.RenderButtonBackground -= handler;
    var strip = new ToolStrip { Bounds = new(0, 0, 200, 25), Renderer = renderer };
    strip.Items.Add(new ToolStripButton("A"));
    var canvas = Show(strip, out _);

    canvas.RaisePaint();

    Assert.That(calls, Is.Zero);
  }

  [Test]
  public void The_arrow_offsets_are_two_pixels_each() => Assert.That(Probe.ArrowOffsets, Is.EqualTo(4));
}
