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

  /// <summary>Classes with their members and how they build on each other (<see cref="DiagramControl.ClassNodes"/>, <see cref="DiagramControl.ClassRelations"/>).</summary>
  ClassDiagram,

  /// <summary>Messages between lifelines in the order they are sent (<see cref="DiagramControl.Lifelines"/>, <see cref="DiagramControl.Messages"/>, <see cref="DiagramControl.Activations"/>).</summary>
  SequenceDiagram,

  /// <summary>States and what leads from one to another (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  StateDiagram,

  /// <summary>What a system does for whom (<see cref="DiagramControl.Actors"/>, <see cref="DiagramControl.UseCases"/>, <see cref="DiagramControl.Edges"/>).</summary>
  UseCaseDiagram,

  /// <summary>Steps, decisions and what runs side by side, in lanes (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>, <see cref="DiagramControl.Swimlanes"/>).</summary>
  ActivityDiagram,

  /// <summary>Parts of a system with the interfaces they offer and need (<see cref="DiagramControl.Components"/>, <see cref="DiagramControl.Edges"/>).</summary>
  ComponentDiagram,

  /// <summary>Machines, what runs on them and how they talk (<see cref="DiagramControl.DeploymentNodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  DeploymentDiagram,

  /// <summary>Objects with their values at one moment (<see cref="DiagramControl.ClassNodes"/>, <see cref="DiagramControl.ClassRelations"/>).</summary>
  ObjectDiagram,

  /// <summary>Packages and what they depend on (<see cref="DiagramControl.Packages"/>, <see cref="DiagramControl.Edges"/>).</summary>
  PackageDiagram,

  /// <summary>Objects and the numbered messages between them (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  CommunicationDiagram,

  /// <summary>Signals and lifelines over a time axis (<see cref="DiagramControl.Signals"/>, <see cref="DiagramControl.Lifelines"/>, <see cref="DiagramControl.Activations"/>).</summary>
  TimingDiagram,

  /// <summary>The order in which interactions follow each other (<see cref="DiagramControl.Nodes"/>, <see cref="DiagramControl.Edges"/>).</summary>
  InteractionOverview,

  /// <summary>Tables with their columns and how many rows belong together (<see cref="DiagramControl.Entities"/>, <see cref="DiagramControl.Relationships"/>).</summary>
  EntityRelationship,

  /// <summary>Processes, stores and outsiders with the data between them (<see cref="DiagramControl.DataFlowElements"/>, <see cref="DiagramControl.Edges"/>).</summary>
  DataFlow,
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

  /// <summary>A folder with a tab: a package.</summary>
  Package,

  /// <summary>A filled dot: where states or activities start.</summary>
  InitialState,

  /// <summary>A dot in a ring: where they end.</summary>
  FinalState,

  /// <summary>A ring with H: back to the state last left.</summary>
  ShallowHistory,

  /// <summary>A ring with H*: back to the state last left, down to the innermost.</summary>
  DeepHistory,

  /// <summary>A small diamond: the way depends on a condition.</summary>
  Choice,

  /// <summary>A small dot: ways meet and part.</summary>
  Junction,

  /// <summary>A small ring: a way into a state.</summary>
  EntryPoint,

  /// <summary>A small ring with a cross: a way out of a state.</summary>
  ExitPoint,

  /// <summary>A rounded rectangle: an action.</summary>
  Action,

  /// <summary>A diamond with its question inside.</summary>
  Decision,

  /// <summary>A bar: what follows runs side by side.</summary>
  Fork,

  /// <summary>A bar: waits for everything that leads to it.</summary>
  Join,

  /// <summary>A small diamond: alternative ways meet.</summary>
  MergeNode,

  /// <summary>A box with a notch on the left: waits for an event.</summary>
  AcceptEvent,

  /// <summary>A box with a point on the right: sends a signal.</summary>
  SendSignal,

  /// <summary>An hourglass: waits for a time.</summary>
  TimeEvent,

  /// <summary>A stick figure with its name below.</summary>
  Actor,

  /// <summary>An ellipse: a use case.</summary>
  UseCase,

  /// <summary>A rectangle with its name at the top.</summary>
  SystemBoundary,

  /// <summary>A rectangle with the symbol of a component.</summary>
  Component,

  /// <summary>A small ring: an interface.</summary>
  Interface,

  /// <summary>A small square: a port.</summary>
  Port,

  /// <summary>A box open to the right: stored data in a data flow.</summary>
  DataStore,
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

  /// <summary>A node of any kind: a class, an entity, a lifeline.</summary>
  Node,

  /// <summary>An edge, a relation or a message.</summary>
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

/// <summary>Who may use a member of a class.</summary>
public enum DiagramVisibility {
  /// <summary>Everyone: +.</summary>
  Public,

  /// <summary>The class itself: −.</summary>
  Private,

  /// <summary>The class and those derived from it: #.</summary>
  Protected,

  /// <summary>The assembly: ~.</summary>
  Internal,

  /// <summary>The package: ~.</summary>
  Package,
}

/// <summary>How one class relates to another.</summary>
public enum DiagramRelationType {
  /// <summary>Derives from it: a hollow triangle at the base.</summary>
  Inheritance,

  /// <summary>Implements it: a dashed line with a hollow triangle.</summary>
  Implementation,

  /// <summary>Knows it: a plain line.</summary>
  Association,

  /// <summary>Is a part that can stand alone: a hollow diamond at the whole.</summary>
  Aggregation,

  /// <summary>Is a part that cannot stand alone: a filled diamond at the whole.</summary>
  Composition,

  /// <summary>Depends on it: a dashed arrow.</summary>
  Dependency,

  /// <summary>Realizes it: a dashed line with a hollow triangle.</summary>
  Realization,

  /// <summary>Uses it: a dashed arrow marked «use».</summary>
  Usage,
}

/// <summary>The kinds of message in a sequence diagram.</summary>
public enum DiagramMessageType {
  /// <summary>The sender waits: a solid head.</summary>
  Sync,

  /// <summary>The sender goes on: an open head.</summary>
  Async,

  /// <summary>An answer: dashed.</summary>
  Return,

  /// <summary>Creates the receiver, whose head stands at the end of the arrow.</summary>
  Create,

  /// <summary>Ends the receiver: a cross on its lifeline.</summary>
  Destroy,

  /// <summary>The sender calls itself: a loop.</summary>
  SelfCall,

  /// <summary>From an unknown sender: starts at a dot.</summary>
  Found,

  /// <summary>Never arrives: ends at a dot.</summary>
  Lost,
}

/// <summary>How many take part at one end of a relationship.</summary>
public enum DiagramCardinality {
  /// <summary>Exactly one: two bars.</summary>
  One,

  /// <summary>None or one: a ring and a bar.</summary>
  ZeroOrOne,

  /// <summary>Many: a crow's foot.</summary>
  Many,

  /// <summary>At least one: a bar and a crow's foot.</summary>
  OneOrMore,

  /// <summary>Any number: a ring and a crow's foot.</summary>
  ZeroOrMore,
}

/// <summary>The parts of a data flow diagram.</summary>
public enum DiagramDFDType {
  /// <summary>Turns data into other data: a circle.</summary>
  Process,

  /// <summary>Keeps data: a box open to the right.</summary>
  DataStore,

  /// <summary>Outside the system: a rectangle.</summary>
  ExternalEntity,

  /// <summary>Data on its way that has a box of its own.</summary>
  DataFlow,
}

/// <summary>How a signal over time is drawn.</summary>
public enum DiagramSignalType {
  /// <summary>As steps between two levels.</summary>
  Digital,

  /// <summary>As boxes with the data in them.</summary>
  Bus,

  /// <summary>As a line from level to level.</summary>
  Analog,

  /// <summary>As steps; without changes of its own it beats once per unit.</summary>
  Clock,
}

/// <summary>The level of a signal.</summary>
public enum DiagramSignalLevel {
  /// <summary>Low.</summary>
  Low,

  /// <summary>High.</summary>
  High,

  /// <summary>Driven by nobody: in the middle.</summary>
  HighZ,

  /// <summary>Not known: hatched.</summary>
  Unknown,

  /// <summary>Goes up here and stays high.</summary>
  Rising,

  /// <summary>Goes down here and stays low.</summary>
  Falling,

  /// <summary>Carries data: a box.</summary>
  Data,

  /// <summary>Undefined: hatched.</summary>
  X,
}
