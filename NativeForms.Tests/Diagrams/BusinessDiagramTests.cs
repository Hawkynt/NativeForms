using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.Renderers;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>What the hierarchy and business diagrams put where, read from the scene their renderers describe.</summary>
[TestFixture]
internal sealed class BusinessDiagramTests {
  private static DiagramScene Laid(DiagramControl diagram) {
    DiagramSamples.Realize(diagram, out _).RaisePaint();
    return diagram.Scene;
  }

  private static string[] Texts(DiagramScene scene, DiagramElement? element) => [.. scene.TextsOf(element).Select(static t => t.Text)];

  private static PointF Middle(RectangleF box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);

  private static bool Overlap(RectangleF a, RectangleF b) {
    var common = RectangleF.Intersect(a, b);
    return common.Width > 0.5f && common.Height > 0.5f;
  }

  private static void AssertApart(DiagramScene scene, IEnumerable<DiagramElement> elements) {
    var boxes = elements.Select(e => (Element: e, Box: scene.BoundsOf(e))).ToList();
    for (var i = 0; i < boxes.Count; ++i) {
      Assert.That(boxes[i].Box.IsEmpty, Is.False, $"{boxes[i].Element} is drawn");
      for (var j = i + 1; j < boxes.Count; ++j)
        Assert.That(Overlap(boxes[i].Box, boxes[j].Box), Is.False, $"{boxes[i].Element} and {boxes[j].Element}");
    }
  }

  private static DiagramControl Family(DiagramType type, params (string Id, string? Parent, double Value)[] nodes) {
    var diagram = DiagramSamples.Bare(type);
    foreach (var (id, parent, value) in nodes)
      diagram.HierarchyNodes.Add(new(id, id, value, parent));
    return diagram;
  }

  private static RectangleF Box(DiagramControl diagram, string id) => diagram.Scene.BoundsOf(diagram.HierarchyNodes.First(n => n.Id == id));

  // ---- hierarchies ----

  private static DiagramControl Company(DiagramType type)
    => Family(type, ("root", null, 0), ("a", "root", 0.25), ("b", "root", 0.75), ("a1", "a", 1), ("a2", "a", 2), ("b1", "b", 3), ("a11", "a1", 4));

  [Test]
  public void An_organization_has_equal_boxes_with_leaders_over_the_middle_of_theirs() {
    var diagram = Company(DiagramType.OrgChart);
    AssertApart(Laid(diagram), diagram.HierarchyNodes);
    Assert.Multiple(() => {
      Assert.That(diagram.HierarchyNodes.Select(n => Box(diagram, n.Id).Size).Distinct().Count(), Is.EqualTo(1));
      Assert.That(Box(diagram, "a1").Y, Is.EqualTo(Box(diagram, "b1").Y).And.GreaterThan(Box(diagram, "a").Bottom));
      Assert.That(Middle(Box(diagram, "a")).X, Is.EqualTo((Middle(Box(diagram, "a1")).X + Middle(Box(diagram, "a2")).X) / 2).Within(0.5));
    });
  }

  [TestCase(DiagramType.OrgChart)]
  [TestCase(DiagramType.DecisionTree)]
  public void A_tree_of_boxes_grows_where_its_renderer_says(DiagramType type) {
    var diagram = Company(type);
    diagram.CustomRenderer = type == DiagramType.OrgChart ? new OrgChartRenderer { Orientation = TreeOrientation.LeftRight } : new DecisionTreeRenderer { Orientation = TreeOrientation.LeftRight };
    AssertApart(Laid(diagram), diagram.HierarchyNodes);
    Assert.That(Box(diagram, "a").X, Is.GreaterThan(Box(diagram, "root").Right));
  }

  [Test]
  public void A_mind_map_has_thoughts_on_both_sides_of_the_subject() {
    var diagram = Company(DiagramType.MindMap);
    AssertApart(Laid(diagram), diagram.HierarchyNodes);
    RectangleF root = Box(diagram, "root"), a = Box(diagram, "a"), b = Box(diagram, "b");
    Assert.Multiple(() => {
      Assert.That(a.X, Is.GreaterThan(root.Right));
      Assert.That(b.Right, Is.LessThan(root.X));
      Assert.That(Box(diagram, "a11").X, Is.GreaterThan(Box(diagram, "a1").Right), "all of a thought goes on to its side");
      Assert.That(Box(diagram, "b1").Right, Is.LessThan(b.X));
    });
  }

  [Test]
  public void A_mind_map_can_have_its_thoughts_on_rings() {
    var diagram = Company(DiagramType.MindMap);
    diagram.HierarchyNodes.Add(new("c", "c", 0, "root"));
    diagram.HierarchyNodes.Add(new("d", "d", 0, "root"));
    diagram.HierarchyNodes.Add(new("other", "other"));
    diagram.HierarchyNodes.Add(new("o1", "o1", 0, "other"));
    diagram.CustomRenderer = new MindMapRenderer { RingRadius = 150, RingGap = 40 };
    AssertApart(Laid(diagram), diagram.HierarchyNodes);

    PointF root = At("root"), a = At("a"), b = At("b");
    Assert.Multiple(() => {
      foreach (var id in new[] { "a", "b", "c", "d" })
        Assert.That(Distance(root, At(id)), Is.EqualTo(150).Within(1), id);
      Assert.That((a.X - root.X, a.Y - root.Y), Is.EqualTo((-(b.X - root.X), b.Y - root.Y)).Using<(float, float)>(static (x, y) => Math.Abs(x.Item1 - y.Item1) < 1 && Math.Abs(x.Item2 - y.Item2) < 1), "a quarter each, from the right on clockwise");
      Assert.That(a.X > root.X && a.Y > root.Y);
      Assert.That(Distance(a, At("a1")), Is.EqualTo(190).Within(1), "a ring around the thought it belongs to");
      Assert.That(Distance(At("a1"), At("a11")), Is.EqualTo(230).Within(1));
      Assert.That(Box(diagram, "other").Top, Is.GreaterThan(diagram.HierarchyNodes.Take(7).Max(n => Box(diagram, n.Id).Bottom)), "a subject of its own stands below");
      Assert.That(Distance(At("other"), At("o1")), Is.EqualTo(150).Within(1));
    });

    PointF At(string id) => Middle(Box(diagram, id));
    static float Distance(PointF x, PointF y) => MathF.Sqrt((x.X - y.X) * (x.X - y.X) + (x.Y - y.Y) * (x.Y - y.Y));
  }

  [Test]
  public void Parts_of_a_project_are_numbered_and_stand_below_theirs() {
    var diagram = Company(DiagramType.WBS);
    var scene = Laid(diagram);
    AssertApart(scene, diagram.HierarchyNodes);
    var numbers = diagram.HierarchyNodes.ToDictionary(static n => n.Id, n => Texts(scene, n)[0]);
    Assert.Multiple(() => {
      Assert.That(numbers["root"], Is.EqualTo("1"));
      Assert.That(numbers["a11"], Is.EqualTo("1.1.1.1"));
      Assert.That(numbers["a2"], Is.EqualTo("1.1.2"));
      Assert.That(numbers["b1"], Is.EqualTo("1.2.1"));
      Assert.That(Box(diagram, "a").Y, Is.EqualTo(Box(diagram, "b").Y), "the first level stands side by side");
      Assert.That(Box(diagram, "a2").Y, Is.GreaterThan(Box(diagram, "a11").Bottom), "and all below it in one column");
      Assert.That(Box(diagram, "a11").X, Is.GreaterThan(Box(diagram, "a1").X));
    });
  }

  [Test]
  public void Several_projects_count_on() {
    var diagram = Family(DiagramType.WBS, ("x", null, 0), ("y", null, 0), ("y1", "y", 0));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.HierarchyNodes);
    Assert.That(Texts(scene, diagram.HierarchyNodes[2])[0], Is.EqualTo("2.1"));
  }

  [Test]
  public void Causes_hang_on_bones_above_and_below_the_spine() {
    var diagram = Company(DiagramType.Fishbone);
    var scene = Laid(diagram);
    RectangleF head = Box(diagram, "root"), a = Box(diagram, "a"), b = Box(diagram, "b");
    var spine = Middle(head).Y;
    Assert.Multiple(() => {
      Assert.That(a.Top, Is.LessThan(spine));
      Assert.That(a.Bottom, Is.EqualTo(spine).Within(8));
      Assert.That(b.Bottom, Is.GreaterThan(spine));
      Assert.That(b.Top, Is.EqualTo(spine).Within(8));
      Assert.That(head.X, Is.GreaterThan(Math.Max(a.Right, b.Right)), "the effect is at the end");
      foreach (var id in new[] { "a1", "a2", "a11", "b1" })
        Assert.That(Texts(scene, diagram.HierarchyNodes.First(n => n.Id == id)), Is.EqualTo(new[] { id }), "no cause is left out");
    });
    AssertApart(scene, diagram.HierarchyNodes.Where(static n => n.Id is not ("root" or "a" or "b")));
  }

  [Test]
  public void Ways_of_a_decision_carry_their_probability() {
    var diagram = Family(DiagramType.DecisionTree, ("root", null, 0), ("yes", "root", 0.25), ("no", "root", 0));
    var scene = Laid(diagram);
    Assert.That(Texts(scene, null), Is.EqualTo(new[] { 0.25.ToString("P0", System.Globalization.CultureInfo.CurrentCulture) }), "0 says nothing");
    Assert.That(Box(diagram, "root").Height, Is.GreaterThan(Box(diagram, "yes").Height + 10), "a decision is a diamond, an outcome a box");
  }

  [Test]
  public void Circles_are_as_large_as_their_values_and_inside_their_group() {
    var diagram = Family(DiagramType.CirclePacking, ("root", null, 0), ("g", "root", 0), ("h", "root", 100), ("g1", "g", 100), ("g2", "g", 25), ("g3", "g", 25));
    Laid(diagram);
    RectangleF g1 = Box(diagram, "g1"), g2 = Box(diagram, "g2"), h = Box(diagram, "h"), g = Box(diagram, "g"), root = Box(diagram, "root");
    Assert.Multiple(() => {
      Assert.That(g1.Width, Is.EqualTo(2 * g2.Width).Within(0.5), "the area says how much");
      Assert.That(h.Width, Is.EqualTo(g1.Width).Within(0.1));
      foreach (var (outer, inner) in new[] { (g, g1), (g, g2), (g, Box(diagram, "g3")), (root, g), (root, h) })
        Assert.That(DiagramScene.Distance(Middle(outer), Middle(inner)) + inner.Width / 2, Is.LessThanOrEqualTo(outer.Width / 2 + 0.1));
      Assert.That(DiagramScene.Distance(Middle(g1), Middle(g2)), Is.GreaterThanOrEqualTo((g1.Width + g2.Width) / 2 - 0.1));
    });
  }

  [Test]
  public void Circles_without_values_are_equal_and_groups_are_in_the_legend() {
    var diagram = Family(DiagramType.CirclePacking, ("root", null, 0), ("g", "root", 0), ("g1", "g", 0), ("g2", "g", 0), ("h", "root", 0));
    diagram.ShowLegend = true;
    var g = DiagramSamples.Realize(diagram, out _).RaisePaint();
    Assert.That(Box(diagram, "g1").Width, Is.EqualTo(Box(diagram, "h").Width).Within(0.1).And.GreaterThan(5));
    Assert.That(g.Operations.Count(static o => o.Contains("\"g\"")), Is.EqualTo(1), "a group is named beside the circles");
  }

  // ---- sets ----

  private static DiagramControl Sets(params (string Id, double Size)[] sets) {
    var diagram = DiagramSamples.Bare(DiagramType.VennDiagram);
    foreach (var (id, size) in sets)
      diagram.Sets.Add(new(id, id, size));
    return diagram;
  }

  [TestCase(1)]
  [TestCase(2)]
  [TestCase(3)]
  [TestCase(5)]
  public void Sets_without_values_are_equal_circles_that_all_meet(int count) {
    var diagram = Sets([.. Enumerable.Range(0, count).Select(static i => ($"s{i}", (double)i + 1))]);
    var common = new DiagramSetIntersection(diagram.Sets.Select(static s => s.Id), 0, "all");
    diagram.SetIntersections.Add(common);
    var scene = Laid(diagram);
    var circles = diagram.Sets.Select(scene.BoundsOf).ToArray();
    var at = Middle(scene.TextsOf(common).Single().Box);
    Assert.Multiple(() => {
      foreach (var circle in circles) {
        Assert.That(circle.Width, Is.EqualTo(circles[0].Width).Within(0.1));
        Assert.That(DiagramScene.Distance(Middle(circle), at), Is.LessThan(circle.Width / 2));
      }
    });
  }

  [Test]
  public void Circles_and_overlaps_follow_the_values() {
    var diagram = Sets(("a", 400), ("b", 100), ("c", 100));
    diagram.SetIntersections.Add(new(["a", "b"], 30));
    var scene = Laid(diagram);
    var circles = diagram.Sets.Select(scene.BoundsOf).ToArray();
    double r = circles[0].Width / 2, s = circles[1].Width / 2;
    Assert.Multiple(() => {
      Assert.That(r, Is.EqualTo(2 * s).Within(0.5));
      Assert.That(CircleSets.Lens(r, s, DiagramScene.Distance(Middle(circles[0]), Middle(circles[1]))) / (Math.PI * r * r), Is.EqualTo(30 / 400.0).Within(0.01));
      Assert.That(DiagramScene.Distance(Middle(circles[0]), Middle(circles[2])), Is.GreaterThanOrEqualTo(r + s - 1), "what shares nothing does not overlap");
      Assert.That(Texts(scene, diagram.SetIntersections[0]), Is.EqualTo(new[] { "30" }));
      Assert.That(Texts(scene, diagram.Sets[0]), Is.EqualTo(new[] { "a", "400" }));
    });
  }

  [Test]
  public void An_intersection_of_unknown_sets_is_left_out() {
    var diagram = Sets(("a", 1), ("b", 1));
    diagram.SetIntersections.AddRange(new DiagramSetIntersection(["a", "gone"], 5), new DiagramSetIntersection([], 5));
    var scene = Laid(diagram);
    Assert.That(diagram.SetIntersections.Select(scene.BoundsOf), Is.All.EqualTo(RectangleF.Empty));
  }

  // ---- quarters ----

  [Test]
  public void Items_stand_where_their_measures_say() {
    var diagram = DiagramSamples.Bare(DiagramType.Matrix);
    diagram.Quadrants.Add(new() { TopLeftLabel = "Now", XAxisLabel = "Effort", YAxisLabel = "Benefit" });
    diagram.MatrixItems.AddRange(new DiagramMatrixItem("low", null, 0, 0), new DiagramMatrixItem("mid", null, 50, 50), new DiagramMatrixItem("high", null, 100, 100) { Size = 3 }, new DiagramMatrixItem("off", null, 500, -20));
    var scene = Laid(diagram);
    PointF low = Middle(scene.BoundsOf(diagram.MatrixItems[0])), mid = Middle(scene.BoundsOf(diagram.MatrixItems[1])), high = Middle(scene.BoundsOf(diagram.MatrixItems[2])), off = Middle(scene.BoundsOf(diagram.MatrixItems[3]));
    Assert.Multiple(() => {
      Assert.That(mid.X, Is.EqualTo((low.X + high.X) / 2).Within(0.5));
      Assert.That(mid.Y, Is.EqualTo((low.Y + high.Y) / 2).Within(0.5));
      Assert.That(high.X > low.X && high.Y < low.Y, Is.True);
      Assert.That((off.X, off.Y), Is.EqualTo((high.X, low.Y)), "nothing leaves the plot");
      Assert.That(scene.BoundsOf(diagram.MatrixItems[2]).Width, Is.EqualTo(40).Within(0.1));
      Assert.That(Texts(scene, null), Is.EquivalentTo(new[] { "Now", "Effort", "Benefit" }));
    });
  }

  [Test]
  public void Names_of_items_close_together_do_not_cover_each_other() {
    var diagram = DiagramSamples.Bare(DiagramType.Matrix);
    for (var i = 0; i < 4; ++i)
      diagram.MatrixItems.Add(new($"i{i}", $"An item {i}", 46 + 4 * i, 50 + i));
    var scene = Laid(diagram);
    var names = diagram.MatrixItems.Select(item => scene.TextsOf(item).Single().Box).ToArray();
    for (var i = 0; i < names.Length; ++i)
      for (var j = i + 1; j < names.Length; ++j)
        Assert.That(Overlap(names[i], names[j]), Is.False, $"{i} and {j}");
  }

  [Test]
  public void Strengths_weaknesses_opportunities_and_threats_have_a_quarter_each() {
    var diagram = DiagramSamples.Bare(DiagramType.SWOT);
    diagram.MatrixItems.AddRange(new DiagramMatrixItem("s", null, 0, 100), new DiagramMatrixItem("w", null, 100, 100), new DiagramMatrixItem("o", null, 0, 0), new DiagramMatrixItem("t", null, 100, 0));
    var scene = Laid(diagram);
    Assert.That(Texts(scene, null), Is.EqualTo(new[] { "Strengths", "Weaknesses", "Opportunities", "Threats" }));
    var heads = scene.TextsOf(null).ToArray();
    for (var i = 0; i < 4; ++i) {
      var item = scene.BoundsOf(diagram.MatrixItems[i]);
      Assert.That(item.Top, Is.GreaterThanOrEqualTo(heads[i].Box.Bottom));
      Assert.That(Middle(item).X, Is.InRange(heads[i].Box.Left - 10, heads[i].Box.Right + 10));
    }

    diagram.Quadrants.Add(new() { TopLeftLabel = "Good" });
    Assert.That(Texts(diagram.Scene, null), Is.EqualTo(new[] { "Good", "Weaknesses", "Opportunities", "Threats" }));
  }

  [Test]
  public void A_quarter_grows_with_its_list() {
    var diagram = DiagramSamples.Bare(DiagramType.SWOT);
    for (var i = 0; i < 60; ++i)
      diagram.MatrixItems.Add(new($"i{i}", null, 0, 100));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.MatrixItems);
    Assert.That(scene.TextsOf(null).Single(static t => t.Text == "Opportunities").Box.Top, Is.GreaterThan(scene.BoundsOf(diagram.MatrixItems[59]).Bottom));
  }

  // ---- journeys ----

  [Test]
  public void Stages_stand_in_their_order_with_their_actions_below() {
    var diagram = DiagramSamples.Bare(DiagramType.JourneyMap);
    diagram.JourneyStages.AddRange(
      new DiagramJourneyStage("use", "Use", 2) { Actions = { new("Ann", "rides", 2), new(null, "rests") } }, new DiagramJourneyStage("buy", "Buy", 1) { Actions = { new("Ann", "pays", -1) } }, new DiagramJourneyStage("sell", "Sell", 3));
    var scene = Laid(diagram);
    var (use, buy) = (diagram.JourneyStages[0], diagram.JourneyStages[1]);
    Assert.Multiple(() => {
      Assert.That(scene.TextsOf(buy).First().Box.X, Is.LessThan(scene.TextsOf(use).First().Box.X));
      Assert.That(Texts(scene, use), Is.EqualTo(new[] { "Use", "+1" }), "a stage has the average of its actions");
      Assert.That(Texts(scene, buy), Is.EqualTo(new[] { "Buy", "-1" }));
      Assert.That(Texts(scene, diagram.JourneyStages[2]), Is.EqualTo(new[] { "Sell" }), "or none");
      Assert.That(Texts(scene, use.Actions[0]), Is.EqualTo(new[] { "Ann: rides", "+2" }));
      Assert.That(Texts(scene, use.Actions[1]), Is.EqualTo(new[] { "rests", "0" }));
      Assert.That(scene.TextsOf(use).Last().Box.Y, Is.LessThan(scene.TextsOf(buy).Last().Box.Y), "the curve is higher where it feels better");
    });
    AssertApart(scene, diagram.JourneyStages.SelectMany(static s => s.Actions));
  }

  // ---- processes ----

  private static DiagramBPMNElement Part(string id, DiagramBPMNType type, string? lane = null, float y = 0) => new(id, id, type, lane) { Position = new(0, y) };

  private static DiagramControl Process() {
    var diagram = DiagramSamples.Bare(DiagramType.BPMN, 900, 600);
    diagram.BPMNElements.AddRange(
      Part("shop", DiagramBPMNType.Pool, y: 50), Part("client", DiagramBPMNType.Pool), Part("store", DiagramBPMNType.Lane, "shop", 60), Part("office", DiagramBPMNType.Lane, "shop", 40),
      Part("start", DiagramBPMNType.StartEvent, "office"), Part("check", DiagramBPMNType.Task, "office"), Part("ok", DiagramBPMNType.Gateway, "office"), Part("pack", DiagramBPMNType.SubProcess, "store"), Part("end", DiagramBPMNType.EndEvent, "store"),
      Part("wait", DiagramBPMNType.IntermediateEvent, "client"));
    diagram.Edges.AddRange(new DiagramEdge("start", "check"), new DiagramEdge("check", "ok"), new DiagramEdge("ok", "pack") { Label = "yes" }, new DiagramEdge("pack", "end"), new DiagramEdge("end", "wait"));
    return diagram;
  }

  private static RectangleF Bpmn(DiagramControl diagram, string id) => diagram.Scene.BoundsOf(diagram.BPMNElements.First(e => e.Id == id));

  [Test]
  public void Parts_of_a_process_stand_in_their_lane_from_left_to_right() {
    var diagram = Process();
    var scene = Laid(diagram);
    AssertApart(scene, diagram.BPMNElements.Where(static e => e.ElementType is not (DiagramBPMNType.Pool or DiagramBPMNType.Lane)));
    Assert.Multiple(() => {
      foreach (var element in diagram.BPMNElements)
        if (element.LaneId is { } lane)
          Assert.That(RectangleF.Inflate(Bpmn(diagram, lane), 1, 1).Contains(Bpmn(diagram, element.Id)), Is.True, $"{element.Id} in {lane}");
      Assert.That(Bpmn(diagram, "client").Bottom, Is.LessThan(Bpmn(diagram, "shop").Top), "pools are apart, ordered by height");
      Assert.That(Bpmn(diagram, "office").Bottom, Is.EqualTo(Bpmn(diagram, "store").Top).Within(2), "lanes of a pool are not");
      Assert.That(Bpmn(diagram, "check").X, Is.GreaterThan(Bpmn(diagram, "start").Right));
      Assert.That(Bpmn(diagram, "end").X, Is.GreaterThan(Bpmn(diagram, "pack").Right));
    });
  }

  [Test]
  public void Flows_end_at_the_symbols() {
    var diagram = Process();
    var scene = Laid(diagram);
    foreach (var edge in diagram.Edges) {
      var route = scene.BoundsOf(edge);
      foreach (var end in new[] { edge.Source, edge.Target })
        Assert.That(route.IntersectsWith(RectangleF.Inflate(Bpmn(diagram, end), 1.5f, 1.5f)), Is.True, $"{edge} touches {end}");
      Assert.That(Overlap(RectangleF.Inflate(Bpmn(diagram, edge.Source), -6, -6), route) && route.Height < 2, Is.False, $"{edge} does not run into its source");
    }
  }

  [Test]
  public void A_flow_to_a_pool_ends_at_its_edge() {
    var diagram = DiagramSamples.Bare(DiagramType.BPMN);
    diagram.BPMNElements.AddRange(Part("client", DiagramBPMNType.Pool), Part("shop", DiagramBPMNType.Pool, y: 1), Part("start", DiagramBPMNType.StartEvent, "shop"));
    diagram.Edges.AddRange(new DiagramEdge("client", "start"), new DiagramEdge("client", "shop"));
    var scene = Laid(diagram);
    RectangleF first = scene.BoundsOf(diagram.Edges[0]), second = scene.BoundsOf(diagram.Edges[1]);
    Assert.Multiple(() => {
      Assert.That(first.Top, Is.EqualTo(Bpmn(diagram, "client").Bottom).Within(2));
      Assert.That(first.Bottom, Is.EqualTo(Bpmn(diagram, "start").Top).Within(2));
      Assert.That(second.Bottom, Is.EqualTo(Bpmn(diagram, "shop").Top).Within(2));
    });
  }

  [Test]
  public void What_is_in_no_lane_stands_above_them() {
    var diagram = DiagramSamples.Bare(DiagramType.BPMN);
    diagram.BPMNElements.AddRange(Part("lane", DiagramBPMNType.Lane), Part("in", DiagramBPMNType.Task, "lane"), Part("out", DiagramBPMNType.Task, "gone"));
    diagram.Edges.Add(new("in", "unknown"));
    var scene = Laid(diagram);
    Assert.That(Bpmn(diagram, "out").Bottom, Is.LessThan(Bpmn(diagram, "lane").Top));
    Assert.That(Bpmn(diagram, "lane").Contains(Bpmn(diagram, "in")), Is.True);
    Assert.That(scene.TextsOf(diagram.ImpliedNode("unknown")).Single().Box.Bottom, Is.LessThan(Bpmn(diagram, "lane").Top));
  }

  [Test]
  public void Positions_place_a_process_without_lanes() {
    var diagram = DiagramSamples.Bare(DiagramType.BPMN);
    diagram.BPMNElements.AddRange(new DiagramBPMNElement("a") { Position = new(100, 100) }, new DiagramBPMNElement("b", "b", DiagramBPMNType.EndEvent) { Position = new(0, 1) });
    diagram.Edges.Add(new("a", "b"));
    Laid(diagram);
    Assert.That(Bpmn(diagram, "a").X > Bpmn(diagram, "b").Right && Bpmn(diagram, "a").Y > Bpmn(diagram, "b").Bottom, Is.True);
  }

  [Test]
  public void Every_kind_of_gateway_looks_different() {
    var pictures = new HashSet<string>();
    foreach (var kind in Enum.GetValues<DiagramGatewayType>()) {
      var diagram = DiagramSamples.Bare(DiagramType.BPMN);
      diagram.BPMNElements.Add(new("g", null, DiagramBPMNType.Gateway) { GatewayType = kind });
      pictures.Add(string.Join('|', DiagramSamples.Realize(diagram, out _).RaisePaint().Operations));
    }

    Assert.That(pictures, Has.Count.EqualTo(5));
  }

  // ---- boards ----

  [Test]
  public void Cards_stand_in_their_column_in_their_order() {
    var diagram = DiagramSamples.Bare(DiagramType.Kanban);
    diagram.KanbanColumns.AddRange(new DiagramKanbanColumn("done", "Done", 2), new DiagramKanbanColumn("todo", "To do", 1, 1));
    diagram.KanbanCards.AddRange(new DiagramKanbanCard("a", "A", "todo") { Order = 2 }, new DiagramKanbanCard("b", "B", "todo", "eva") { Order = 1 }, new DiagramKanbanCard("c", "C", "done"), new DiagramKanbanCard("d", "D", "lost"));
    var scene = Laid(diagram);
    RectangleF CardOf(int i) => scene.BoundsOf(diagram.KanbanCards[i]);
    AssertApart(scene, diagram.KanbanCards);
    AssertApart(scene, diagram.KanbanColumns);
    Assert.Multiple(() => {
      Assert.That(scene.BoundsOf(diagram.KanbanColumns[1]).Contains(CardOf(0)), Is.True);
      Assert.That(scene.BoundsOf(diagram.KanbanColumns[0]).Contains(CardOf(2)), Is.True);
      Assert.That(scene.BoundsOf(diagram.KanbanColumns[1]).X, Is.LessThan(scene.BoundsOf(diagram.KanbanColumns[0]).X));
      Assert.That(CardOf(1).Bottom, Is.LessThan(CardOf(0).Top));
      Assert.That(Texts(scene, diagram.KanbanCards[1]), Is.EqualTo(new[] { "B", "E", "eva" }));
      Assert.That(Texts(scene, diagram.KanbanColumns[1]), Is.EqualTo(new[] { "To do", "2 / 1 !" }), "a column says when it has too many");
      Assert.That(Texts(scene, diagram.KanbanColumns[0]), Is.EqualTo(new[] { "Done", "1" }));
      Assert.That(Texts(scene, null), Is.EqualTo(new[] { "lost", "1" }), "no card is lost");
    });
  }
}
