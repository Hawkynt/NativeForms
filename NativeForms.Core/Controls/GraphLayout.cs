using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An automatic placement algorithm for a <see cref="GraphView"/> (or for any graph: it sees only arrays
/// of value types, never a control). <see cref="GraphView.ApplyGraphLayout"/> fills a
/// <see cref="GraphLayoutGraph"/> from the view, calls <see cref="Arrange"/>, and copies the positions,
/// edge routes and group frames back.
/// </summary>
public interface IGraphLayout {
  /// <summary>Writes <see cref="GraphLayoutNode.Position"/> for every node, and optionally
  /// <see cref="GraphLayoutEdge.Route"/> and <see cref="GraphLayoutGroup.Bounds"/>. On entry each
  /// position holds where the node is now, which an incremental layout may use to stay stable.</summary>
  void Arrange(GraphLayoutGraph graph);
}

/// <summary>One node handed to an <see cref="IGraphLayout"/>.</summary>
public struct GraphLayoutNode {
  /// <summary>A stable identity across calls (the view passes <see cref="GraphNode.Id"/>), or <see langword="null"/>.</summary>
  public string? Key { get; set; }

  /// <summary>The node's size in graph units (input).</summary>
  public SizeF Size { get; set; }

  /// <summary>The node's top-left corner: where it is on entry, where the layout puts it on exit.</summary>
  public PointF Position { get; set; }

  /// <summary>The index of the node's group in <see cref="GraphLayoutGraph.Groups"/>, or -1.</summary>
  public int Group { get; set; }
}

/// <summary>One directed edge handed to an <see cref="IGraphLayout"/>.</summary>
public struct GraphLayoutEdge {
  /// <summary>The index of the source node in <see cref="GraphLayoutGraph.Nodes"/>.</summary>
  public int Source { get; set; }

  /// <summary>The index of the target node in <see cref="GraphLayoutGraph.Nodes"/>.</summary>
  public int Target { get; set; }

  /// <summary>Whether <see cref="SourceOffset"/> holds a port position.</summary>
  public bool HasSourcePort { get; set; }

  /// <summary>The source port's position relative to the source node's top-left corner.</summary>
  public PointF SourceOffset { get; set; }

  /// <summary>Whether <see cref="TargetOffset"/> holds a port position.</summary>
  public bool HasTargetPort { get; set; }

  /// <summary>The target port's position relative to the target node's top-left corner.</summary>
  public PointF TargetOffset { get; set; }

  /// <summary>The bend points the layout routed the edge through (output), or <see langword="null"/>.</summary>
  public PointF[]? Route { get; set; }
}

/// <summary>One cluster handed to an <see cref="IGraphLayout"/>.</summary>
public struct GraphLayoutGroup {
  /// <summary>A stable identity across calls (the view passes <see cref="GraphGroup.Id"/>), or <see langword="null"/>.</summary>
  public string? Key { get; set; }

  /// <summary>The index of the enclosing group, or -1.</summary>
  public int Parent { get; set; }

  /// <summary>The frame the layout reserved for the group (output), or empty.</summary>
  public RectangleF Bounds { get; set; }
}

/// <summary>The graph an <see cref="IGraphLayout"/> arranges: three arrays of value types it edits in place.</summary>
public sealed class GraphLayoutGraph {
  /// <summary>Creates the graph.</summary>
  /// <exception cref="ArgumentOutOfRangeException">An edge or a group refers outside the arrays.</exception>
  public GraphLayoutGraph(GraphLayoutNode[] nodes, GraphLayoutEdge[] edges, GraphLayoutGroup[]? groups = null) {
    ArgumentNullException.ThrowIfNull(nodes);
    ArgumentNullException.ThrowIfNull(edges);
    groups ??= [];
    foreach (var edge in edges)
      if ((uint)edge.Source >= (uint)nodes.Length || (uint)edge.Target >= (uint)nodes.Length)
        throw new ArgumentOutOfRangeException(nameof(edges), "An edge refers to a node outside the node array.");

    foreach (var node in nodes)
      if (node.Group < -1 || node.Group >= groups.Length)
        throw new ArgumentOutOfRangeException(nameof(nodes), "A node refers to a group outside the group array.");

    foreach (var group in groups)
      if (group.Parent < -1 || group.Parent >= groups.Length)
        throw new ArgumentOutOfRangeException(nameof(groups), "A group refers to a parent outside the group array.");

    this.Nodes = nodes;
    this.Edges = edges;
    this.Groups = groups;
  }

  /// <summary>The nodes.</summary>
  public GraphLayoutNode[] Nodes { get; }

  /// <summary>The directed edges.</summary>
  public GraphLayoutEdge[] Edges { get; }

  /// <summary>The clusters.</summary>
  public GraphLayoutGroup[] Groups { get; }
}
