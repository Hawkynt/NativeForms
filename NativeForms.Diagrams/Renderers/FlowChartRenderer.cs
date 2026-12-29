using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws steps in the direction of their arrows, laid out by <see cref="LayeredGraphLayout"/>. Once a node has a
/// <see cref="DiagramNode.Position"/> the picture fills the plot, positioned nodes stand where they say and edges run straight.
/// </summary>
public sealed class FlowChartRenderer : DiagramRenderer {
  internal static readonly FlowChartRenderer Default = new();

  private const float _WidestText = 150;

  /// <summary>The direction the steps follow each other in.</summary>
  public LayeredGraphDirection Direction { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.FlowChart;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var nodes = context.NodesOf(context.Diagram.Edges);
    if (nodes.Count == 0)
      return;

    var texts = new List<string>[nodes.Count];
    var sizes = new SizeF[nodes.Count];
    for (var i = 0; i < texts.Length; ++i) {
      texts[i] = context.Wrap(nodes[i].Text, context.Font, _WidestText);
      sizes[i] = DiagramShapes.Around(nodes[i].Shape, context.Measure(texts[i], context.Font));
    }

    var graph = LayeredDiagram.Of(context, nodes, sizes, this.Direction);
    foreach (var edge in graph.Edges) {
      scene.Element = edge.Data;
      scene.Line(edge.Route, edge.Data.Color ?? context.LineColor, context.WidthOf(edge.Data), end: edge.Data.Directed ? DiagramArrow.Filled : DiagramArrow.None);
      context.Cross(edge.Route);
    }

    for (var i = 0; i < nodes.Count; ++i) {
      var given = nodes[i].Group is { Length: > 0 } ? context.ColorOf(nodes[i]) : context.Palette(0);
      context.Inks(nodes[i].Color, given, out var fill, out var stroke, out var text);
      scene.Element = nodes[i];
      DiagramShapes.Draw(scene, nodes[i].Shape, graph.Boxes[i], fill, stroke);
      context.Write(texts[i], context.Font, text, DiagramShapes.TextBox(nodes[i].Shape, graph.Boxes[i]));
      context.Occupy(graph.Boxes[i]);
    }

    foreach (var edge in graph.Edges)
      context.LabelEdge(edge.Data, edge.Data.Label, edge.Route);
    scene.Element = null;
  }
}
