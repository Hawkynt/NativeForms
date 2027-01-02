using System.ComponentModel;
using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="GraphView"/> draws edges that carry no layout <see cref="GraphEdge.Route"/>.</summary>
public enum GraphEdgeRouting {
  /// <summary>A smooth cubic curve leaving and entering along the port sides (the default).</summary>
  Spline,

  /// <summary>Horizontal and vertical segments with a vertical jog half-way.</summary>
  Orthogonal,

  /// <summary>A straight line.</summary>
  Straight,
}

/// <summary>What a left-button drag that starts on empty space does in a <see cref="GraphView"/>.</summary>
public enum GraphEmptySpaceDrag {
  /// <summary>Pans the view (the default); Shift or Ctrl held draws a selection band instead.</summary>
  Pan,

  /// <summary>Draws a selection band; the middle button still pans.</summary>
  Select,
}

/// <summary>Which part of a <see cref="GraphView"/> a point is over.</summary>
public enum GraphHitArea {
  /// <summary>Empty space.</summary>
  None,

  /// <summary>A node's card.</summary>
  Node,

  /// <summary>A port dot.</summary>
  Port,

  /// <summary>An edge.</summary>
  Edge,

  /// <summary>A group's header or collapsed box.</summary>
  Group,

  /// <summary>The minimap overlay.</summary>
  Minimap,
}

/// <summary>The answer of <see cref="GraphView.HitTest(Point)"/>.</summary>
public readonly record struct GraphHitTestInfo(GraphHitArea Area, GraphNode? Node, GraphPort? Port, GraphEdge? Edge, GraphGroup? Group) {
  /// <summary>Nothing is under the point.</summary>
  public static GraphHitTestInfo Nowhere => default;
}

/// <summary>Identifies the node a <see cref="GraphView"/> event is about.</summary>
public sealed class GraphNodeEventArgs(GraphNode node) : EventArgs {
  /// <summary>The node.</summary>
  public GraphNode Node { get; } = node;
}

/// <summary>Identifies the edge a <see cref="GraphView"/> event is about.</summary>
public sealed class GraphEdgeEventArgs(GraphEdge edge) : EventArgs {
  /// <summary>The edge.</summary>
  public GraphEdge Edge { get; } = edge;
}

/// <summary>
/// Raised before a <see cref="GraphView"/> adds an edge the user drew from port to port. Set
/// <see cref="CancelEventArgs.Cancel"/> to refuse it; edit <see cref="Edge"/> (label, style) to shape it.
/// </summary>
public sealed class GraphEdgeCreatingEventArgs(GraphEdge edge) : CancelEventArgs {
  /// <summary>The edge about to be added, not yet in <see cref="GraphView.Edges"/>.</summary>
  public GraphEdge Edge { get; } = edge;

  /// <summary>The output port the edge starts at.</summary>
  public GraphPort Source => this.Edge.SourcePort!;

  /// <summary>The input port the edge ends at.</summary>
  public GraphPort Target => this.Edge.TargetPort!;
}

/// <summary>Raised after the user dragged nodes to a new place in a <see cref="GraphView"/>.</summary>
public sealed class GraphNodesMovedEventArgs(GraphNode[] nodes, SizeF offset) : EventArgs {
  /// <summary>The nodes that moved.</summary>
  public IReadOnlyList<GraphNode> Nodes { get; } = nodes;

  /// <summary>How far they moved, in graph units.</summary>
  public SizeF Offset { get; } = offset;
}

/// <summary>Raised before a <see cref="GraphView"/> deletes its selection on the Delete key; set
/// <see cref="CancelEventArgs.Cancel"/> to keep it.</summary>
public sealed class GraphSelectionDeletingEventArgs(GraphNode[] nodes, GraphEdge[] edges) : CancelEventArgs {
  /// <summary>The selected nodes, which go with every edge attached to them.</summary>
  public IReadOnlyList<GraphNode> Nodes { get; } = nodes;

  /// <summary>The selected edges.</summary>
  public IReadOnlyList<GraphEdge> Edges { get; } = edges;
}
