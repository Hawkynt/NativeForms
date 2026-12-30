using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Boxes in ranks with right-angled edges between them. <see cref="LayeredGraphLayout"/> places the boxes; the edges are
/// routed here: those that share a side of a box leave it at different points, and where several run along between
/// two ranks each has a line of its own.
/// </summary>
internal sealed class LayeredDiagram {
  /// <summary>What few graphs need: frames around boxes, lanes, room beside a box, slanted edges.</summary>
  internal sealed class Options {
    /// <summary>The frame around each box, or -1.</summary>
    public int[]? FrameOf;

    /// <summary>The frame around each frame, or -1; a frame comes after the one around it.</summary>
    public int[] FrameParents = [];

    /// <summary>The room for the name at the top of a frame.</summary>
    public float Header;

    /// <summary>The lane each box stands in; lanes run in the direction of the edges.</summary>
    public int[]? LaneOf;

    /// <summary>How wide each lane is at least.</summary>
    public float[] LaneWidths = [];

    /// <summary>The room kept free left and right of each box.</summary>
    public float[]? Margins;

    /// <summary>Boxes that stand in a rank before another's without an edge.</summary>
    public List<(int First, int Then)> Orders = [];

    /// <summary>Whether edges run straight from box to box instead of at right angles.</summary>
    public bool Slanted;
  }

  /// <summary>One edge while it is routed, from its upper to its lower end.</summary>
  private sealed class Way {
    public int From, To;
    public bool Reversed;

    /// <summary>The ranks from the first to the last, and where the edge passes each.</summary>
    public int First;
    public float[] X = [];

    /// <summary>The height at which it runs across to the next rank.</summary>
    public float[] Track = [];
  }

  private const float _BeforeTrack = 8;
  private const float _BeforeArrow = 16;
  private const float _BetweenTracks = 9;
  private const float _FramePadding = 16;

  public readonly RectangleF[] Boxes;
  public readonly PointF[][] Routes;
  public readonly RectangleF[] Frames;

  /// <summary>Where lanes begin across the direction of the edges, and where the last one ends.</summary>
  public readonly float[] LaneEdges = [];

  private readonly DiagramNodeShape[] _shapes;
  private readonly Options _options;
  private readonly LayeredGraphDirection _direction;

  /// <summary>Lays out boxes and the edges between them.</summary>
  public LayeredDiagram(SizeF[] sizes, DiagramNodeShape[] shapes, List<(int Source, int Target)> edges, LayeredGraphDirection direction, float nodeGap, float rankGap, Options? options = null) {
    _options = options ??= new();
    _shapes = shapes;
    _direction = direction;
    this.Boxes = new RectangleF[sizes.Length];
    this.Routes = new PointF[edges.Count][];
    this.Frames = new RectangleF[options.FrameParents.Length];
    // Everything runs downwards here; the other directions turn the result.
    var sideways = direction is LayeredGraphDirection.LeftRight or LayeredGraphDirection.RightLeft;
    var nodes = new GraphLayoutNode[sizes.Length];
    for (var i = 0; i < nodes.Length; ++i) {
      var width = sizes[i].Width + 2 * (options.Margins?[i] ?? 0);
      nodes[i] = new() { Size = sideways ? new(sizes[i].Height, width) : new(width, sizes[i].Height), Group = options.FrameOf?[i] ?? -1 };
    }

    var groups = new GraphLayoutGroup[options.FrameParents.Length];
    for (var i = 0; i < groups.Length; ++i)
      groups[i] = new() { Parent = options.FrameParents[i] };

    var back = FindCircles(nodes.Length, edges);
    var ways = new Way[edges.Count];
    var links = new GraphLayoutEdge[edges.Count + options.Orders.Count];
    for (var i = 0; i < options.Orders.Count; ++i)
      links[edges.Count + i] = new() { Source = options.Orders[i].First, Target = options.Orders[i].Then };
    for (var i = 0; i < ways.Length; ++i) {
      var (source, target) = edges[i];
      ways[i] = new() { From = back[i] ? target : source, To = back[i] ? source : target, Reversed = back[i] };
      links[i] = new() { Source = ways[i].From, Target = ways[i].To };
    }

    // The layout knows a header above its frames only; where that is not up it surrounds them on all sides.
    var upright = direction == LayeredGraphDirection.TopDown;
    new LayeredGraphLayout {
      NodeSeparation = nodeGap,
      RankSeparation = rankGap,
      EdgeSeparation = 16,
      Margin = 0,
      ClusterPadding = upright ? _FramePadding : _FramePadding + options.Header,
      ClusterHeader = upright ? options.Header : 0,
    }.Arrange(new(nodes, links, groups));

    var boxes = new RectangleF[nodes.Length];
    for (var i = 0; i < boxes.Length; ++i)
      boxes[i] = new(nodes[i].Position, nodes[i].Size);

    // Around frames the layout puts ranks of its own; there only those of boxes count.
    var ranks = Ranks(boxes, options.FrameOf is null ? links : [], out var middles, out var rankOf);
    // Where boxes were only put in order, the layout may have turned another edge than FindCircles did.
    foreach (var way in ways)
      if (rankOf(boxes[way.To].Y + boxes[way.To].Height / 2) < rankOf(boxes[way.From].Y + boxes[way.From].Height / 2))
        (way.From, way.To, way.Reversed) = (way.To, way.From, !way.Reversed);

    if (options.LaneOf is { } lanes)
      this.LaneEdges = IntoLanes(boxes, lanes, options.LaneWidths, rankOf);
    for (var i = 0; i < ways.Length; ++i)
      Follow(ways[i], boxes, options.LaneOf is null ? links[i].Route : null, middles, rankOf);
    if (options.LaneOf is not null)
      Evade(ways, boxes, ranks.Length, rankOf);
    if (options.Margins is { } margins)
      for (var i = 0; i < boxes.Length; ++i)
        boxes[i].Inflate(sideways ? 0 : -margins[i], sideways ? -margins[i] : 0);

    this.SpreadPorts(ways, boxes);
    if (options.LaneOf is not null)
      Straighten(ways);
    if (options.FrameOf is not null)
      this.MakeRoomForFrames(boxes, ranks, middles, rankOf, rankGap);
    if (!options.Slanted)
      Tracks(ways, boxes, ranks, rankOf);

    for (var i = 0; i < boxes.Length; ++i)
      this.Boxes[i] = this.Turn(boxes[i]);
    this.FrameBoxes();
    for (var i = 0; i < ways.Length; ++i)
      this.Routes[i] = ways[i].From == ways[i].To ? this.Loop(ways[i].From)
          : options.Slanted ? this.SlantedRouteOf(ways[i], boxes, ranks)
          : this.RouteOf(ways[i], boxes);
  }

  #region Frames and lanes

  /// <summary>Puts each frame around its boxes and the frames in it.</summary>
  private void FrameBoxes() {
    var frames = this.Frames;
    Array.Clear(frames);
    for (var i = 0; i < this.Boxes.Length; ++i)
      if (_options.FrameOf is { } of && of[i] >= 0) {
        var margin = _options.Margins?[i] ?? 0;
        Include(of[i], RectangleF.Inflate(this.Boxes[i], margin, 0));
      }

    for (var i = frames.Length - 1; i >= 0; --i) {
      if (frames[i].IsEmpty)
        continue;

      frames[i] = RectangleF.FromLTRB(frames[i].Left - _FramePadding, frames[i].Top - _FramePadding - _options.Header, frames[i].Right + _FramePadding, frames[i].Bottom + _FramePadding);
      if (_options.FrameParents[i] >= 0)
        Include(_options.FrameParents[i], frames[i]);
    }

    void Include(int frame, RectangleF box) => frames[frame] = frames[frame].IsEmpty ? box : RectangleF.Union(frames[frame], box);
  }

  /// <summary>
  /// Lets a rank reach as far as the frames that begin or end in it, so no edge runs along a frame's name, and puts the
  /// ranks one gap apart.
  /// </summary>
  private void MakeRoomForFrames(RectangleF[] boxes, (float Top, float Bottom)[] ranks, List<float> middles, Func<float, int> rankOf, float rankGap) {
    // The name of a frame stands above its boxes, so it takes room between ranks only where those follow downwards.
    var up = _direction == LayeredGraphDirection.BottomUp;
    var sideways = _direction is LayeredGraphDirection.LeftRight or LayeredGraphDirection.RightLeft;
    var header = sideways ? 0 : _options.Header;
    var ends = new (int First, int Last, float Top, float Bottom)[this.Frames.Length];
    Array.Fill(ends, (int.MaxValue, -1, float.MaxValue, float.MinValue));
    for (var i = 0; i < boxes.Length; ++i)
      if (_options.FrameOf![i] is >= 0 and var frame) {
        var rank = rankOf(boxes[i].Y + boxes[i].Height / 2);
        var margin = sideways ? _options.Margins?[i] ?? 0 : 0;
        Include(frame, (rank, rank, boxes[i].Top - margin, boxes[i].Bottom + margin));
      }

    for (var i = ends.Length - 1; i >= 0; --i) {
      ref var end = ref ends[i];
      if (end.Last < 0)
        continue;

      end.Top -= _FramePadding + (up ? 0 : header);
      end.Bottom += _FramePadding + (up ? header : 0);
      ranks[end.First].Top = Math.Min(ranks[end.First].Top, end.Top);
      ranks[end.Last].Bottom = Math.Max(ranks[end.Last].Bottom, end.Bottom);
      if (_options.FrameParents[i] >= 0)
        Include(_options.FrameParents[i], end);
    }

    var rankOfBox = new int[boxes.Length];
    for (var i = 0; i < boxes.Length; ++i)
      rankOfBox[i] = rankOf(boxes[i].Y + boxes[i].Height / 2);
    var moved = new float[ranks.Length];
    for (var i = 1; i < ranks.Length; ++i) {
      moved[i] = ranks[i - 1].Bottom + rankGap - ranks[i].Top;
      ranks[i] = (ranks[i].Top + moved[i], ranks[i].Bottom + moved[i]);
      middles[i] += moved[i];
    }

    for (var i = 0; i < boxes.Length; ++i)
      boxes[i].Y += moved[rankOfBox[i]];

    void Include(int frame, (int First, int Last, float Top, float Bottom) part) {
      ref var end = ref ends[frame];
      // Only what stands in the outermost ranks says where the frame ends.
      if (part.First < end.First)
        (end.First, end.Top) = (part.First, part.Top);
      else if (part.First == end.First)
        end.Top = Math.Min(end.Top, part.Top);
      if (part.Last > end.Last)
        (end.Last, end.Bottom) = (part.Last, part.Bottom);
      else if (part.Last == end.Last)
        end.Bottom = Math.Max(end.Bottom, part.Bottom);
    }
  }

  /// <summary>Moves boxes sideways into their lanes, in the order the layout gave them, and says where the lanes are.</summary>
  private static float[] IntoLanes(RectangleF[] boxes, int[] lanes, float[] widths, Func<float, int> rankOf) {
    const float gap = 24;
    var cells = new Dictionary<(int Rank, int Lane), List<int>>();
    for (var i = 0; i < boxes.Length; ++i) {
      var key = (rankOf(boxes[i].Y + boxes[i].Height / 2), lanes[i]);
      if (!cells.TryGetValue(key, out var cell))
        cells.Add(key, cell = []);
      cell.Add(i);
    }

    var needed = (float[])widths.Clone();
    foreach (var (key, cell) in cells) {
      cell.Sort((a, b) => boxes[a].X.CompareTo(boxes[b].X));
      needed[key.Lane] = Math.Max(needed[key.Lane], Width(cell) + 2 * gap);
    }

    var edges = new float[needed.Length + 1];
    for (var i = 0; i < needed.Length; ++i)
      edges[i + 1] = edges[i] + needed[i];

    foreach (var (key, cell) in cells) {
      var x = edges[key.Lane] + (needed[key.Lane] - Width(cell)) / 2;
      foreach (var index in cell) {
        boxes[index].X = x;
        x += boxes[index].Width + gap;
      }
    }

    return edges;

    float Width(List<int> cell) {
      var width = gap * (cell.Count - 1);
      foreach (var index in cell)
        width += boxes[index].Width;
      return width;
    }
  }

  /// <summary>Takes out the small steps left where an edge does not leave from the middle of its box.</summary>
  private static void Straighten(Way[] ways) {
    foreach (var way in ways) {
      for (var i = 1; i < way.X.Length - 1; ++i)
        if (Math.Abs(way.X[i] - way.X[i - 1]) < 10)
          way.X[i] = way.X[i - 1];
      if (way.X.Length > 2 && Math.Abs(way.X[^1] - way.X[^2]) < 10)
        way.X[^1] = way.X[^2];
    }
  }

  /// <summary>Leads edges past the boxes of the ranks they cross, once lanes moved those.</summary>
  private static void Evade(Way[] ways, RectangleF[] boxes, int ranks, Func<float, int> rankOf) {
    const float beside = 12;
    var taken = new List<(float Left, float Right)>[ranks];
    for (var i = 0; i < taken.Length; ++i)
      taken[i] = [];
    foreach (var box in boxes)
      taken[rankOf(box.Y + box.Height / 2)].Add((box.Left - beside, box.Right + beside));

    foreach (var way in ways)
      for (var i = 1; i < way.X.Length - 1; ++i) {
        var spans = taken[way.First + i];
        var x = Free(spans, way.X[i - 1]);
        way.X[i] = x;
        spans.Add((x - 8, x + 8));
      }

    static float Free(List<(float Left, float Right)> spans, float wanted) {
      var best = float.NaN;
      Try(wanted);
      foreach (var (left, right) in spans) {
        Try(left);
        Try(right);
      }

      return float.IsNaN(best) ? wanted : best;

      void Try(float x) {
        if (Math.Abs(x - wanted) >= Math.Abs(best - wanted))
          return;

        foreach (var (left, right) in spans)
          if (x > left && x < right)
            return;
        best = x;
      }
    }
  }

  #endregion

  /// <summary>
  /// Finds the edges that lead back to where they came from, following the nodes in the order they were added, so the
  /// main way of a chart runs forward and what returns runs back.
  /// </summary>
  private static bool[] FindCircles(int nodes, List<(int Source, int Target)> edges) {
    var back = new bool[edges.Count];
    var leaving = new List<int>[nodes];
    var entered = new bool[nodes];
    for (var i = 0; i < nodes; ++i)
      leaving[i] = [];
    for (var i = 0; i < edges.Count; ++i) {
      leaving[edges[i].Source].Add(i);
      if (edges[i].Source != edges[i].Target)
        entered[edges[i].Target] = true;
    }

    var state = new byte[nodes];
    var way = new Stack<(int Node, int Next)>();
    for (var pass = 0; pass < 2; ++pass)
      for (var start = 0; start < nodes; ++start) {
        if (state[start] != 0 || pass == 0 && entered[start])
          continue;

        state[start] = 1;
        way.Push((start, 0));
        while (way.TryPop(out var at)) {
          if (at.Next == leaving[at.Node].Count) {
            state[at.Node] = 2;
            continue;
          }

          way.Push((at.Node, at.Next + 1));
          var edge = leaving[at.Node][at.Next];
          var target = edges[edge].Target;
          if (state[target] == 1)
            back[edge] = target != at.Node;
          else if (state[target] == 0) {
            state[target] = 1;
            way.Push((target, 0));
          }
        }
      }

    return back;
  }

  /// <summary>The heights the layout put nodes and bends at, from the top, with the part of the picture each rank takes.</summary>
  private static (float Top, float Bottom)[] Ranks(RectangleF[] boxes, GraphLayoutEdge[] links, out List<float> middles, out Func<float, int> rankOf) {
    var heights = new List<float>();
    foreach (var box in boxes)
      heights.Add(box.Y + box.Height / 2);
    foreach (var link in links)
      foreach (var bend in link.Route ?? [])
        heights.Add(bend.Y);

    heights.Sort();
    var found = middles = [];
    foreach (var height in heights)
      if (middles.Count == 0 || height - middles[^1] > 1)
        middles.Add(height);

    rankOf = y => {
      var at = found.BinarySearch(y);
      at = at < 0 ? ~at : at;
      return at > 0 && (at == found.Count || y - found[at - 1] < found[at] - y) ? at - 1 : at;
    };
    var ranks = new (float Top, float Bottom)[middles.Count];
    for (var i = 0; i < ranks.Length; ++i)
      ranks[i] = (middles[i], middles[i]);
    foreach (var box in boxes) {
      ref var rank = ref ranks[rankOf(box.Y + box.Height / 2)];
      rank = (Math.Min(rank.Top, box.Top), Math.Max(rank.Bottom, box.Bottom));
    }

    return ranks;
  }

  /// <summary>Notes where a way passes each rank between its ends.</summary>
  private static void Follow(Way way, RectangleF[] boxes, PointF[]? bends, List<float> middles, Func<float, int> rankOf) {
    if (way.From == way.To)
      return;

    var from = DiagramShapes.Center(boxes[way.From]);
    var to = DiagramShapes.Center(boxes[way.To]);
    way.First = rankOf(from.Y);
    var last = Math.Max(way.First + 1, rankOf(to.Y));
    way.X = new float[last - way.First + 1];
    way.Track = new float[way.X.Length - 1];
    Array.Fill(way.X, float.NaN);
    foreach (var bend in bends ?? []) {
      var rank = rankOf(bend.Y) - way.First;
      if (rank > 0 && rank < way.X.Length - 1 && Math.Abs(bend.Y - middles[way.First + rank]) <= 1)
        way.X[rank] = bend.X;
    }

    way.X[0] = from.X;
    way.X[^1] = to.X;
    for (var i = 1; i < way.X.Length - 1; ++i)
      if (float.IsNaN(way.X[i]))
        way.X[i] = way.X[i - 1];
  }

  #region Ports

  /// <summary>Gives the edges at one side of a box places of their own, in the order of where they go.</summary>
  private void SpreadPorts(Way[] ways, RectangleF[] boxes) {
    var below = new List<Way>[boxes.Length];
    var above = new List<Way>[boxes.Length];
    for (var i = 0; i < boxes.Length; ++i)
      (below[i], above[i]) = ([], []);
    foreach (var way in ways)
      if (way.X.Length > 0) {
        below[way.From].Add(way);
        above[way.To].Add(way);
      }

    for (var i = 0; i < boxes.Length; ++i) {
      this.Spread(below[i], boxes[i], i, down: true);
      this.Spread(above[i], boxes[i], i, down: false);
    }

    // An edge that has its side for itself moves along it to run straight.
    foreach (var way in ways) {
      if (way.X.Length == 0)
        continue;

      if (above[way.To].Count == 1)
        way.X[^1] = this.Slide(way.X[^2], boxes[way.To], way.To);
      if (below[way.From].Count == 1)
        way.X[0] = this.Slide(way.X[1], boxes[way.From], way.From);
    }

    // One that would step aside by a hair takes the place across, where no other edge has it.
    foreach (var way in ways) {
      if (way.X.Length == 0)
        continue;

      if (IsFree(above[way.To], way, last: true, way.X[^2]))
        way.X[^1] = way.X[^2];
      if (IsFree(below[way.From], way, last: false, way.X[1]))
        way.X[0] = way.X[1];
    }

    static bool IsFree(List<Way> beside, Way way, bool last, float x) {
      if (Math.Abs(x - way.X[last ? ^1 : 0]) > 10)
        return false;

      foreach (var other in beside)
        if (!ReferenceEquals(other, way) && Math.Abs(other.X[last ? ^1 : 0] - x) < 8)
          return false;
      return true;
    }
  }

  private float Reach(RectangleF box, int node) => _shapes[node] switch {
    DiagramNodeShape.Rectangle or DiagramNodeShape.RoundedRectangle or DiagramNodeShape.Task or DiagramNodeShape.Pool or DiagramNodeShape.Cylinder or DiagramNodeShape.Document or DiagramNodeShape.Action
      or DiagramNodeShape.SystemBoundary or DiagramNodeShape.Component or DiagramNodeShape.DataStore or DiagramNodeShape.Fork or DiagramNodeShape.Join => box.Width * 0.38f,
    DiagramNodeShape.Parallelogram or DiagramNodeShape.Hexagon or DiagramNodeShape.ManualInput or DiagramNodeShape.Package
      or DiagramNodeShape.AcceptEvent or DiagramNodeShape.SendSignal => box.Width * 0.3f,
    _ => box.Width * 0.18f,
  };

  private float Slide(float x, RectangleF box, int node) {
    var middle = box.X + box.Width / 2;
    return Math.Abs(x - middle) <= this.Reach(box, node) ? x : middle;
  }

  private void Spread(List<Way> ways, RectangleF box, int node, bool down) {
    if (ways.Count < 2)
      return;

    var order = new int[ways.Count];
    var keys = new (float X, int Index)[ways.Count];
    for (var i = 0; i < order.Length; ++i) {
      order[i] = i;
      keys[i] = (Direction(ways[i], down), i);
    }

    Array.Sort(keys, order);
    var step = Math.Min(18, 2 * this.Reach(box, node) / (ways.Count - 1));
    var first = box.X + box.Width / 2 - step * (ways.Count - 1) / 2;
    for (var i = 0; i < order.Length; ++i)
      ways[order[i]].X[down ? 0 : ^1] = first + i * step;

    // Where the edge is heading: its next place, or beyond it the first that differs.
    float Direction(Way way, bool fromTop) => fromTop ? way.X[1] : way.X[^2];
  }

  #endregion

  /// <summary>Hands out the heights at which edges run across between two ranks, and moves the ranks apart where they do not suffice.</summary>
  private static void Tracks(Way[] ways, RectangleF[] boxes, (float Top, float Bottom)[] ranks, Func<float, int> rankOf) {
    var shift = 0f;
    var shifts = new float[ranks.Length];
    var spans = new List<(Way Way, int At, float Left, float Right, int Track)>();
    for (var gap = 0; gap + 1 < ranks.Length; ++gap) {
      spans.Clear();
      foreach (var way in ways) {
        var at = gap - way.First;
        if (at < 0 || at >= way.Track.Length)
          continue;

        float a = way.X[at], b = way.X[at + 1];
        way.Track[at] = float.NaN;
        if (Math.Abs(a - b) > 0.5f)
          spans.Add((way, at, Math.Min(a, b), Math.Max(a, b), 0));
      }

      // Of edges that run to the right the one that starts farthest right goes on top, so none crosses the
      // leg of another; of those that run to the left the other way round.
      spans.Sort(static (a, b) => {
        bool right = a.Way.X[a.At] < a.Way.X[a.At + 1], other = b.Way.X[b.At] < b.Way.X[b.At + 1];
        if (right != other)
          return right ? -1 : 1;
        var by = a.Way.X[a.At].CompareTo(b.Way.X[b.At]);
        return right ? -by : by;
      });
      var tracks = 0;
      for (var i = 0; i < spans.Count; ++i) {
        var span = spans[i];
        for (var j = 0; j < i; ++j)
          if (spans[j].Left < span.Right + 6 && span.Left < spans[j].Right + 6)
            span.Track = Math.Max(span.Track, spans[j].Track + 1);
        spans[i] = span;
        tracks = Math.Max(tracks, span.Track + 1);
      }

      var top = ranks[gap].Bottom + shift;
      var room = ranks[gap + 1].Top - ranks[gap].Bottom;
      var needed = tracks == 0 ? Math.Max(room, _BeforeArrow) : _BeforeTrack + (tracks - 1) * _BetweenTracks + _BeforeArrow;
      var extra = Math.Max(0, needed - room);
      var free = room + extra - _BeforeTrack - _BeforeArrow;
      foreach (var span in spans)
        span.Way.Track[span.At] = top + _BeforeTrack + free * (tracks == 1 ? 0.5f : span.Track / (float)(tracks - 1));
      shift += extra;
      shifts[gap + 1] = shift;
    }

    var moved = new float[boxes.Length];
    for (var i = 0; i < boxes.Length; ++i)
      moved[i] = shifts[rankOf(boxes[i].Y + boxes[i].Height / 2)];
    for (var i = 0; i < boxes.Length; ++i)
      boxes[i].Y += moved[i];
  }

  private PointF[] RouteOf(Way way, RectangleF[] boxes) {
    var points = new List<PointF>();
    var from = boxes[way.From];
    var to = boxes[way.To];
    points.Add(new(way.X[0], from.Y + from.Height / 2));
    for (var i = 0; i < way.Track.Length; ++i)
      if (!float.IsNaN(way.Track[i])) {
        points.Add(new(way.X[i], way.Track[i]));
        points.Add(new(way.X[i + 1], way.Track[i]));
      }

    points.Add(new(way.X[^1], to.Y + to.Height / 2));
    var route = new PointF[points.Count];
    for (var i = 0; i < route.Length; ++i)
      route[i] = this.Turn(points[i]);

    route[0] = DiagramShapes.Border(_shapes[way.From], this.Boxes[way.From], route[0], route[1]);
    route[^1] = DiagramShapes.Border(_shapes[way.To], this.Boxes[way.To], route[^1], route.Length > 2 ? route[^2] : this.Turn(points[0]));
    if (way.Reversed)
      Array.Reverse(route);
    return route;
  }

  /// <summary>The way straight from box to box, over the places kept free for it in the ranks between.</summary>
  private PointF[] SlantedRouteOf(Way way, RectangleF[] boxes, (float Top, float Bottom)[] ranks) {
    var route = new PointF[way.X.Length];
    for (var i = 0; i < route.Length; ++i) {
      var rank = ranks[way.First + i];
      route[i] = this.Turn(new PointF(way.X[i], (rank.Top + rank.Bottom) / 2));
    }

    route[0] = this.Turn(new PointF(way.X[0], boxes[way.From].Y + boxes[way.From].Height / 2));
    route[^1] = this.Turn(new PointF(way.X[^1], boxes[way.To].Y + boxes[way.To].Height / 2));
    route[0] = DiagramShapes.Border(_shapes[way.From], this.Boxes[way.From], route[0], route[1]);
    route[^1] = DiagramShapes.Border(_shapes[way.To], this.Boxes[way.To], route[^1], route[^2]);
    if (way.Reversed)
      Array.Reverse(route);
    return route;
  }

  private PointF Turn(PointF p) => _direction switch {
    LayeredGraphDirection.BottomUp => new(p.X, -p.Y),
    LayeredGraphDirection.LeftRight => new(p.Y, p.X),
    LayeredGraphDirection.RightLeft => new(-p.Y, p.X),
    _ => p,
  };

  private RectangleF Turn(RectangleF box) => _direction switch {
    LayeredGraphDirection.BottomUp => new(box.X, -box.Bottom, box.Width, box.Height),
    LayeredGraphDirection.LeftRight => new(box.Y, box.X, box.Height, box.Width),
    LayeredGraphDirection.RightLeft => new(-box.Bottom, box.X, box.Height, box.Width),
    _ => box,
  };

  /// <summary>
  /// Puts positioned nodes where they ask to be and the others where the layout has them, squeezed into the plot;
  /// edges then run straight.
  /// </summary>
  public void Place(DiagramLayoutContext context, ReadOnlySpan<PointF> positions, List<(int Source, int Target)> edges) {
    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var box in this.Boxes) {
      left = Math.Min(left, box.Left);
      top = Math.Min(top, box.Top);
      right = Math.Max(right, box.Right);
      bottom = Math.Max(bottom, box.Bottom);
    }

    var room = context.Viewport;
    for (var i = 0; i < this.Boxes.Length; ++i) {
      ref var box = ref this.Boxes[i];
      box.Location = positions[i] != PointF.Empty
        ? context.Place(positions[i], box.Size)
        : new((box.X - left) * Math.Min(1, room.Width / Math.Max(1, right - left)), (box.Y - top) * Math.Min(1, room.Height / Math.Max(1, bottom - top)));
    }

    this.FrameBoxes();
    for (var i = 0; i < edges.Count; ++i) {
      var (source, target) = edges[i];
      this.Routes[i] = source == target ? this.Loop(source) : this.Straight(source, target);
    }
  }

  private PointF[] Straight(int source, int target) {
    var from = DiagramShapes.Center(this.Boxes[source]);
    var to = DiagramShapes.Center(this.Boxes[target]);
    return [DiagramShapes.Border(_shapes[source], this.Boxes[source], from, to), DiagramShapes.Border(_shapes[target], this.Boxes[target], to, from)];
  }

  /// <summary>How far an edge from a box to itself reaches out.</summary>
  public const float LoopReach = 22;

  private PointF[] Loop(int node) {
    var box = this.Boxes[node];
    var middle = DiagramShapes.Center(box);
    var arm = Math.Min(box.Height / 4, 10);
    PointF above = new(box.Right + LoopReach, middle.Y - arm), below = new(box.Right + LoopReach, middle.Y + arm);
    return [DiagramShapes.Border(_shapes[node], box, new(middle.X, above.Y), above), above, below, DiagramShapes.Border(_shapes[node], box, new(middle.X, below.Y), below)];
  }
}
