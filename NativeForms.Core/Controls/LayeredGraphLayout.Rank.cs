namespace Hawkynt.NativeForms;

public sealed partial class LayeredGraphLayout {
  private sealed partial class Run {
    // ---- acyclic: greedy feedback arc set (Eades, Lin, Smyth), as in Dagre's greedy-fas ----

    /// <summary>Reverses a feedback arc set so the graph becomes acyclic.</summary>
    private void Acyclic() {
      var nodes = new List<Node>();
      foreach (var node in _g.Nodes)
        if (node.Kind != NodeKind.Cluster)
          nodes.Add(node);

      if (nodes.Count <= 1)
        return;

      var index = new int[_g.IdCount];
      for (var i = 0; i < nodes.Count; ++i)
        index[nodes[i].Id] = i;

      // Multi-edges are summed into one weighted pair.
      var n = nodes.Count;
      var outs = new List<(int To, int Weight)>[n];
      var ins = new List<(int From, int Weight)>[n];
      for (var i = 0; i < n; ++i) {
        outs[i] = [];
        ins[i] = [];
      }

      var pair = new Dictionary<long, int>();
      var inWeight = new int[n];
      var outWeight = new int[n];
      int maxIn = 0, maxOut = 0;
      foreach (var edge in _g.Edges) {
        var v = index[edge.V.Id];
        var w = index[edge.W.Id];
        var key = ((long)v << 32) | (uint)w;
        if (pair.TryGetValue(key, out var slot)) {
          outs[v][slot] = (w, outs[v][slot].Weight + edge.Weight);
          var inSlot = ins[w].FindIndex(t => t.From == v);
          ins[w][inSlot] = (v, ins[w][inSlot].Weight + edge.Weight);
        } else {
          pair[key] = outs[v].Count;
          outs[v].Add((w, edge.Weight));
          ins[w].Add((v, edge.Weight));
        }

        maxOut = Math.Max(maxOut, outWeight[v] += edge.Weight);
        maxIn = Math.Max(maxIn, inWeight[w] += edge.Weight);
      }

      var buckets = new LinkedList<int>[maxOut + maxIn + 3];
      for (var i = 0; i < buckets.Length; ++i)
        buckets[i] = new();

      var zero = maxIn + 1;
      var entries = new LinkedListNode<int>?[n];
      var removed = new bool[n];
      void Assign(int v) {
        var bucket = outWeight[v] == 0 ? 0 : inWeight[v] == 0 ? buckets.Length - 1 : outWeight[v] - inWeight[v] + zero;
        if (entries[v] is { List: { } list } entry)
          list.Remove(entry);

        entries[v] = buckets[bucket].AddFirst(v);
      }

      for (var v = 0; v < n; ++v)
        Assign(v);

      var reversed = new List<(int From, int To)>();
      void Remove(int v, bool collect) {
        removed[v] = true;
        entries[v] = null;
        foreach (var (u, weight) in ins[v]) {
          if (removed[u])
            continue;

          if (collect)
            reversed.Add((u, v));

          outWeight[u] -= weight;
          Assign(u);
        }

        foreach (var (w, weight) in outs[v]) {
          if (removed[w])
            continue;

          inWeight[w] -= weight;
          Assign(w);
        }
      }

      int? Dequeue(LinkedList<int> bucket) {
        if (bucket.Last is not { } last)
          return null;

        bucket.RemoveLast();
        entries[last.Value] = null;
        return last.Value;
      }

      var remaining = n;
      var sinks = buckets[0];
      var sources = buckets[^1];
      while (remaining > 0) {
        while (Dequeue(sinks) is { } sink) {
          Remove(sink, false);
          --remaining;
        }

        while (Dequeue(sources) is { } source) {
          Remove(source, false);
          --remaining;
        }

        if (remaining == 0)
          break;

        for (var i = buckets.Length - 2; i > 0; --i)
          if (Dequeue(buckets[i]) is { } pick) {
            Remove(pick, true);
            --remaining;
            break;
          }
      }

      if (reversed.Count == 0)
        return;

      var flip = new HashSet<long>();
      foreach (var (from, to) in reversed)
        flip.Add(((long)from << 32) | (uint)to);

      foreach (var edge in _g.Edges.ToArray())
        if (flip.Contains(((long)index[edge.V.Id] << 32) | (uint)index[edge.W.Id]))
          WorkGraph.Reverse(edge);
    }

    // ---- nesting graph: clusters become top/bottom borders tied to their members ----

    private void RunNestingGraph() {
      var root = _g.AddNode(NodeKind.NestingRoot);
      _g.NestingRoot = root;
      var depths = new Dictionary<Node, int>();
      void Depths(Node v, int depth) {
        foreach (var child in v.Children)
          Depths(child, depth + 1);

        depths[v] = depth;
      }

      foreach (var top in _g.TopLevel.ToArray())
        Depths(top, 1);

      var maxDepth = 1;
      foreach (var depth in depths.Values)
        maxDepth = Math.Max(maxDepth, depth);

      var height = maxDepth - 1;
      var nodeSep = (2 * height) + 1;
      foreach (var edge in _g.Edges)
        edge.MinLength *= nodeSep;

      var weight = 1;
      foreach (var edge in _g.Edges)
        weight += edge.Weight;

      var (topSize, bottomSize) = this.BorderRankSizes();
      void Dfs(Node v) {
        if (v.Children.Count == 0) {
          if (v != root)
            this.AddNestingEdge(root, v, 0, nodeSep);

          return;
        }

        var top = _g.AddNode(NodeKind.Border);
        top.Height = topSize;
        var bottom = _g.AddNode(NodeKind.Border);
        bottom.Height = bottomSize;
        _g.SetParent(top, v);
        _g.SetParent(bottom, v);
        v.BorderTop = top;
        v.BorderBottom = bottom;
        foreach (var child in v.Children.ToArray()) {
          if (child == top || child == bottom)
            continue;

          Dfs(child);
          var childTop = child.BorderTop ?? child;
          var childBottom = child.BorderBottom ?? child;
          var thisWeight = child.BorderTop is not null ? weight : 2 * weight;
          var minLength = childTop != childBottom ? 1 : height - depths[v] + 1;
          this.AddNestingEdge(top, childTop, thisWeight, minLength);
          this.AddNestingEdge(childBottom, bottom, thisWeight, minLength);
        }

        if (v.Parent is null)
          this.AddNestingEdge(root, top, 0, height + depths[v]);
      }

      foreach (var top in _g.TopLevel.ToArray())
        Dfs(top);

      _g.NodeRankFactor = nodeSep;
    }

    private void AddNestingEdge(Node v, Node w, int weight, int minLength) {
      var edge = _g.AddEdge(v, w, weight, minLength);
      edge.Nesting = true;
    }

    /// <summary>How far along the ranks a cluster's top and bottom borders reach, so its frame and title
    /// fit between the ranks even when <see cref="RankSeparation"/> is small.</summary>
    private (double Top, double Bottom) BorderRankSizes() {
      var twoGaps = 2 * Math.Max(0, owner.RankSeparation);
      var pad = Math.Max(0, owner.ClusterPadding);
      var titled = Math.Max(0, pad + Math.Max(0, owner.ClusterHeader) - twoGaps);
      var plain = Math.Max(0, pad - twoGaps);
      return owner.Direction switch {
        LayeredGraphDirection.TopDown => (titled, plain),
        LayeredGraphDirection.BottomUp => (plain, titled),
        _ => (plain, plain),
      };
    }

    private void CleanupNestingGraph() {
      if (_g.NestingRoot is { } root)
        _g.RemoveNode(root);

      _g.NestingRoot = null;
      foreach (var edge in _g.Edges)
        if (edge.Nesting)
          _g.RemoveEdge(edge);

      _g.CompactEdges();
    }

    // ---- network simplex (Gansner et al.), as in Dagre's rank/network-simplex ----

    private void NetworkSimplexRank() {
      var nodes = new List<Node>();
      foreach (var node in _g.Nodes)
        if (node.Kind != NodeKind.Cluster)
          nodes.Add(node);

      var n = nodes.Count;
      var index = new int[_g.IdCount];
      for (var i = 0; i < n; ++i)
        index[nodes[i].Id] = i;

      // Simplify: one edge per ordered pair, weights summed, the longest minimum length kept.
      var ev = new List<int>();
      var ew = new List<int>();
      var weight = new List<int>();
      var minLength = new List<int>();
      var pair = new Dictionary<long, int>();
      foreach (var edge in _g.Edges) {
        var v = index[edge.V.Id];
        var w = index[edge.W.Id];
        var key = ((long)v << 32) | (uint)w;
        if (pair.TryGetValue(key, out var slot)) {
          weight[slot] += edge.Weight;
          minLength[slot] = Math.Max(minLength[slot], edge.MinLength);
        } else {
          pair[key] = ev.Count;
          ev.Add(v);
          ew.Add(w);
          weight.Add(edge.Weight);
          minLength.Add(edge.MinLength);
        }
      }

      var simplex = new NetworkSimplex(n, [.. ev], [.. ew], [.. weight], [.. minLength]);
      var ranks = simplex.Solve();
      for (var i = 0; i < n; ++i) {
        nodes[i].Rank = ranks[i];
        nodes[i].HasRank = true;
      }
    }

    // ---- incremental ranking ----

    /// <summary>
    /// Ranks with the remembered layers of known nodes fixed and new nodes fitted in by longest path.
    /// Returns <see langword="false"/> when the edges no longer agree with the remembered layers.
    /// </summary>
    private bool RankIncrementally() {
      // Edges between known nodes follow the remembered layers.
      foreach (var edge in _g.Edges.ToArray()) {
        if (edge.V.PreviousLayer < 0 || edge.W.PreviousLayer < 0)
          continue;

        if (edge.V.PreviousLayer == edge.W.PreviousLayer)
          return false;

        if (edge.V.PreviousLayer > edge.W.PreviousLayer)
          WorkGraph.Reverse(edge);
      }

      this.Acyclic();
      foreach (var edge in _g.Edges)
        if (edge.V.PreviousLayer >= 0 && edge.W.PreviousLayer >= 0 && edge.V.PreviousLayer >= edge.W.PreviousLayer)
          return false;

      // Topological order of the real nodes.
      var n = _real.Length;
      var indexOf = new Dictionary<Node, int>(n);
      for (var i = 0; i < n; ++i)
        indexOf[_real[i]] = i;

      var indegree = new int[n];
      foreach (var edge in _g.Edges)
        ++indegree[indexOf[edge.W]];

      var topo = new List<int>(n);
      var queue = new Queue<int>();
      for (var i = 0; i < n; ++i)
        if (indegree[i] == 0)
          queue.Enqueue(i);

      while (queue.Count > 0) {
        var v = queue.Dequeue();
        topo.Add(v);
        foreach (var edge in _real[v].Out)
          if (--indegree[indexOf[edge.W]] == 0)
            queue.Enqueue(indexOf[edge.W]);
      }

      if (topo.Count != n)
        return false;

      const int unset = int.MinValue;
      var layer = new int[n];
      foreach (var v in topo) {
        var node = _real[v];
        var l = node.PreviousLayer >= 0 ? node.PreviousLayer : unset;
        foreach (var edge in node.In) {
          var p = layer[indexOf[edge.V]];
          if (p != unset)
            l = Math.Max(l, p + 1);
        }

        layer[v] = l;
      }

      for (var t = topo.Count - 1; t >= 0; --t) {
        var v = topo[t];
        if (layer[v] != unset)
          continue;

        var l = int.MaxValue;
        foreach (var edge in _real[v].Out)
          l = Math.Min(l, layer[indexOf[edge.W]] - 1);

        layer[v] = l == int.MaxValue ? 0 : l;
      }

      foreach (var v in topo)
        foreach (var edge in _real[v].In)
          layer[v] = Math.Max(layer[v], layer[indexOf[edge.V]] + 1);

      // Clusters get their borders; ranks are spread by the nesting factor so the borders fit between layers.
      this.RunNestingGraph();
      var factor = _g.NodeRankFactor;
      var half = (factor - 1) / 2;
      for (var i = 0; i < n; ++i) {
        _real[i].Rank = (layer[i] * factor) + half;
        _real[i].HasRank = true;
      }

      void RankCluster(Node cluster, int depth, out int min, out int max) {
        min = int.MaxValue;
        max = int.MinValue;
        foreach (var child in cluster.Children) {
          if (child.Kind == NodeKind.Real) {
            var l = layer[indexOf[child]];
            min = Math.Min(min, l);
            max = Math.Max(max, l);
          } else if (child.Kind == NodeKind.Cluster) {
            RankCluster(child, depth + 1, out var childMin, out var childMax);
            min = Math.Min(min, childMin);
            max = Math.Max(max, childMax);
          }
        }

        cluster.BorderTop!.Rank = (min * factor) + (depth - 1);
        cluster.BorderTop.HasRank = true;
        cluster.BorderBottom!.Rank = (max * factor) + (factor - 1) - (depth - 1);
        cluster.BorderBottom.HasRank = true;
      }

      foreach (var top in _g.TopLevel)
        if (top.Kind == NodeKind.Cluster)
          RankCluster(top, 1, out _, out _);

      return true;
    }

    // ---- rank clean-up ----

    private void RemoveEmptyRanks() {
      var min = int.MaxValue;
      var max = int.MinValue;
      foreach (var node in _g.Nodes)
        if (node.HasRank && node.Kind != NodeKind.NestingRoot) {
          min = Math.Min(min, node.Rank);
          max = Math.Max(max, node.Rank);
        }

      if (min > max)
        return;

      var layers = new List<Node>?[max - min + 1];
      foreach (var node in _g.Nodes)
        if (node.HasRank && node.Kind != NodeKind.NestingRoot)
          (layers[node.Rank - min] ??= []).Add(node);

      var delta = 0;
      var factor = _g.NodeRankFactor;
      for (var i = 0; i < layers.Length; ++i) {
        if (layers[i] is null && i % factor != 0)
          --delta;
        else if (delta != 0 && layers[i] is { } layer)
          foreach (var node in layer)
            node.Rank += delta;
      }
    }

    private void NormalizeRanks() {
      var min = int.MaxValue;
      foreach (var node in _g.Nodes)
        if (node.HasRank)
          min = Math.Min(min, node.Rank);

      if (min == int.MaxValue)
        return;

      foreach (var node in _g.Nodes)
        if (node.HasRank)
          node.Rank -= min;
    }

    private void AssignRankMinMax() {
      foreach (var node in _g.Nodes)
        if (node is { Kind: NodeKind.Cluster, BorderTop: { } top, BorderBottom: { } bottom }) {
          node.MinRank = top.Rank;
          node.MaxRank = bottom.Rank;
          node.HasRankRange = true;
        }
    }

    // ---- normalize: long edges become chains of one-rank dummies ----

    private void Normalize() {
      foreach (var edge in _g.Edges.ToArray()) {
        var vRank = edge.V.Rank;
        var wRank = edge.W.Rank;
        if (wRank == vRank + 1)
          continue;

        _g.RemoveEdge(edge);
        var v = edge.V;
        Edge? previous = null;
        for (var rank = vRank + 1; rank < wRank; ++rank) {
          var dummy = _g.AddNode(NodeKind.EdgeDummy);
          dummy.Rank = rank;
          dummy.HasRank = true;
          dummy.EdgeObject = edge;
          var link = _g.AddEdge(v, dummy, edge.Weight);
          if (previous is null) {
            link.TailFraction = edge.TailFraction;
            _g.DummyChains.Add(dummy);
          }

          previous = link;
          v = dummy;
        }

        var last = _g.AddEdge(v, edge.W, edge.Weight);
        last.HeadFraction = edge.HeadFraction;
        if (previous is null)
          last.TailFraction = edge.TailFraction;
      }

      _g.CompactEdges();
    }

    /// <summary>Reads the dummy chains' coordinates into their input edges, oriented as the input edge.</summary>
    private void CollectPoints() {
      foreach (var head in _g.DummyChains) {
        var edge = head.EdgeObject!;
        var points = new List<(double X, double Y)>();
        var ranks = new List<int>();
        for (var v = head; v.Kind == NodeKind.EdgeDummy; v = v.Out[0].W) {
          points.Add((v.X, v.Y));
          ranks.Add(v.Rank);
        }

        if (edge.Reversed) {
          points.Reverse();
          ranks.Reverse();
        }

        edge.Points = points;
        edge.PointRanks = ranks;
      }
    }

    // ---- parent dummy chains: a long edge's dummies belong to the clusters it passes through ----

    private void ParentDummyChains() {
      if (_g.DummyChains.Count == 0)
        return;

      var low = new int[_g.IdCount];
      var lim = new int[_g.IdCount];
      var next = 0;
      void Postorder(Node v) {
        var l = next;
        foreach (var child in v.Children)
          Postorder(child);

        low[v.Id] = l;
        lim[v.Id] = next++;
      }

      foreach (var top in _g.TopLevel)
        Postorder(top);

      foreach (var head in _g.DummyChains) {
        var edge = head.EdgeObject!;
        var (path, lca) = FindPath(edge.V, edge.W);
        var pathIndex = 0;
        var ascending = true;
        var v = head;
        while (v != edge.W) {
          Node? pathV = path[pathIndex];
          if (ascending) {
            while ((pathV = path[pathIndex]) != lca && pathV!.MaxRank < v.Rank)
              ++pathIndex;

            if (pathV == lca)
              ascending = false;
          }

          if (!ascending) {
            while (pathIndex < path.Count - 1 && path[pathIndex + 1]!.MinRank <= v.Rank)
              ++pathIndex;

            pathV = path[pathIndex];
          }

          _g.SetParent(v, pathV);
          v = v.Out[0].W;
        }
      }

      (List<Node?> Path, Node? Lca) FindPath(Node v, Node w) {
        var vPath = new List<Node?>();
        var wPath = new List<Node?>();
        var lowest = Math.Min(low[v.Id], low[w.Id]);
        var limit = Math.Max(lim[v.Id], lim[w.Id]);
        Node? parent = v;
        do {
          parent = parent!.Parent;
          vPath.Add(parent);
        } while (parent is not null && (low[parent.Id] > lowest || limit > lim[parent.Id]));

        var lca = parent;
        parent = w;
        while ((parent = parent!.Parent) != lca)
          wPath.Add(parent);

        wPath.Reverse();
        vPath.AddRange(wPath);
        return (vPath, lca);
      }
    }

    // ---- border segments: one left and one right border node per rank a cluster spans ----

    private void AddBorderSegments() {
      void Dfs(Node v) {
        foreach (var child in v.Children.ToArray())
          Dfs(child);

        if (!v.HasRankRange)
          return;

        v.BorderLeft = new Node?[v.MaxRank + 1];
        v.BorderRight = new Node?[v.MaxRank + 1];
        for (var rank = v.MinRank; rank <= v.MaxRank; ++rank) {
          this.AddBorderNode(v, v.BorderLeft, BorderSide.Left, rank);
          this.AddBorderNode(v, v.BorderRight, BorderSide.Right, rank);
        }
      }

      foreach (var top in _g.TopLevel.ToArray())
        Dfs(top);
    }

    private void AddBorderNode(Node cluster, Node?[] borders, BorderSide side, int rank) {
      var node = _g.AddNode(NodeKind.Border);
      node.Rank = rank;
      node.HasRank = true;
      node.BorderType = side;
      borders[rank] = node;
      _g.SetParent(node, cluster);
      if (rank > 0 && borders[rank - 1] is { } previous)
        _g.AddEdge(previous, node);
    }
  }
}
