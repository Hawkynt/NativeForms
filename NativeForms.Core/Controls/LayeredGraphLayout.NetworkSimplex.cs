namespace Hawkynt.NativeForms;

public sealed partial class LayeredGraphLayout {
  /// <summary>
  /// Network simplex ranking (Gansner, Koutsofios, North, Vo: "A Technique for Drawing Directed Graphs"),
  /// converted from Dagre's rank/network-simplex and rank/feasible-tree onto index arrays. The graph must
  /// be a connected DAG with at most one edge per ordered pair.
  /// </summary>
  /// <remarks>
  /// Dagre recomputes every cut value and postorder number after each pivot and leaves on the first
  /// negative tree edge; on large graphs that is quadratic and can cycle through degenerate pivots. Here,
  /// as the paper suggests, a pivot only touches what it changes: the ranks of the subtree that moves,
  /// the postorder numbers below the cycle's top, and the cut values along the cycle. The leaving edge is
  /// the most negative of a window searched round-robin, and a long run of pivots that change no rank
  /// ends the search (the ranking is then as good as degenerate pivoting can make it).
  /// </remarks>
  private sealed class NetworkSimplex {
    private const int _SearchWindow = 30;

    private readonly int _n;
    private readonly int[] _ev, _ew, _weight, _minLength;
    private readonly List<int>[] _incident;
    private readonly int[] _rank;

    // The spanning tree, rooted at its first node.
    private readonly bool[] _inTree;
    private readonly bool[] _treeEdge;
    private readonly List<int> _treeNodes = [];
    private readonly List<int>[] _treeAdjacent;
    private readonly int[] _cutValue;
    private readonly int[] _low, _lim, _parent, _parentEdge;
    private readonly int[] _nodeAtLim;
    private int[] _treeList = [];
    private int _searchStart;

    public NetworkSimplex(int n, int[] ev, int[] ew, int[] weight, int[] minLength) {
      _n = n;
      _ev = ev;
      _ew = ew;
      _weight = weight;
      _minLength = minLength;
      _incident = new List<int>[n];
      _treeAdjacent = new List<int>[n];
      for (var i = 0; i < n; ++i) {
        _incident[i] = [];
        _treeAdjacent[i] = [];
      }

      // In-edges first, then out-edges, like graphlib's nodeEdges.
      for (var e = 0; e < ev.Length; ++e)
        _incident[ew[e]].Add(e);

      for (var e = 0; e < ev.Length; ++e)
        _incident[ev[e]].Add(e);

      _rank = new int[n];
      _inTree = new bool[n];
      _treeEdge = new bool[ev.Length];
      _cutValue = new int[ev.Length];
      _low = new int[n];
      _lim = new int[n];
      _parent = new int[n];
      _parentEdge = new int[n];
      _nodeAtLim = new int[n + 1];
    }

    public int[] Solve() {
      if (_n == 0)
        return _rank;

      this.LongestPath();
      this.FeasibleTree();
      var root = _treeNodes[0];
      _parent[root] = -1;
      _parentEdge[root] = -1;
      this.Relabel(root, 1);
      this.InitCutValues();

      var stall = 0;
      var stallLimit = (2 * _n) + 100;
      for (var e = this.LeaveEdge(); e >= 0 && stall < stallLimit; e = this.LeaveEdge()) {
        var f = this.EnterEdge(e);
        if (f < 0)
          break;

        stall = this.Slack(f) == 0 ? stall + 1 : 0;
        this.Exchange(e, f);
      }

      return _rank;
    }

    private int Slack(int e) => _rank[_ew[e]] - _rank[_ev[e]] - _minLength[e];

    /// <summary>Initial ranks: every node as low as its successors allow (rank/util longestPath).</summary>
    private void LongestPath() {
      var visited = new bool[_n];
      var stack = new Stack<(int Node, int Next)>();
      var hasIn = new bool[_n];
      for (var e = 0; e < _ev.Length; ++e)
        hasIn[_ew[e]] = true;

      for (var s = 0; s < _n; ++s) {
        if (hasIn[s] || visited[s])
          continue;

        visited[s] = true;
        stack.Push((s, 0));
        while (stack.Count > 0) {
          var (v, next) = stack.Pop();
          var incident = _incident[v];
          var descended = false;
          for (var i = next; i < incident.Count; ++i) {
            var e = incident[i];
            if (_ev[e] != v)
              continue;

            var w = _ew[e];
            if (!visited[w]) {
              visited[w] = true;
              stack.Push((v, i));
              stack.Push((w, 0));
              descended = true;
              break;
            }
          }

          if (descended)
            continue;

          var rank = int.MaxValue;
          foreach (var e in incident)
            if (_ev[e] == v)
              rank = Math.Min(rank, _rank[_ew[e]] - _minLength[e]);

          _rank[v] = rank == int.MaxValue ? 0 : rank;
        }
      }
    }

    /// <summary>A spanning tree of tight edges, shifting ranks until one exists (rank/feasible-tree).</summary>
    private void FeasibleTree() {
      var treeEdges = new List<int>(_n);
      this.AddTreeNode(0);
      var stack = new Stack<int>();
      while (true) {
        // Grow the tree along tight edges.
        for (var grown = 0; grown < _treeNodes.Count; ++grown) {
          stack.Push(_treeNodes[grown]);
          while (stack.Count > 0) {
            var v = stack.Pop();
            foreach (var e in _incident[v]) {
              var w = _ev[e] == v ? _ew[e] : _ev[e];
              if (_inTree[w] || this.Slack(e) != 0)
                continue;

              this.AddTreeNode(w);
              this.AddTreeEdge(e);
              treeEdges.Add(e);
              stack.Push(w);
            }
          }
        }

        if (_treeNodes.Count >= _n)
          break;

        // The incident edge with the least slack, and shift the tree to make it tight.
        var best = -1;
        var bestSlack = int.MaxValue;
        for (var e = 0; e < _ev.Length; ++e) {
          if (_inTree[_ev[e]] == _inTree[_ew[e]])
            continue;

          var slack = this.Slack(e);
          if (slack < bestSlack) {
            bestSlack = slack;
            best = e;
          }
        }

        if (best < 0)
          throw new InvalidOperationException("The ranking graph is not connected.");

        var delta = _inTree[_ev[best]] ? bestSlack : -bestSlack;
        foreach (var v in _treeNodes)
          _rank[v] += delta;
      }

      _treeList = [.. treeEdges];
    }

    private void AddTreeNode(int v) {
      _inTree[v] = true;
      _treeNodes.Add(v);
    }

    private void AddTreeEdge(int e) {
      _treeEdge[e] = true;
      _treeAdjacent[_ev[e]].Add(e);
      _treeAdjacent[_ew[e]].Add(e);
    }

    private void RemoveTreeEdge(int e) {
      _treeEdge[e] = false;
      _treeAdjacent[_ev[e]].Remove(e);
      _treeAdjacent[_ew[e]].Remove(e);
    }

    /// <summary>Numbers the subtree under <paramref name="top"/> in postorder from <paramref name="low"/>
    /// and sets its parents; <paramref name="top"/>'s own parent is kept.</summary>
    private void Relabel(int top, int low) {
      var stack = new Stack<(int Node, int Next, int Low)>();
      var nextLim = low;
      stack.Push((top, 0, nextLim));
      while (stack.Count > 0) {
        var (v, next, vLow) = stack.Pop();
        var adjacent = _treeAdjacent[v];
        var descended = false;
        for (var i = next; i < adjacent.Count; ++i) {
          var e = adjacent[i];
          if (e == _parentEdge[v])
            continue;

          var w = _ev[e] == v ? _ew[e] : _ev[e];
          _parent[w] = v;
          _parentEdge[w] = e;
          stack.Push((v, i + 1, vLow));
          stack.Push((w, 0, nextLim));
          descended = true;
          break;
        }

        if (descended)
          continue;

        _low[v] = vLow;
        _lim[v] = nextLim;
        _nodeAtLim[nextLim] = v;
        ++nextLim;
      }
    }

    private void InitCutValues() {
      // Children before parents: postorder.
      for (var lim = 1; lim <= _n; ++lim) {
        var child = _nodeAtLim[lim];
        if (_parentEdge[child] >= 0)
          _cutValue[_parentEdge[child]] = this.CutValue(child);
      }
    }

    private int CutValue(int child) {
      var treeEdge = _parentEdge[child];
      var childIsTail = _ev[treeEdge] == child;
      var cut = _weight[treeEdge];
      foreach (var e in _incident[child]) {
        if (e == treeEdge)
          continue;

        var isOut = _ev[e] == child;
        var pointsToHead = isOut == childIsTail;
        cut += pointsToHead ? _weight[e] : -_weight[e];
        if (_treeEdge[e])
          cut += pointsToHead ? -_cutValue[e] : _cutValue[e];
      }

      return cut;
    }

    /// <summary>The most negative tree edge among the next few negative ones, searched round-robin, or -1.</summary>
    private int LeaveEdge() {
      var count = _treeList.Length;
      var best = -1;
      var bestValue = 0;
      var found = 0;
      for (var k = 0; k < count; ++k) {
        var slot = (_searchStart + k) % count;
        var e = _treeList[slot];
        if (_cutValue[e] >= 0)
          continue;

        if (_cutValue[e] < bestValue) {
          bestValue = _cutValue[e];
          best = slot;
        }

        if (++found >= _SearchWindow)
          break;
      }

      if (best < 0)
        return -1;

      _searchStart = best;
      return _treeList[best];
    }

    private bool IsDescendant(int v, int root) => _low[root] <= _lim[v] && _lim[v] <= _lim[root];

    /// <summary>The non-tree edge of least slack that crosses the cut the leaving edge defines the other way.</summary>
    private int EnterEdge(int edge) {
      var v = _ev[edge];
      var w = _ew[edge];
      var tail = v;
      var flip = false;
      if (_lim[v] > _lim[w]) {
        tail = w;
        flip = true;
      }

      var best = -1;
      var bestSlack = int.MaxValue;
      for (var e = 0; e < _ev.Length; ++e) {
        if (flip != this.IsDescendant(_ev[e], tail) || flip == this.IsDescendant(_ew[e], tail))
          continue;

        var slack = this.Slack(e);
        if (slack < bestSlack) {
          bestSlack = slack;
          best = e;
        }
      }

      return best;
    }

    private void Exchange(int leaving, int entering) {
      var a = _ev[leaving];
      var b = _ew[leaving];
      var x = _ev[entering];
      var y = _ew[entering];

      // The subtree the leaving edge cuts off moves so the entering edge becomes tight.
      var child = _lim[a] < _lim[b] ? a : b;
      var delta = this.Slack(entering);
      if (delta != 0) {
        var shift = this.IsDescendant(y, child) ? -delta : delta;
        for (var lim = _low[child]; lim <= _lim[child]; ++lim)
          _rank[_nodeAtLim[lim]] += shift;
      }

      // The top of the cycle the entering edge closes; nothing above it changes.
      var top = x;
      while (!this.IsDescendant(y, top))
        top = _parent[top];

      _treeList[Array.IndexOf(_treeList, leaving)] = entering;
      this.RemoveTreeEdge(leaving);
      this.AddTreeEdge(entering);
      this.Relabel(top, _low[top]);

      // The cut values that change are those along the new tree path between the leaving edge's ends.
      var path = new List<int>();
      var lca = a;
      while (!this.IsDescendant(b, lca)) {
        path.Add(lca);
        lca = _parent[lca];
      }

      for (var v = b; v != lca; v = _parent[v])
        path.Add(v);

      path.Sort((p, q) => _lim[p].CompareTo(_lim[q]));
      foreach (var v in path)
        _cutValue[_parentEdge[v]] = this.CutValue(v);
    }
  }
}
