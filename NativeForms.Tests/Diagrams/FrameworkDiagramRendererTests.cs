using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.WinForms;
using Hawkynt.NativeForms.Diagrams.WinForms.Renderers;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>Diagram renderers written against GDI+ (#557): what they are given, where they draw and what can be clicked.</summary>
[TestFixture]
internal sealed class FrameworkDiagramRendererTests {
  /// <summary>A renderer as an application of the original has it: a row of boxes.</summary>
  private sealed class Boxes : GraphicsDiagramRenderer {
    public GraphicsDiagramRenderContext? Seen;

    public override DiagramType DiagramType => DiagramType.Network;

    public override void Render(GraphicsDiagramRenderContext context) {
      this.Seen = context;
      var g = context.Graphics;
      var canvas = new VirtualCanvas(80, 40);
      canvas.LayoutAsGrid([.. context.Diagram.Nodes.Select(static n => n.Id)]);
      foreach (var (id, _) in canvas.GetVirtualPositions()) {
        var node = context.Diagram.Nodes.First(n => n.Id == id);
        var box = new RectangleF(context.PlotArea.X + 100 * context.Diagram.Nodes.IndexOf(node), context.PlotArea.Y + 50, 80, 40);
        using var brush = new SolidBrush(id == context.HighlightedNodeId ? Color.Gold : Color.Navy);
        FillRoundedRectangle(g, brush, box, 6);
        context.RegisterHitTestRect(node, box);
      }
    }

    public override IList<GraphicsDiagramLegendItem> GetLegendItems(DiagramControl diagram) => [new() { Text = "Boxes", Color = Color.Navy }];
  }

  private static DiagramControl Diagram(DiagramRenderer? renderer = null) {
    var diagram = new DiagramControl { Bounds = new(0, 0, 500, 300), CustomRenderer = renderer };
    diagram.Nodes.AddRange(new DiagramNode("a"), new DiagramNode("b"));
    diagram.Edges.Add(new DiagramEdge("a", "b"));
    return diagram;
  }

  private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";

  [Test]
  public void A_renderer_of_the_application_draws_into_the_plot_and_its_nodes_can_be_clicked() {
    var renderer = new Boxes();
    var diagram = Diagram(renderer);
    var clicked = new List<string>();
    diagram.NodeClicked += (_, e) => clicked.Add(e.Node.Id);
    var canvas = DiagramSamples.Realize(diagram, out _);
    var painted = canvas.RaisePaint().Operations;
    var plot = diagram.PlotArea;

    canvas.RaiseMouseDown(plot.X + 140, plot.Y + 70);
    canvas.RaiseMouseUp(plot.X + 140, plot.Y + 70);
    Assert.Multiple(() => {
      Assert.That(painted, Has.Some.Contains(Hex(Color.Navy)).And.Some.Contains("\"Boxes\""));
      Assert.That(renderer.Seen!.PlotArea, Is.EqualTo((RectangleF)plot));
      Assert.That(renderer.Seen!.TotalBounds, Is.EqualTo(new RectangleF(0, 0, 500, 300)));
      Assert.That(renderer.Seen!.AnimationProgress, Is.EqualTo(1));
      Assert.That(clicked, Is.EqualTo(new[] { "b" }));
      Assert.That(diagram.HitTest(plot.X + 90, plot.Y + 70).ElementType, Is.EqualTo(DiagramHitTestElement.PlotArea));
    });
  }

  [Test]
  public void The_node_under_the_pointer_is_handed_to_the_next_paint() {
    var renderer = new Boxes();
    var diagram = Diagram(renderer);
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    canvas.RaiseMouseMove(diagram.PlotArea.X + 10, diagram.PlotArea.Y + 60);
    var painted = canvas.RaisePaint().Operations;
    Assert.That(renderer.Seen!.HighlightedNodeId, Is.EqualTo("a"));
    Assert.That(painted, Has.Some.Contains(Hex(Color.Gold)));
  }

  [Test]
  public void Zoom_and_pan_move_the_drawing_and_what_can_be_hit() {
    var diagram = Diagram(new Boxes());
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var plot = diagram.PlotArea;
    diagram.ZoomLevel = 2;
    diagram.PanOffset = new(-30, 10);
    canvas.RaisePaint();
    // The second box is 100,50 to 180,90 from the plot's corner before zoom, so 170,110 to 330,190 now.
    Assert.Multiple(() => {
      Assert.That(diagram.HitTest(plot.X + 172, plot.Y + 112).Node?.Id, Is.EqualTo("b"));
      Assert.That(diagram.HitTest(plot.X + 167, plot.Y + 112).Node, Is.Null);
      Assert.That(diagram.HitTest(plot.X + 172, plot.Y + 112).Bounds, Is.EqualTo(new Rectangle(plot.X + 170, plot.Y + 110, 160, 80)));
    });
  }

  [Test]
  public void A_renderer_moves_its_picture_by_the_eased_progress() {
    var clock = DiagramControl.Clock;
    try {
      var now = 0L;
      DiagramControl.Clock = () => now;
      var renderer = new Boxes();
      var diagram = Diagram(renderer);
      diagram.EnableAnimation = true;
      diagram.AnimationDuration = 100;
      var backend = new HeadlessBackend { ClientAreaAnimation = true };
      var form = new Form { Bounds = new(0, 0, 900, 700) };
      form.Controls.Add(diagram);
      Application.Run(form, backend);
      var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
      canvas.RaisePaint();
      now = 50;
      backend.Timers.Single(static t => t.IsRunning).FireTick();
      canvas.RaisePaint();
      Assert.That(renderer.Seen!.AnimationProgress, Is.EqualTo(0.875).Within(1e-9));
    } finally {
      DiagramControl.Clock = clock;
    }
  }

  [Test]
  public void A_registered_renderer_draws_its_type_in_every_diagram() {
    DiagramRenderers.Register(DiagramType.Network, new Boxes());
    try {
      Assert.That(DiagramSamples.Realize(Diagram(), out _).RaisePaint().Operations, Has.Some.Contains(Hex(Color.Navy)));
    } finally {
      DiagramRenderers.Register(DiagramType.Network, null);
    }

    Assert.That(DiagramSamples.Realize(Diagram(), out _).RaisePaint().Operations, Has.None.Contains(Hex(Color.Navy)));
  }

  /// <summary>A renderer that lets one of the original's draw and marks a node.</summary>
  private sealed class Marked : NetworkDiagramRenderer {
    public RectangleF Mark;

    public override void Render(GraphicsDiagramRenderContext context) {
      base.Render(context);
      this.Mark = context.HitTestRects[context.Diagram.Nodes[0]];
      context.Graphics.DrawEllipse(Pens.Red, this.Mark);
    }
  }

  [Test]
  public void A_renderer_deriving_from_one_of_the_original_draws_over_its_picture() {
    var plain = DiagramSamples.Realize(Diagram(), out _).RaisePaint().Operations;
    var renderer = new Marked();
    var diagram = Diagram(renderer);
    var canvas = DiagramSamples.Realize(diagram, out _);
    var painted = canvas.RaisePaint().Operations;
    var mark = renderer.Mark;
    Assert.Multiple(() => {
      Assert.That(plain, Is.SubsetOf(painted));
      Assert.That(painted, Has.Some.Contains(Hex(Color.Red)));
      Assert.That(diagram.HitTest((int)(mark.X + mark.Width / 2), (int)(mark.Y + mark.Height / 2)).Node?.Id, Is.EqualTo("a"));
    });
  }

  /// <summary>Every renderer the original ships, by its type.</summary>
  private static GraphicsDiagramRenderer[] Originals => [
    new SankeyDiagramRenderer(), new ChordDiagramRenderer(), new TreeDiagramRenderer(), new FlowChartDiagramRenderer(), new ClassDiagramRenderer(),
    new C4ContextDiagramRenderer(), new C4DeploymentDiagramRenderer(), new KanbanDiagramRenderer(), new SWOTDiagramRenderer(), new WaveformDiagramRenderer(),
  ];

  [Test]
  public void The_renderers_of_the_original_draw_what_the_toolkit_draws([ValueSource(nameof(Originals))] GraphicsDiagramRenderer renderer) {
    var expected = DiagramSamples.Bare(renderer.DiagramType);
    DiagramSamples.Fill(expected);
    var actual = DiagramSamples.Bare(DiagramType.Arc);
    actual.CustomRenderer = renderer;
    DiagramSamples.Fill(actual);
    var painted = DiagramSamples.Realize(actual, out _).RaisePaint().Operations;
    Assert.That(painted, Is.EqualTo(DiagramSamples.Realize(expected, out _).RaisePaint().Operations));
  }

  /// <summary>A C4 renderer of the application's own, on the shapes of the original.</summary>
  private sealed class People : C4DiagramRendererBase {
    public override DiagramType DiagramType => DiagramType.C4Context;

    public override void Render(GraphicsDiagramRenderContext context) {
      var plot = context.PlotArea;
      this.DrawC4SystemBoundary(context.Graphics, context, plot, "Bank");
      this.DrawC4Person(context.Graphics, context, new(plot.X, plot.Y, 100, 140), "Customer", "Has an account", Color.Navy);
      this.DrawC4Container(context.Graphics, context, new(plot.X + 200, plot.Y, 160, 120), "Web", "C#", "Shows accounts", Color.Teal);
      this.DrawC4Relationship(context.Graphics, new(plot.X + 100, plot.Y + 70), new(plot.X + 200, plot.Y + 70), "uses", "HTTPS", context.Diagram.Font);
    }
  }

  [Test]
  public void The_shapes_of_the_C4_base_serve_a_renderer_of_the_application() {
    var painted = DiagramSamples.Realize(Diagram(new People()), out _).RaisePaint().Operations;
    foreach (var text in new[] { "Bank", "Customer", "Web", "[C#]", "uses" })
      Assert.That(painted, Has.Some.Contains(text));
  }

  [Test]
  public void The_package_does_not_bring_in_the_charts() {
    var references = typeof(GraphicsDiagramRenderer).Assembly.GetReferencedAssemblies().Select(static a => a.Name);
    Assert.That(references, Has.None.Contains("Charting"));
  }
}
