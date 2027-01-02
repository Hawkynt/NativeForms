using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>Says which node an event is about.</summary>
public sealed class DiagramNodeEventArgs(DiagramNode node) : EventArgs {
  /// <summary>The node.</summary>
  public DiagramNode Node { get; } = node;
}

/// <summary>Says which edge an event is about.</summary>
public sealed class DiagramEdgeEventArgs(DiagramEdge edge) : EventArgs {
  /// <summary>The edge.</summary>
  public DiagramEdge Edge { get; } = edge;
}

/// <summary>Says which link an event is about.</summary>
public sealed class DiagramLinkEventArgs(DiagramSankeyLink link) : EventArgs {
  /// <summary>The link.</summary>
  public DiagramSankeyLink Link { get; } = link;
}

/// <summary>Says which element of any kind an event is about.</summary>
public sealed class DiagramElementEventArgs(DiagramElement element, Rectangle bounds) : EventArgs {
  /// <summary>The element.</summary>
  public DiagramElement Element { get; } = element;

  /// <summary>What the element covers in the control.</summary>
  public Rectangle Bounds { get; } = bounds;
}

/// <summary>What lies at a point of a <see cref="DiagramControl"/>.</summary>
public sealed class DiagramHitTestResult {
  internal DiagramHitTestResult(DiagramHitTestElement type, DiagramElement? element = null, Rectangle bounds = default) {
    this.ElementType = type;
    this.Element = element;
    this.Bounds = bounds;
  }

  /// <summary>The kind of thing at the point.</summary>
  public DiagramHitTestElement ElementType { get; }

  /// <summary>The element at the point, or <see langword="null"/>.</summary>
  public DiagramElement? Element { get; }

  /// <summary>What <see cref="Element"/> covers in the control.</summary>
  public Rectangle Bounds { get; }

  /// <summary><see cref="Element"/> where it is a node.</summary>
  public DiagramNode? Node => this.Element as DiagramNode;

  /// <summary><see cref="Element"/> where it is an edge.</summary>
  public DiagramEdge? Edge => this.Element as DiagramEdge;

  /// <summary><see cref="Element"/> where it is a link.</summary>
  public DiagramSankeyLink? SankeyLink => this.Element as DiagramSankeyLink;

  /// <summary><see cref="Element"/> where it is a node of a hierarchy.</summary>
  public DiagramHierarchyNode? HierarchyNode => this.Element as DiagramHierarchyNode;
}

/// <summary>An entry of a diagram's legend.</summary>
/// <param name="Text">What the entry says.</param>
/// <param name="Color">The colour it explains.</param>
public readonly record struct DiagramLegendItem(string Text, Color Color);
