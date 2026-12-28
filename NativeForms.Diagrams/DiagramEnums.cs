namespace Hawkynt.NativeForms.Diagrams;

/// <summary>The kinds of diagram a <see cref="DiagramControl"/> draws.</summary>
public enum DiagramType {
  /// <summary>Quantities that flow through stages, as ribbons of their width (<see cref="DiagramControl.SankeyLinks"/>).</summary>
  Sankey,

  /// <summary>Quantities between members of one circle (<see cref="DiagramControl.SankeyLinks"/>).</summary>
  Chord,

  /// <summary>Nodes on a line with arcs between them (<see cref="DiagramControl.Edges"/>).</summary>
  Arc,

  /// <summary>Nodes that push each other apart, held together by their edges (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  Network,

  /// <summary>A hierarchy from its root to its leaves (<see cref="DiagramControl.HierarchyNodes"/>).</summary>
  Tree,

  /// <summary>A hierarchy with right-angled branches and its leaves in one column (<see cref="DiagramControl.HierarchyNodes"/>).</summary>
  Dendrogram,

  /// <summary>Steps and decisions in the direction of their arrows (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  FlowChart,
}

/// <summary>The direction a hierarchy grows in.</summary>
public enum TreeOrientation {
  /// <summary>The root is at the top.</summary>
  TopDown,

  /// <summary>The root is at the bottom.</summary>
  BottomUp,

  /// <summary>The root is on the left.</summary>
  LeftRight,

  /// <summary>The root is on the right.</summary>
  RightLeft,
}

/// <summary>The outline of a <see cref="DiagramNode"/>.</summary>
public enum DiagramNodeShape {
  /// <summary>A rectangle.</summary>
  Rectangle,

  /// <summary>A rectangle with rounded corners: a step.</summary>
  RoundedRectangle,

  /// <summary>A circle.</summary>
  Circle,

  /// <summary>An ellipse.</summary>
  Ellipse,

  /// <summary>A square on its corner: a decision.</summary>
  Diamond,

  /// <summary>A triangle that stands on its base.</summary>
  Triangle,

  /// <summary>A hexagon: a preparation.</summary>
  Hexagon,

  /// <summary>A slanted rectangle: input or output.</summary>
  Parallelogram,

  /// <summary>A standing cylinder: stored data.</summary>
  Cylinder,

  /// <summary>A sheet with a curved lower edge.</summary>
  Document,

  /// <summary>A box with a slanted upper edge: data typed in by hand.</summary>
  ManualInput,
}

/// <summary>Where the legend of a diagram stands.</summary>
public enum DiagramLegendPosition {
  /// <summary>No legend.</summary>
  None,

  /// <summary>Above the plot.</summary>
  Top,

  /// <summary>Below the plot.</summary>
  Bottom,

  /// <summary>Left of the plot.</summary>
  Left,

  /// <summary>Right of the plot.</summary>
  Right,

  /// <summary>Left of the plot, at its top.</summary>
  TopLeft,

  /// <summary>Right of the plot, at its top.</summary>
  TopRight,

  /// <summary>Left of the plot, at its bottom.</summary>
  BottomLeft,

  /// <summary>Right of the plot, at its bottom.</summary>
  BottomRight,

  /// <summary>Over the plot, in its upper right corner.</summary>
  Floating,
}

/// <summary>What a click selects in a diagram.</summary>
public enum DiagramSelectionMode {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>One element.</summary>
  Single,

  /// <summary>One element, or several with Ctrl.</summary>
  Multiple,
}

/// <summary>How a diagram appears.</summary>
public enum DiagramAnimationStyle {
  /// <summary>At once.</summary>
  None,

  /// <summary>Out of the background.</summary>
  Fade,

  /// <summary>Out of the middle of the plot.</summary>
  Grow,

  /// <summary>From the left.</summary>
  Slide,
}

/// <summary>A corner of the plot.</summary>
public enum DiagramCornerPosition {
  /// <summary>The upper left corner.</summary>
  TopLeft,

  /// <summary>The upper right corner.</summary>
  TopRight,

  /// <summary>The lower left corner.</summary>
  BottomLeft,

  /// <summary>The lower right corner.</summary>
  BottomRight,
}

/// <summary>What brings up the tip over an element.</summary>
public enum DiagramTooltipTrigger {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>The pointer coming to rest.</summary>
  Hover,

  /// <summary>A click.</summary>
  Click,

  /// <summary>Either.</summary>
  Both,
}

/// <summary>The colours a diagram gives to groups and to nodes that need one each.</summary>
public enum DiagramColorPalette {
  /// <summary>Colours derived from the theme's accent; pure ones in high contrast.</summary>
  Default,

  /// <summary>Six light colours.</summary>
  Pastel,

  /// <summary>Six pure colours.</summary>
  Bright,

  /// <summary>Six dark colours.</summary>
  Dark,

  /// <summary>Four greys.</summary>
  Monochrome,

  /// <summary>The ten category colours of D3.</summary>
  Category10,

  /// <summary>The ten category colours of D3, each with a lighter one.</summary>
  Category20,

  /// <summary>The ten colours of Tableau.</summary>
  Tableau10,

  /// <summary>Ten colours of Material Design.</summary>
  Material,

  /// <summary>The colours of <see cref="DiagramControl.CustomColors"/>.</summary>
  Custom,
}

/// <summary>What a <see cref="DiagramHitTestResult"/> found.</summary>
public enum DiagramHitTestElement {
  /// <summary>Nothing: the point is outside the diagram.</summary>
  None,

  /// <summary>A node of any kind.</summary>
  Node,

  /// <summary>An edge.</summary>
  Edge,

  /// <summary>A <see cref="DiagramSankeyLink"/>.</summary>
  Link,

  /// <summary>The legend.</summary>
  Legend,

  /// <summary>The title or subtitle.</summary>
  Title,

  /// <summary>The plot between the elements.</summary>
  PlotArea,
}
