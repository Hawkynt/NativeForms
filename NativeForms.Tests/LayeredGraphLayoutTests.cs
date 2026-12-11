using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="LayeredGraphLayout"/>: direction, overlap, clusters, ports, routing and incremental stability.</summary>
[TestFixture]
internal sealed class LayeredGraphLayoutTests {
  private static readonly SizeF _card = new(120, 60);

  internal static GraphLayoutGraph Graph(int nodes, (int From, int To)[] edges, SizeF? size = null, int[]? groupOf = null, GraphLayoutGroup[]? groups = null) {
    var n = new GraphLayoutNode[nodes];
    for (var i = 0; i < nodes; ++i)
      n[i] = new GraphLayoutNode { Key = "n" + i, Size = size ?? _card, Group = groupOf?[i] ?? -1 };

    var e = new GraphLayoutEdge[edges.Length];
    for (var i = 0; i < edges.Length; ++i)
      e[i] = new GraphLayoutEdge { Source = edges[i].From, Target = edges[i].To };

    return new GraphLayoutGraph(n, e, groups);
  }

  /// <summary>A random DAG: edges only from a lower to a higher index, so the input order is a topological order.</summary>
  internal static (int From, int To)[] RandomDag(int nodes, int edges, int seed) {
    var random = new Random(seed);
    var set = new HashSet<(int, int)>();
    while (set.Count < edges) {
      var a = random.Next(nodes);
      var b = random.Next(nodes);
      if (a == b)
        continue;

      set.Add(a < b ? (a, b) : (b, a));
    }

    return [.. set];
  }

  private static RectangleF Box(GraphLayoutNode node) => new(node.Position, node.Size);

  private static void AssertNoOverlap(GraphLayoutGraph graph) {
    var nodes = graph.Nodes;
    for (var i = 0; i < nodes.Length; ++i)
      for (var j = i + 1; j < nodes.Length; ++j)
        Assert.That(Box(nodes[i]).IntersectsWith(Box(nodes[j])), Is.False, $"nodes {i} and {j} overlap: {Box(nodes[i])} / {Box(nodes[j])}");
  }

  [Test]
  public void Every_edge_of_a_DAG_points_down_and_no_two_nodes_overlap() {
    var graph = Graph(40, RandomDag(40, 70, seed: 1));
    new LayeredGraphLayout().Arrange(graph);

    foreach (var edge in graph.Edges) {
      var source = Box(graph.Nodes[edge.Source]);
      var target = Box(graph.Nodes[edge.Target]);
      Assert.That(target.Top, Is.GreaterThan(source.Bottom), $"edge {edge.Source}->{edge.Target}");
    }

    AssertNoOverlap(graph);
  }

  [TestCase(LayeredGraphDirection.LeftRight)]
  [TestCase(LayeredGraphDirection.RightLeft)]
  [TestCase(LayeredGraphDirection.BottomUp)]
  public void The_other_directions_turn_the_drawing(LayeredGraphDirection direction) {
    var graph = Graph(25, RandomDag(25, 40, seed: 2));
    new LayeredGraphLayout { Direction = direction }.Arrange(graph);

    foreach (var edge in graph.Edges) {
      var source = Box(graph.Nodes[edge.Source]);
      var target = Box(graph.Nodes[edge.Target]);
      var forward = direction switch {
        LayeredGraphDirection.LeftRight => target.Left > source.Right,
        LayeredGraphDirection.RightLeft => target.Right < source.Left,
        _ => target.Bottom < source.Top,
      };
      Assert.That(forward, Is.True, $"edge {edge.Source}->{edge.Target}: {source} -> {target}");
    }

    AssertNoOverlap(graph);
  }

  [Test]
  public void A_cyclic_graph_is_laid_out_with_most_edges_pointing_down() {
    (int, int)[] edges = [(0, 1), (1, 2), (2, 3), (3, 0), (1, 4), (4, 2), (3, 5)];
    var graph = Graph(6, edges);
    new LayeredGraphLayout().Arrange(graph);

    AssertNoOverlap(graph);
    var backwards = graph.Edges.Count(e => graph.Nodes[e.Target].Position.Y < graph.Nodes[e.Source].Position.Y);
    Assert.That(backwards, Is.EqualTo(1), "a single back edge breaks the cycle");
  }

  [Test]
  public void The_drawing_starts_at_the_margin_and_rank_separation_is_kept() {
    var graph = Graph(3, [(0, 1), (1, 2)]);
    new LayeredGraphLayout { Margin = 10, RankSeparation = 30 }.Arrange(graph);

    Assert.That(graph.Nodes.Min(n => n.Position.X), Is.EqualTo(10).Within(0.01));
    Assert.That(graph.Nodes.Min(n => n.Position.Y), Is.EqualTo(10).Within(0.01));
    Assert.That(graph.Nodes[1].Position.Y - Box(graph.Nodes[0]).Bottom, Is.EqualTo(30).Within(0.01));
    Assert.That(graph.Nodes[0].Position.X, Is.EqualTo(graph.Nodes[1].Position.X).Within(0.01), "a chain is straight");
  }

  [Test]
  public void Nodes_of_one_rank_keep_the_node_separation() {
    var graph = Graph(3, [(0, 1), (0, 2)]);
    new LayeredGraphLayout { NodeSeparation = 40 }.Arrange(graph);

    var left = Box(graph.Nodes[1]);
    var right = Box(graph.Nodes[2]);
    if (left.X > right.X)
      (left, right) = (right, left);

    Assert.That(right.Left - left.Right, Is.EqualTo(40).Within(0.01));
    Assert.That(graph.Nodes[0].Position.X + (_card.Width / 2), Is.EqualTo((left.Left + right.Right) / 2).Within(0.01), "the parent is centred over its children");
  }

  [Test]
  public void An_empty_graph_a_single_node_and_a_self_loop_are_handled() {
    var empty = Graph(0, []);
    new LayeredGraphLayout().Arrange(empty);

    var single = Graph(1, [(0, 0)]);
    new LayeredGraphLayout().Arrange(single);
    Assert.That(single.Nodes[0].Position, Is.EqualTo(new PointF(20, 20)));
    Assert.That(single.Edges[0].Route, Is.Null);
  }

  [Test]
  public void Disconnected_components_and_parallel_edges_are_laid_out() {
    var graph = Graph(6, [(0, 1), (0, 1), (2, 3), (4, 5), (4, 5)]);
    new LayeredGraphLayout().Arrange(graph);

    AssertNoOverlap(graph);
    foreach (var edge in graph.Edges)
      Assert.That(graph.Nodes[edge.Target].Position.Y, Is.GreaterThan(graph.Nodes[edge.Source].Position.Y));
  }

  [Test]
  public void A_long_edge_gets_one_bend_point_per_rank_it_crosses() {
    var graph = Graph(4, [(0, 1), (1, 2), (2, 3), (0, 3)]);
    new LayeredGraphLayout().Arrange(graph);

    var route = graph.Edges[3].Route;
    Assert.That(route, Has.Length.EqualTo(2));
    Assert.That(route![0].Y, Is.LessThan(route[1].Y), "the bends run from the source to the target");
    Assert.That(graph.Edges[0].Route, Is.Null, "a one-rank edge needs no bend");
    foreach (var p in route) {
      var y = p.Y;
      Assert.That(graph.Nodes.Any(n => Math.Abs((n.Position.Y + (n.Size.Height / 2)) - y) < 0.01), Is.True, "a bend sits in a rank");
    }
  }

  [Test]
  public void A_reversed_edge_is_still_routed_from_its_source() {
    var graph = Graph(4, [(0, 1), (1, 2), (2, 3), (3, 0)]);
    new LayeredGraphLayout().Arrange(graph);

    var back = graph.Edges.Single(e => graph.Nodes[e.Target].Position.Y < graph.Nodes[e.Source].Position.Y);
    var route = back.Route!;
    Assert.That(route.Length, Is.GreaterThan(0));
    Assert.That(route[0].Y, Is.GreaterThan(route[^1].Y), "the bends start at the lower source");
  }

  [Test]
  public void Orthogonal_routes_are_axis_parallel_from_end_to_end() {
    var graph = Graph(12, RandomDag(12, 20, seed: 5));
    new LayeredGraphLayout { EdgeRouting = LayeredEdgeRouting.Orthogonal }.Arrange(graph);

    var routed = 0;
    foreach (var edge in graph.Edges) {
      if (edge.Route is not { } route)
        continue;

      ++routed;
      var source = Box(graph.Nodes[edge.Source]);
      var target = Box(graph.Nodes[edge.Target]);
      var points = new List<PointF> { new(source.X + (source.Width / 2), source.Bottom) };
      points.AddRange(route);
      points.Add(new PointF(target.X + (target.Width / 2), target.Top));
      for (var i = 1; i < points.Count; ++i)
        Assert.That(Math.Abs(points[i].X - points[i - 1].X) < 0.01 || Math.Abs(points[i].Y - points[i - 1].Y) < 0.01, Is.True, $"segment {i} of {edge.Source}->{edge.Target}");

      foreach (var p in route)
        Assert.That(graph.Nodes.Any(n => Box(n).Contains(p)), Is.False, "a bend lies between the ranks, not in a node");
    }

    Assert.That(routed, Is.GreaterThan(0));
  }

  [Test]
  public void Ports_order_the_targets_like_the_ports() {
    // Left to right: a node with an upper and a lower output port; the upper one leads to the node added last.
    var nodes = new GraphLayoutNode[3];
    nodes[0] = new GraphLayoutNode { Key = "a", Size = new SizeF(120, 80), Group = -1 };
    nodes[1] = new GraphLayoutNode { Key = "b", Size = _card, Group = -1 };
    nodes[2] = new GraphLayoutNode { Key = "c", Size = _card, Group = -1 };
    GraphLayoutEdge[] edges = [
      new() { Source = 0, Target = 1, HasSourcePort = true, SourceOffset = new PointF(120, 70) },
      new() { Source = 0, Target = 2, HasSourcePort = true, SourceOffset = new PointF(120, 10) },
    ];
    var graph = new GraphLayoutGraph(nodes, edges);
    new LayeredGraphLayout { Direction = LayeredGraphDirection.LeftRight }.Arrange(graph);

    Assert.That(graph.Nodes[2].Position.Y, Is.LessThan(graph.Nodes[1].Position.Y), "the target of the upper port is above");
  }

  [Test]
  public void Group_members_stay_inside_their_frame_and_others_stay_out() {
    // 0..3 in group 0, 4 in nested group 1 (inside 0), 5..7 outside.
    GraphLayoutGroup[] groups = [new() { Key = "outer", Parent = -1 }, new() { Key = "inner", Parent = 0 }, new() { Key = "empty", Parent = -1 }];
    int[] groupOf = [0, 0, 0, 0, 1, -1, -1, -1];
    var graph = Graph(8, [(5, 0), (0, 1), (1, 2), (0, 3), (3, 4), (2, 6), (4, 7), (5, 6), (6, 7)], groupOf: groupOf, groups: groups);
    new LayeredGraphLayout().Arrange(graph);

    var outer = graph.Groups[0].Bounds;
    var inner = graph.Groups[1].Bounds;
    Assert.That(graph.Groups[2].Bounds.IsEmpty, Is.True, "an empty group gets no frame");
    Assert.That(outer.Contains(inner), Is.True, "the nested frame lies inside");
    for (var i = 0; i < 8; ++i) {
      var box = Box(graph.Nodes[i]);
      if (groupOf[i] >= 0)
        Assert.That(graph.Groups[groupOf[i]].Bounds.Contains(box), Is.True, $"node {i} inside its frame");
      else
        Assert.That(outer.IntersectsWith(box), Is.False, $"node {i} outside the frame");
    }

    Assert.That(Box(graph.Nodes[4]).Top - inner.Top, Is.GreaterThanOrEqualTo(16 + 24 - 0.01), "room for the title");
    AssertNoOverlap(graph);
  }

  [Test]
  public void Sibling_groups_do_not_overlap() {
    GraphLayoutGroup[] groups = [new() { Key = "a", Parent = -1 }, new() { Key = "b", Parent = -1 }];
    int[] groupOf = [0, 0, 1, 1, -1];
    var graph = Graph(5, [(4, 0), (4, 2), (0, 1), (2, 3), (1, 3)], groupOf: groupOf, groups: groups);
    foreach (var direction in Enum.GetValues<LayeredGraphDirection>()) {
      new LayeredGraphLayout { Direction = direction }.Arrange(graph);
      Assert.That(graph.Groups[0].Bounds.IntersectsWith(graph.Groups[1].Bounds), Is.False, direction.ToString());
      AssertNoOverlap(graph);
    }
  }

  [Test]
  public void An_added_node_leaves_the_previous_nodes_in_their_layer_and_order() {
    var edges = RandomDag(30, 45, seed: 7);
    var layout = new LayeredGraphLayout { Incremental = true };
    var before = Graph(30, edges);
    layout.Arrange(before);

    // Node 30 hangs below node 3 and feeds node 20.
    var after = Graph(31, [.. edges, (3, 30), (30, 20)]);
    layout.Arrange(after);

    for (var i = 0; i < 30; ++i)
      for (var j = 0; j < 30; ++j) {
        if (i == j)
          continue;

        var (a0, b0) = (before.Nodes[i].Position, before.Nodes[j].Position);
        var (a1, b1) = (after.Nodes[i].Position, after.Nodes[j].Position);
        Assert.That(Math.Sign(Math.Round(a1.Y - b1.Y, 2)), Is.EqualTo(Math.Sign(Math.Round(a0.Y - b0.Y, 2))), $"layers of {i} and {j}");
        if (Math.Abs(a0.Y - b0.Y) < 0.01)
          Assert.That(Math.Sign(a1.X - b1.X), Is.EqualTo(Math.Sign(a0.X - b0.X)), $"order of {i} and {j}");
      }

    AssertNoOverlap(after);
  }

  [Test]
  public void Without_incremental_mode_and_after_Reset_nothing_is_remembered() {
    var layout = new LayeredGraphLayout { Incremental = true };
    var graph = Graph(3, [(0, 1), (1, 2)]);
    layout.Arrange(graph);
    layout.Reset();

    // The reversed chain must now be laid out from scratch: 2 on top.
    var reversed = Graph(3, [(2, 1), (1, 0)]);
    layout.Arrange(reversed);
    Assert.That(reversed.Nodes[2].Position.Y, Is.LessThan(reversed.Nodes[0].Position.Y));
  }

  [Test]
  public void Incremental_mode_falls_back_when_the_edges_contradict_the_layers() {
    var layout = new LayeredGraphLayout { Incremental = true };
    layout.Arrange(Graph(3, [(0, 1), (1, 2)]));

    var flipped = Graph(3, [(0, 1), (1, 2), (2, 0), (1, 0)]);
    layout.Arrange(flipped);
    AssertNoOverlap(flipped);
  }

  [Test]
  public void A_large_graph_is_laid_out_correctly() {
    var graph = Graph(1000, RandomDag(1000, 2000, seed: 11));
    new LayeredGraphLayout().Arrange(graph);

    foreach (var edge in graph.Edges)
      Assert.That(graph.Nodes[edge.Target].Position.Y, Is.GreaterThan(graph.Nodes[edge.Source].Position.Y));

    // Overlap within each rank only: nodes of different ranks are separated by y already.
    foreach (var rank in graph.Nodes.GroupBy(n => n.Position.Y)) {
      var row = rank.OrderBy(n => n.Position.X).ToArray();
      for (var i = 1; i < row.Length; ++i)
        Assert.That(row[i].Position.X, Is.GreaterThanOrEqualTo(row[i - 1].Position.X + row[i - 1].Size.Width));
    }
  }

  [Test]
  public void GraphView_applies_the_layout_with_ports_and_routes() {
    var view = new GraphView { GraphLayout = new LayeredGraphLayout { Direction = LayeredGraphDirection.LeftRight } };
    var a = view.Nodes.Add("a", "A");
    var b = view.Nodes.Add("b", "B");
    var c = view.Nodes.Add("c", "C");
    var outA = a.Ports.AddOutput("out", "int");
    var inB = b.Ports.AddInput("in", "int");
    var outB = b.Ports.AddOutput("out", "int");
    var inC = c.Ports.AddInput("in", "int");
    var inC2 = c.Ports.AddInput("in2", "int");
    view.Edges.Add(outA, inB);
    view.Edges.Add(outB, inC);
    var skip = view.Edges.Add(outA, inC2);

    view.ApplyGraphLayout();

    Assert.That(b.Position.X, Is.GreaterThan(a.Bounds.Right));
    Assert.That(c.Position.X, Is.GreaterThan(b.Bounds.Right));
    Assert.That(skip.Route, Is.Not.Null, "the edge that skips a rank is routed around B");
    Assert.That(a.Bounds.IntersectsWith(b.Bounds) || b.Bounds.IntersectsWith(c.Bounds), Is.False);
  }
}
