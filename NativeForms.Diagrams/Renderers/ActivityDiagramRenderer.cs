using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws actions, decisions and what runs side by side, from top to bottom. With <see cref="DiagramControl.Swimlanes"/>
/// each node stands in the lane its <see cref="DiagramNode.Group"/> names; one that names none stands in a lane of its own in front.
/// </summary>
public sealed class ActivityDiagramRenderer : DiagramRenderer {
  internal static readonly ActivityDiagramRenderer Default = new();

  /// <summary>The least width of a node; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a node; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.ActivityDiagram;

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    // The lanes already say what the groups are.
    if (context.Diagram.Swimlanes.Count == 0)
      base.GetLegendItems(context, items);
  }

  /// <summary>A condition between brackets, which it may already have.</summary>
  internal static string? Guard(DiagramEdge edge) => string.IsNullOrEmpty(edge.Label) || edge.Label.StartsWith('[') ? edge.Label : $"[{edge.Label}]";

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Diagram.Swimlanes.Count == 0) {
      var chart = new NodeChart(context) { Arrow = DiagramArrow.Open, AlwaysDirected = true, LabelOf = Guard, Least = new(this.NodeWidth, this.NodeHeight) };
      chart.Arrange();
      chart.Draw();
      return;
    }

    var lanes = new Lanes(context);
    var inLanes = new NodeChart(context) { Arrow = DiagramArrow.Open, AlwaysDirected = true, LabelOf = Guard, Least = new(this.NodeWidth, this.NodeHeight), ColorOf = lanes.ColorOf };
    inLanes.Arrange(laneOf: lanes.Of, laneWidths: lanes.Widths);
    lanes.Draw(inLanes.Graph);
    inLanes.Draw();
  }

  /// <summary>The lanes of a diagram, in their order.</summary>
  private sealed class Lanes {
    private readonly DiagramLayoutContext _context;
    private readonly DiagramSwimlane?[] _lanes;
    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);
    private readonly float _header;

    public float[] Widths { get; }

    public Lanes(DiagramLayoutContext context) {
      _context = context;
      var given = new List<DiagramSwimlane?>(InOrder(context.Diagram.Swimlanes, static lane => lane.Order));
      foreach (var lane in given)
        foreach (var key in (ReadOnlySpan<string?>)[lane!.Id, lane.Name])
          if (!string.IsNullOrEmpty(key))
            _index.TryAdd(key, given.IndexOf(lane));

      foreach (var node in context.NodesOf(context.Diagram.Edges))
        if (node.Group is null || !_index.ContainsKey(node.Group)) {
          given.Insert(0, null);
          foreach (var key in _index.Keys.ToArray()) // .NET Framework allows no change while enumerating
            ++_index[key];
          break;
        }

      _lanes = [.. given];
      this.Widths = new float[_lanes.Length];
      for (var i = 0; i < _lanes.Length; ++i) {
        var size = context.Measure(_lanes[i]?.Text, context.BoldFont);
        this.Widths[i] = _lanes[i] is null ? 0 : Math.Max(110, size.Width + 24);
        _header = Math.Max(_header, size.Height + 12);
      }
    }

    public int Of(DiagramNode node) => node.Group is null ? 0 : _index.GetValueOrDefault(node.Group);

    /// <summary>The colour of its lane; the lane itself says which it is, so without one all nodes look alike.</summary>
    public Color ColorOf(DiagramNode node) => _lanes[this.Of(node)]?.Color ?? _context.Palette(0);

    public void Draw(BoxGraph graph) {
      if (graph.LaneEdges.Length == 0)
        return;

      var scene = _context.Scene;
      float top = graph.Bounds.Top - 16 - _header, bottom = graph.Bounds.Bottom + 16;
      for (var i = 0; i < _lanes.Length; ++i) {
        if (_lanes[i] is not { } lane)
          continue;

        var box = RectangleF.FromLTRB(graph.LaneEdges[i], top, graph.LaneEdges[i + 1], bottom);
        var head = box with { Height = _header };
        scene.Element = lane;
        scene.Rectangle(box, lane.Color is { } color ? _context.Tint(color, 0.08) : _context.Background, _context.FaintColor);
        scene.Rectangle(head, lane.Color is { } strong ? _context.Tint(strong, 0.3) : _context.Tint(_context.Ink, 0.07), _context.FaintColor);
        scene.Text(lane.Text, _context.BoldFont, _context.Ink, head);
      }

      scene.Element = null;
    }
  }

  /// <summary>Elements by their order; equal ones stay as they were added.</summary>
  internal static List<T> InOrder<T>(DiagramCollection<T> elements, Func<T, int> orderOf) where T : DiagramElement {
    var sorted = new List<T>(elements);
    var places = new (int Order, int Index)[sorted.Count];
    for (var i = 0; i < places.Length; ++i)
      places[i] = (orderOf(sorted[i]), i);

    var result = sorted.ToArray();
    Array.Sort(places, result);
    return [.. result];
  }
}
