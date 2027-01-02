using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The direction the edges of a <see cref="LayeredGraphLayout"/> point in.</summary>
public enum LayeredGraphDirection {
  /// <summary>Ranks run from top to bottom.</summary>
  TopDown,

  /// <summary>Ranks run from bottom to top.</summary>
  BottomUp,

  /// <summary>Ranks run from left to right; suits nodes with ports on their left and right sides.</summary>
  LeftRight,

  /// <summary>Ranks run from right to left.</summary>
  RightLeft,
}

/// <summary>How a <see cref="LayeredGraphLayout"/> routes the edges it lays out.</summary>
public enum LayeredEdgeRouting {
  /// <summary>Through one bend point per rank an edge crosses; a <see cref="GraphView"/> in
  /// <see cref="GraphEdgeRouting.Spline"/> mode smooths them into a curve.</summary>
  Spline,

  /// <summary>Axis-parallel segments that turn halfway between two ranks.</summary>
  Orthogonal,
}

/// <summary>
/// A layered (Sugiyama) layout for directed graphs, converted from Dagre: cycles are broken by a greedy
/// feedback arc set, nodes are ranked by network simplex, crossings are reduced by barycenter sweeps and
/// adjacent transpositions, and coordinates come from Brandes-Köpf. Groups are kept together as
/// clusters, ports order the edges at a node, and in <see cref="Incremental"/> mode nodes seen before
/// keep their layer and relative order.
/// </summary>
/// <remarks>
/// The algorithm works on <see cref="GraphLayoutGraph"/> alone, so it runs without a control and can lay
/// out any graph. Self-loops keep no route; nodes of empty groups are laid out as if ungrouped.
/// </remarks>
public sealed partial class LayeredGraphLayout : IGraphLayout {
  private readonly Dictionary<string, (int Layer, int Order)> _memory = new(StringComparer.Ordinal);

  /// <summary>The direction the edges point in. Defaults to <see cref="LayeredGraphDirection.TopDown"/>.</summary>
  public LayeredGraphDirection Direction { get; set; }

  /// <summary>How edges are routed. Defaults to <see cref="LayeredEdgeRouting.Spline"/>.</summary>
  public LayeredEdgeRouting EdgeRouting { get; set; }

  /// <summary>The gap between two neighbouring nodes of a rank, in graph units. Defaults to 50.</summary>
  public float NodeSeparation { get; set; } = 50;

  /// <summary>The gap between edges, and between an edge and a node, within a rank. Defaults to 20.</summary>
  public float EdgeSeparation { get; set; } = 20;

  /// <summary>The gap between two ranks, in graph units. Defaults to 50.</summary>
  public float RankSeparation { get; set; } = 50;

  /// <summary>Where the drawing starts: the top-left corner of everything is put at (Margin, Margin). Defaults to 20.</summary>
  public float Margin { get; set; } = 20;

  /// <summary>The space kept between a group's frame and its members. Defaults to 16.</summary>
  public float ClusterPadding { get; set; } = 16;

  /// <summary>The extra space kept above a group's members for its title. Defaults to 24.</summary>
  public float ClusterHeader { get; set; } = 24;

  /// <summary>
  /// Whether nodes laid out by an earlier <see cref="Arrange"/> (recognized by their
  /// <see cref="GraphLayoutNode.Key"/>) keep their layer and their order relative to each other, so a
  /// graph the user is editing does not jump around. New nodes are fitted in. Defaults to
  /// <see langword="false"/>.
  /// </summary>
  public bool Incremental { get; set; }

  /// <summary>Forgets the layers and orders an <see cref="Incremental"/> layout remembered.</summary>
  public void Reset() => _memory.Clear();

  /// <summary>Lays out <paramref name="graph"/>: writes every node's position, every edge's route and every
  /// group's frame.</summary>
  public void Arrange(GraphLayoutGraph graph) {
    ArgumentNullException.ThrowIfNull(graph);
    var run = new Run(this, graph);
    run.Execute();
  }

  /// <summary>One layout pass: builds the working graph, runs the pipeline, writes the results back.</summary>
  private sealed partial class Run(LayeredGraphLayout owner, GraphLayoutGraph input) {
    private readonly WorkGraph _g = new();
    private Node[] _real = [];
    private Node?[] _clusters = [];
    private readonly List<Edge> _inputEdges = [];
    private double[] _rankTop = [], _rankBottom = [];
    private bool _incremental;

    private bool Swapped => owner.Direction is LayeredGraphDirection.LeftRight or LayeredGraphDirection.RightLeft;

    public void Execute() {
      var nodes = input.Nodes;
      if (nodes.Length == 0) {
        foreach (ref var group in input.Groups.AsSpan())
          group.Bounds = RectangleF.Empty;

        return;
      }

      this.Build();
      _incremental = owner.Incremental && this.HasMemory();
      if (_incremental && !this.RankIncrementally()) {
        _incremental = false;
        this.ResetGraph();
        this.Build();
        this.RankFully();
      } else if (!_incremental)
        this.RankFully();

      this.RemoveEmptyRanks();
      this.CleanupNestingGraph();
      this.NormalizeRanks();
      this.AssignRankMinMax();
      this.Normalize();
      this.ParentDummyChains();
      this.AddBorderSegments();
      this.Order();
      this.PositionY();
      this.PositionX();
      this.CollectPoints();
      this.WriteBack();
      if (owner.Incremental)
        this.Remember();
    }

    private void ResetGraph() {
      _g.Nodes.Clear();
      _g.Edges.Clear();
      _g.TopLevel.Clear();
      _g.DummyChains.Clear();
      _g.NestingRoot = null;
      _g.NodeRankFactor = 1;
      _inputEdges.Clear();
    }

    private bool HasMemory() {
      if (owner._memory.Count == 0)
        return false;

      foreach (var node in input.Nodes)
        if (node.Key is { } key && owner._memory.ContainsKey(key))
          return true;

      return false;
    }

    // ---- building ----

    /// <summary>The working graph: one node per input node, one cluster per group that has members, one edge per non-loop input edge.</summary>
    private void Build() {
      var nodes = input.Nodes;
      var groups = input.Groups;
      var swapped = this.Swapped;

      // A group is a cluster when it, or a group nested in it, has a member.
      var populated = new bool[groups.Length];
      foreach (var node in nodes)
        for (var g = node.Group; g >= 0 && !populated[g]; g = groups[g].Parent)
          populated[g] = true;

      _clusters = new Node?[groups.Length];
      for (var i = 0; i < groups.Length; ++i)
        if (populated[i])
          _clusters[i] = _g.AddNode(NodeKind.Cluster);

      for (var i = 0; i < groups.Length; ++i)
        if (_clusters[i] is { } cluster && groups[i].Parent >= 0)
          _g.SetParent(cluster, this.ClusterOf(groups[i].Parent));

      _real = new Node[nodes.Length];
      for (var i = 0; i < nodes.Length; ++i) {
        var size = nodes[i].Size;
        var node = _g.AddNode(NodeKind.Real);
        node.Source = i;
        node.Width = Math.Max(0, swapped ? size.Height : size.Width);
        node.Height = Math.Max(0, swapped ? size.Width : size.Height);
        if (nodes[i].Group >= 0)
          _g.SetParent(node, this.ClusterOf(nodes[i].Group));

        if (owner.Incremental)
          if (nodes[i].Key is { } key && owner._memory.TryGetValue(key, out var memo))
            (node.PreviousLayer, node.PreviousOrder) = memo;

        _real[i] = node;
      }

      var edges = input.Edges;
      for (var i = 0; i < edges.Length; ++i) {
        var e = edges[i];
        if (e.Source == e.Target)
          continue;

        var edge = _g.AddEdge(_real[e.Source], _real[e.Target]);
        edge.Source = i;
        edge.TailFraction = e.HasSourcePort ? this.PortFraction(e.Source, e.SourceOffset) : 0;
        edge.HeadFraction = e.HasTargetPort ? this.PortFraction(e.Target, e.TargetOffset) : 0;
        _inputEdges.Add(edge);
      }
    }

    /// <summary>The cluster of a group, or of its nearest populated ancestor.</summary>
    private Node? ClusterOf(int group) {
      for (; group >= 0; group = input.Groups[group].Parent)
        if (_clusters[group] is { } cluster)
          return cluster;

      return null;
    }

    /// <summary>Where a port sits across the node, as a fraction of the node's cross size from its centre.</summary>
    private double PortFraction(int node, PointF offset) {
      var size = input.Nodes[node].Size;
      var (along, extent) = this.Swapped ? (offset.Y, size.Height) : (offset.X, size.Width);
      if (extent <= 0)
        return 0;

      var fraction = (along - (extent / 2.0)) / extent;
      return Math.Clamp(fraction, -0.45, 0.45);
    }

    // ---- ranking ----

    private void RankFully() {
      this.Acyclic();
      this.RunNestingGraph();
      this.NetworkSimplexRank();
    }

    // ---- coordinates ----

    /// <summary>Dagre's positionY: each rank is as tall as its tallest node, ranks are <see cref="RankSeparation"/> apart.</summary>
    private void PositionY() {
      var layers = _g.BuildLayerMatrix();
      _rankTop = new double[layers.Length];
      _rankBottom = new double[layers.Length];
      var rankSep = Math.Max(0, owner.RankSeparation);
      var y = 0.0;
      for (var r = 0; r < layers.Length; ++r) {
        var height = 0.0;
        foreach (var node in layers[r])
          height = Math.Max(height, node.Height);

        foreach (var node in layers[r])
          node.Y = y + (height / 2);

        _rankTop[r] = y;
        _rankBottom[r] = y + height;
        y += height + rankSep;
      }
    }

    /// <summary>Maps an internal point (x across the ranks, y along them) to graph coordinates.</summary>
    private PointF ToView(double x, double y) => owner.Direction switch {
      LayeredGraphDirection.BottomUp => new PointF((float)x, (float)-y),
      LayeredGraphDirection.LeftRight => new PointF((float)y, (float)x),
      LayeredGraphDirection.RightLeft => new PointF((float)-y, (float)x),
      _ => new PointF((float)x, (float)y),
    };

    private void WriteBack() {
      var nodes = input.Nodes;
      var minX = double.PositiveInfinity;
      var minY = double.PositiveInfinity;
      void Extend(double x, double y) {
        minX = Math.Min(minX, x);
        minY = Math.Min(minY, y);
      }

      // Nodes: centre to top-left.
      var positions = new PointF[nodes.Length];
      for (var i = 0; i < nodes.Length; ++i) {
        var node = _real[i];
        var centre = this.ToView(node.X, node.Y);
        var size = nodes[i].Size;
        positions[i] = new PointF(centre.X - (size.Width / 2), centre.Y - (size.Height / 2));
        Extend(positions[i].X, positions[i].Y);
      }

      // Groups: the members' union, padded, with room for the title on top.
      var groups = input.Groups;
      var frames = new RectangleF[groups.Length];
      var depthOrder = new int[groups.Length];
      for (var i = 0; i < groups.Length; ++i)
        depthOrder[i] = i;

      var depth = new int[groups.Length];
      for (var i = 0; i < groups.Length; ++i)
        for (var p = groups[i].Parent; p >= 0 && depth[i] <= groups.Length; p = groups[p].Parent)
          ++depth[i];

      Array.Sort(depthOrder, (a, b) => depth[b].CompareTo(depth[a]));
      var pad = Math.Max(0, owner.ClusterPadding);
      var header = Math.Max(0, owner.ClusterHeader);
      for (var i = 0; i < nodes.Length; ++i)
        if (nodes[i].Group >= 0 && _clusters[nodes[i].Group] is not null)
          Union(ref frames[nodes[i].Group], new RectangleF(positions[i], nodes[i].Size));

      foreach (var g in depthOrder) {
        if (_clusters[g] is null || frames[g].IsEmpty) {
          frames[g] = RectangleF.Empty;
          continue;
        }

        var members = frames[g];
        frames[g] = RectangleF.FromLTRB(members.Left - pad, members.Top - pad - header, members.Right + pad, members.Bottom + pad);
        Extend(frames[g].Left, frames[g].Top);
        if (groups[g].Parent >= 0)
          Union(ref frames[groups[g].Parent], frames[g]);
      }

      // Routes.
      var routes = new PointF[]?[input.Edges.Length];
      foreach (var edge in _inputEdges) {
        var route = this.RouteOf(edge);
        routes[edge.Source] = route;
        if (route is not null)
          foreach (var p in route)
            Extend(p.X, p.Y);
      }

      // Translate so the drawing starts at the margin.
      var dx = (float)(owner.Margin - minX);
      var dy = (float)(owner.Margin - minY);
      for (var i = 0; i < nodes.Length; ++i)
        nodes[i].Position = new PointF(positions[i].X + dx, positions[i].Y + dy);

      for (var g = 0; g < groups.Length; ++g)
        groups[g].Bounds = frames[g].IsEmpty ? RectangleF.Empty : new RectangleF(frames[g].X + dx, frames[g].Y + dy, frames[g].Width, frames[g].Height);

      var edges = input.Edges;
      for (var i = 0; i < edges.Length; ++i) {
        var route = routes[i];
        if (route is not null)
          for (var p = 0; p < route.Length; ++p)
            route[p] = new PointF(route[p].X + dx, route[p].Y + dy);

        edges[i].Route = route;
      }

      static void Union(ref RectangleF frame, RectangleF rect)
        => frame = frame.IsEmpty ? rect : RectangleF.Union(frame, rect);
    }

    /// <summary>The bend points of an input edge in graph coordinates (before translation), or <see langword="null"/>.</summary>
    private PointF[]? RouteOf(Edge edge) {
      // The internal points from the original source to the original target, with their ranks.
      var points = edge.Points ?? [];
      var ranks = edge.PointRanks ?? [];
      var source = _real[input.Edges[edge.Source].Source];
      var target = _real[input.Edges[edge.Source].Target];

      if (owner.EdgeRouting == LayeredEdgeRouting.Spline) {
        if (points.Count == 0)
          return null;

        var result = new PointF[points.Count];
        for (var i = 0; i < result.Length; ++i)
          result[i] = this.ToView(points[i].X, points[i].Y);

        return result;
      }

      // Orthogonal: run along the ranks and turn in the middle of each gap.
      var layout = input.Edges[edge.Source];
      var chainX = new List<double>(points.Count + 2) { this.EndCross(source, layout.HasSourcePort, layout.SourceOffset, layout.Source) };
      var chainRank = new List<int>(points.Count + 2) { source.Rank };
      for (var i = 0; i < points.Count; ++i) {
        chainX.Add(points[i].X);
        chainRank.Add(ranks[i]);
      }

      chainX.Add(this.EndCross(target, layout.HasTargetPort, layout.TargetOffset, layout.Target));
      chainRank.Add(target.Rank);

      var bends = new List<PointF>();
      for (var i = 0; i + 1 < chainX.Count; ++i) {
        var a = chainX[i];
        var b = chainX[i + 1];
        if (Math.Abs(a - b) < 0.5)
          continue;

        var lo = Math.Min(chainRank[i], chainRank[i + 1]);
        var hi = Math.Max(chainRank[i], chainRank[i + 1]);
        var mid = (_rankBottom[lo] + _rankTop[hi]) / 2;
        bends.Add(this.ToView(a, mid));
        bends.Add(this.ToView(b, mid));
      }

      return bends.Count == 0 ? null : [.. bends];
    }

    /// <summary>Where across the ranks an edge leaves or enters a node: its port, or the node's centre.</summary>
    private double EndCross(Node node, bool hasPort, PointF offset, int index) {
      if (!hasPort)
        return node.X;

      var size = input.Nodes[index].Size;
      return node.X + (this.Swapped ? offset.Y - (size.Height / 2.0) : offset.X - (size.Width / 2.0));
    }

    // ---- incremental memory ----

    /// <summary>Stores each keyed node's layer (dense over the ranks real nodes use) and order within it.</summary>
    private void Remember() {
      owner._memory.Clear();
      var ranks = new SortedSet<int>();
      foreach (var node in _real)
        ranks.Add(node.Rank);

      var layerOf = new Dictionary<int, int>();
      foreach (var rank in ranks)
        layerOf[rank] = layerOf.Count;

      var byLayer = new List<Node>[layerOf.Count];
      for (var i = 0; i < byLayer.Length; ++i)
        byLayer[i] = [];

      foreach (var node in _real)
        byLayer[layerOf[node.Rank]].Add(node);

      for (var layer = 0; layer < byLayer.Length; ++layer) {
        var members = byLayer[layer];
        members.Sort(static (a, b) => a.Order.CompareTo(b.Order));
        for (var order = 0; order < members.Count; ++order)
          if (input.Nodes[members[order].Source].Key is { } key)
            owner._memory[key] = (layer, order);
      }
    }
  }
}
