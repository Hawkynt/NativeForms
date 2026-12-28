using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws a business process from left to right in the notation of BPMN: tasks, events and gateways in the lanes of their
/// pools, sequence flows as solid arrows, and what goes from one pool to another as dashed ones.
/// </summary>
public sealed class BPMNRenderer : DiagramRenderer {
  internal static readonly BPMNRenderer Default = new();

  private const float _WidestText = 120, _WidestName = 100, _BetweenPools = 18, _Side = 26;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.BPMN;

  /// <summary>One row of the picture: a lane, a pool without lanes, or the room between two pools.</summary>
  private struct Band {
    public DiagramBPMNElement? Pool, Lane;
    public float Height, Top, Bottom;

    /// <summary>Whether it is room between pools.</summary>
    public bool IsGap;
  }

  private static bool IsBand(DiagramBPMNElement element) => element.ElementType is DiagramBPMNType.Pool or DiagramBPMNType.Lane;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var byId = new Dictionary<string, DiagramBPMNElement>(StringComparer.Ordinal);
    foreach (var element in context.Diagram.BPMNElements)
      byId.TryAdd(element.Id, element);

    var bands = Bands(context, byId, out var poolHead, out var laneHead);
    var graph = new BoxGraph(context) { NodeGap = 30, RankGap = 46 };
    var texts = new List<List<string>>();
    foreach (var element in context.Diagram.BPMNElements)
      if (!IsBand(element)) {
        var size = SizeOf(context, element, out var lines, out var margin);
        texts.Add(lines);
        graph.Add(element, element.Id, size, element.Position, ShapeOf(element), margin: margin, lane: BandOf(bands, element, byId));
      }

    // What goes to a pool or lane as a whole ends at its edge, so it takes no part in the arrangement.
    var toBands = new List<DiagramEdge>();
    foreach (var edge in context.Diagram.Edges)
      if (IsBandId(edge.Source) || IsBandId(edge.Target))
        toBands.Add(edge);
      else
        graph.Connect(edge, edge.Source, edge.Target, edge.Label);

    float[]? heights = null;
    if (bands.Length > 0) {
      heights = new float[bands.Length];
      for (var i = 0; i < heights.Length; ++i)
        heights[i] = bands[i].Height;
    }

    graph.Arrange(LayeredGraphDirection.LeftRight, heights);
    var area = Area(graph);
    if (bands.Length > 0) {
      var y = 0f;
      for (var i = 0; i < bands.Length; ++i) {
        bands[i].Top = graph.LaneEdges.Length > 0 ? graph.LaneEdges[i] : y;
        bands[i].Bottom = graph.LaneEdges.Length > 0 ? graph.LaneEdges[i + 1] : y += bands[i].Height;
      }

      area = RectangleF.FromLTRB(area.Left - _Side, bands[0].Top, Math.Max(area.Right + _Side, area.Left + 200), bands[^1].Bottom);
      DrawBands(context, bands, area, poolHead, laneHead);
    }

    foreach (ref readonly var link in graph.Links) {
      if (link.Route.Length > 1) {
        End(graph, link.From, ref link.Route[0], link.Route[1]);
        End(graph, link.To, ref link.Route[^1], link.Route[^2]);
      }

      DiagramBPMNElement? from = PoolOf(graph, link.From), to = PoolOf(graph, link.To);
      Draw(link.Element, link.Route, !ReferenceEquals(from, to));
    }

    var places = new Dictionary<string, RectangleF>(StringComparer.Ordinal);
    for (var i = 0; i < graph.Boxes.Length; ++i)
      if (graph.Boxes[i] is { Id: { } id } box)
        places.TryAdd(id, box.Element is DiagramBPMNElement element ? SymbolOf(element, box.Bounds) : box.Bounds);
    var messages = new List<(DiagramEdge Edge, PointF[] Route)>();
    foreach (var edge in toBands)
      if (Straight(edge) is { } route) {
        messages.Add((edge, route));
        Draw(edge, route, isMessage: true);
      }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (box.Element is DiagramBPMNElement element)
        DrawElement(context, element, texts[i], box.Bounds);
      else if (BoxGraph.IsImplied(box, out var node)) {
        context.Occupy(box.Bounds);
        graph.DrawImplied(box, node);
      }
    }

    graph.LabelLinks();
    foreach (var (edge, route) in messages)
      context.LabelEdge(edge, edge.Label, route);

    bool IsBandId(string id) => byId.TryGetValue(id, out var element) && IsBand(element);

    void Draw(DiagramElement element, PointF[] route, bool isMessage) {
      if (route.Length < 2)
        return;

      context.Scene.Element = element;
      context.Scene.Line(route, (element as DiagramEdge)?.Color ?? context.LineColor, 1.5f, isMessage ? DashStyle.Dash : DashStyle.Solid, end: isMessage ? DiagramArrow.Triangle : DiagramArrow.Filled);
      context.Scene.Element = null;
      context.Cross(route);
    }

    DiagramBPMNElement? PoolOf(BoxGraph of, int box) => bands.Length > 0 && box >= 0 ? bands[of.Boxes[box].Lane].Pool : null;

    // Straight up or down from one end to the edge of the other.
    PointF[]? Straight(DiagramEdge edge) {
      if (Place(edge.Source) is not { } source || Place(edge.Target) is not { } target)
        return null;

      var x = IsBandId(edge.Source) ? IsBandId(edge.Target) ? area.X + area.Width / 2 : DiagramShapes.Center(target).X : DiagramShapes.Center(source).X;
      return source.Bottom <= target.Top ? [new(x, source.Bottom), new(x, target.Top)]
          : target.Bottom <= source.Top ? [new(x, source.Top), new(x, target.Bottom)]
          : null;
    }

    RectangleF? Place(string id) {
      if (places.TryGetValue(id, out var place))
        return place;
      if (!byId.TryGetValue(id, out var band))
        return null;

      var span = RectangleF.Empty;
      foreach (ref readonly var row in bands.AsSpan())
        if (ReferenceEquals(row.Lane, band) || ReferenceEquals(row.Pool, band)) {
          var box = RectangleF.FromLTRB(area.Left, row.Top, area.Right, row.Bottom);
          span = span.IsEmpty ? box : RectangleF.Union(span, box);
        }

      return span.IsEmpty ? null : span;
    }
  }

  #region Pools and lanes

  /// <summary>The rows of all pools, from the top, and how wide the names in front of them are.</summary>
  private static Band[] Bands(DiagramLayoutContext context, Dictionary<string, DiagramBPMNElement> byId, out float poolHead, out float laneHead) {
    List<DiagramBPMNElement> pools = [], lanes = [];
    foreach (var element in context.Diagram.BPMNElements)
      if (element.ElementType == DiagramBPMNType.Pool)
        pools.Add(element);
      else if (element.ElementType == DiagramBPMNType.Lane)
        lanes.Add(element);

    poolHead = laneHead = 0;
    if (pools.Count + lanes.Count == 0)
      return [];

    pools = ByHeight(pools);
    lanes = ByHeight(lanes);
    var bands = new List<Band>();
    // What is in no lane, or only named by an edge, stands above them.
    if (HasLoose())
      bands.Add(new());
    foreach (var pool in pools) {
      Separate();
      var first = bands.Count;
      if (HasOwn(pool))
        bands.Add(new() { Pool = pool });
      foreach (var lane in lanes)
        if (ReferenceEquals(PoolOf(lane), pool))
          bands.Add(new() { Pool = pool, Lane = lane });
      if (bands.Count == first)
        bands.Add(new() { Pool = pool });
    }

    var isFirst = true;
    foreach (var lane in lanes)
      if (PoolOf(lane) is null) {
        if (isFirst)
          Separate();
        isFirst = false;
        bands.Add(new() { Lane = lane });
      }

    var result = bands.ToArray();
    for (var i = 0; i < result.Length; ++i) {
      ref var band = ref result[i];
      if (band.IsGap) {
        band.Height = _BetweenPools;
        continue;
      }

      band.Height = 64;
      Fit(band.Lane, ref laneHead, ref band.Height);
      if (i == 0 || !ReferenceEquals(result[i - 1].Pool, band.Pool))
        Fit(band.Pool, ref poolHead, ref band.Height);
    }

    return result;

    void Separate() {
      if (bands.Count > 0)
        bands.Add(new() { IsGap = true });
    }

    void Fit(DiagramBPMNElement? element, ref float width, ref float height) {
      if (element is null)
        return;

      var size = context.Measure(context.Wrap(element.Text, context.BoldFont, _WidestName), context.BoldFont);
      width = Math.Max(width, size.Width + 16);
      height = Math.Max(height, size.Height + 16);
    }

    DiagramBPMNElement? PoolOf(DiagramBPMNElement lane)
      => lane.LaneId is { Length: > 0 } id && byId.TryGetValue(id, out var pool) && pool.ElementType == DiagramBPMNType.Pool ? pool
          : pools.Count == 1 ? pools[0] : null;

    bool HasOwn(DiagramBPMNElement pool) {
      foreach (var element in context.Diagram.BPMNElements)
        if (!IsBand(element) && element.LaneId is { } id && byId.TryGetValue(id, out var band) && ReferenceEquals(band, pool))
          return true;
      return false;
    }

    bool HasLoose() {
      foreach (var element in context.Diagram.BPMNElements)
        if (!IsBand(element) && !(element.LaneId is { } id && byId.TryGetValue(id, out var band) && IsBand(band)))
          return true;
      foreach (var edge in context.Diagram.Edges)
        if (edge.Source.Length > 0 && edge.Target.Length > 0 && !(byId.ContainsKey(edge.Source) && byId.ContainsKey(edge.Target)))
          return true;
      return false;
    }

    static List<DiagramBPMNElement> ByHeight(List<DiagramBPMNElement> elements) {
      var keys = new (float Y, int Index)[elements.Count];
      for (var i = 0; i < keys.Length; ++i)
        keys[i] = (elements[i].Position.Y, i);
      var sorted = elements.ToArray();
      Array.Sort(keys, sorted);
      return [.. sorted];
    }
  }

  private static int BandOf(Band[] bands, DiagramBPMNElement element, Dictionary<string, DiagramBPMNElement> byId) {
    if (element.LaneId is { } id && byId.TryGetValue(id, out var lane))
      for (var i = 0; i < bands.Length; ++i)
        if (lane.ElementType == DiagramBPMNType.Lane ? ReferenceEquals(bands[i].Lane, lane) : bands[i].Lane is null && ReferenceEquals(bands[i].Pool, lane))
          return i;
    return 0;
  }

  /// <summary>What the elements cover, with names wider than their symbols.</summary>
  private static RectangleF Area(BoxGraph graph) {
    var area = RectangleF.Empty;
    foreach (ref readonly var box in graph.Boxes) {
      var wide = RectangleF.Inflate(box.Bounds, box.Margin, 0);
      area = area.IsEmpty ? wide : RectangleF.Union(area, wide);
    }

    return area;
  }

  /// <summary>Draws the pools and lanes, each with its name in front.</summary>
  private static void DrawBands(DiagramLayoutContext context, Band[] bands, RectangleF area, float poolHead, float laneHead) {
    var scene = context.Scene;
    for (var i = 0; i < bands.Length; ++i) {
      ref readonly var band = ref bands[i];
      if (band.Pool is null || i > 0 && ReferenceEquals(bands[i - 1].Pool, band.Pool))
        continue;

      var last = i;
      while (last + 1 < bands.Length && ReferenceEquals(bands[last + 1].Pool, band.Pool))
        ++last;
      Name(band.Pool, RectangleF.FromLTRB(area.Left - laneHead - poolHead, band.Top, area.Right, bands[last].Bottom), poolHead, 0.16);
    }

    foreach (ref readonly var band in bands.AsSpan())
      if (band.Lane is not null)
        Name(band.Lane, RectangleF.FromLTRB(area.Left - laneHead, band.Top, area.Right, band.Bottom), laneHead, 0.07);

    scene.Element = null;

    void Name(DiagramBPMNElement element, RectangleF box, float width, double strength) {
      scene.Element = element;
      scene.Rectangle(box, element.Color is { } own ? context.Tint(own, 0.07) : context.Background, context.LineColor);
      var head = box with { Width = width };
      scene.Rectangle(head, element.Color is { } strong ? context.Tint(strong, 0.3) : context.Tint(context.Ink, strength), context.LineColor);
      context.Write(context.Wrap(element.Text, context.BoldFont, _WidestName), context.BoldFont, context.Ink, head);
      scene.Element = null;
    }
  }

  #endregion

  #region Elements

  private static DiagramNodeShape ShapeOf(DiagramBPMNElement element) => element.ElementType switch {
    DiagramBPMNType.Gateway => DiagramNodeShape.Gateway,
    DiagramBPMNType.StartEvent or DiagramBPMNType.IntermediateEvent or DiagramBPMNType.EndEvent => DiagramNodeShape.Event,
    _ => DiagramNodeShape.Task,
  };

  /// <summary>The size of the symbol an element is; empty where the box is as large as its text.</summary>
  private static float SymbolSize(DiagramBPMNElement element) => ShapeOf(element) switch {
    DiagramNodeShape.Gateway => 42,
    DiagramNodeShape.Event => 32,
    _ => 0,
  };

  /// <summary>The room an element takes. A symbol has its name below, and as much room above, so it stands in the middle.</summary>
  private static SizeF SizeOf(DiagramLayoutContext context, DiagramBPMNElement element, out List<string> lines, out float margin) {
    margin = 0;
    if (SymbolSize(element) is > 0 and var symbol) {
      lines = string.IsNullOrEmpty(element.Name) ? [] : context.Wrap(element.Name, context.SmallFont, _WidestName);
      if (lines.Count == 0)
        return new(symbol, symbol);

      var name = context.Measure(lines, context.SmallFont);
      margin = Math.Max(0, (name.Width - symbol) / 2);
      return new(symbol, symbol + 2 * (name.Height + 4));
    }

    lines = context.Wrap(element.Text, context.Font, _WidestText);
    var text = context.Measure(lines, context.Font);
    return new(Math.Max(84, text.Width + 24), Math.Max(44, text.Height + 20) + (element.ElementType == DiagramBPMNType.SubProcess ? 14 : 0));
  }

  private static RectangleF SymbolOf(DiagramBPMNElement element, RectangleF box) {
    var center = DiagramShapes.Center(box);
    return SymbolSize(element) is > 0 and var size ? new(center.X - size / 2, center.Y - size / 2, size, size) : box;
  }

  /// <summary>Has a flow end at a symbol instead of the room around it.</summary>
  private static void End(BoxGraph graph, int box, ref PointF end, PointF next) {
    if (box < 0 || graph.Boxes[box].Element is not DiagramBPMNElement element || SymbolSize(element) <= 0)
      return;

    var symbol = SymbolOf(element, graph.Boxes[box].Bounds);
    var center = DiagramShapes.Center(symbol);
    if (Math.Abs(end.Y - next.Y) < 0.5f && Math.Abs(end.Y - center.Y) < symbol.Height / 2 - 2)
      end = DiagramShapes.Border(ShapeOf(element), symbol, new(center.X, end.Y), next);
    else
      end = DiagramShapes.Border(ShapeOf(element), symbol, center, next);
  }

  private static void DrawElement(DiagramLayoutContext context, DiagramBPMNElement element, List<string> lines, RectangleF box) {
    var scene = context.Scene;
    var shape = ShapeOf(element);
    var symbol = SymbolOf(element, box);
    context.Inks(element.Color, shape == DiagramNodeShape.Task ? context.Palette(0) : context.LineColor, out var fill, out var stroke, out var ink);
    scene.Element = element;
    context.Occupy(symbol);
    switch (element.ElementType) {
      case DiagramBPMNType.StartEvent:
        scene.Ellipse(symbol, fill, stroke, 1.5f);
        break;
      case DiagramBPMNType.IntermediateEvent:
        scene.Ellipse(symbol, fill, stroke, 1.5f);
        scene.Ellipse(RectangleF.Inflate(symbol, -4, -4), Color.Empty, stroke, 1.5f);
        break;
      case DiagramBPMNType.EndEvent:
        scene.Ellipse(RectangleF.Inflate(symbol, -1.25f, -1.25f), fill, stroke, 4);
        break;
      case DiagramBPMNType.Gateway:
        DiagramShapes.Draw(scene, shape, symbol, fill, stroke);
        Mark(scene, element.GatewayType ?? DiagramGatewayType.Exclusive, DiagramShapes.Center(symbol), ink == context.Ink ? stroke : ink);
        break;
      default:
        scene.Rounded(box, 8, fill, stroke, 1.5f);
        if (element.ElementType == DiagramBPMNType.SubProcess) {
          var sign = new RectangleF(box.X + box.Width / 2 - 7, box.Bottom - 16, 14, 14);
          scene.Rectangle(sign, Color.Empty, stroke);
          Plus(scene, DiagramShapes.Center(sign), 4, stroke, 1.5f);
          box.Height -= 14;
        }

        context.Write(lines, context.Font, ink, box);
        break;
    }

    if (shape != DiagramNodeShape.Task && lines.Count > 0) {
      var size = context.Measure(lines, context.SmallFont);
      var name = new RectangleF(symbol.X + (symbol.Width - size.Width) / 2, symbol.Bottom + 3, size.Width, size.Height);
      scene.Element = null;
      scene.Rectangle(name, Color.FromArgb(205, context.Background));
      scene.Element = element;
      context.Write(lines, context.SmallFont, context.Ink, name);
      context.Occupy(name);
    }

    scene.Element = null;
  }

  /// <summary>Draws in a gateway how it decides.</summary>
  private static void Mark(DiagramScene scene, DiagramGatewayType type, PointF at, Color color) {
    switch (type) {
      case DiagramGatewayType.Exclusive:
        DiagramShapes.Cross(scene, at, 6, color, 2.5f);
        break;
      case DiagramGatewayType.Inclusive:
        scene.Circle(at, 8, Color.Empty, color, 2.5f);
        break;
      case DiagramGatewayType.Parallel:
        Plus(scene, at, 9, color, 3);
        break;
      case DiagramGatewayType.EventBased:
        scene.Circle(at, 10, Color.Empty, color, 1.2f);
        scene.Circle(at, 7, Color.Empty, color, 1.2f);
        break;
      default:
        Plus(scene, at, 9, color, 2.5f);
        DiagramShapes.Cross(scene, at, 6.5f, color, 2.5f);
        break;
    }
  }

  private static void Plus(DiagramScene scene, PointF at, float reach, Color color, float width) {
    scene.Line(new(at.X - reach, at.Y), new(at.X + reach, at.Y), color, width);
    scene.Line(new(at.X, at.Y - reach), new(at.X, at.Y + reach), color, width);
  }

  #endregion

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
