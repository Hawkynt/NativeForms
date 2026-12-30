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

  /// <summary>People and systems of the C4 model, from <see cref="DiagramControl.Nodes"/> and <see cref="DiagramControl.Edges"/>.</summary>
  C4Context,

  /// <summary>The applications and stores of a system, in a frame per <see cref="DiagramNode.Group"/>.</summary>
  C4Container,

  /// <summary>The components of an application; <see cref="DiagramNode.Group"/> is the technology.</summary>
  C4Component,

  /// <summary>Where containers run: <see cref="DiagramNode.Group"/> names the machine around them.</summary>
  C4Deployment,

  /// <summary>Commits on their branches, from <see cref="DiagramControl.GitCommits"/>.</summary>
  Gitgraph,

  /// <summary>Requirements and what meets them, from <see cref="DiagramControl.Requirements"/>.</summary>
  Requirement,

  /// <summary>Blocks and what connects them, from left to right, from <see cref="DiagramControl.Nodes"/> and <see cref="DiagramControl.Edges"/>.</summary>
  BlockDiagram,

  /// <summary>Devices in racks, from <see cref="DiagramControl.Racks"/> and <see cref="DiagramControl.RackDevices"/>.</summary>
  RackDiagram,

  /// <summary>Devices of a network as symbols, from <see cref="DiagramControl.Nodes"/> and <see cref="DiagramControl.Edges"/>.</summary>
  NetworkTopology,

  /// <summary>The fields of a packet in rows of bits, from <see cref="DiagramControl.PacketFields"/>.</summary>
  PacketDiagram,

  /// <summary>The fields of a register, from <see cref="DiagramControl.ByteFields"/>.</summary>
  ByteField,

  /// <summary>Signals over time, from <see cref="DiagramControl.Signals"/>.</summary>
  Waveform,

  /// <summary>A hierarchy as circles in circles, as large as their <see cref="DiagramHierarchyNode.Value"/>, from <see cref="DiagramControl.HierarchyNodes"/>.</summary>
  CirclePacking,

  /// <summary>Who leads whom, from <see cref="DiagramControl.HierarchyNodes"/>.</summary>
  OrgChart,

  /// <summary>Thoughts on both sides of a subject, from <see cref="DiagramControl.HierarchyNodes"/>.</summary>
  MindMap,

  /// <summary>The numbered parts of a project, from <see cref="DiagramControl.HierarchyNodes"/>.</summary>
  WBS,

  /// <summary>Sets and what they share, from <see cref="DiagramControl.Sets"/>.</summary>
  VennDiagram,

  /// <summary>What leads to an effect, from <see cref="DiagramControl.HierarchyNodes"/>.</summary>
  Fishbone,

  /// <summary>Decisions and where they lead, from <see cref="DiagramControl.HierarchyNodes"/>; the value of a node is its probability.</summary>
  DecisionTree,

  /// <summary>Items in four quarters, from <see cref="DiagramControl.MatrixItems"/>.</summary>
  Matrix,

  /// <summary>Strengths, weaknesses, opportunities and threats, from <see cref="DiagramControl.MatrixItems"/>.</summary>
  SWOT,

  /// <summary>What someone goes through and how it feels, from <see cref="DiagramControl.JourneyStages"/>.</summary>
  JourneyMap,

  /// <summary>A business process, from <see cref="DiagramControl.BPMNElements"/> and <see cref="DiagramControl.Edges"/>.</summary>
  BPMN,

  /// <summary>Cards in the columns of a board, from <see cref="DiagramControl.KanbanColumns"/>.</summary>
  Kanban,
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

  /// <summary>A router: a disc with arrows in and out; the text stands beside it.</summary>
  Router,

  /// <summary>A switch: a box with arrows both ways; the text stands beside it.</summary>
  Switch,

  /// <summary>A hub: a flat box with ports; the text stands beside it.</summary>
  Hub,

  /// <summary>A firewall: a wall of bricks; the text stands beside it.</summary>
  Firewall,

  /// <summary>A server: a tower; the text stands beside it.</summary>
  Server,

  /// <summary>A computer with its screen; the text stands beside it.</summary>
  Workstation,

  /// <summary>A cloud, for a network nobody looks into; the text stands beside it.</summary>
  Cloud,

  /// <summary>A database: a small cylinder; the text stands beside it.</summary>
  Database,

  /// <summary>A load balancer: a disc in which one way becomes three; the text stands beside it.</summary>
  LoadBalancer,

  /// <summary>A task: a rounded rectangle.</summary>
  Task,

  /// <summary>A gateway: a diamond.</summary>
  Gateway,

  /// <summary>An event: a circle.</summary>
  Event,

  /// <summary>A pool: a rectangle.</summary>
  Pool,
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

/// <summary>What a commit is.</summary>
public enum DiagramGitCommitType {
  /// <summary>A change: a disc.</summary>
  Normal,

  /// <summary>Joins two branches: a ring.</summary>
  Merge,

  /// <summary>A change taken from another branch: a ring around a dot.</summary>
  CherryPick,

  /// <summary>Takes a change back: a crossed disc.</summary>
  Revert,

  /// <summary>A change with a tag; without a name of its own the tag shows the id.</summary>
  Tag,
}

/// <summary>The kinds of requirements.</summary>
public enum DiagramRequirementType {
  /// <summary>Any requirement.</summary>
  Requirement,

  /// <summary>What the system does.</summary>
  FunctionalReq,

  /// <summary>How well it does it.</summary>
  PerformanceReq,

  /// <summary>How it meets others.</summary>
  InterfaceReq,

  /// <summary>What limits how it is built.</summary>
  DesignConstraint,
}

/// <summary>What a relation of a requirement says.</summary>
public enum DiagramRequirementRelationType {
  /// <summary>The first consists of the second, among others.</summary>
  Contains,

  /// <summary>The first repeats the second.</summary>
  Copies,

  /// <summary>The first follows from the second.</summary>
  Derives,

  /// <summary>The first says the second in more detail.</summary>
  Refines,

  /// <summary>The first has to do with the second.</summary>
  Traces,

  /// <summary>The first does what the second asks for.</summary>
  Satisfies,

  /// <summary>The first shows that the second is met.</summary>
  Verifies,
}

/// <summary>How the devices of a network stand.</summary>
public enum NetworkLayout {
  /// <summary>Around the device with the most links, those behind others further out.</summary>
  Star,

  /// <summary>On a circle, in the order they were added.</summary>
  Ring,

  /// <summary>On a circle, with the links there are.</summary>
  Mesh,

  /// <summary>On both sides of one cable that carries all links.</summary>
  Bus,

  /// <summary>Level by level below the first device.</summary>
  Tree,

  /// <summary>Where the links pull them.</summary>
  Hybrid,

  /// <summary>On a circle, with a faint line between any two that have no link.</summary>
  FullMesh,
}

/// <summary>The parts of a business process.</summary>
public enum DiagramBPMNType {
  /// <summary>Work: a rounded rectangle.</summary>
  Task,

  /// <summary>Where ways part or meet: a diamond.</summary>
  Gateway,

  /// <summary>Where it begins: a thin circle.</summary>
  StartEvent,

  /// <summary>Where it ends: a thick circle.</summary>
  EndEvent,

  /// <summary>What happens on the way: a double circle.</summary>
  IntermediateEvent,

  /// <summary>Who takes part: a band with lanes in it.</summary>
  Pool,

  /// <summary>Who does what: a band with the elements in it.</summary>
  Lane,

  /// <summary>Work with a process of its own: a rounded rectangle with a plus.</summary>
  SubProcess,
}

/// <summary>How a gateway decides.</summary>
public enum DiagramGatewayType {
  /// <summary>One of the ways: a cross.</summary>
  Exclusive,

  /// <summary>One or more of the ways: a circle.</summary>
  Inclusive,

  /// <summary>All of the ways: a plus.</summary>
  Parallel,

  /// <summary>The way of what happens first: two circles.</summary>
  EventBased,

  /// <summary>A rule of its own: a star.</summary>
  Complex,
}
