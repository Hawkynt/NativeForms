using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws blocks and what goes from one to the next. Blocks without edges stand in a grid.</summary>
public sealed class BlockDiagramRenderer : DiagramRenderer {
  internal static readonly BlockDiagramRenderer Default = new();

  /// <summary>The direction the blocks follow each other in.</summary>
  public LayeredGraphDirection Direction { get; init; } = LayeredGraphDirection.LeftRight;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.BlockDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var chart = new NodeChart(context);
    if (context.Diagram.Edges.Count == 0) {
      var columns = (int)Math.Ceiling(Math.Sqrt(chart.Nodes.Count));
      for (var i = columns; i < chart.Nodes.Count; ++i)
        chart.Graph.PutBefore(i - columns, i);
      chart.Arrange(LayeredGraphDirection.TopDown, extra: new(24, 14));
    } else
      chart.Arrange(this.Direction, extra: new(24, 14));

    chart.Draw();
  }
}

/// <summary>Draws signals in rows over one time axis.</summary>
public sealed class WaveformRenderer : DiagramRenderer {
  internal static readonly WaveformRenderer Default = new();

  /// <summary>The height of a row; rows move closer where they do not all fit.</summary>
  public float RowHeight { get; init; } = 50;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Waveform;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var rows = new List<SignalRow>();
    foreach (var signal in ActivityDiagramRenderer.InOrder(context.Diagram.Signals, static signal => signal.Order))
      rows.Add(new(signal, signal.Text, signal.SignalType, signal.Color, SignalRow.InTime(signal.Transitions)));
    if (rows.Count > 0)
      SignalRow.Draw(context, rows, this.RowHeight);
  }
}
