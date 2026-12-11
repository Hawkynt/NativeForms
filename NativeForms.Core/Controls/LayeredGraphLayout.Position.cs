namespace Hawkynt.NativeForms;

public sealed partial class LayeredGraphLayout {
  private sealed partial class Run {
    // ---- Brandes-Köpf horizontal coordinates (Dagre's position/bk) ----

    private void PositionX() {
      var layering = _g.BuildLayerMatrix();
      var conflicts = new HashSet<long>();
      FindType1Conflicts(layering, conflicts);
      FindType2Conflicts(layering, conflicts);

      var ids = _g.IdCount;
      var alignments = new double[4][];
      var index = 0;
      foreach (var up in (ReadOnlySpan<bool>)[true, false]) {
        var adjusted = up ? layering : Reversed(layering);
        foreach (var right in (ReadOnlySpan<bool>)[false, true]) {
          if (right) {
            var mirrored = new List<Node>[adjusted.Length];
            for (var i = 0; i < adjusted.Length; ++i) {
              mirrored[i] = [.. adjusted[i]];
              mirrored[i].Reverse();
            }

            adjusted = mirrored;
          }

          var (root, align) = VerticalAlignment(adjusted, conflicts, up, ids);
          var xs = this.HorizontalCompaction(adjusted, root, align, right, ids);
          if (right)
            foreach (var layer in adjusted)
              foreach (var v in layer)
                xs[v.Id] = -xs[v.Id];

          alignments[index++] = xs;
        }
      }

      // ul, ur, dl, dr: align all four to the narrowest, then take the median of each node's four values.
      var all = new List<Node>();
      foreach (var layer in layering)
        all.AddRange(layer);

      var smallest = 0;
      var smallestWidth = double.PositiveInfinity;
      for (var a = 0; a < 4; ++a) {
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        foreach (var v in all) {
          min = Math.Min(min, alignments[a][v.Id] - (v.Width / 2));
          max = Math.Max(max, alignments[a][v.Id] + (v.Width / 2));
        }

        if (max - min < smallestWidth) {
          smallestWidth = max - min;
          smallest = a;
        }
      }

      var (alignMin, alignMax) = Extent(alignments[smallest], all);
      for (var a = 0; a < 4; ++a) {
        if (a == smallest)
          continue;

        var (min, max) = Extent(alignments[a], all);
        var delta = a % 2 == 0 ? alignMin - min : alignMax - max;
        if (delta != 0)
          foreach (var v in all)
            alignments[a][v.Id] += delta;
      }

      Span<double> four = stackalloc double[4];
      foreach (var v in all) {
        for (var a = 0; a < 4; ++a)
          four[a] = alignments[a][v.Id];

        four.Sort();
        v.X = (four[1] + four[2]) / 2;
      }

      static (double Min, double Max) Extent(double[] xs, List<Node> nodes) {
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        foreach (var v in nodes) {
          min = Math.Min(min, xs[v.Id]);
          max = Math.Max(max, xs[v.Id]);
        }

        return (min, max);
      }

      static List<Node>[] Reversed(List<Node>[] layering) {
        var result = (List<Node>[])layering.Clone();
        Array.Reverse(result);
        return result;
      }
    }

    private static long ConflictKey(Node v, Node w) {
      var (a, b) = v.Id < w.Id ? (v.Id, w.Id) : (w.Id, v.Id);
      return ((long)a << 32) | (uint)b;
    }

    /// <summary>Type 1 conflicts: a non-inner segment crossing an inner segment (between two dummies).</summary>
    private static void FindType1Conflicts(List<Node>[] layering, HashSet<long> conflicts) {
      for (var r = 1; r < layering.Length; ++r) {
        var previous = layering[r - 1];
        var layer = layering[r];
        var k0 = 0;
        var scanPos = 0;
        for (var i = 0; i < layer.Count; ++i) {
          var v = layer[i];
          var w = OtherInnerSegmentNode(v);
          var k1 = w?.Order ?? previous.Count;
          if (w is null && i != layer.Count - 1)
            continue;

          for (var s = scanPos; s <= i; ++s) {
            var scanNode = layer[s];
            foreach (var u in WorkGraph.Predecessors(scanNode))
              if ((u.Order < k0 || k1 < u.Order) && !(u.IsDummy && scanNode.IsDummy))
                conflicts.Add(ConflictKey(u, scanNode));
          }

          scanPos = i + 1;
          k0 = k1;
        }
      }
    }

    /// <summary>Type 2 conflicts: inner segments crossing cluster border segments.</summary>
    private static void FindType2Conflicts(List<Node>[] layering, HashSet<long> conflicts) {
      for (var r = 1; r < layering.Length; ++r) {
        var north = layering[r - 1];
        var south = layering[r];
        var prevNorthPos = -1;
        var nextNorthPos = -1;
        var southPos = 0;
        for (var lookahead = 0; lookahead < south.Count; ++lookahead) {
          var v = south[lookahead];
          if (v.Kind != NodeKind.Border)
            continue;

          var predecessors = WorkGraph.Predecessors(v);
          if (predecessors.Count == 0)
            continue;

          nextNorthPos = predecessors[0].Order;
          Scan(south, southPos, lookahead, prevNorthPos, nextNorthPos, conflicts);
          southPos = lookahead;
          prevNorthPos = nextNorthPos;
        }

        Scan(south, southPos, south.Count, nextNorthPos, north.Count, conflicts);
      }

      static void Scan(List<Node> south, int from, int to, int prevNorthBorder, int nextNorthBorder, HashSet<long> conflicts) {
        for (var i = from; i < to; ++i) {
          var v = south[i];
          if (!v.IsDummy)
            continue;

          foreach (var u in WorkGraph.Predecessors(v))
            if (u.IsDummy && (u.Order < prevNorthBorder || u.Order > nextNorthBorder))
              conflicts.Add(ConflictKey(u, v));
        }
      }
    }

    private static Node? OtherInnerSegmentNode(Node v) {
      if (!v.IsDummy)
        return null;

      foreach (var edge in v.In)
        if (edge.V.IsDummy)
          return edge.V;

      return null;
    }

    /// <summary>Aligns each node with a median neighbour into vertical blocks.</summary>
    private static (int[] Root, int[] Align) VerticalAlignment(List<Node>[] layering, HashSet<long> conflicts, bool up, int ids) {
      var root = new int[ids];
      var align = new int[ids];
      var pos = new int[ids];
      var byId = new Node[ids];
      foreach (var layer in layering)
        for (var order = 0; order < layer.Count; ++order) {
          var v = layer[order];
          root[v.Id] = v.Id;
          align[v.Id] = v.Id;
          pos[v.Id] = order;
          byId[v.Id] = v;
        }

      foreach (var layer in layering) {
        var prevIdx = -1;
        foreach (var v in layer) {
          var ws = up ? WorkGraph.Predecessors(v) : WorkGraph.Successors(v);
          if (ws.Count == 0)
            continue;

          ws = [.. ws.OrderBy(w => pos[w.Id])];
          var mp = (ws.Count - 1) / 2.0;
          for (int i = (int)Math.Floor(mp), last = (int)Math.Ceiling(mp); i <= last; ++i) {
            var w = ws[i];
            if (align[v.Id] == v.Id && prevIdx < pos[w.Id] && !conflicts.Contains(ConflictKey(v, w))) {
              align[w.Id] = v.Id;
              align[v.Id] = root[v.Id] = root[w.Id];
              prevIdx = pos[w.Id];
            }
          }
        }
      }

      return (root, align);
    }

    /// <summary>Places the blocks as far left as their separations allow, then pulls them right where they can go.</summary>
    private double[] HorizontalCompaction(List<Node>[] layering, int[] root, int[] align, bool reverseSep, int ids) {
      // The block graph: an edge from the block on the left to the block on the right, weighted by the separation.
      var nodeById = new Node?[ids];
      var outs = new Dictionary<int, Dictionary<int, double>>();
      var ins = new Dictionary<int, List<int>>();
      var blocks = new List<int>();
      var isBlock = new bool[ids];
      foreach (var layer in layering) {
        Node? u = null;
        foreach (var v in layer) {
          nodeById[v.Id] = v;
          var vRoot = root[v.Id];
          if (!isBlock[vRoot]) {
            isBlock[vRoot] = true;
            blocks.Add(vRoot);
          }

          if (u is not null) {
            var uRoot = root[u.Id];
            var separation = reverseSep ? this.Separation(v, u) : this.Separation(u, v);
            if (!outs.TryGetValue(uRoot, out var targets))
              outs[uRoot] = targets = [];

            if (targets.TryGetValue(vRoot, out var existing))
              targets[vRoot] = Math.Max(existing, separation);
            else {
              targets[vRoot] = separation;
              if (!ins.TryGetValue(vRoot, out var sources))
                ins[vRoot] = sources = [];

              sources.Add(uRoot);
            }
          }

          u = v;
        }
      }

      // Topological order of the blocks.
      var indegree = new Dictionary<int, int>(blocks.Count);
      foreach (var b in blocks)
        indegree[b] = ins.TryGetValue(b, out var sources) ? sources.Count : 0;

      var topo = new List<int>(blocks.Count);
      var queue = new Queue<int>();
      foreach (var b in blocks)
        if (indegree[b] == 0)
          queue.Enqueue(b);

      while (queue.Count > 0) {
        var b = queue.Dequeue();
        topo.Add(b);
        if (outs.TryGetValue(b, out var targets))
          foreach (var t in targets.Keys)
            if (--indegree[t] == 0)
              queue.Enqueue(t);
      }

      // A cycle cannot come out of a proper alignment; should one appear, its blocks are placed in list order.
      if (topo.Count < blocks.Count) {
        var seen = new HashSet<int>(topo);
        foreach (var b in blocks)
          if (seen.Add(b))
            topo.Add(b);
      }

      var xs = new double[ids];
      foreach (var b in topo) {
        var x = 0.0;
        if (ins.TryGetValue(b, out var sources))
          foreach (var s in sources)
            x = Math.Max(x, xs[s] + outs[s][b]);

        xs[b] = x;
      }

      var borderSide = reverseSep ? BorderSide.Left : BorderSide.Right;
      for (var i = topo.Count - 1; i >= 0; --i) {
        var b = topo[i];
        if (!outs.TryGetValue(b, out var targets))
          continue;

        var min = double.PositiveInfinity;
        foreach (var (t, separation) in targets)
          min = Math.Min(min, xs[t] - separation);

        if (!double.IsPositiveInfinity(min) && nodeById[b]!.BorderType != borderSide)
          xs[b] = Math.Max(xs[b], min);
      }

      foreach (var layer in layering)
        foreach (var v in layer)
          xs[v.Id] = xs[root[v.Id]];

      return xs;
    }

    /// <summary>The distance between the centres of <paramref name="left"/> and <paramref name="right"/> when
    /// they stand next to each other in a rank.</summary>
    private double Separation(Node left, Node right) => this.RightReach(left) + this.LeftReach(right);

    private double RightReach(Node v) => v.Kind switch {
      NodeKind.Real => (v.Width / 2) + (Math.Max(0, owner.NodeSeparation) / 2),
      NodeKind.Border when v.BorderType == BorderSide.Left => this.InnerPadding(titleSide: true),
      NodeKind.Border when v.BorderType == BorderSide.Right => Math.Max(0, owner.NodeSeparation) / 2,
      _ => (v.Width / 2) + (Math.Max(0, owner.EdgeSeparation) / 2),
    };

    private double LeftReach(Node v) => v.Kind switch {
      NodeKind.Real => (v.Width / 2) + (Math.Max(0, owner.NodeSeparation) / 2),
      NodeKind.Border when v.BorderType == BorderSide.Left => Math.Max(0, owner.NodeSeparation) / 2,
      NodeKind.Border when v.BorderType == BorderSide.Right => this.InnerPadding(titleSide: false),
      _ => (v.Width / 2) + (Math.Max(0, owner.EdgeSeparation) / 2),
    };

    /// <summary>The space inside a cluster's left or right border; with ranks running sideways the left
    /// border is the frame's top, where the title goes.</summary>
    private double InnerPadding(bool titleSide) {
      var pad = Math.Max(0, owner.ClusterPadding);
      return titleSide && this.Swapped ? pad + Math.Max(0, owner.ClusterHeader) : pad;
    }
  }
}
