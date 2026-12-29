using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>
/// What every diagram has whatever its type: it lays out once per change, fits its plot, zooms about the pointer, pans,
/// finds what lies under a point, selects, explains its groups in a legend and moves in when it is shown.
/// </summary>
[TestFixture]
internal sealed class DiagramControlTests {
  private static DiagramControl Sample(DiagramType type = DiagramType.FlowChart) {
    var diagram = new DiagramControl { Bounds = new(0, 0, 600, 400), DiagramType = type };
    DiagramSamples.Fill(diagram);
    return diagram;
  }

  /// <summary>The middle of an element in the control.</summary>
  private static Point Middle(DiagramControl diagram, DiagramElement element) {
    var plot = diagram.PlotArea;
    for (var y = plot.Top; y < plot.Bottom; y += 2)
      for (var x = plot.Left; x < plot.Right; x += 2)
        if (diagram.HitTest(x, y) is { Element: { } hit } result && ReferenceEquals(hit, element))
          return element is DiagramEdge ? new(x, y) : new(result.Bounds.X + result.Bounds.Width / 2, result.Bounds.Y + result.Bounds.Height / 2);
    throw new AssertionException($"{element} is not on the surface");
  }

  // ---- defaults and data ----

  [Test]
  public void A_new_diagram_has_the_defaults_of_the_original() {
    var diagram = new DiagramControl();
    Assert.Multiple(() => {
      Assert.That(diagram.DiagramType, Is.EqualTo(DiagramType.Network));
      Assert.That(diagram.ShowLegend, Is.True);
      Assert.That(diagram.LegendPosition, Is.EqualTo(DiagramLegendPosition.Right));
      Assert.That(diagram.EnableTooltips, Is.True);
      Assert.That(diagram.TooltipTrigger, Is.EqualTo(DiagramTooltipTrigger.Hover));
      Assert.That(diagram.SelectionMode, Is.EqualTo(DiagramSelectionMode.None));
      Assert.That(diagram.EnableAnimation, Is.False);
      Assert.That((diagram.MinZoom, diagram.MaxZoom, diagram.ZoomStep, diagram.ZoomLevel), Is.EqualTo((0.1f, 10f, 0.1f, 1f)));
      Assert.That(diagram.DiagramPadding, Is.EqualTo(10));
      Assert.That((diagram.ShowZoomIndicator, diagram.ShowZoomSlider), Is.EqualTo((false, true)));
      Assert.That(diagram.ZoomIndicatorPosition, Is.EqualTo(DiagramCornerPosition.BottomRight));
    });
  }

  [Test]
  public void An_empty_diagram_of_any_type_paints([Values] DiagramType type) {
    var diagram = new DiagramControl { Bounds = new(0, 0, 300, 200), DiagramType = type };
    var canvas = DiagramSamples.Realize(diagram, out _);

    Assert.DoesNotThrow(() => canvas.RaisePaint());
    Assert.That(diagram.HitTest(150, 100).ElementType, Is.EqualTo(DiagramHitTestElement.PlotArea));
  }

  [Test]
  public void Any_size_paints_without_an_exception([Values] DiagramType type, [Values(0, 1, 15, 40, 3000)] int size) {
    var diagram = Sample(type);
    diagram.Title = "Title";
    var canvas = DiagramSamples.Realize(diagram, out _);
    diagram.Size = new(size, size);

    Assert.DoesNotThrow(() => canvas.RaisePaint());
  }

  [Test]
  public void A_change_of_data_lays_out_again_and_a_repaint_does_not() {
    var renderer = new CountingRenderer();
    var diagram = new DiagramControl { Bounds = new(0, 0, 300, 200), CustomRenderer = renderer };
    var node = new DiagramNode("a");
    diagram.Nodes.Add(node);
    var canvas = DiagramSamples.Realize(diagram, out _);

    canvas.RaisePaint();
    canvas.RaisePaint();
    diagram.ZoomLevel = 2;
    canvas.RaisePaint();
    Assert.That(renderer.Layouts, Is.EqualTo(1), "zoom and repaint replay the scene");

    node.Label = "changed";
    canvas.RaisePaint();
    Assert.That(renderer.Layouts, Is.EqualTo(2));

    diagram.Nodes.Remove(node);
    canvas.RaisePaint();
    Assert.That(renderer.Layouts, Is.EqualTo(3));

    node.Label = "no longer ours";
    canvas.RaisePaint();
    Assert.That(renderer.Layouts, Is.EqualTo(3), "a removed element is let go");

    diagram.Size = new(320, 220);
    canvas.RaisePaint();
    Assert.That(renderer.Layouts, Is.EqualTo(3), "a renderer that does not look at the viewport is only moved on resize");
  }

  [Test]
  public void Clear_empties_every_collection() {
    var diagram = Sample();
    diagram.Clear();
    Assert.That((diagram.Nodes.Count, diagram.Edges.Count, diagram.SankeyLinks.Count, diagram.HierarchyNodes.Count), Is.EqualTo((0, 0, 0, 0)));
  }

  [Test]
  public void A_registered_renderer_draws_its_type_until_it_is_taken_back() {
    var renderer = new CountingRenderer();
    DiagramRenderers.Register(DiagramType.Arc, renderer);
    try {
      Assert.That(DiagramRenderers.Get(DiagramType.Arc), Is.SameAs(renderer));
    } finally {
      DiagramRenderers.Register(DiagramType.Arc, null);
    }

    Assert.That(DiagramRenderers.Get(DiagramType.Arc), Is.Not.SameAs(renderer));
  }

  [Test]
  public void Every_type_has_a_renderer_that_says_so([Values] DiagramType type)
    => Assert.That(DiagramRenderers.Get(type).DiagramType, Is.EqualTo(type));

  // ---- layout ----

  [Test]
  public void Every_type_draws_its_sample_inside_the_plot([Values] DiagramType type) {
    var diagram = Sample(type);
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();

    var plot = diagram.PlotArea;
    var boxes = Elements(diagram).Select(diagram.HitBounds).Where(static b => !b.IsEmpty).ToList();
    Assert.Multiple(() => {
      Assert.That(diagram.Scene.Count, Is.GreaterThan(3));
      Assert.That(boxes, Is.Not.Empty);
      foreach (var box in boxes)
        Assert.That(Rectangle.Inflate(plot, 2, 2).Contains(box), Is.True, $"{box} in {plot}");
    });
  }

  private static IEnumerable<DiagramElement> Elements(DiagramControl diagram)
    => [
      .. diagram.Nodes, .. diagram.Edges, .. diagram.SankeyLinks, .. diagram.HierarchyNodes, .. diagram.ClassNodes, .. diagram.ClassRelations, .. diagram.Lifelines, .. diagram.Messages, .. diagram.Activations,
      .. diagram.Actors, .. diagram.UseCases, .. diagram.Swimlanes, .. diagram.Components, .. diagram.DeploymentNodes, .. diagram.Packages, .. diagram.Signals, .. diagram.Entities, .. diagram.Relationships,
      .. diagram.DataFlowElements, .. diagram.GitCommits, .. diagram.GitBranches, .. diagram.Requirements, .. diagram.RequirementRelations, .. diagram.Racks, .. diagram.RackDevices,
      .. diagram.PacketFields, .. diagram.ByteFields,
      .. diagram.Sets, .. diagram.SetIntersections, .. diagram.MatrixItems, .. diagram.JourneyStages, .. diagram.JourneyStages.SelectMany(static s => s.Actions), .. diagram.BPMNElements, .. diagram.KanbanColumns, .. diagram.KanbanCards,
    ];

  [Test]
  public void Title_and_legend_take_their_room_from_the_plot([Values] DiagramLegendPosition position) {
    var diagram = Sample();
    diagram.Title = "Orders";
    diagram.LegendPosition = position;
    var canvas = DiagramSamples.Realize(diagram, out _);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Orders"), Is.True);
      Assert.That(diagram.PlotArea.Top, Is.GreaterThan(10));
      Assert.That(g.DrewText("Input"), Is.EqualTo(position != DiagramLegendPosition.None));
      Assert.That(new Rectangle(0, 0, 600, 400).Contains(diagram.PlotArea), Is.True);
    });
  }

  [Test]
  public void The_legend_names_the_groups_in_the_colours_of_their_nodes() {
    var diagram = Sample(DiagramType.Network);
    diagram.ColorPalette = DiagramColorPalette.Tableau10;
    var g = DiagramSamples.Realize(diagram, out _).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Control") && g.DrewText("Input"), Is.True);
      Assert.That(diagram.PaletteColor(0), Is.Not.EqualTo(diagram.PaletteColor(1)));
      Assert.That(diagram.HitTest(diagram.Width - 14, 16).ElementType, Is.EqualTo(DiagramHitTestElement.Legend));
    });
  }

  [Test]
  public void Custom_colors_are_used_in_turn() {
    var diagram = new DiagramControl { ColorPalette = DiagramColorPalette.Custom, CustomColors = [Color.Red, Color.Blue] };
    Assert.That((diagram.PaletteColor(0), diagram.PaletteColor(1), diagram.PaletteColor(2)), Is.EqualTo((Color.Red, Color.Blue, Color.Red)));
  }

  // ---- zoom and pan ----

  [Test]
  public void The_wheel_zooms_about_the_pointer() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var node = diagram.Nodes[3];
    var at = Middle(diagram, node);

    canvas.RaiseMouseWheel(120, at.X, at.Y);
    canvas.RaiseMouseWheel(120, at.X, at.Y);

    Assert.Multiple(() => {
      Assert.That(diagram.ZoomLevel, Is.EqualTo(1.21f).Within(0.001));
      Assert.That(diagram.IsUserZoomed, Is.True);
      Assert.That(diagram.HitTest(at).Element, Is.SameAs(node), "what was under the pointer stays there");
      Assert.That(Middle(diagram, node).X, Is.EqualTo(at.X).Within(2));
    });

    canvas.RaiseMouseWheel(-120, at.X, at.Y);
    canvas.RaiseMouseWheel(-120, at.X, at.Y);
    Assert.That(diagram.ZoomLevel, Is.EqualTo(1).Within(0.001));
  }

  [Test]
  public void Zoom_stays_between_its_limits() {
    var diagram = new DiagramControl { ZoomLevel = 100 };
    Assert.That(diagram.ZoomLevel, Is.EqualTo(10));
    diagram.ZoomLevel = 0;
    Assert.That(diagram.ZoomLevel, Is.EqualTo(0.1f));
    diagram.ZoomLevel = float.NaN;
    Assert.That(diagram.ZoomLevel, Is.EqualTo(0.1f));
    diagram.MinZoom = 0.5f;
    Assert.That(diagram.ZoomLevel, Is.EqualTo(0.5f));
  }

  [Test]
  public void The_wheel_is_left_alone_while_zoom_is_off() {
    var diagram = Sample();
    diagram.EnableZoom = false;
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaiseMouseWheel(120, 200, 200);
    Assert.That(diagram.ZoomLevel, Is.EqualTo(1));
  }

  [Test]
  public void The_middle_button_drags_the_picture_and_the_left_one_once_it_is_zoomed() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();

    canvas.RaiseMouseDown(100, 100);
    canvas.RaiseMouseMove(140, 120);
    canvas.RaiseMouseUp(140, 120);
    Assert.That(diagram.PanOffset, Is.EqualTo(PointF.Empty), "a fitted picture does not move with the left button");

    canvas.RaiseMouseDown(100, 100, MouseButtons.Middle);
    canvas.RaiseMouseMove(140, 120);
    canvas.RaiseMouseUp(140, 120, MouseButtons.Middle);
    Assert.That(diagram.PanOffset, Is.EqualTo(new PointF(40, 20)));

    canvas.RaiseMouseDown(100, 100);
    canvas.RaiseMouseMove(110, 100);
    canvas.RaiseMouseMove(90, 100);
    canvas.RaiseMouseUp(90, 100);
    Assert.That(diagram.PanOffset, Is.EqualTo(new PointF(30, 20)));

    diagram.ResetZoom();
    Assert.That(diagram.IsUserZoomed, Is.False);
  }

  [Test]
  public void Dragging_is_no_click() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    diagram.ZoomLevel = 1.5f;
    var at = Middle(diagram, diagram.Nodes[2]);
    var clicks = 0;
    diagram.ElementClicked += (_, _) => ++clicks;

    canvas.RaiseMouseDown(at.X, at.Y);
    canvas.RaiseMouseMove(at.X + 30, at.Y);
    canvas.RaiseMouseUp(at.X + 30, at.Y);
    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Keys_zoom_pan_and_reset() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(diagram.PanOffset, Is.EqualTo(PointF.Empty), "nothing to pan to while the picture fits");

    canvas.RaiseKeyDown(Keys.Add);
    Assert.That(diagram.ZoomLevel, Is.EqualTo(1.1f).Within(0.001));
    var before = diagram.PanOffset;
    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(diagram.PanOffset.X, Is.EqualTo(before.X - 40).Within(0.01));
    canvas.RaiseKeyDown(Keys.Subtract);
    canvas.RaiseKeyDown(Keys.D0, KeyModifiers.Control);
    Assert.That(diagram.IsUserZoomed, Is.False);
  }

  [Test]
  public void The_zoom_indicator_has_buttons_a_slider_and_a_field_to_type_in() {
    var diagram = Sample();
    diagram.ShowZoomIndicator = true;
    var canvas = DiagramSamples.Realize(diagram, out var backend);
    var g = canvas.RaisePaint();
    Assert.That(g.DrewText("100%"), Is.True);

    var plot = diagram.PlotArea;
    int right = plot.Right - 5, middle = plot.Bottom - 20;
    // From the right: the number, +, the slider, −.
    var plus = Enumerable.Range(0, 200).Select(i => right - i).First(x => Press(x) > 1.01f);
    Assert.That(diagram.ZoomLevel, Is.EqualTo(1.2f).Within(0.01));
    diagram.ResetZoom();
    canvas.RaiseMouseDown(plus - 40, middle);
    Assert.That(diagram.ZoomLevel, Is.GreaterThan(1.2f), "the slider's right part magnifies");
    canvas.RaiseMouseMove(plus - 125, middle);
    Assert.That(diagram.ZoomLevel, Is.EqualTo(0.1f).Within(0.05), "and follows the pointer to its left end");
    canvas.RaiseMouseUp(plus - 125, middle);
    diagram.ResetZoom();

    canvas.RaiseMouseDown(right - 20, middle);
    var editor = diagram.Controls.OfType<TextBox>().Single();
    Assert.That(editor.Visible, Is.True);
    editor.Text = "250 %";
    diagram.Focus();
    canvas.RaiseMouseDown(50, 50);
    Assert.That((editor.Visible, diagram.ZoomLevel), Is.EqualTo((false, 2.5f)));

    float Press(int x) {
      canvas.RaiseMouseDown(x, middle);
      canvas.RaiseMouseUp(x, middle);
      return diagram.ZoomLevel;
    }
  }

  // ---- hit testing, selection, hover ----

  [Test]
  public void Hit_testing_finds_nodes_edges_and_links() {
    var flow = Sample();
    DiagramSamples.Realize(flow, out _).RaisePaint();
    var sankey = Sample(DiagramType.Sankey);
    DiagramSamples.Realize(sankey, out _).RaisePaint();
    var tree = Sample(DiagramType.Tree);
    DiagramSamples.Realize(tree, out _).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(flow.HitTest(Middle(flow, flow.Nodes[1])).Node, Is.SameAs(flow.Nodes[1]));
      Assert.That(flow.HitTest(Middle(flow, flow.Edges[1])).ElementType, Is.EqualTo(DiagramHitTestElement.Edge));
      Assert.That(sankey.HitTest(Middle(sankey, sankey.SankeyLinks[0])).ElementType, Is.EqualTo(DiagramHitTestElement.Link));
      Assert.That(tree.HitTest(Middle(tree, tree.HierarchyNodes[0])).HierarchyNode, Is.SameAs(tree.HierarchyNodes[0]));
      Assert.That(flow.HitTest(1, 1).ElementType, Is.EqualTo(DiagramHitTestElement.None));
    });
  }

  [Test]
  public void A_click_raises_the_events_of_the_element() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var log = new List<string>();
    diagram.ElementClicked += (_, e) => log.Add($"element {e.Element}");
    diagram.NodeClicked += (_, e) => log.Add($"node {e.Node}");
    diagram.EdgeClicked += (_, e) => log.Add($"edge {e.Edge}");

    Click(canvas, Middle(diagram, diagram.Nodes[0]));
    Click(canvas, Middle(diagram, diagram.Edges[1]));
    Assert.That(log, Is.EqualTo(new[] { "element Start", "node Start", "element read → ok", "edge read → ok" }));
  }

  [Test]
  public void Clicks_select_one_element_or_several_with_control() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var a = Middle(diagram, diagram.Nodes[0]);
    var b = Middle(diagram, diagram.Nodes[1]);
    var changes = 0;
    diagram.SelectionChanged += (_, _) => ++changes;

    Click(canvas, a);
    Assert.That(diagram.SelectedElements, Is.Empty, "SelectionMode is None");

    diagram.SelectionMode = DiagramSelectionMode.Multiple;
    Click(canvas, a);
    Click(canvas, b, KeyModifiers.Control);
    Assert.That(diagram.SelectedElements, Is.EquivalentTo(new[] { diagram.Nodes[0], diagram.Nodes[1] }));
    Click(canvas, a, KeyModifiers.Control);
    Assert.That(diagram.SelectedElements, Is.EqualTo(new[] { diagram.Nodes[1] }));

    diagram.SelectionMode = DiagramSelectionMode.Single;
    Click(canvas, a, KeyModifiers.Control);
    Assert.That(diagram.SelectedElements, Is.EqualTo(new[] { diagram.Nodes[0] }));
    diagram.SelectionMode = DiagramSelectionMode.None;
    Assert.That(diagram.SelectedElements, Is.Empty);
    Assert.That(changes, Is.EqualTo(5));
  }

  [Test]
  public void A_node_only_edges_name_is_the_same_one_after_every_layout() {
    var diagram = DiagramSamples.Bare(DiagramType.Network);
    diagram.Edges.Add(new("a", "b"));
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var node = diagram.ImpliedNode("a");
    diagram.Edges.Add(new("b", "c"));
    canvas.RaisePaint();
    Assert.That(diagram.HitTest(Middle(diagram, node)).Element, Is.SameAs(node));
  }

  [Test]
  public void Hovering_marks_the_element_and_names_it_in_the_tip() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out _);
    canvas.RaisePaint();
    var hovered = new List<DiagramNode>();
    diagram.NodeHovered += (_, e) => hovered.Add(e.Node);
    var at = Middle(diagram, diagram.Nodes[1]);

    canvas.RaiseMouseMove(at.X, at.Y);
    canvas.RaiseMouseMove(at.X + 1, at.Y);

    Assert.Multiple(() => {
      Assert.That(hovered, Is.EqualTo(new[] { diagram.Nodes[1] }), "once per element");
      Assert.That(diagram.HoveredElement, Is.SameAs(diagram.Nodes[1]));
      Assert.That(diagram.HoveredTipText(), Is.EqualTo("Read the order\n3"));
    });
    canvas.RaiseMouseMove(diagram.PlotArea.Left + 2, diagram.PlotArea.Bottom - 2);
    Assert.That(diagram.HoveredElement, Is.Null);
  }

  [Test]
  public void A_text_that_fits_is_never_shortened_when_the_picture_is_scaled() {
    var diagram = Sample();
    diagram.Size = new(300, 200);
    var g = DiagramSamples.Realize(diagram, out _).RaisePaint();
    Assert.That(g.DrewText("Read the order"), Is.True);
  }

  [Test]
  public void High_contrast_draws_edges_in_the_colour_of_text() {
    var diagram = Sample(DiagramType.Tree);
    var canvas = DiagramSamples.Realize(diagram, out var backend);
    var theme = new StubTheme { IsHighContrast = true };
    backend.Theme = theme;
    backend.FireThemeChanged();
    var g = canvas.RaisePaint();
    var ink = theme.ControlText;
    Assert.That(g.Operations.Any(o => o.StartsWith("bezier") && o.Contains($"#{ink.A:X2}{ink.R:X2}{ink.G:X2}{ink.B:X2}")), Is.True);
  }

  // ---- animation ----

  [Test]
  public void An_animation_runs_to_its_end_and_stops_its_timer([Values(DiagramAnimationStyle.Fade, DiagramAnimationStyle.Grow, DiagramAnimationStyle.Slide)] DiagramAnimationStyle style) {
    var clock = DiagramControl.Clock;
    var now = 0L;
    DiagramControl.Clock = () => now;
    try {
      var diagram = Sample();
      diagram.EnableAnimation = true;
      diagram.AnimationStyle = style;
      diagram.AnimationDuration = 200;
      var canvas = DiagramSamples.Realize(diagram, out var backend);
      backend.ClientAreaAnimation = true;
      canvas.RaisePaint();
      Assert.That(diagram.IsAnimating, Is.True);
      var timer = backend.Timers.Single(static t => t.IsRunning);

      now = 100;
      timer.FireTick();
      Assert.DoesNotThrow(() => canvas.RaisePaint());
      Assert.That(diagram.IsAnimating, Is.True);
      now = 200;
      timer.FireTick();
      Assert.That((diagram.IsAnimating, timer.IsRunning), Is.EqualTo((false, false)));

      var rest = canvas.RaisePaint();
      var still = Sample();
      var other = DiagramSamples.Realize(still, out _).RaisePaint();
      Assert.That(rest.Operations, Is.EqualTo(other.Operations), "the end is the picture without animation");
    } finally {
      DiagramControl.Clock = clock;
    }
  }

  [Test]
  public void Reduced_motion_shows_the_picture_at_once() {
    var diagram = Sample();
    diagram.EnableAnimation = true;
    var canvas = DiagramSamples.Realize(diagram, out var backend);
    backend.ClientAreaAnimation = false;
    canvas.RaisePaint();
    Assert.That((diagram.IsAnimating, backend.Timers.Any(static t => t.IsRunning)), Is.EqualTo((false, false)));
  }

  [Test]
  public void Nothing_moves_unless_it_is_asked_to() {
    var diagram = Sample();
    var canvas = DiagramSamples.Realize(diagram, out var backend);
    diagram.Animate();
    canvas.RaisePaint();
    Assert.That((diagram.IsAnimating, backend.Timers.Any(static t => t.IsRunning)), Is.EqualTo((false, false)));
  }

  private static void Click(HeadlessCanvasPeer canvas, Point at, KeyModifiers modifiers = KeyModifiers.None) {
    canvas.RaiseMouseDown(at.X, at.Y, MouseButtons.Left, modifiers);
    canvas.RaiseMouseUp(at.X, at.Y, MouseButtons.Left, modifiers);
  }

  private sealed class CountingRenderer : DiagramRenderer {
    public int Layouts;
    public override DiagramType DiagramType => DiagramType.Arc;

    public override void Layout(DiagramLayoutContext context) {
      ++this.Layouts;
      context.Scene.Rectangle(new(0, 0, 50, 30), Color.Red);
    }
  }
}
