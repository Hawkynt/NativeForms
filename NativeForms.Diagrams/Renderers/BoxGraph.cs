using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// The part all diagrams of connected boxes share: a renderer adds its boxes, the frames around them and the edges
/// between their ids, has them arranged, and draws them where they stand.
/// </summary>
internal sealed class BoxGraph(DiagramLayoutContext context) {
  internal struct Box {
    public DiagramElement Element;
    public string? Id;
    public SizeF Size;
    public DiagramNodeShape Shape;
    public PointF Position;

    /// <summary>The frame around the box, or -1.</summary>
    public int Frame;

    /// <summary>The lane the box stands in.</summary>
    public int Lane;

    /// <summary>The room kept free on both sides, for what is written or drawn there.</summary>
    public float Margin;

    /// <summary>Where the box stands once <see cref="Arrange"/> ran.</summary>
    public RectangleF Bounds;
  }

  internal struct Frame {
    public DiagramElement? Element;
    public int Parent;
    public DiagramNodeShape Shape;

    /// <summary>The width its name needs.</summary>
    public float NameWidth;

    public RectangleF Bounds;
  }

  internal struct Link {
    public DiagramElement Element;

    /// <summary>The ends: a box, or <c>~frame</c>.</summary>
    public int From, To;

    /// <summary>Whether <see cref="To"/> stands before <see cref="From"/>: a base above what derives from it.</summary>
    public bool Backwards;

    public string? Label;

    /// <summary>The way from <see cref="From"/> to <see cref="To"/>; empty where there is none.</summary>
    public PointF[] Route;
  }

  private const float _BesideLoop = 5;

  private readonly List<(int First, int Then)> _orders = [];
  private readonly Dictionary<string, int> _ids = new(StringComparer.Ordinal);
  private Box[] _boxes = [];
  private Frame[] _frames = [];
  private Link[] _links = [];
  private int _boxCount, _frameCount, _linkCount;

  /// <summary>The room for the name at the top of a frame.</summary>
  public float FrameHeader { get; init; } = 22;

  /// <summary>Whether edges run straight from box to box instead of at right angles.</summary>
  public bool Slanted { get; init; }

  /// <summary>The gap between boxes side by side.</summary>
  public float NodeGap { get; init; } = 34;

  /// <summary>The gap between ranks where edges carry no text.</summary>
  public float RankGap { get; init; } = 44;

  public ReadOnlySpan<Box> Boxes => _boxes.AsSpan(0, _boxCount);
  public ReadOnlySpan<Frame> Frames => _frames.AsSpan(0, _frameCount);
  public ReadOnlySpan<Link> Links => _links.AsSpan(0, _linkCount);

  /// <summary>Where lanes begin, and where the last one ends.</summary>
  public float[] LaneEdges { get; private set; } = [];

  /// <summary>What the boxes and frames cover.</summary>
  public RectangleF Bounds { get; private set; }

  /// <summary>Adds a box and says at which index.</summary>
  public int Add(DiagramElement element, string? id, SizeF size, PointF position = default, DiagramNodeShape shape = DiagramNodeShape.Rectangle, int frame = -1, float margin = 0, int lane = 0) {
    if (_boxCount == _boxes.Length)
      Array.Resize(ref _boxes, Math.Max(8, _boxCount * 2));
    _boxes[_boxCount] = new() { Element = element, Id = id, Size = size, Position = position, Shape = shape, Frame = frame, Margin = margin, Lane = lane };
    if (!string.IsNullOrEmpty(id))
      _ids.TryAdd(id, _boxCount);
    return _boxCount++;
  }

  /// <summary>Adds a frame, after the one around it, and says at which index. It needs a box inside to be seen.</summary>
  public int AddFrame(DiagramElement? element, string? id, int parent = -1, DiagramNodeShape shape = DiagramNodeShape.Rectangle, float nameWidth = 0) {
    if (_frameCount == _frames.Length)
      Array.Resize(ref _frames, Math.Max(4, _frameCount * 2));
    _frames[_frameCount] = new() { Element = element, Parent = parent, Shape = shape, NameWidth = nameWidth };
    if (!string.IsNullOrEmpty(id))
      _ids.TryAdd(id, ~_frameCount);
    return _frameCount++;
  }

  /// <summary>Adds an edge between two ids. An id nothing has gets a box with its name.</summary>
  public void Connect(DiagramElement element, string from, string to, string? label = null, bool backwards = false) {
    if (from.Length == 0 || to.Length == 0)
      return;

    int source = this.End(from), target = this.End(to);
    if (_linkCount == _links.Length)
      Array.Resize(ref _links, Math.Max(8, _linkCount * 2));
    _links[_linkCount++] = new() { Element = element, From = source, To = target, Label = label, Backwards = backwards, Route = [] };
    if (source != target || source < 0)
      return;

    ref var box = ref _boxes[source];
    box.Margin = Math.Max(box.Margin, LayeredDiagram.LoopReach + 2 * _BesideLoop + context.Measure(label, context.SmallFont).Width);
  }

  /// <summary>Has a box stand in a rank before another's without an edge between them.</summary>
  public void PutBefore(int first, int then) => _orders.Add((first, then));

  /// <summary>Adds the <see cref="DiagramControl.Edges"/>.</summary>
  public void ConnectEdges() {
    foreach (var edge in context.Diagram.Edges)
      this.Connect(edge, edge.Source, edge.Target, edge.Label);
  }

  private int End(string id) {
    if (_ids.TryGetValue(id, out var end))
      return end;

    var node = context.Node(id);
    return this.Add(node, id, DiagramShapes.Around(DiagramNodeShape.Rectangle, context.Measure(node.Text)));
  }

  /// <summary>Whether a box is there only because an edge names it.</summary>
  public static bool IsImplied(in Box box, out DiagramNode node) {
    node = (box.Element as DiagramNode)!;
    return node is not null;
  }

  /// <summary>Draws a box that is there only because an edge names it.</summary>
  public void DrawImplied(in Box box, DiagramNode node) {
    context.Inks(node.Color, context.LineColor, out var fill, out var stroke, out var ink);
    context.Scene.Element = node;
    context.Scene.Rectangle(box.Bounds, fill, stroke);
    context.Scene.Text(node.Text, context.Font, ink, box.Bounds);
    context.Scene.Element = null;
  }

  /// <summary>Places everything.</summary>
  public void Arrange(LayeredGraphDirection direction = LayeredGraphDirection.TopDown, float[]? laneWidths = null) {
    if (_boxCount == 0)
      return;

    // A frame is as wide as what is in it; its first box keeps the room its name needs.
    for (var i = 0; i < _frameCount; ++i)
      if (this.Inside(~i) is >= 0 and var first)
        _boxes[first].Margin = Math.Max(_boxes[first].Margin, (_frames[i].NameWidth - _boxes[first].Size.Width) / 2);

    var sizes = new SizeF[_boxCount];
    var shapes = new DiagramNodeShape[_boxCount];
    var positions = new PointF[_boxCount];
    var frames = new int[_boxCount];
    var lanes = new int[_boxCount];
    var margins = new float[_boxCount];
    var placed = false;
    for (var i = 0; i < _boxCount; ++i) {
      ref readonly var box = ref _boxes[i];
      (sizes[i], shapes[i], positions[i], frames[i], lanes[i], margins[i]) = (box.Size, box.Shape, box.Position, box.Frame, box.Lane, box.Margin);
      placed |= box.Position != PointF.Empty;
    }

    var parents = new int[_frameCount];
    for (var i = 0; i < parents.Length; ++i)
      parents[i] = _frames[i].Parent;

    this.KeepFramesWhole();
    var ends = new List<(int Source, int Target)>(_linkCount);
    var widest = 0f;
    foreach (ref readonly var link in this.Links) {
      int from = this.Inside(link.From), to = this.Inside(link.To);
      // A frame without a box is not there, and neither is an edge to it.
      if (from < 0 || to < 0)
        from = to = 0;
      ends.Add(link.Backwards ? (to, from) : (from, to));
      if (string.IsNullOrEmpty(link.Label))
        continue;

      var size = context.Measure(link.Label, context.SmallFont);
      widest = Math.Max(widest, direction is LayeredGraphDirection.TopDown or LayeredGraphDirection.BottomUp ? size.Height : size.Width);
    }

    var plan = new LayeredDiagram(sizes, shapes, ends, direction, this.NodeGap, this.RankGap + 1.4f * widest, new() {
      FrameOf = _frameCount > 0 ? frames : null,
      FrameParents = parents,
      Header = this.FrameHeader,
      LaneOf = laneWidths is null ? null : lanes,
      LaneWidths = laneWidths ?? [],
      Margins = margins,
      Slanted = this.Slanted,
      Orders = _orders,
    });
    if (placed && laneWidths is null)
      plan.Place(context, positions, ends);

    this.LaneEdges = plan.LaneEdges;
    var bounds = RectangleF.Empty;
    for (var i = 0; i < _boxCount; ++i) {
      _boxes[i].Bounds = plan.Boxes[i];
      bounds = i == 0 ? plan.Boxes[i] : RectangleF.Union(bounds, plan.Boxes[i]);
    }

    for (var i = 0; i < _frameCount; ++i) {
      _frames[i].Bounds = plan.Frames[i];
      if (!plan.Frames[i].IsEmpty)
        bounds = RectangleF.Union(bounds, plan.Frames[i]);
    }

    this.Bounds = bounds;
    for (var i = 0; i < _linkCount; ++i) {
      ref var link = ref _links[i];
      if (ends[i].Source == ends[i].Target && (link.From != link.To || link.From < 0))
        continue;

      var route = plan.Routes[i];
      if (link.Backwards)
        Array.Reverse(route);
      if (link.From < 0)
        route = this.Clip(route, ~link.From, link.To, fromStart: true);
      if (link.To < 0)
        route = this.Clip(route, ~link.To, link.From, fromStart: false);
      link.Route = route;
    }
  }

  /// <summary>Has what leads to a frame stand before all of it, and what it leads to after all of it.</summary>
  private void KeepFramesWhole() {
    if (_frameCount == 0)
      return;

    // What another box already stands before or after needs no order of its own.
    var hasBefore = new bool[_boxCount];
    var hasAfter = new bool[_boxCount];
    foreach (ref readonly var link in this.Links) {
      var (first, then) = link.Backwards ? (link.To, link.From) : (link.From, link.To);
      if (first >= 0 && then >= 0 && first != then)
        hasAfter[first] = hasBefore[then] = true;
    }

    foreach (ref readonly var link in this.Links) {
      var (first, then) = link.Backwards ? (link.To, link.From) : (link.From, link.To);
      if (then < 0 && first >= 0 && !this.IsWithin(first, ~then)) {
        for (var i = 0; i < _boxCount; ++i)
          if (!hasBefore[i] && this.IsWithin(i, ~then))
            _orders.Add((first, i));
      } else if (first < 0 && then >= 0 && !this.IsWithin(then, ~first))
        for (var i = 0; i < _boxCount; ++i)
          if (!hasAfter[i] && this.IsWithin(i, ~first))
            _orders.Add((i, then));
    }
  }

  /// <summary>A box that stands for an end of an edge: itself, or the first one in a frame.</summary>
  private int Inside(int end) {
    if (end >= 0)
      return end;

    for (var i = 0; i < _boxCount; ++i)
      if (this.IsWithin(i, ~end))
        return i;
    return -1;
  }

  private bool IsWithin(int box, int frame) {
    for (var at = _boxes[box].Frame; at >= 0; at = _frames[at].Parent)
      if (at == frame)
        return true;
    return false;
  }

  /// <summary>Ends a route at a frame instead of the box in it.</summary>
  private PointF[] Clip(PointF[] route, int frame, int other, bool fromStart) {
    if (other >= 0 && this.IsWithin(other, frame) || route.Length < 2)
      return route;

    var box = _frames[frame].Bounds;
    if (fromStart)
      Array.Reverse(route);
    for (var i = 1; i < route.Length; ++i)
      if (box.Contains(route[i]) && !box.Contains(route[i - 1])) {
        route = route[..(i + 1)];
        route[i] = DiagramShapes.Border(_frames[frame].Shape, box, route[i], route[i - 1]);
        break;
      }

    if (fromStart)
      Array.Reverse(route);
    return route;
  }

  /// <summary>Draws an edge along its route and keeps the texts of others off it.</summary>
  public void Draw(in Link link, Color color, float width = 1.5f, bool dashed = false, DiagramArrow start = DiagramArrow.None, DiagramArrow end = DiagramArrow.None) {
    context.Scene.Element = link.Element;
    context.Scene.Line(link.Route, color, width, dashed ? Drawing.DashStyle.Dash : Drawing.DashStyle.Solid, start, end);
    context.Scene.Element = null;
    context.Cross(link.Route);
  }

  /// <summary>Writes on the edges, once everything they must not cover is known; beside the loops.</summary>
  public void LabelLinks() {
    var scene = context.Scene;
    foreach (ref readonly var link in this.Links) {
      if (link.From != link.To || link.From < 0 || link.Route.Length < 3) {
        context.LabelEdge(link.Element, link.Label, link.Route);
        continue;
      }

      if (string.IsNullOrEmpty(link.Label))
        continue;

      var size = context.Measure(link.Label, context.SmallFont);
      var box = new RectangleF(link.Route[1].X + _BesideLoop, (link.Route[1].Y + link.Route[2].Y - size.Height) / 2, size.Width, size.Height);
      scene.Element = link.Element;
      scene.Text(link.Label, context.SmallFont, context.Muted, box);
      scene.Element = null;
      context.Occupy(box);
    }
  }

  /// <summary>Keeps the texts of edges off all boxes; call it before the first of those is written.</summary>
  public void OccupyBoxes() {
    foreach (ref readonly var box in this.Boxes)
      context.Occupy(box.Bounds);
  }
}
