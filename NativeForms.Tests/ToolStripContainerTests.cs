using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #349: <see cref="ToolStripContainer"/> docks a <see cref="ToolStripPanel"/> on each edge around a
/// <see cref="ToolStripContentPanel"/> that fills the rest. A container filling a 400 × 300 form.
/// </summary>
[TestFixture]
internal sealed class ToolStripContainerTests {
  private static ToolStripContainer Scene() {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var container = new ToolStripContainer { Dock = DockStyle.Fill };
    form.Controls.Add(container);
    form.RealizeWindow(new HeadlessBackend());
    return container;
  }

  private static ToolStrip Strip() => new(new ToolStripButton("B1"), new ToolStripButton("B2"));

  [Test]
  public void Given_no_strips_then_the_content_panel_fills_the_container() {
    var container = Scene();

    Assert.Multiple(() => {
      Assert.That(container.ContentPanel.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, 300)));
      Assert.That(container.TopToolStripPanel.Orientation, Is.EqualTo(Orientation.Horizontal));
      Assert.That(container.BottomToolStripPanel.Orientation, Is.EqualTo(Orientation.Horizontal));
      Assert.That(container.LeftToolStripPanel.Orientation, Is.EqualTo(Orientation.Vertical));
      Assert.That(container.RightToolStripPanel.Orientation, Is.EqualTo(Orientation.Vertical));
      Assert.That(container.TopToolStripPanelVisible && container.BottomToolStripPanelVisible && container.LeftToolStripPanelVisible && container.RightToolStripPanelVisible, Is.True);
      Assert.That(new ToolStripContainer().Size, Is.EqualTo(new Size(150, 175)));
    });
  }

  [Test]
  public void Given_a_tool_strip_in_the_top_panel_then_the_content_panel_fills_the_rest() {
    var container = Scene();
    var strip = Strip();

    container.TopToolStripPanel.Join(strip);

    var height = strip.Height;
    Assert.Multiple(() => {
      Assert.That(container.TopToolStripPanel.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, height)));
      Assert.That(container.ContentPanel.Bounds, Is.EqualTo(new Rectangle(0, height, 400, 300 - height)));
    });
  }

  [Test]
  public void Given_the_tool_strip_joined_to_the_left_panel_then_it_turns_vertical_and_the_content_panel_shrinks_from_the_left() {
    var container = Scene();
    var strip = Strip();
    container.TopToolStripPanel.Join(strip);

    container.LeftToolStripPanel.Join(strip);

    var width = strip.Width;
    Assert.Multiple(() => {
      Assert.That(strip.Parent, Is.SameAs(container.LeftToolStripPanel));
      Assert.That(strip.IsVertical, Is.True);
      Assert.That(container.TopToolStripPanel.Height, Is.Zero);
      Assert.That(container.LeftToolStripPanel.Bounds, Is.EqualTo(new Rectangle(0, 0, width, 300)));
      Assert.That(container.ContentPanel.Bounds, Is.EqualTo(new Rectangle(width, 0, 400 - width, 300)));
    });
  }

  [Test]
  public void The_top_and_bottom_panels_run_the_whole_width_and_the_side_panels_between_them() {
    var container = Scene();
    var (top, bottom, left, right) = (Strip(), Strip(), Strip(), Strip());
    container.TopToolStripPanel.Join(top);
    container.BottomToolStripPanel.Join(bottom);
    container.LeftToolStripPanel.Join(left);
    container.RightToolStripPanel.Join(right);

    var (th, bh, lw, rw) = (top.Height, bottom.Height, left.Width, right.Width);
    Assert.Multiple(() => {
      Assert.That(container.TopToolStripPanel.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, th)));
      Assert.That(container.BottomToolStripPanel.Bounds, Is.EqualTo(new Rectangle(0, 300 - bh, 400, bh)));
      Assert.That(container.LeftToolStripPanel.Bounds, Is.EqualTo(new Rectangle(0, th, lw, 300 - th - bh)));
      Assert.That(container.RightToolStripPanel.Bounds, Is.EqualTo(new Rectangle(400 - rw, th, rw, 300 - th - bh)));
      Assert.That(container.ContentPanel.Bounds, Is.EqualTo(new Rectangle(lw, th, 400 - lw - rw, 300 - th - bh)));
    });
  }

  [Test]
  public void A_hidden_edge_panel_gives_its_room_to_the_content_panel() {
    var container = Scene();
    container.TopToolStripPanel.Join(Strip());

    container.TopToolStripPanelVisible = false;

    Assert.Multiple(() => {
      Assert.That(container.TopToolStripPanelVisible, Is.False);
      Assert.That(container.ContentPanel.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, 300)));
    });
  }

  [Test]
  public void The_container_takes_no_controls_of_its_own() {
    var container = Scene();

    Assert.That(() => container.Controls.Add(new Button()), Throws.InstanceOf<NotSupportedException>());
  }

  [Test]
  public void The_content_panel_loads_once_and_paints_through_its_renderer() {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var container = new ToolStripContainer { Dock = DockStyle.Fill };
    var loads = 0;
    container.ContentPanel.Load += (_, _) => ++loads;
    form.Controls.Add(container);
    form.RealizeWindow(new HeadlessBackend());

    var renderer = new ContentRenderer();
    var raised = 0;
    renderer.RenderToolStripContentPanelBackground += (_, e) => {
      Assert.That(e.ToolStripContentPanel, Is.SameAs(container.ContentPanel));
      ++raised;
    };
    var changed = 0;
    container.ContentPanel.RendererChanged += (_, _) => ++changed;
    Assert.That(container.ContentPanel.RenderMode, Is.EqualTo(ToolStripRenderMode.System), "the Windows Forms default");

    container.ContentPanel.Renderer = renderer;
    var g = ((HeadlessCanvasPeer)container.ContentPanel.Peer!).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(loads, Is.EqualTo(1));
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(container.ContentPanel.RenderMode, Is.EqualTo(ToolStripRenderMode.Custom));
      Assert.That(renderer.Initialized, Is.SameAs(container.ContentPanel));
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(g.Operations.Count(o => o.StartsWith("fill #FF00FF00", StringComparison.Ordinal)), Is.EqualTo(1));
      Assert.That(g.Operations.Any(o => o.StartsWith("fill ", StringComparison.Ordinal) && !o.StartsWith("fill #FF00FF00", StringComparison.Ordinal)), Is.False, "handled: no background of the panel's own");
      Assert.That(() => container.ContentPanel.RenderMode = ToolStripRenderMode.Custom, Throws.InstanceOf<NotSupportedException>());
    });
  }

  private sealed class ContentRenderer : ToolStripSystemRenderer {
    public ToolStripContentPanel? Initialized;

    protected internal override void InitializeContentPanel(ToolStripContentPanel contentPanel) => this.Initialized = contentPanel;

    protected override void OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs e) {
      e.Graphics.FillRectangle(Color.Lime, new Rectangle(0, 0, e.ToolStripContentPanel.Width, e.ToolStripContentPanel.Height));
      e.Handled = true;
    }
  }
}
