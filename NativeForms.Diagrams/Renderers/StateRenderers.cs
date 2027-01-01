using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws states and what leads from one to the next.</summary>
public sealed class StateDiagramRenderer : DiagramRenderer {
  internal static readonly StateDiagramRenderer Default = new();

  /// <summary>The direction the states follow each other in.</summary>
  public LayeredGraphDirection Direction { get; init; }

  /// <summary>The least width of a state; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a state; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.StateDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var chart = new NodeChart(context) { Arrow = DiagramArrow.Open, AlwaysDirected = true, Least = new(this.NodeWidth, this.NodeHeight) };
    chart.Arrange(this.Direction);
    chart.Draw();
  }
}

/// <summary>Draws objects and the messages between them, numbered in the order of <see cref="DiagramControl.Edges"/>.</summary>
public sealed class CommunicationDiagramRenderer : DiagramRenderer {
  internal static readonly CommunicationDiagramRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.CommunicationDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var numbers = new Dictionary<DiagramEdge, int>(context.Diagram.Edges.Count);
    foreach (var edge in context.Diagram.Edges)
      numbers.TryAdd(edge, numbers.Count + 1);

    var chart = new NodeChart(context) {
      AlwaysDirected = true,
      Underlined = true,
      LabelOf = edge => string.IsNullOrEmpty(edge.Label) ? $"{numbers[edge]}" : $"{numbers[edge]}: {edge.Label}",
    };
    chart.Arrange();
    chart.Draw((node, box) => {
      if (node.Shape != DiagramNodeShape.RoundedRectangle)
        return null;

      chart.InksOf(node, out var fill, out var stroke, out _);
      context.Scene.Rectangle(box, fill, stroke, 1.5f);
      return box;
    });
  }
}

/// <summary>Draws the order in which interactions follow each other, each a frame that refers to a diagram of its own.</summary>
public sealed class InteractionOverviewRenderer : DiagramRenderer {
  internal static readonly InteractionOverviewRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.InteractionOverview;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var tab = context.Measure("ref", context.SmallFont) + new SizeF(16, 4);
    var chart = new NodeChart(context) { Arrow = DiagramArrow.Open, AlwaysDirected = true, LabelOf = ActivityDiagramRenderer.Guard };
    chart.Arrange(extra: new(8, tab.Height));
    chart.Draw((node, box) => {
      if (node.Shape is not (DiagramNodeShape.RoundedRectangle or DiagramNodeShape.Rectangle))
        return null;

      chart.InksOf(node, out var fill, out var stroke, out _);
      context.Scene.Rectangle(box, node.Color is null ? context.Background : fill, stroke, 1.5f);
      context.Scene.Polygon(
          [box.Location, new(box.X + tab.Width, box.Y), new(box.X + tab.Width, box.Y + tab.Height - 6), new(box.X + tab.Width - 6, box.Y + tab.Height), new(box.X, box.Y + tab.Height)],
          context.Tint(stroke, 0.25), stroke);
      context.Scene.Text("ref", context.SmallFont, context.Ink, new(box.X, box.Y, tab.Width - 4, tab.Height));
      return RectangleF.FromLTRB(box.X, box.Y + tab.Height - 4, box.Right, box.Bottom);
    });
  }
}
