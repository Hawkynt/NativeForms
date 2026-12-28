using System.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.WinForms;

/// <summary>What a <see cref="GraphicsDiagramRenderer"/> draws with, as the original's <c>DiagramControl</c> gave it.</summary>
public class GraphicsDiagramRenderContext {
  /// <summary>The surface, clipped to the plot and moved by the control's zoom and pan.</summary>
  public Graphics Graphics { get; set; } = null!;

  /// <summary>The control.</summary>
  public DiagramControl Diagram { get; set; } = null!;

  /// <summary>The whole control.</summary>
  public RectangleF TotalBounds { get; set; }

  /// <summary>Where the picture goes.</summary>
  public RectangleF PlotArea { get; set; }

  /// <summary>Where the elements were drawn, by <see cref="RegisterHitTestRect"/>.</summary>
  public Dictionary<object, RectangleF> HitTestRects { get; } = [];

  /// <summary>The id of the node under the pointer.</summary>
  public string? HighlightedNodeId { get; set; }

  /// <summary>The edge under the pointer.</summary>
  public DiagramEdge? HighlightedEdge { get; set; }

  /// <summary>How far the picture is on its way, 0 to 1.</summary>
  public double AnimationProgress { get; set; } = 1;

  /// <summary>
  /// Says where an element of the diagram was drawn, so that it can be hovered, clicked and selected. An object that is
  /// no <see cref="DiagramElement"/> stays in <see cref="HitTestRects"/>; the control raises nothing for it.
  /// </summary>
  public void RegisterHitTestRect(object element, RectangleF rect) => this.HitTestRects[element] = rect;

  internal DiagramPaint Paint { get; init; } = null!;
}

/// <summary>What a renderer of the application says lies at a point.</summary>
public class GraphicsDiagramHitTestResult {
  /// <summary>The node there.</summary>
  public DiagramNode? Node { get; set; }

  /// <summary>The edge there.</summary>
  public DiagramEdge? Edge { get; set; }

  /// <summary>The Sankey link there.</summary>
  public DiagramSankeyLink? SankeyLink { get; set; }

  /// <summary>The node of a hierarchy there.</summary>
  public DiagramHierarchyNode? HierarchyNode { get; set; }

  /// <summary>The kind of thing there.</summary>
  public DiagramHitTestElement ElementType { get; set; }

  /// <summary>Anything else the renderer has to say.</summary>
  public object? AdditionalInfo { get; set; }
}

/// <summary>An entry of the legend a <see cref="GraphicsDiagramRenderer"/> gives.</summary>
public class GraphicsDiagramLegendItem {
  /// <summary>What the entry says.</summary>
  public string? Text { get; set; }

  /// <summary>The colour it explains.</summary>
  public Color Color { get; set; }

  /// <summary>Kept for the renderer; the legend shows the entry either way, as the original does.</summary>
  public bool Visible { get; set; } = true;

  /// <summary>Data of the renderer's own.</summary>
  public object? Tag { get; set; }
}
