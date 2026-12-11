namespace Hawkynt.NativeForms;

public sealed partial class LayeredGraphLayout {
  /// <summary>What a node of the working graph stands for.</summary>
  private enum NodeKind : byte {
    /// <summary>A node of the caller's graph.</summary>
    Real,

    /// <summary>A group of the caller's graph that has members; it has children instead of edges.</summary>
    Cluster,

    /// <summary>One rank of a long edge.</summary>
    EdgeDummy,

    /// <summary>A cluster's top, bottom, left or right border.</summary>
    Border,

    /// <summary>The root the nesting graph hangs everything from while ranking.</summary>
    NestingRoot,
  }

  /// <summary>Which side of its cluster a left/right border node marks.</summary>
  private enum BorderSide : byte {
    None,
    Left,
    Right,
  }

  /// <summary>A node of the working graph. Coordinates are internal: y runs along the ranks, x across them.</summary>
  private sealed class Node(int id, NodeKind kind) {
    public readonly int Id = id;
    public readonly NodeKind Kind = kind;
    public readonly List<Edge> In = [];
    public readonly List<Edge> Out = [];
    public readonly List<Node> Children = [];
    public int Source = -1;
    public double Width, Height, X, Y;
    public int Rank;
    public bool HasRank;
    public int Order;
    public Node? Parent;
    public int MinRank, MaxRank;
    public bool HasRankRange;
    public Node? BorderTop, BorderBottom;
    public Node?[]? BorderLeft, BorderRight;
    public BorderSide BorderType;
    public Edge? EdgeObject;

    /// <summary>The (layer, order) this node had in the previous incremental run, or -1.</summary>
    public int PreviousLayer = -1, PreviousOrder = -1;

    public bool IsDummy => this.Kind is NodeKind.EdgeDummy or NodeKind.Border or NodeKind.NestingRoot;
  }

  /// <summary>A directed edge of the working graph.</summary>
  private sealed class Edge(Node v, Node w) {
    public Node V = v, W = w;
    public int Weight = 1;
    public int MinLength = 1;
    public bool Reversed;
    public bool Nesting;
    public bool Removed;
    public int Source = -1;

    /// <summary>Where the edge's port sits across the node at its <see cref="V"/> and <see cref="W"/> end,
    /// as a fraction of the node's width around its centre (−0.45 … 0.45; 0 without a port).</summary>
    public double TailFraction, HeadFraction;

    /// <summary>The centres of the dummies the edge was split into, from the input edge's source to its target.</summary>
    public List<(double X, double Y)>? Points;

    /// <summary>The rank of each of <see cref="Points"/>.</summary>
    public List<int>? PointRanks;
  }

  /// <summary>
  /// The compound multigraph the pipeline works on — the parts of graphlib that Dagre uses: nodes with
  /// parents and children, directed multi-edges with in/out lists, all in insertion order.
  /// </summary>
  private sealed class WorkGraph {
    public readonly List<Node> Nodes = [];
    public readonly List<Edge> Edges = [];
    public readonly List<Node> TopLevel = [];
    public readonly List<Node> DummyChains = [];
    public int NodeRankFactor = 1;
    public Node? NestingRoot;
    private int _nextId;

    /// <summary>One more than the largest node id handed out, for arrays indexed by <see cref="Node.Id"/>.</summary>
    public int IdCount => _nextId;

    public Node AddNode(NodeKind kind) {
      var node = new Node(_nextId++, kind);
      this.Nodes.Add(node);
      this.TopLevel.Add(node);
      return node;
    }

    public void SetParent(Node node, Node? parent) {
      if (ReferenceEquals(node.Parent, parent))
        return;

      (node.Parent?.Children ?? this.TopLevel).Remove(node);
      node.Parent = parent;
      (parent?.Children ?? this.TopLevel).Add(node);
    }

    public List<Node> ChildrenOf(Node? node) => node?.Children ?? this.TopLevel;

    public Edge AddEdge(Node v, Node w, int weight = 1, int minLength = 1) {
      var edge = new Edge(v, w) { Weight = weight, MinLength = minLength };
      this.Edges.Add(edge);
      v.Out.Add(edge);
      w.In.Add(edge);
      return edge;
    }

    public void RemoveEdge(Edge edge) {
      if (edge.Removed)
        return;

      edge.Removed = true;
      edge.V.Out.Remove(edge);
      edge.W.In.Remove(edge);
    }

    /// <summary>Drops removed edges from <see cref="Edges"/>, keeping the order of the rest.</summary>
    public void CompactEdges() => this.Edges.RemoveAll(static e => e.Removed);

    public void RemoveNode(Node node) {
      foreach (var edge in node.In.ToArray())
        this.RemoveEdge(edge);

      foreach (var edge in node.Out.ToArray())
        this.RemoveEdge(edge);

      this.CompactEdges();
      foreach (var child in node.Children.ToArray())
        this.SetParent(child, node.Parent);

      (node.Parent?.Children ?? this.TopLevel).Remove(node);
      this.Nodes.Remove(node);
    }

    /// <summary>Turns an edge around (Dagre's acyclic step), keeping its place in the edge list.</summary>
    public static void Reverse(Edge edge) {
      edge.V.Out.Remove(edge);
      edge.W.In.Remove(edge);
      (edge.V, edge.W) = (edge.W, edge.V);
      (edge.TailFraction, edge.HeadFraction) = (edge.HeadFraction, edge.TailFraction);
      edge.Reversed = !edge.Reversed;
      edge.V.Out.Add(edge);
      edge.W.In.Add(edge);
    }

    /// <summary>The distinct successors in the order their first edge was added.</summary>
    public static List<Node> Successors(Node node) {
      var result = new List<Node>(node.Out.Count);
      foreach (var edge in node.Out)
        if (!result.Contains(edge.W))
          result.Add(edge.W);

      return result;
    }

    /// <summary>The distinct predecessors in the order their first edge was added.</summary>
    public static List<Node> Predecessors(Node node) {
      var result = new List<Node>(node.In.Count);
      foreach (var edge in node.In)
        if (!result.Contains(edge.V))
          result.Add(edge.V);

      return result;
    }

    public int MaxRank() {
      var max = int.MinValue;
      foreach (var node in this.Nodes)
        if (node.HasRank && node.Rank > max)
          max = node.Rank;

      return max == int.MinValue ? 0 : max;
    }

    /// <summary>Every ranked node in a matrix of layers, each layer sorted by order.</summary>
    public List<Node>[] BuildLayerMatrix() {
      var layers = new List<Node>[this.MaxRank() + 1];
      for (var i = 0; i < layers.Length; ++i)
        layers[i] = [];

      foreach (var node in this.Nodes)
        if (node.HasRank)
          layers[node.Rank].Add(node);

      foreach (var layer in layers)
        layer.Sort(static (a, b) => a.Order.CompareTo(b.Order));

      return layers;
    }
  }
}
