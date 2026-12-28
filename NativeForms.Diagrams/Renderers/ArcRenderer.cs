using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws nodes on a line, in the order they were added, and their edges as arcs above it.</summary>
public sealed class ArcRenderer : DiagramRenderer {
  internal static readonly ArcRenderer Default = new();

  /// <summary>How much wider than needed the nodes stand where the plot has the room.</summary>
  private const float _Loosest = 2.5f;
  private const float _WidestLabel = 140;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Arc;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var nodes = context.NodesOf(context.Diagram.Edges);
    if (nodes.Count == 0)
      return;

    var places = new Dictionary<DiagramNode, (float X, float Radius)>(nodes.Count);
    float x = 0, last = 0;
    var radii = NodeSizes.Radii(nodes, 5, 12);
    for (var i = 0; i < nodes.Count; ++i) {
      var half = Math.Max(Math.Min(_WidestLabel, context.Measure(nodes[i].Text).Width) / 2 + 7, radii[i] + 12);
      x += i == 0 ? 0 : last + half;
      last = half;
      places.Add(nodes[i], (x, radii[i]));
    }

    var room = context.Viewport;
    var loose = Math.Clamp((room.Width - 60) / Math.Max(1, x), 1, _Loosest);
    x *= loose;
    foreach (var node in nodes)
      places[node] = (places[node].X * loose, places[node].Radius);
    var flat = Math.Min(1, Math.Max(80, room.Height - 50) / Math.Max(1, x / 2));
    scene.Line(new(-20, 0), new(x + 20, 0), context.FaintColor);

    var between = new Dictionary<(DiagramNode, DiagramNode), int>();
    var routes = new List<(DiagramEdge Edge, PointF[] Route)>();
    foreach (var edge in context.Diagram.Edges) {
      if (edge.Source.Length == 0 || edge.Target.Length == 0)
        continue;

      var from = context.Node(edge.Source);
      var to = context.Node(edge.Target);
      var (sourceX, sourceRadius) = places[from];
      var (targetX, targetRadius) = places[to];
      var pair = sourceX <= targetX ? (from, to) : (to, from);
      var nth = between.GetValueOrDefault(pair);
      between[pair] = nth + 1;

      float rx, ry, middle;
      if (ReferenceEquals(from, to)) {
        rx = sourceRadius * 0.7f;
        ry = sourceRadius * 2.4f + 8 * nth;
        middle = sourceX;
      } else {
        rx = Math.Abs(targetX - sourceX) / 2;
        ry = rx * flat * Math.Max(0.3f, 1 - 0.16f * nth);
        middle = (sourceX + targetX) / 2;
      }

      var route = Arc(middle, rx, ry, leftToRight: sourceX <= targetX, sourceX, sourceRadius, targetX, targetRadius);
      scene.Element = edge;
      scene.Line(route, edge.Color ?? context.LineColor, context.WidthOf(edge), end: edge.Directed ? DiagramArrow.Filled : DiagramArrow.None);
      context.Cross(route);
      if (!string.IsNullOrEmpty(edge.Label))
        routes.Add((edge, route));
    }

    foreach (var node in nodes) {
      var (at, radius) = places[node];
      var color = context.ColorOf(node);
      var size = context.Measure(node.Text);
      scene.Element = node;
      scene.Circle(new(at, 0), radius, color, context.Outline(color));
      size.Width = Math.Min(_WidestLabel, size.Width);
      scene.Text(node.Text, context.Font, context.Ink, new(at - size.Width / 2, 16, size.Width, size.Height));
      context.Occupy(new(at - radius, -radius, 2 * radius, 2 * radius));
    }

    foreach (var (edge, route) in routes)
      context.LabelEdge(edge, edge.Label, route);
    scene.Element = null;
  }

  /// <summary>Half an ellipse over the line without the ends that lie inside the nodes.</summary>
  private static PointF[] Arc(float middle, float rx, float ry, bool leftToRight, float sourceX, float sourceRadius, float targetX, float targetRadius) {
    const int steps = 48;
    var points = new List<PointF>(steps + 1);
    for (var i = 0; i <= steps; ++i) {
      var angle = Math.PI * (leftToRight ? steps - i : i) / steps;
      var p = new PointF(middle + (float)(rx * Math.Cos(angle)), -(float)(ry * Math.Sin(angle)));
      if (DiagramScene.Distance(p, new(sourceX, 0)) < sourceRadius && i < steps / 2 || DiagramScene.Distance(p, new(targetX, 0)) < targetRadius + 1 && i > steps / 2)
        continue;

      points.Add(p);
    }

    return [.. points];
  }
}

/// <summary>Radii for nodes that are drawn as large as their <see cref="DiagramNode.Size"/> says.</summary>
internal static class NodeSizes {
  /// <summary>Spreads the sizes between two radii; nodes that all have the same size get one in between.</summary>
  public static float[] Radii(List<DiagramNode> nodes, float smallest, float largest) {
    double least = double.MaxValue, most = double.MinValue;
    foreach (var node in nodes)
      if (double.IsFinite(node.Size)) {
        least = Math.Min(least, node.Size);
        most = Math.Max(most, node.Size);
      }

    var radii = new float[nodes.Count];
    for (var i = 0; i < radii.Length; ++i)
      radii[i] = most > least && double.IsFinite(nodes[i].Size)
        ? smallest + (float)((nodes[i].Size - least) / (most - least)) * (largest - smallest)
        : smallest + (largest - smallest) * 0.3f;
    return radii;
  }
}
