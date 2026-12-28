using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws steps in the direction of their arrows, laid out by <see cref="LayeredGraphLayout"/>. Once a node has a
/// <see cref="DiagramNode.Position"/> the picture fills the plot, positioned nodes stand where they say and edges run straight.
/// </summary>
public sealed class FlowChartRenderer : DiagramRenderer {
  internal static readonly FlowChartRenderer Default = new();

  /// <summary>The direction the steps follow each other in.</summary>
  public LayeredGraphDirection Direction { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.FlowChart;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var chart = new NodeChart(context);
    chart.Arrange(this.Direction);
    chart.Draw();
  }
}
