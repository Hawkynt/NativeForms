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
    var plain = DiagramSamples.Realize(Diagram(new NetworkDiagramRenderer { MinNodeSize = 20 }), out _).RaisePaint().Operations;
    var renderer = new Marked { MinNodeSize = 20 };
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

  /// <summary>Renderers the original ships without sizes of their own, and one whose size is the toolkit's.</summary>
  private static GraphicsDiagramRenderer[] Originals => [
    new ChordDiagramRenderer(), new TreeDiagramRenderer(), new FlowChartDiagramRenderer(), new ObjectDiagramRenderer(),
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

  private static TestCaseData Setting<T>(string name, float value, Action<T, float> set, Func<T, float> get) where T : BuiltInDiagramRenderer, new()
    => new TestCaseData(new T(), (Action<BuiltInDiagramRenderer>)(r => set((T)r, value)), (Func<BuiltInDiagramRenderer, float>)(r => get((T)r)), value).SetArgDisplayNames(typeof(T).Name, name);

  /// <summary>The settings of the original's renderers, each with a value that has to show.</summary>
  private static IEnumerable<TestCaseData> Settings => [
    Setting<SankeyDiagramRenderer>("NodeWidth", 40, static (r, v) => r.NodeWidth = v, static r => r.NodeWidth),
    Setting<SankeyDiagramRenderer>("NodePadding", 40, static (r, v) => r.NodePadding = v, static r => r.NodePadding),
    Setting<ChordDiagramRenderer>("GroupGap", 12, static (r, v) => r.GroupGap = v, static r => r.GroupGap),
    Setting<NetworkDiagramRenderer>("MinNodeSize", 26, static (r, v) => r.MinNodeSize = v, static r => r.MinNodeSize),
    Setting<NetworkDiagramRenderer>("MaxNodeSize", 60, static (r, v) => r.MaxNodeSize = v, static r => r.MaxNodeSize),
    Setting<OrgChartDiagramRenderer>("NodeWidth", 200, static (r, v) => r.NodeWidth = v, static r => r.NodeWidth),
    Setting<OrgChartDiagramRenderer>("NodeHeight", 90, static (r, v) => r.NodeHeight = v, static r => r.NodeHeight),
    Setting<OrgChartDiagramRenderer>("LevelSpacing", 80, static (r, v) => r.LevelSpacing = v, static r => r.LevelSpacing),
    Setting<OrgChartDiagramRenderer>("SiblingSpacing", 60, static (r, v) => r.SiblingSpacing = v, static r => r.SiblingSpacing),
    Setting<WBSDiagramRenderer>("NodeWidth", 200, static (r, v) => r.NodeWidth = v, static r => r.NodeWidth),
    Setting<WBSDiagramRenderer>("NodeHeight", 90, static (r, v) => r.NodeHeight = v, static r => r.NodeHeight),
    Setting<WBSDiagramRenderer>("HorizontalSpacing", 60, static (r, v) => r.HorizontalSpacing = v, static r => r.HorizontalSpacing),
    Setting<WBSDiagramRenderer>("VerticalSpacing", 60, static (r, v) => r.VerticalSpacing = v, static r => r.VerticalSpacing),
    Setting<MindMapDiagramRenderer>("MinRadius", 200, static (r, v) => r.MinRadius = v, static r => r.MinRadius),
    Setting<MindMapDiagramRenderer>("RadiusIncrement", 40, static (r, v) => r.RadiusIncrement = v, static r => r.RadiusIncrement),
    Setting<FishboneDiagramRenderer>("BoneAngle", 80, static (r, v) => r.BoneAngle = v, static r => r.BoneAngle),
    Setting<DecisionTreeDiagramRenderer>("DecisionSize", 180, static (r, v) => r.DecisionSize = v, static r => r.DecisionSize),
    Setting<DecisionTreeDiagramRenderer>("OutcomeWidth", 200, static (r, v) => r.OutcomeWidth = v, static r => r.OutcomeWidth),
    Setting<DecisionTreeDiagramRenderer>("OutcomeHeight", 90, static (r, v) => r.OutcomeHeight = v, static r => r.OutcomeHeight),
    Setting<ClassDiagramRenderer>("ClassWidth", 250, static (r, v) => r.ClassWidth = v, static r => r.ClassWidth),
    Setting<ClassDiagramRenderer>("HeaderHeight", 90, static (r, v) => r.HeaderHeight = v, static r => r.HeaderHeight),
    Setting<ClassDiagramRenderer>("MemberLineHeight", 40, static (r, v) => r.MemberLineHeight = v, static r => r.MemberLineHeight),
    Setting<SequenceDiagramRenderer>("HeaderHeight", 80, static (r, v) => r.HeaderHeight = v, static r => r.HeaderHeight),
    Setting<SequenceDiagramRenderer>("LifelineSpacing", 220, static (r, v) => r.LifelineSpacing = v, static r => r.LifelineSpacing),
    Setting<SequenceDiagramRenderer>("MessageSpacing", 80, static (r, v) => r.MessageSpacing = v, static r => r.MessageSpacing),
    Setting<StateDiagramRenderer>("StateWidth", 200, static (r, v) => r.StateWidth = v, static r => r.StateWidth),
    Setting<StateDiagramRenderer>("StateHeight", 90, static (r, v) => r.StateHeight = v, static r => r.StateHeight),
    Setting<ActivityDiagramRenderer>("ActivityWidth", 200, static (r, v) => r.ActivityWidth = v, static r => r.ActivityWidth),
    Setting<ActivityDiagramRenderer>("ActivityHeight", 90, static (r, v) => r.ActivityHeight = v, static r => r.ActivityHeight),
    Setting<UseCaseDiagramRenderer>("UseCaseWidth", 250, static (r, v) => r.UseCaseWidth = v, static r => r.UseCaseWidth),
    Setting<UseCaseDiagramRenderer>("UseCaseHeight", 120, static (r, v) => r.UseCaseHeight = v, static r => r.UseCaseHeight),
    Setting<UseCaseDiagramRenderer>("ActorSize", 80, static (r, v) => r.ActorSize = v, static r => r.ActorSize),
    Setting<ComponentDiagramRenderer>("ComponentWidth", 220, static (r, v) => r.ComponentWidth = v, static r => r.ComponentWidth),
    Setting<ComponentDiagramRenderer>("ComponentHeight", 120, static (r, v) => r.ComponentHeight = v, static r => r.ComponentHeight),
    Setting<DeploymentDiagramRenderer>("NodeWidth", 260, static (r, v) => r.NodeWidth = v, static r => r.NodeWidth),
    Setting<DeploymentDiagramRenderer>("NodeHeight", 180, static (r, v) => r.NodeHeight = v, static r => r.NodeHeight),
    Setting<PackageDiagramRenderer>("PackageWidth", 260, static (r, v) => r.PackageWidth = v, static r => r.PackageWidth),
    Setting<PackageDiagramRenderer>("PackageHeight", 160, static (r, v) => r.PackageHeight = v, static r => r.PackageHeight),
    Setting<TimingDiagramRenderer>("RowHeight", 30, static (r, v) => r.RowHeight = v, static r => r.RowHeight),
  ];

  [TestCaseSource(nameof(Settings))]
  public void A_setting_of_the_original_shows_and_does_so_after_the_first_paint_too(BuiltInDiagramRenderer renderer, Action<BuiltInDiagramRenderer> set, Func<BuiltInDiagramRenderer, float> get, float value) {
    var diagram = DiagramSamples.Bare(renderer.DiagramType, 1600, 1400);
    DiagramSamples.Fill(diagram);
    diagram.CustomRenderer = renderer;
    var canvas = DiagramSamples.Realize(diagram, out _);
    var before = canvas.RaisePaint().Operations.ToArray();
    set(renderer);
    var after = canvas.RaisePaint().Operations.ToArray();
    Assert.Multiple(() => {
      Assert.That(get(renderer), Is.EqualTo(value));
      Assert.That(after, Is.Not.EqualTo(before));
      Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(after));
    });
  }

  private static DiagramControl Sized(BuiltInDiagramRenderer renderer) {
    var diagram = DiagramSamples.Bare(renderer.DiagramType, 1600, 1400);
    DiagramSamples.Fill(diagram);
    diagram.CustomRenderer = renderer;
    return diagram;
  }

  [Test]
  public void Sizes_of_the_original_are_the_least_a_node_gets() {
    var states = Sized(new StateDiagramRenderer { StateWidth = 140, StateHeight = 70 });
    var classes = Sized(new ClassDiagramRenderer { ClassWidth = 220, HeaderHeight = 60, MemberLineHeight = 30 });
    var packages = Sized(new PackageDiagramRenderer { PackageWidth = 180, PackageHeight = 90 });
    var small = Sized(new StateDiagramRenderer { StateWidth = 1, StateHeight = float.NaN });
    var plain = DiagramSamples.Bare(DiagramType.StateDiagram, 1600, 1400);
    DiagramSamples.Fill(plain);
    Assert.Multiple(() => {
      foreach (var node in states.Nodes)
        Assert.That(states.Scene.BoundsOf(node) is { Width: >= 139, Height: >= 69 }, $"{node.Id} {states.Scene.BoundsOf(node)}");
      Assert.That(classes.ClassNodes.Select(classes.Scene.BoundsOf).Select(static b => b.Width), Is.All.EqualTo(220).Within(2));
      Assert.That(classes.Scene.BoundsOf(classes.ClassNodes[1]).Height, Is.EqualTo(60 + 10 + 2 * 31).Within(3), "head, rule and two fields");
      Assert.That(packages.Scene.BoundsOf(packages.Packages[2]) is { Width: >= 179, Height: >= 101 }, "the tab stands on top");
      foreach (var (own, given) in small.Nodes.Zip(plain.Nodes))
        Assert.That(small.Scene.BoundsOf(own), Is.EqualTo(plain.Scene.BoundsOf(given)), "a text is never cut");
    });
  }

  [Test]
  public void Lifelines_and_messages_keep_the_distance_asked_for() {
    var diagram = Sized(new SequenceDiagramRenderer { LifelineSpacing = 300, MessageSpacing = 90 });
    var lines = diagram.Lifelines.Select(diagram.Scene.BoundsOf).Select(static b => b.X + b.Width / 2).ToArray();
    Assert.Multiple(() => {
      Assert.That(lines[1] - lines[0], Is.EqualTo(300).Within(1));
      Assert.That(lines[2] - lines[1], Is.EqualTo(300).Within(1));
    });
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

  /// <summary>A renderer that draws two things of the application's own beside a node.</summary>
  private sealed class Spots : GraphicsDiagramRenderer {
    public override DiagramType DiagramType => DiagramType.Network;

    public override void Render(GraphicsDiagramRenderContext context) {
      var plot = context.PlotArea;
      context.RegisterHitTestRect(context.Diagram.Nodes[0], new(plot.X, plot.Y, 50, 50));
      context.RegisterHitTestRect("spot", new(plot.X + 100, plot.Y, 50, 50));
      context.RegisterHitTestRect(7, new(plot.X + 200, plot.Y, 50, 50));
    }
  }

  [Test]
  public void An_object_of_the_application_can_be_clicked_and_hovered() {
    var diagram = Diagram(new Spots());
    diagram.SelectionMode = DiagramSelectionMode.Single;
    var seen = new List<string>();
    diagram.ElementClicked += (_, e) => seen.Add($"click {e.Subject} {e.ElementTypeName} {e.Bounds.Width}");
    diagram.ElementHovered += (_, e) => seen.Add($"hover {e.Subject}");
    diagram.NodeClicked += (_, _) => seen.Add("node");
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var plot = diagram.PlotArea;
    foreach (var x in new[] { 110, 120, 210, 10 }) {
      canvas.RaiseMouseMove(plot.X + x, plot.Y + 10);
      canvas.RaisePaint();
    }

    Assert.That(seen, Is.EqualTo(new[] { "hover spot", "hover 7", "hover " + diagram.Nodes[0] }), "a paint between does not make it another one");
    seen.Clear();
    foreach (var x in new[] { 110, 10 }) {
      canvas.RaiseMouseDown(plot.X + x, plot.Y + 10);
      canvas.RaiseMouseUp(plot.X + x, plot.Y + 10);
    }

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { "click spot String 50", "click " + diagram.Nodes[0] + " DiagramNode 50", "node" }));
      Assert.That(diagram.HitTest(plot.X + 210, plot.Y + 10).Element?.Tag, Is.EqualTo(7));
      Assert.That(FrameworkDiagramEvents.ElementArgs(null, new(1.6f, 2, 3, 4)) is { Bounds: { X: 2, Width: 3 } } args && args.Subject is null && args.ElementTypeName == "Unknown");
    });
  }

  [Test]
  public void A_list_of_the_applications_own_repaints_the_diagram_and_leaves_its_elements_alone() {
    var diagram = Diagram();
    var canvas = DiagramSamples.Realize(diagram, out _);
    var before = canvas.RaisePaint().Operations.ToArray();
    var node = diagram.Nodes[0];
    var list = new DiagramList<DiagramNode>(diagram);
    var repaints = canvas.InvalidateCount;
    list.Add(node);
    list.AddRange(new DiagramNode("x"), new DiagramNode("y"));
    Assert.That(canvas.InvalidateCount, Is.GreaterThan(repaints));
    Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(before), "the diagram shows its own nodes");

    list[1] = node;
    list.Remove(node);
    list.Clear();
    new DiagramList<DiagramNode>(null).Add(node);
    node.Label = "Renamed";
    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains("Renamed"), "the node is still the diagram's");
  }

  [Test]
  public void The_package_does_not_bring_in_the_charts() {
    var references = typeof(GraphicsDiagramRenderer).Assembly.GetReferencedAssemblies().Select(static a => a.Name);
    Assert.That(references, Has.None.Contains("Charting"));
  }
}
