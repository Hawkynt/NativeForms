namespace Hawkynt.NativeForms;

public sealed partial class LayeredGraphLayout {
  /// <summary>One sortable unit of a layer: a node, or a cluster's nodes merged with what it is tied to.</summary>
  private sealed class OrderEntry(Node v, int index) {
    public readonly Node V = v;
    public List<Node> Vs = [v];
    public int Index = index;
    public double Barycenter;
    public double Weight;
    public bool HasBarycenter;
    public int Indegree;
    public readonly List<OrderEntry> In = [];
    public readonly List<OrderEntry> Out = [];
    public bool Merged;
  }

  /// <summary>The result of sorting one cluster (or the root) of a layer.</summary>
  private struct SortResult {
    public List<Node> Vs;
    public double Barycenter;
    public double Weight;
    public bool HasBarycenter;
  }

  /// <summary>The ordering constraints between siblings that one sweep accumulates (Dagre's constraint graph).</summary>
  private sealed class Constraints {
    private readonly Dictionary<Node, List<Node>> _out = [];
    private readonly HashSet<(Node, Node)> _edges = [];

    public void Add(Node v, Node w) {
      if (!_edges.Add((v, w)))
        return;

      if (!_out.TryGetValue(v, out var list))
        _out[v] = list = [];

      list.Add(w);
    }

    public List<Node>? Successors(Node v) => _out.GetValueOrDefault(v);
  }

  private sealed partial class Run {
    /// <summary>The children each cluster has in one rank, and the root's, in node insertion order.</summary>
    private sealed class LayerTree {
      public readonly List<Node> Root = [];
      public readonly Dictionary<Node, List<Node>> Children = [];

      public List<Node> ChildrenOf(Node? v) => v is null ? this.Root : this.Children.GetValueOrDefault(v) ?? [];
    }

    private LayerTree[] _layerTrees = [];

    private const int _PatienceSweeps = 5;
    private const int _MaxSweeps = 24;
    private const int _MaxExchangeRounds = 50;
    private const int _PlainExchangeRounds = 2;
    private const int _OrderSeed = 187;
    private const int _SiftPasses = 2;

    // Searching effort: the number of searches is this divided by the layer graph's nodes plus edges,
    // within the bounds; up to the size limit the exchanges are MSAGL's and sifting follows them.
    private const int _SearchEffort = 8_000;
    private const int _MinSearches = 1;
    private const int _MaxSearches = 16;
    private const int _MaxThoroughSize = 500;

    /// <summary>The sentinel that stands for the layer graph's root in sibling constraints.</summary>
    private static readonly Node _layerRoot = new(-1, NodeKind.NestingRoot);

    // ---- order: median sweeps (Dagre's order/*), exchanges and sifting ----

    private void Order() {
      var maxRank = _g.MaxRank();
      _layerTrees = new LayerTree[maxRank + 1];
      for (var r = 0; r <= maxRank; ++r)
        _layerTrees[r] = new LayerTree();

      foreach (var node in _g.Nodes) {
        if (node.Kind == NodeKind.Cluster) {
          if (!node.HasRankRange)
            continue;

          for (var r = node.MinRank; r <= node.MaxRank; ++r)
            AddToTree(_layerTrees[r], node);
        } else if (node.HasRank)
          AddToTree(_layerTrees[node.Rank], node);
      }

      // Several searches, alternately starting from the sources and sweeping down and from the sinks and
      // sweeping up; the best one wins. Small graphs get more of them and sifting, large ones stay in budget.
      var size = _g.Nodes.Count + _g.Edges.Count;
      var searches = Math.Clamp(_SearchEffort / Math.Max(size, 1), _MinSearches, _MaxSearches);
      var thorough = size <= _MaxThoroughSize;
      Node[][]? best = null;
      var bestCrossings = long.MaxValue;
      var random = new Random(_OrderSeed);
      for (var search = 0; search < searches && bestCrossings > 0; ++search) {
        var fromSources = search % 2 == 0;
        this.InitOrder(fromSources);
        var (order, crossings) = this.Search(fromSources, thorough, random);
        if (crossings < bestCrossings) {
          best = order;
          bestCrossings = crossings;
        }
      }

      foreach (var layer in best!)
        for (var i = 0; i < layer.Length; ++i)
          layer[i].Order = i;

      static void AddToTree(LayerTree tree, Node node) {
        if (node.Parent is { } parent) {
          if (!tree.Children.TryGetValue(parent, out var list))
            tree.Children[parent] = list = [];

          list.Add(node);
        } else
          tree.Root.Add(node);
      }
    }

    /// <summary>
    /// Alternating median sweeps, each followed by adjacent exchanges and, when <paramref name="thorough"/>
    /// is set, exchanges that also try swaps of no gain and sifting; a pass that makes things worse is
    /// undone, one that ties is kept on a coin toss (as MSAGL's ordering does, to leave plateaus), and the
    /// search ends after <see cref="_MaxSweeps"/> passes or <see cref="_PatienceSweeps"/> passes in a row
    /// without gain.
    /// </summary>
    private (Node[][] Order, long Crossings) Search(bool downFirst, bool thorough, Random random) {
      // The first pass always counts: the starting order neither keeps groups together nor, in incremental
      // mode, the remembered order; the sweeps establish both.
      Node[][]? best = null;
      var bestCrossings = long.MaxValue;
      for (int i = 0, noGain = 0; i < _MaxSweeps && noGain < _PatienceSweeps && bestCrossings > 0; ++i) {
        var down = (i % 2 == 0) == downFirst;
        this.Sweep(down, i % 4 >= 2);
        this.Transpose(thorough, random);
        if (thorough)
          for (var pass = 0; pass < _SiftPasses && this.Sift(); ++pass) { }

        var crossings = this.CrossCount();
        if (crossings > bestCrossings) {
          Apply(best!);
          ++noGain;
        } else if (crossings < bestCrossings || random.Next(2) == 0) {
          noGain = crossings < bestCrossings ? 0 : noGain + 1;
          best = this.Snapshot();
          bestCrossings = crossings;
        } else
          ++noGain;
      }

      return (best!, bestCrossings);
    }

    private static void Apply(Node[][] layers) {
      foreach (var layer in layers)
        for (var i = 0; i < layer.Length; ++i)
          layer[i].Order = i;
    }

    private Node[][] Snapshot() {
      var layers = _g.BuildLayerMatrix();
      var result = new Node[layers.Length][];
      for (var i = 0; i < layers.Length; ++i)
        result[i] = [.. layers[i]];

      return result;
    }

    /// <summary>A depth-first order from the nodes of the lowest ranks (order/init-order), or, for the
    /// second search, from the highest ranks along predecessors.</summary>
    private void InitOrder(bool fromSources) {
      var simple = new List<Node>();
      foreach (var node in _g.Nodes)
        if (node.Kind != NodeKind.Cluster && node.HasRank)
          simple.Add(node);

      // Stable by rank, like _.sortBy.
      var sorted = simple.Select((node, i) => (node, i)).OrderBy(t => fromSources ? t.node.Rank : -t.node.Rank).ThenBy(t => t.i).Select(t => t.node).ToList();
      var counts = new int[_g.MaxRank() + 1];
      var visited = new HashSet<Node>();
      var stack = new Stack<Node>();
      foreach (var start in sorted) {
        if (visited.Contains(start))
          continue;

        stack.Push(start);
        while (stack.Count > 0) {
          var v = stack.Pop();
          if (!visited.Add(v))
            continue;

          v.Order = counts[v.Rank]++;
          var successors = fromSources ? WorkGraph.Successors(v) : WorkGraph.Predecessors(v);
          for (var i = successors.Count - 1; i >= 0; --i)
            if (!visited.Contains(successors[i]))
              stack.Push(successors[i]);
        }
      }
    }

    private void Sweep(bool down, bool biasRight) {
      var constraints = new Constraints();
      this.AddIncrementalConstraints(constraints);
      var maxRank = _layerTrees.Length - 1;
      if (down) {
        for (var r = 1; r <= maxRank; ++r)
          this.SweepLayer(r, true, constraints, biasRight);
      } else {
        for (var r = maxRank - 1; r >= 0; --r)
          this.SweepLayer(r, false, constraints, biasRight);
      }
    }

    private void SweepLayer(int rank, bool down, Constraints constraints, bool biasRight) {
      var sorted = this.SortSubgraph(rank, null, down, constraints, biasRight);
      for (var i = 0; i < sorted.Vs.Count; ++i)
        sorted.Vs[i].Order = i;

      AddSubgraphConstraints(constraints, sorted.Vs);
    }

    /// <summary>In incremental mode the known nodes of a cluster keep their remembered order.</summary>
    private void AddIncrementalConstraints(Constraints constraints) {
      if (!_incremental)
        return;

      foreach (var tree in _layerTrees) {
        Constrain(tree.Root);
        foreach (var children in tree.Children.Values)
          Constrain(children);
      }

      void Constrain(List<Node> siblings) {
        List<Node>? known = null;
        foreach (var node in siblings)
          if (node.Kind == NodeKind.Real && node.PreviousOrder >= 0)
            (known ??= []).Add(node);

        if (known is null || known.Count < 2)
          return;

        known.Sort(static (a, b) => a.PreviousLayer != b.PreviousLayer ? a.PreviousLayer.CompareTo(b.PreviousLayer) : a.PreviousOrder.CompareTo(b.PreviousOrder));
        for (var i = 1; i < known.Count; ++i)
          if (known[i - 1].PreviousLayer == known[i].PreviousLayer)
            constraints.Add(known[i - 1], known[i]);
      }
    }

    [ThreadStatic] private static List<double>? _medianBuffer;

    /// <summary>
    /// Where a node wants to sit: the weighted median (Gansner et al.) of its neighbours' positions — its
    /// predecessors when sweeping down, its successors when sweeping up — with each position refined by
    /// the port the edge uses. Dagre takes the barycenter here; the median follows the majority of a
    /// node's edges instead of being dragged by a far-off one, which crosses markedly less.
    /// </summary>
    private static void Barycenter(Node v, bool down, OrderEntry entry) {
      var positions = _medianBuffer ??= [];
      positions.Clear();
      var weight = 0.0;
      if (down) {
        foreach (var edge in v.In) {
          for (var k = 0; k < edge.Weight; ++k)
            positions.Add(edge.V.Order + edge.TailFraction);

          weight += edge.Weight;
        }
      } else {
        foreach (var edge in v.Out) {
          for (var k = 0; k < edge.Weight; ++k)
            positions.Add(edge.W.Order + edge.HeadFraction);

          weight += edge.Weight;
        }
      }

      if (positions.Count == 0)
        return;

      positions.Sort();
      entry.Barycenter = WeightedMedian(positions);
      entry.Weight = weight;
      entry.HasBarycenter = true;
    }

    private static double WeightedMedian(List<double> p) {
      var count = p.Count;
      var middle = count / 2;
      if (count % 2 == 1)
        return p[middle];

      if (count == 2)
        return (p[0] + p[1]) / 2;

      // Lean towards the side whose neighbours lie closer together.
      var left = p[middle - 1] - p[0];
      var right = p[count - 1] - p[middle];
      return left + right == 0 ? (p[middle - 1] + p[middle]) / 2 : ((p[middle - 1] * right) + (p[middle] * left)) / (left + right);
    }

    /// <summary>The first neighbour of a border node in the sweep direction, or <see langword="null"/>.</summary>
    private static Node? SweepNeighbour(Node v, bool down)
      => down ? (v.In.Count > 0 ? v.In[0].V : null) : (v.Out.Count > 0 ? v.Out[0].W : null);

    private SortResult SortSubgraph(int rank, Node? v, bool down, Constraints constraints, bool biasRight) {
      var tree = _layerTrees[rank];
      var bl = v?.BorderLeft?[rank];
      var br = v?.BorderRight?[rank];
      var subgraphs = new Dictionary<Node, SortResult>();
      var entries = new List<OrderEntry>();
      foreach (var w in tree.ChildrenOf(v)) {
        if (w == bl || w == br)
          continue;

        var entry = new OrderEntry(w, entries.Count);
        if (w.Kind != NodeKind.Cluster)
          Barycenter(w, down, entry);

        entries.Add(entry);
      }

      foreach (var entry in entries) {
        if (entry.V.Kind != NodeKind.Cluster)
          continue;

        var sub = this.SortSubgraph(rank, entry.V, down, constraints, biasRight);
        subgraphs[entry.V] = sub;
        if (sub.HasBarycenter)
          MergeBarycenter(entry, sub);
      }

      var resolved = ResolveConflicts(entries, constraints);
      foreach (var entry in resolved) {
        var expanded = new List<Node>(entry.Vs.Count);
        foreach (var w in entry.Vs)
          if (subgraphs.TryGetValue(w, out var sub))
            expanded.AddRange(sub.Vs);
          else
            expanded.Add(w);

        entry.Vs = expanded;
      }

      var result = SortEntries(resolved, biasRight);
      if (bl is not null && br is not null) {
        var vs = new List<Node>(result.Vs.Count + 2) { bl };
        vs.AddRange(result.Vs);
        vs.Add(br);
        result.Vs = vs;
        if (SweepNeighbour(bl, down) is { } blNeighbour && SweepNeighbour(br, down) is { } brNeighbour) {
          if (!result.HasBarycenter) {
            result.Barycenter = 0;
            result.Weight = 0;
          }

          result.Barycenter = ((result.Barycenter * result.Weight) + blNeighbour.Order + brNeighbour.Order) / (result.Weight + 2);
          result.Weight += 2;
          result.HasBarycenter = true;
        }
      }

      return result;
    }

    private static void MergeBarycenter(OrderEntry target, SortResult other) {
      if (target.HasBarycenter) {
        target.Barycenter = ((target.Barycenter * target.Weight) + (other.Barycenter * other.Weight)) / (target.Weight + other.Weight);
        target.Weight += other.Weight;
      } else {
        target.Barycenter = other.Barycenter;
        target.Weight = other.Weight;
        target.HasBarycenter = true;
      }
    }

    /// <summary>Merges entries whose barycenters would break a sibling constraint (order/resolve-conflicts).</summary>
    private static List<OrderEntry> ResolveConflicts(List<OrderEntry> entries, Constraints constraints) {
      var mapped = new Dictionary<Node, OrderEntry>(entries.Count);
      foreach (var entry in entries)
        mapped[entry.V] = entry;

      foreach (var entry in entries)
        if (constraints.Successors(entry.V) is { } successors)
          foreach (var w in successors)
            if (mapped.TryGetValue(w, out var target)) {
              ++target.Indegree;
              entry.Out.Add(target);
            }

      var sources = new List<OrderEntry>();
      foreach (var entry in entries)
        if (entry.Indegree == 0)
          sources.Add(entry);

      var result = new List<OrderEntry>();
      while (sources.Count > 0) {
        var entry = sources[^1];
        sources.RemoveAt(sources.Count - 1);
        result.Add(entry);
        for (var i = entry.In.Count - 1; i >= 0; --i) {
          var u = entry.In[i];
          if (u.Merged)
            continue;

          if (!u.HasBarycenter || !entry.HasBarycenter || u.Barycenter >= entry.Barycenter)
            MergeEntries(entry, u);
        }

        foreach (var w in entry.Out) {
          w.In.Add(entry);
          if (--w.Indegree == 0)
            sources.Add(w);
        }
      }

      result.RemoveAll(static e => e.Merged);
      return result;
    }

    private static void MergeEntries(OrderEntry target, OrderEntry source) {
      var sum = 0.0;
      var weight = 0.0;
      if (target.HasBarycenter && target.Weight != 0) {
        sum += target.Barycenter * target.Weight;
        weight += target.Weight;
      }

      if (source.HasBarycenter && source.Weight != 0) {
        sum += source.Barycenter * source.Weight;
        weight += source.Weight;
      }

      var vs = new List<Node>(source.Vs.Count + target.Vs.Count);
      vs.AddRange(source.Vs);
      vs.AddRange(target.Vs);
      target.Vs = vs;
      if (weight > 0) {
        target.Barycenter = sum / weight;
        target.Weight = weight;
        target.HasBarycenter = true;
      }

      target.Index = Math.Min(source.Index, target.Index);
      source.Merged = true;
    }

    /// <summary>Sorts by barycenter and puts the entries without one back where they were (order/sort).</summary>
    private static SortResult SortEntries(List<OrderEntry> entries, bool biasRight) {
      var sortable = new List<OrderEntry>();
      var unsortable = new List<OrderEntry>();
      foreach (var entry in entries)
        (entry.HasBarycenter ? sortable : unsortable).Add(entry);

      unsortable.Sort(static (a, b) => b.Index.CompareTo(a.Index));
      sortable.Sort((a, b) => {
        var c = a.Barycenter.CompareTo(b.Barycenter);
        if (c != 0)
          return c;

        return biasRight ? b.Index.CompareTo(a.Index) : a.Index.CompareTo(b.Index);
      });

      var vs = new List<Node>();
      var sum = 0.0;
      var weight = 0.0;
      var index = Consume(vs, unsortable, 0);
      foreach (var entry in sortable) {
        index += entry.Vs.Count;
        vs.AddRange(entry.Vs);
        sum += entry.Barycenter * entry.Weight;
        weight += entry.Weight;
        index = Consume(vs, unsortable, index);
      }

      var result = new SortResult { Vs = vs };
      if (weight > 0) {
        result.Barycenter = sum / weight;
        result.Weight = weight;
        result.HasBarycenter = true;
      }

      return result;

      static int Consume(List<Node> vs, List<OrderEntry> unsortable, int index) {
        while (unsortable.Count > 0 && unsortable[^1].Index <= index) {
          vs.AddRange(unsortable[^1].Vs);
          unsortable.RemoveAt(unsortable.Count - 1);
          ++index;
        }

        return index;
      }
    }

    /// <summary>Records the order clusters ended up in so later layers keep it (order/add-subgraph-constraints).</summary>
    private static void AddSubgraphConstraints(Constraints constraints, List<Node> vs) {
      var previous = new Dictionary<Node, Node>();
      Node? rootPrevious = null;
      foreach (var v in vs) {
        var child = LayerParent(v);
        while (child is not null) {
          var parent = LayerParent(child);
          Node? previousChild;
          if (parent is not null) {
            previousChild = previous.GetValueOrDefault(parent);
            previous[parent] = child;
          } else {
            previousChild = rootPrevious;
            rootPrevious = child;
          }

          if (previousChild is not null && previousChild != child) {
            constraints.Add(previousChild, child);
            break;
          }

          child = parent;
        }
      }

      static Node? LayerParent(Node v) => v == _layerRoot ? null : v.Parent ?? _layerRoot;
    }

    // ---- crossings ----

    /// <summary>The weighted number of crossings between all adjacent layers.</summary>
    private long CrossCount() {
      var layers = _g.BuildLayerMatrix();
      long total = 0;
      for (var i = 1; i < layers.Length; ++i)
        total += TwoLayerCrossCount(layers[i - 1], layers[i]);

      return total;
    }

    /// <summary>
    /// The crossings between two layers. Dagre's accumulator tree counts edges by the order of their ends;
    /// here an end is also told apart by its port, so two edges leaving one node from swapped ports count
    /// as a crossing too. Without ports the result is Dagre's.
    /// </summary>
    private static long TwoLayerCrossCount(List<Node> north, List<Node> south) {
      var edges = new List<(int North, double Tail, int South, double Head, int Weight)>();
      foreach (var v in north)
        foreach (var edge in v.Out)
          edges.Add((v.Order, edge.TailFraction, edge.W.Order, edge.HeadFraction, edge.Weight));

      if (edges.Count < 2)
        return 0;

      // Dense ranks of the south ends.
      var keys = new List<(int South, double Head)>(edges.Count);
      foreach (var e in edges)
        keys.Add((e.South, e.Head));

      keys.Sort();
      var rankOf = new Dictionary<(int, double), int>();
      foreach (var key in keys)
        rankOf.TryAdd(key, rankOf.Count);

      edges.Sort(static (a, b) => {
        var c = a.North.CompareTo(b.North);
        if (c != 0)
          return c;

        c = a.Tail.CompareTo(b.Tail);
        return c != 0 ? c : a.South != b.South ? a.South.CompareTo(b.South) : a.Head.CompareTo(b.Head);
      });

      // A Fenwick tree of the weights inserted so far; each edge crosses the heavier-ranked ones before it.
      var size = rankOf.Count;
      var tree = new long[size + 1];
      long inserted = 0;
      long crossings = 0;
      foreach (var e in edges) {
        var rank = rankOf[(e.South, e.Head)] + 1;
        long atOrBelow = 0;
        for (var i = rank; i > 0; i -= i & -i)
          atOrBelow += tree[i];

        crossings += e.Weight * (inserted - atOrBelow);
        for (var i = rank; i <= size; i += i & -i)
          tree[i] += e.Weight;

        inserted += e.Weight;
      }

      return crossings;
    }

    // ---- transposition: swap neighbours while that removes crossings ----

    /// <summary>
    /// Adjacent exchanges after a sweep (Gansner's transpose, in the form MSAGL uses): within each layer,
    /// swap neighbours while a swap removes crossings with both adjacent layers; when none does, swap
    /// equal neighbours on a coin toss once and look again, to get off a plateau. Large graphs only get
    /// two passes of the plain transpose, which swaps the neighbours whose swap removes crossings.
    /// </summary>
    private void Transpose(bool thorough, Random random) {
      var layers = _g.BuildLayerMatrix();
      if (!thorough) {
        // dot's transpose: swap neighbours that remove crossings, for a bounded number of rounds.
        for (var round = 0; round < _PlainExchangeRounds; ++round) {
          var gained = false;
          foreach (var layer in layers)
            for (var i = 0; i + 1 < layer.Count; ++i)
              if (this.Gain(layer[i], layer[i + 1]) > 0) {
                Swap(layer, i);
                gained = true;
              }

          if (!gained)
            break;
        }

        return;
      }

      var progress = true;
      for (var round = 0; progress && round < _MaxExchangeRounds; ++round) {
        progress = false;
        for (var r = 0; r < layers.Length; ++r)
          progress |= this.ExchangeLayer(layers[r], random);

        for (var r = layers.Length - 2; r >= 0; --r)
          progress |= this.ExchangeLayer(layers[r], random);
      }
    }

    private bool ExchangeLayer(List<Node> layer, Random random) {
      if (this.ExchangeWhileGaining(layer, random))
        return true;

      for (var i = 0; i + 1 < layer.Count; ++i)
        this.SwapIfNoWorse(layer, i, random);

      return this.ExchangeWhileGaining(layer, random);
    }

    private bool ExchangeWhileGaining(List<Node> layer, Random random) {
      var gained = false;
      for (var found = true; found;) {
        found = false;
        for (var i = 0; i + 1 < layer.Count; ++i) {
          if (this.Gain(layer[i], layer[i + 1]) <= 0)
            continue;

          Swap(layer, i);
          for (var j = i - 1; j >= 0; --j)
            this.SwapIfNoWorse(layer, j, random);

          for (var j = i + 1; j + 1 < layer.Count; ++j)
            this.SwapIfNoWorse(layer, j, random);

          found = gained = true;
          break;
        }
      }

      return gained;
    }

    private void SwapIfNoWorse(List<Node> layer, int i, Random random) {
      var gain = this.Gain(layer[i], layer[i + 1]);
      if (gain > 0 || (gain == 0 && random.Next(2) == 0))
        Swap(layer, i);
    }

    /// <summary>How many crossings swapping the neighbours <paramref name="left"/> and <paramref name="right"/>
    /// removes; never positive for a pair that may not swap.</summary>
    private long Gain(Node left, Node right) => this.CanSwap(left, right) ? Crossings(left, right) - Crossings(right, left) : long.MinValue;

    /// <summary>
    /// Sifting (Matuszewski, Schönfeld, Molitor): each node in turn tries every place it can reach in its
    /// layer and takes the one with the fewest crossings. Returns whether anything moved.
    /// </summary>
    private bool Sift() {
      var moved = false;
      foreach (var layer in _g.BuildLayerMatrix()) {
        var nodes = layer.ToArray();
        Array.Sort(nodes, static (a, b) => (b.In.Count + b.Out.Count).CompareTo(a.In.Count + a.Out.Count));
        foreach (var v in nodes) {
          var start = v.Order;

          // Walk left as far as allowed, then right, adding up what each step changes.
          var left = start;
          long delta = 0, bestDelta = 0;
          var bestPosition = start;
          while (left > 0 && this.CanSwap(layer[left - 1], v)) {
            delta += Crossings(v, layer[left - 1]) - Crossings(layer[left - 1], v);
            --left;
            if (delta < bestDelta) {
              bestDelta = delta;
              bestPosition = left;
            }
          }

          delta = 0;
          var right = start;
          while (right + 1 < layer.Count && this.CanSwap(v, layer[right + 1])) {
            delta += Crossings(layer[right + 1], v) - Crossings(v, layer[right + 1]);
            ++right;
            if (delta < bestDelta) {
              bestDelta = delta;
              bestPosition = right;
            }
          }

          if (bestPosition == start)
            continue;

          layer.RemoveAt(start);
          layer.Insert(bestPosition, v);
          for (int i = Math.Min(start, bestPosition), last = Math.Max(start, bestPosition); i <= last; ++i)
            layer[i].Order = i;

          moved = true;
        }
      }

      return moved;
    }

    private static void Swap(List<Node> layer, int i) {
      (layer[i], layer[i + 1]) = (layer[i + 1], layer[i]);
      layer[i].Order = i;
      layer[i + 1].Order = i + 1;
    }

    private bool CanSwap(Node v, Node w) {
      if (v.Kind == NodeKind.Border || w.Kind == NodeKind.Border || v.Parent != w.Parent)
        return false;

      // Known nodes keep their remembered order.
      return !(_incremental && v.PreviousOrder >= 0 && w.PreviousOrder >= 0 && v.PreviousLayer == w.PreviousLayer);
    }

    /// <summary>The crossings between the edges of <paramref name="left"/> and <paramref name="right"/> if
    /// <paramref name="left"/> stands left of <paramref name="right"/>, against both adjacent layers.</summary>
    private static long Crossings(Node left, Node right) {
      long count = 0;
      foreach (var a in left.In)
        foreach (var b in right.In)
          if (a.V.Order + a.TailFraction > b.V.Order + b.TailFraction)
            count += (long)a.Weight * b.Weight;

      foreach (var a in left.Out)
        foreach (var b in right.Out)
          if (a.W.Order + a.HeadFraction > b.W.Order + b.HeadFraction)
            count += (long)a.Weight * b.Weight;

      return count;
    }
  }
}
