using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.Renderers;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>What each general diagram puts where, read from the scene its renderer describes.</summary>
[TestFixture]
internal sealed class GeneralDiagramTests {
  private static DiagramScene Laid(DiagramControl diagram) {
    DiagramSamples.Realize(diagram, out _).RaisePaint();
    return diagram.Scene;
  }

  private static void AssertApart(DiagramScene scene, IEnumerable<DiagramElement> elements, string what) {
    var boxes = elements.Select(e => (Element: e, Box: scene.BoundsOf(e))).Where(static b => !b.Box.IsEmpty).ToList();
    for (var i = 0; i < boxes.Count; ++i)
      for (var j = i + 1; j < boxes.Count; ++j) {
        var common = RectangleF.Intersect(boxes[i].Box, boxes[j].Box);
        Assert.That(common.Width > 0.5f && common.Height > 0.5f, Is.False, $"{what}: {boxes[i].Element} and {boxes[j].Element} overlap");
      }
  }

  // ---- Sankey ----

  private static DiagramControl Sankey(params (string From, string To, double Value)[] links) {
    var diagram = DiagramSamples.Bare(DiagramType.Sankey);
    foreach (var (from, to, value) in links)
      diagram.SankeyLinks.Add(new(from, to, value));
    return diagram;
  }

  [Test]
  public void Sankey_nodes_stand_in_the_column_of_their_longest_way_and_ends_in_the_last() {
    var diagram = Sankey(("a", "b", 4), ("b", "c", 3), ("a", "c", 2), ("b", "end", 1));
    var scene = Laid(diagram);
    RectangleF Box(string id) => scene.BoundsOf(diagram.ImpliedNode(id));

    Assert.Multiple(() => {
      Assert.That(Box("a").X, Is.LessThan(Box("b").X));
      Assert.That(Box("b").X, Is.LessThan(Box("c").X));
      Assert.That(Box("end").X, Is.EqualTo(Box("c").X));
      Assert.That(Box("a").Height / Box("b").Height, Is.EqualTo(6 / 4d).Within(0.02), "heights are the quantities");
      Assert.That(Box("c").Height / Box("b").Height, Is.EqualTo(5 / 4d).Within(0.02));
    });
    AssertApart(scene, "a b c end".Split(' ').Select(diagram.ImpliedNode), "Sankey");
  }

  [Test]
  public void A_Sankey_circle_runs_back_instead_of_failing() {
    var diagram = Sankey(("a", "b", 4), ("b", "c", 3), ("c", "a", 1), ("x", "y", 1), ("y", "x", 1), ("self", "self", 5));
    var scene = Laid(diagram);

    Assert.Multiple(() => {
      Assert.That(scene.BoundsOf(diagram.ImpliedNode("a")).X, Is.LessThan(scene.BoundsOf(diagram.ImpliedNode("c")).X));
      Assert.That(scene.BoundsOf(diagram.SankeyLinks[2]).IsEmpty, Is.False, "the closing link is drawn");
      Assert.That(scene.BoundsOf(diagram.SankeyLinks[5]).IsEmpty, Is.True, "a link to itself has no way to run");
    });
  }

  [Test]
  public void Sankey_leaves_out_links_without_a_quantity() {
    var diagram = Sankey(("a", "b", 4), ("a", "c", 0), ("a", "d", -1), ("a", "e", double.NaN), ("a", "f", double.PositiveInfinity));
    var scene = Laid(diagram);
    Assert.That(diagram.SankeyLinks.Count(l => !scene.BoundsOf(l).IsEmpty), Is.EqualTo(1));
  }

  [Test]
  public void Many_Sankey_nodes_share_the_height() {
    var diagram = Sankey([.. Enumerable.Range(0, 80).Select(static i => ("all", $"n{i}", 1d))]);
    var scene = Laid(diagram);
    Assert.That(scene.BoundsOf(diagram.ImpliedNode("all")).Height, Is.GreaterThan(100), "padding never takes it all");
    AssertApart(scene, Enumerable.Range(0, 80).Select(i => diagram.ImpliedNode($"n{i}")), "Sankey");
  }

  // ---- Chord ----

  [Test]
  public void Chord_names_every_member_outside_the_ring_and_draws_every_exchange() {
    var diagram = DiagramSamples.Bare(DiagramType.Chord);
    diagram.SankeyLinks.AddRange(new DiagramSankeyLink("A", "B", 3), new DiagramSankeyLink("B", "C", 2), new DiagramSankeyLink("C", "C", 1));
    var scene = Laid(diagram);

    Assert.Multiple(() => {
      Assert.That(diagram.SankeyLinks.All(l => !scene.BoundsOf(l).IsEmpty), Is.True);
      foreach (var id in (string[])["A", "B", "C"])
        Assert.That(scene.TextsOf(diagram.ImpliedNode(id)).Select(static t => t.Text), Is.EqualTo(new[] { id }));
      Assert.That(scene.Bounds.Width, Is.LessThanOrEqualTo(584));
    });
  }

  [Test]
  public void Names_on_the_chord_ring_do_not_touch() {
    var diagram = DiagramSamples.Bare(DiagramType.Chord);
    for (var i = 0; i < 60; ++i)
      diagram.SankeyLinks.Add(new($"Member {i}", $"Member {(i * 7 + 1) % 60}", 1 + i % 5));
    var scene = Laid(diagram);
    var boxes = Enumerable.Range(0, 60).SelectMany(i => scene.TextsOf(diagram.ImpliedNode($"Member {i}"))).Select(static t => t.Box).ToList();
    Assert.That(boxes, Has.Count.GreaterThan(10));
    for (var i = 0; i < boxes.Count; ++i)
      for (var j = i + 1; j < boxes.Count; ++j)
        Assert.That(boxes[i].IntersectsWith(boxes[j]), Is.False);
  }

  // ---- Arc ----

  [Test]
  public void Arc_nodes_stand_on_a_line_with_the_arcs_above() {
    var diagram = DiagramSamples.Bare(DiagramType.Arc);
    diagram.Edges.AddRange(new DiagramEdge("a", "b"), new DiagramEdge("a", "d"), new DiagramEdge("d", "a", 1, true), new DiagramEdge("c", "c"));
    var scene = Laid(diagram);
    var boxes = "a b d c".Split(' ').Select(i => scene.BoundsOf(diagram.ImpliedNode(i))).ToList();

    Assert.Multiple(() => {
      Assert.That(boxes.Select(static b => b.X), Is.Ordered.Ascending);
      Assert.That(boxes.Select(static b => b.Y).Distinct().Count(), Is.EqualTo(1));
      foreach (var edge in diagram.Edges)
        Assert.That(scene.BoundsOf(edge).Bottom, Is.LessThanOrEqualTo(6), $"{edge} is above the line");
      Assert.That(scene.BoundsOf(diagram.Edges[1]).Top, Is.LessThan(scene.BoundsOf(diagram.Edges[0]).Top), "a longer way is a higher arc");
      Assert.That(scene.BoundsOf(diagram.Edges[2]).Top, Is.GreaterThan(scene.BoundsOf(diagram.Edges[1]).Top), "the way back does not cover it");
    });
  }

  // ---- Network ----

  [Test]
  public void A_network_keeps_circles_and_names_apart_and_linked_nodes_together() {
    var diagram = DiagramSamples.Bare(DiagramType.Network);
    for (var i = 0; i < 30; ++i)
      diagram.Edges.Add(new($"Station {i / 3}", $"Station {i + 1}"));
    var scene = Laid(diagram);
    var nodes = Enumerable.Range(0, 31).Select(i => diagram.ImpliedNode($"Station {i}")).ToList();

    AssertApart(scene, nodes, "Network");
    var texts = nodes.Select(n => scene.TextsOf(n).Single().Box).ToList();
    for (var i = 0; i < texts.Count; ++i)
      for (var j = i + 1; j < texts.Count; ++j)
        Assert.That(texts[i].IntersectsWith(texts[j]), Is.False, $"names {i} and {j}");
  }

  [Test]
  public void The_same_network_always_looks_the_same() {
    static RectangleF[] Boxes() {
      var diagram = DiagramSamples.Bare(DiagramType.Network);
      DiagramSamples.Fill(diagram);
      var scene = Laid(diagram);
      return [.. diagram.Nodes.Select(scene.BoundsOf)];
    }

    Assert.That(Boxes(), Is.EqualTo(Boxes()));
  }

  [Test]
  public void Network_sizes_are_spread_and_positions_are_kept() {
    var diagram = DiagramSamples.Bare(DiagramType.Network);
    diagram.Nodes.AddRange(
      new DiagramNode("a", size: 1) { Position = new(0.001f, 0.001f) },
      new DiagramNode("b", size: 9) { Position = new(100, 100) },
      new DiagramNode("c", size: 5));
    diagram.Edges.Add(new("a", "c"));
    var scene = Laid(diagram);
    var a = scene.BoundsOf(diagram.Nodes[0]);
    var b = scene.BoundsOf(diagram.Nodes[1]);
    Assert.Multiple(() => {
      Assert.That((a.Width, b.Width), Is.EqualTo((16f, 44f)));
      Assert.That((a.X, a.Y), Is.EqualTo((0f, 0f)).Within(0.1f), "0 % is the upper left corner of the plot");
      Assert.That(b.Right, Is.EqualTo(600 - 20 - 16).Within(0.1f), "100 % the lower right one");
    });
  }

  [Test]
  public void A_large_network_is_laid_out_in_reasonable_time() {
    var diagram = DiagramSamples.Bare(DiagramType.Network);
    for (var i = 1; i < 1500; ++i)
      diagram.Edges.Add(new($"n{i / 4}", $"n{i}"));
    var watch = System.Diagnostics.Stopwatch.StartNew();
    Laid(diagram);
    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(20), "a cap on the steps, not on a quiet machine's speed");
  }

  // ---- Tree and dendrogram ----

  [Test]
  public void A_tree_grows_in_its_orientation([Values] TreeOrientation orientation) {
    var diagram = DiagramSamples.Bare(DiagramType.Tree);
    DiagramSamples.Fill(diagram);
    diagram.CustomRenderer = new TreeRenderer { Orientation = orientation };
    var scene = Laid(diagram);
    var root = scene.BoundsOf(diagram.HierarchyNodes[0]);
    var child = scene.BoundsOf(diagram.HierarchyNodes[1]);
    var leaf = scene.BoundsOf(diagram.HierarchyNodes[3]);

    var gaps = orientation switch {
      TreeOrientation.TopDown => (child.Top - root.Bottom, leaf.Top - child.Bottom),
      TreeOrientation.BottomUp => (root.Top - child.Bottom, child.Top - leaf.Bottom),
      TreeOrientation.LeftRight => (child.Left - root.Right, leaf.Left - child.Right),
      _ => (root.Left - child.Right, child.Left - leaf.Right),
    };
    Assert.That(Math.Min(gaps.Item1, gaps.Item2), Is.GreaterThan(20));
    AssertApart(scene, diagram.HierarchyNodes, orientation.ToString());
  }

  [Test]
  public void Parents_named_by_id_and_children_in_a_collection_mix() {
    var diagram = DiagramSamples.Bare(DiagramType.Tree);
    var root = new DiagramHierarchyNode("root");
    var inner = new DiagramHierarchyNode("inner");
    root.Children.Add(inner);
    var byId = new DiagramHierarchyNode("leaf", parentId: "inner");
    diagram.HierarchyNodes.AddRange(root, byId);
    var scene = Laid(diagram);
    Assert.That(scene.BoundsOf(root).Bottom, Is.LessThan(scene.BoundsOf(inner).Top));
    Assert.That(scene.BoundsOf(inner).Bottom, Is.LessThan(scene.BoundsOf(byId).Top));

    var late = new DiagramHierarchyNode("late");
    inner.Children.Add(late);
    Assert.That(diagram.Scene.BoundsOf(late).IsEmpty, Is.False, "a child added later is noticed");
  }

  [Test]
  public void Circles_duplicates_and_missing_parents_do_not_lose_a_node([Values(DiagramType.Tree, DiagramType.Dendrogram, DiagramType.OrgChart, DiagramType.MindMap, DiagramType.WBS, DiagramType.DecisionTree)] DiagramType type) {
    var diagram = DiagramSamples.Bare(type);
    diagram.HierarchyNodes.AddRange(
      new DiagramHierarchyNode("a", parentId: "b"), new DiagramHierarchyNode("b", parentId: "a"),
      new DiagramHierarchyNode("self", parentId: "self"), new DiagramHierarchyNode("lost", parentId: "nowhere"),
      new DiagramHierarchyNode("twice"), new DiagramHierarchyNode("twice"), new DiagramHierarchyNode("child", parentId: "twice"));
    var scene = Laid(diagram);
    Assert.That(diagram.HierarchyNodes.All(n => !scene.BoundsOf(n).IsEmpty), Is.True);
    AssertApart(scene, diagram.HierarchyNodes, type.ToString());
  }

  [Test]
  public void A_deep_hierarchy_does_not_exhaust_the_stack(
      [Values(DiagramType.Tree, DiagramType.Dendrogram, DiagramType.OrgChart, DiagramType.MindMap, DiagramType.DecisionTree, DiagramType.Fishbone, DiagramType.CirclePacking)] DiagramType type) {
    var diagram = DiagramSamples.Bare(type);
    for (var i = 0; i < 20000; ++i)
      diagram.HierarchyNodes.Add(new($"n{i}", parentId: i == 0 ? null : $"n{i - 1}"));
    Assert.DoesNotThrow(() => Laid(diagram));
  }

  [Test]
  public void Dendrogram_leaves_stand_in_one_column() {
    var diagram = DiagramSamples.Bare(DiagramType.Dendrogram);
    diagram.HierarchyNodes.AddRange(
      new DiagramHierarchyNode("root"), new DiagramHierarchyNode("near", parentId: "root"),
      new DiagramHierarchyNode("mid", parentId: "root"), new DiagramHierarchyNode("far", parentId: "mid"), new DiagramHierarchyNode("far2", parentId: "mid"));
    var scene = Laid(diagram);
    float X(int i) => scene.BoundsOf(diagram.HierarchyNodes[i]).X;
    Assert.That((X(1), X(4)), Is.EqualTo((X(3), X(3))));
    Assert.That(X(2), Is.LessThan(X(3)));
  }

  // ---- Flow chart ----

  [Test]
  public void A_flow_chart_runs_downwards_and_its_texts_fit_their_shapes() {
    var diagram = DiagramSamples.Bare(DiagramType.FlowChart);
    foreach (var shape in Enum.GetValues<DiagramNodeShape>())
      diagram.Nodes.Add(new($"{shape}", $"A step of shape {shape}") { Shape = shape });
    for (var i = 1; i < diagram.Nodes.Count; ++i)
      diagram.Edges.Add(new(diagram.Nodes[i - 1].Id, diagram.Nodes[i].Id, 1, true));
    var scene = Laid(diagram);

    Assert.Multiple(() => {
      for (var i = 0; i < diagram.Nodes.Count; ++i) {
        var box = scene.BoundsOf(diagram.Nodes[i]);
        if (i > 0) {
          Assert.That(box.Top, Is.GreaterThan(scene.BoundsOf(diagram.Nodes[i - 1]).Bottom));
          var edge = scene.BoundsOf(diagram.Edges[i - 1]);
          Assert.That(edge.Bottom, Is.EqualTo(box.Top).Within(13), $"the arrow reaches {diagram.Nodes[i].Shape}");
        }

        if (DiagramShapes.IsSymbol(diagram.Nodes[i].Shape)) {
          Assert.That(scene.TextsOf(diagram.Nodes[i]).All(t => t.Box.X > box.Right), Is.True, $"the name of {diagram.Nodes[i].Shape} stands beside it");
          continue;
        }

        foreach (var (text, at) in scene.TextsOf(diagram.Nodes[i]))
          Assert.That(at.Top >= box.Top - 1 && at.Bottom <= box.Bottom + 1, Is.True, text);
      }
    });
    AssertApart(scene, diagram.Nodes, "FlowChart");
  }

  [Test]
  public void The_main_way_of_a_flow_chart_runs_forward_and_what_returns_runs_back([Values] LayeredGraphDirection direction) {
    var diagram = DiagramSamples.Bare(DiagramType.FlowChart);
    diagram.CustomRenderer = new FlowChartRenderer { Direction = direction };
    foreach (var (from, to) in (ReadOnlySpan<(string, string)>)[("start", "check"), ("check", "repair"), ("repair", "check"), ("check", "end"), ("end", "end")])
      diagram.Edges.Add(new(from, to, 1, true));
    var scene = Laid(diagram);
    float At(string id) {
      var box = scene.BoundsOf(diagram.ImpliedNode(id));
      return direction switch {
        LayeredGraphDirection.TopDown => box.Y,
        LayeredGraphDirection.BottomUp => -box.Y,
        LayeredGraphDirection.LeftRight => box.X,
        _ => -box.X,
      };
    }

    Assert.That(new[] { At("start"), At("check"), At("repair") }, Is.Ordered.Ascending);
    Assert.That(At("check"), Is.LessThan(At("end")));
    Assert.That(scene.BoundsOf(diagram.Edges[4]).IsEmpty, Is.False, "a step that repeats itself has a loop");
  }

  [Test]
  public void Edges_between_the_same_ranks_do_not_run_on_top_of_each_other() {
    // Every one of five sources leads to every one of five targets: twenty-five edges in one gap.
    var sizes = Enumerable.Repeat(new SizeF(80, 30), 10).ToArray();
    var edges = new List<(int, int)>();
    for (var i = 0; i < 5; ++i)
      for (var j = 5; j < 10; ++j)
        edges.Add((i, j));
    var plan = new LayeredDiagram(sizes, new DiagramNodeShape[10], edges, LayeredGraphDirection.TopDown, 30, 40);

    var runs = new List<(int Edge, PointF From, PointF To)>();
    for (var i = 0; i < edges.Count; ++i)
      for (var j = 1; j < plan.Routes[i].Length; ++j) {
        var (a, b) = (plan.Routes[i][j - 1], plan.Routes[i][j]);
        Assert.That(Math.Min(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)), Is.LessThan(0.6f), "right angles only");
        runs.Add((i, a, b));
      }

    foreach (var a in runs)
      foreach (var b in runs) {
        if (a.Edge >= b.Edge || a.From.Y != a.To.Y || b.From.Y != b.To.Y || Math.Abs(a.From.Y - b.From.Y) > 1)
          continue;

        var common = Math.Min(Math.Max(a.From.X, a.To.X), Math.Max(b.From.X, b.To.X)) - Math.Max(Math.Min(a.From.X, a.To.X), Math.Min(b.From.X, b.To.X));
        Assert.That(common, Is.LessThanOrEqualTo(0), $"edges {a.Edge} and {b.Edge}");
      }
  }

  [Test]
  public void Positioned_steps_stand_where_they_say() {
    var diagram = DiagramSamples.Bare(DiagramType.FlowChart);
    diagram.Nodes.AddRange(new DiagramNode("left") { Position = new(0.001f, 50) }, new DiagramNode("right") { Position = new(100, 50) }, new DiagramNode("free"));
    diagram.Edges.Add(new("left", "right"));
    var scene = Laid(diagram);
    var left = scene.BoundsOf(diagram.Nodes[0]);
    var right = scene.BoundsOf(diagram.Nodes[1]);
    Assert.Multiple(() => {
      Assert.That(left.X, Is.EqualTo(0).Within(0.1));
      Assert.That(right.Right, Is.EqualTo(564).Within(0.1));
      Assert.That(right.Y, Is.EqualTo(left.Y).Within(0.1));
      Assert.That(scene.BoundsOf(diagram.Edges[0]).Left, Is.EqualTo(left.Right).Within(0.1));
    });
  }

  [Test]
  public void Edge_labels_of_a_flow_chart_stay_off_the_nodes() {
    var diagram = DiagramSamples.Bare(DiagramType.FlowChart);
    DiagramSamples.Fill(diagram);
    var scene = Laid(diagram);
    foreach (var edge in diagram.Edges.Where(static e => e.Label is not null)) {
      var label = scene.TextsOf(edge).Single();
      Assert.That(label.Text, Is.EqualTo(edge.Label));
      foreach (var node in diagram.Nodes)
        Assert.That(label.Box.IntersectsWith(scene.BoundsOf(node)), Is.False, $"{edge.Label} on {node}");
    }
  }

  [Test]
  public void A_line_meets_a_shape_at_its_outline([Values] DiagramNodeShape shape) {
    var box = new RectangleF(100, 100, 120, 60);
    var center = new PointF(160, 130);
    foreach (var outside in (PointF[])[new(160, 0), new(400, 130), new(0, 300), new(300, 10)]) {
      var at = DiagramShapes.Border(shape, box, center, outside);
      Assert.That(at, Is.Not.EqualTo(center));
      Assert.That(RectangleF.Inflate(box, 0.1f, 0.1f).Contains(at), Is.True, $"{at} from {outside}");
    }
  }

  // ---- colours ----

  [Test]
  public void A_node_with_a_colour_of_its_own_is_filled_with_it_and_written_on_in_contrast() {
    var diagram = DiagramSamples.Bare(DiagramType.FlowChart);
    diagram.Nodes.Add(new("dark") { Color = Color.FromArgb(0x10, 0x20, 0x60), Shape = DiagramNodeShape.Rectangle });
    diagram.Nodes.Add(new("light") { Color = Color.FromArgb(0xFF, 0xF0, 0xA0), Shape = DiagramNodeShape.Rectangle });
    var g = DiagramSamples.Realize(diagram, out _).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(static o => o.Contains("#FF102060")), Is.True);
      Assert.That(g.Operations.Single(static o => o.Contains("dark")), Does.Contain("#FFFFFFFF"));
      Assert.That(g.Operations.Single(static o => o.Contains("light")), Does.Contain("#FF000000"));
    });
  }
}
