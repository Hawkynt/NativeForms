# DiagramControl

> An owner-drawn diagram in its own package: Sankey, chord, arc, network, tree, dendrogram and flow chart, the twelve diagrams of UML, entity relationship and data flow, the C4 model, Git graphs, requirements, blocks, racks, networks, packets, registers and waveforms, circle packing, organizations, mind maps, work breakdown, Venn, fishbone, decision trees, matrix, SWOT, journeys, BPMN and Kanban, each laid out from the data it is given. The reader zooms, pans, points and selects. For showing how things flow, depend and belong together; to let the user edit a graph, use [GraphView](graphview.md).

`Hawkynt.NativeForms.Diagrams.DiagramControl` · package: `Hawkynt.NativeForms.Diagrams` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms.Diagrams;

var diagram = new DiagramControl { Dock = DockStyle.Fill, DiagramType = DiagramType.Sankey, Title = "Energy" };
diagram.SankeyLinks.Add(new DiagramSankeyLink("Gas", "Power plants", 26));
diagram.SankeyLinks.Add(new DiagramSankeyLink("Gas", "Heating", 31));
diagram.SankeyLinks.Add(new DiagramSankeyLink("Power plants", "Homes", 12));

diagram.SelectionMode = DiagramSelectionMode.Multiple;
diagram.ElementClicked += (_, e) => Console.WriteLine(e.Element);
```

`DiagramControl` lives in a package of its own: `dotnet add package Hawkynt.NativeForms.Diagrams`. It does not need
the chart package. The designer lists it in the toolbox under *Data & visualization*.

## Types and their data

| `DiagramType` | Reads | Drawn as |
|---|---|---|
| `Sankey` | `SankeyLinks` (`Nodes` for labels, colours and groups) | Ribbons as wide as their value between columns of nodes. A link that closes a circle runs back. |
| `Chord` | `SankeyLinks`, `Nodes` | Members on a ring, as large as what they exchange, with a ribbon per link. A name that finds no room is left to the tip. |
| `Arc` | `Edges`, `Nodes` | Nodes on a line in the order they were added, edges as arcs above it. |
| `Network` | `Edges`, `Nodes` | Circles sized by `Size` that push each other apart while their edges hold them. The same data always gives the same picture. |
| `Tree` | `HierarchyNodes` | Boxes level by level. `TreeRenderer.Orientation` turns it. |
| `Dendrogram` | `HierarchyNodes` | Right-angled branches, all leaves in one column. |
| `FlowChart` | `Nodes`, `Edges` | Shapes in the direction of the arrows, from the first node added; what leads back runs back. `FlowChartRenderer.Direction` turns it. |
| `ClassDiagram` | `ClassNodes`, `ClassRelations` | Classes with fields and methods; a base stands above what derives from it, a whole above its parts. |
| `ObjectDiagram` | `ClassNodes`, `ClassRelations` | Objects as `id : ClassName`; the `Type` of a field is its value. |
| `SequenceDiagram` | `Lifelines`, `Messages`, `Activations` | Messages by their `SequenceNumber`; create, destroy, found, lost and self calls. The stereotype `actor` draws a person. |
| `StateDiagram` | `Nodes`, `Edges` | States with initial, final, history, choice, junction, entry and exit symbols from `Shape`. |
| `ActivityDiagram` | `Nodes`, `Edges`, `Swimlanes` | Actions, decisions, forks, signals. A node stands in the lane its `Group` names. |
| `InteractionOverview` | `Nodes`, `Edges` | Interactions as `ref` frames in their order. |
| `CommunicationDiagram` | `Nodes`, `Edges` | Objects and messages, numbered in the order of `Edges`. |
| `UseCaseDiagram` | `Actors`, `UseCases`, `Edges` | People left, other systems right, a frame per `SystemBoundary`. An edge labelled `include` or `extend` is dashed. |
| `ComponentDiagram` | `Components`, `Edges` | Components with balls for provided and sockets for required interfaces. |
| `DeploymentDiagram` | `DeploymentNodes`, `Components`, `Edges` | Boxes in space, nested by `ParentId`, with their `ArtifactIds` inside. |
| `PackageDiagram` | `Packages`, `Edges` | Folders, nested by `ParentId` or `ContainedElements`. |
| `TimingDiagram` | `Signals`, `Lifelines`, `Activations` | Digital, clock, analog and bus signals over one axis; a lifeline is up during its activations. |
| `EntityRelationship` | `Entities`, `Relationships` | Tables with PK, FK and U marks, `*` for not null, crow's feet at the ends. |
| `DataFlow` | `DataFlowElements`, `Edges` | Numbered processes, open data stores, external entities. |
| `C4Context` | `Nodes`, `Edges` | People (`Group` is `Person`, or the shape `Actor`) and systems with their `Description`. |
| `C4Container` | `Nodes`, `Edges` | Applications and stores (shape `Cylinder`), with a dashed frame around those of one `Group`. |
| `C4Component` | `Nodes`, `Edges` | Components; `Group` is the technology, written as `[…]`. |
| `C4Deployment` | `Nodes`, `Edges` | Containers in the machine their `Group` names, from left to right. `C4DeploymentRenderer.Direction` turns it. |
| `Gitgraph` | `GitCommits`, `GitBranches` | Commits from left to right in the order they were added, a row and colour per branch, tags above. |
| `Requirement` | `Requirements`, `RequirementRelations`, `Nodes` | Requirements with id, text, risk and verification above what satisfies or verifies them. |
| `BlockDiagram` | `Nodes`, `Edges` | Blocks from left to right; without edges in a grid. `BlockDiagramRenderer.Direction` turns it. |
| `RackDiagram` | `Racks`, `RackDevices` | Racks on one floor, unit 1 at the bottom; devices of one `DeviceType` share a colour. Two in one unit share its width. |
| `NetworkTopology` | `Nodes`, `Edges` | Devices as symbols, from `Shape` or, without one, from a word such as *router* or *PC* in the name. `NetworkTopologyRenderer.Arrangement` picks star, ring, mesh, full mesh, bus, tree or hybrid. |
| `PacketDiagram` | `PacketFields` | Fields one after the other in rows of `PacketDiagramRenderer.BitsPerRow`; a field of many rows is cut short. |
| `ByteField` | `ByteFields` | Fields over their bits; `ByteFieldRenderer.HighestBitFirst` turns the order round. |
| `Waveform` | `Signals` | The signals of `TimingDiagram` alone. |
| `CirclePacking` | `HierarchyNodes` | Circles in circles, a leaf as large as its `Value`; the legend names the top groups. |
| `OrgChart` | `HierarchyNodes` | Boxes of one size, joined at right angles. `OrgChartRenderer.Orientation` turns it. |
| `MindMap` | `HierarchyNodes` | The root in the middle, its branches right and left of it or on rings (`MindMapRenderer.RingRadius`), a colour for each. |
| `WBS` | `HierarchyNodes` | The first level side by side, all below in a column, numbered 1, 1.1, 1.1.1. |
| `Fishbone` | `HierarchyNodes` | The root is the effect at the head, its children the bones, all below them causes. `FishboneRenderer.BoneAngle` leans the bones. |
| `DecisionTree` | `HierarchyNodes` | Diamonds for what has children, boxes for outcomes; `Value` is the probability on the way to a node, 0.25 for 25 %. `DecisionTreeRenderer.Orientation` turns it. |
| `VennDiagram` | `Sets`, `SetIntersections` | Circles that overlap. Once an intersection has a `Value`, circles and overlaps are as large as their values. |
| `Matrix` | `MatrixItems`, `Quadrants` | Circles at `X` and `Y` (percent, from the lower left) in four quarters; the first quadrant element names quarters and axes. |
| `SWOT` | `MatrixItems`, `Quadrants` | Four lists; `X` below 50 is left, `Y` from 50 up is above. |
| `JourneyMap` | `JourneyStages` | Stages by `Order` with their actions, the `Score` of each, and the curve of the averages. |
| `BPMN` | `BPMNElements`, `Edges` | Tasks, events and gateways from left to right in the lanes and pools their `LaneId` names; flows between pools, or to a pool, are dashed. The height in `Position` orders pools and lanes; without them it places the elements. |
| `Kanban` | `KanbanColumns`, `KanbanCards` | Columns by `Order` with count and `WipLimit`; one over its limit has a red frame and a `!`. |

An id that only edges or links name gets a node of that name. In a hierarchy a child names its parent in `ParentId` or
stands in the parent's `Children`; a node whose parent is missing becomes a root.

## Model

| Type | What it is |
|---|---|
| `DiagramNode` | `Id`, `Label` (`null` shows the id), `Size`, `Color`, `Group` (nodes of a group share a colour, which the legend names), `Shape`, `Description` (C4), `Position` (percent of the plot, 0 to 100; empty lets the diagram place it), `Tag`. |
| `DiagramEdge` | `Source`, `Target`, `Weight` (thickness), `Directed` (arrowhead), `Label`, `Color`, `Tag`. |
| `DiagramSankeyLink` | `Source`, `Target`, `Value`, `Label`, `Color`, `Tag`. |
| `DiagramHierarchyNode` | `Id`, `Label`, `ParentId`, `Children`, `Value`, `Color`, `Tag`. |
| `DiagramClassNode`, `DiagramClassMember`, `DiagramClassRelation` | A class with `Fields` and `Methods`; a relation of a `DiagramRelationType` with label and multiplicities. |
| `DiagramLifeline`, `DiagramMessage`, `DiagramActivation` | Who takes part, what is sent (`DiagramMessageType`), when a lifeline is busy. |
| `DiagramActor`, `DiagramUseCase`, `DiagramSwimlane`, `DiagramComponent`, `DiagramDeploymentNode`, `DiagramPackage` | The boxes of the other UML diagrams. |
| `DiagramSignal`, `DiagramSignalTransition` | A signal and its levels over time. |
| `DiagramEntity`, `DiagramEntityAttribute`, `DiagramRelationship`, `DiagramDataFlowElement` | Tables, columns and cardinalities; the parts of a data flow. |
| `DiagramGitCommit`, `DiagramGitBranch` | A commit with branch, `ParentIds`, `DiagramGitCommitType` and tag; the order and colour of a branch. |
| `DiagramRequirement`, `DiagramRequirementRelation` | What is asked for, and what a `DiagramRequirementRelationType` ties to it. |
| `DiagramRack`, `DiagramRackDevice` | A rack and its units; a device from its lowest unit upwards. |
| `DiagramPacketField`, `DiagramByteField` | A field by its length, and one by its first and last bit. |
| `DiagramSet`, `DiagramSetIntersection` | A set with its `Size`, and what the sets of some ids share. |
| `DiagramQuadrant`, `DiagramMatrixItem` | Names and colours of four quarters and their axes; an item by two measures. |
| `DiagramJourneyStage`, `DiagramJourneyAction` | A stage and its `Actions`: who does what, and how it feels from -2 to 2. |
| `DiagramBPMNElement` | A task, sub-process, event, gateway (`DiagramGatewayType`), lane or pool. |
| `DiagramKanbanColumn`, `DiagramKanbanCard` | A column with its limit, and a card with its assignee. |

A changed property or collection shows with the next paint; several changes lay out once.

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `DiagramType` | `DiagramType` | `Network` | How the data is drawn. |
| `CustomRenderer` | `DiagramRenderer?` | `null` | Draws this control in place of the type's renderer. |
| `Title`, `Subtitle` | `string` | empty | Headings, with `TitleFont`, `SubtitleFont`, `TitleColor`, `SubtitleColor`. |
| `ColorPalette` | `DiagramColorPalette` | `Default` | `Default` follows the theme's accent (pure colours in high contrast); `Pastel`, `Bright`, `Dark`, `Monochrome`, `Category10`, `Category20`, `Tableau10`, `Material`, or `Custom` with `CustomColors`. |
| `ShowLegend`, `LegendPosition` | `bool`, `DiagramLegendPosition` | `true`, `Right` | The legend names the groups; without groups there is none. |
| `EnableTooltips`, `TooltipTrigger` | `bool`, `DiagramTooltipTrigger` | `true`, `Hover` | Names the element under the pointer with its value. |
| `SelectionMode` | `DiagramSelectionMode` | `None` | `Single`, or `Multiple` with Ctrl. |
| `SelectedElements`, `HoveredElement` | | | What is selected and pointed at. |
| `EnableZoom` | `bool` | `true` | Whether wheel, keys and indicator zoom. |
| `ZoomLevel`, `MinZoom`, `MaxZoom`, `ZoomStep` | `float` | 1, 0.1, 10, 0.1 | 1 fits the picture into the plot. |
| `PanOffset`, `IsUserZoomed` | | | How far the picture was dragged, and whether it is off its fitted place. |
| `ShowZoomIndicator`, `ShowZoomSlider`, `ZoomIndicatorPosition` | | `false`, `true`, `BottomRight` | The zoom in a corner of the plot: buttons, a logarithmic slider with a mark at 100 %, and the number, which takes a typed zoom. |
| `EnableAnimation`, `AnimationStyle`, `AnimationDuration` | | `false`, `Grow`, 500 | How the picture appears; nothing moves where the desktop asks for reduced motion or in lite mode. |
| `DiagramPadding`, `PlotAreaBackground`, `PlotAreaBorderColor`, `PlotAreaBorderWidth` | | 10, theme, theme, 1 | The frame of the plot. |

### Methods

| Name | Description |
|---|---|
| `HitTest(x, y)` | The element under a point (relations and messages count as edges), or legend, title and plot. |
| `ZoomAt(zoom, point)` | Zooms and keeps what is at the point there. |
| `ResetZoom()`, `ZoomToFit()` | Fits the whole picture again. |
| `Animate()` | Shows the picture in motion again. |
| `IsSelected`, `SetSelected`, `ClearSelection` | The selection by code. |
| `Clear()` | Removes all data. |
| `DrawTo(IGraphics)` | Draws the diagram elsewhere, for instance onto a printed page. |

### Events

`NodeClicked`, `EdgeClicked`, `LinkClicked`, `ElementClicked`, `NodeHovered`, `EdgeHovered`, `ElementHovered`,
`SelectionChanged`, `ZoomChanged`. Each is raised through a `protected virtual` method (`OnNodeClicked`, …) a derived control
can override or call.

## Mouse and keyboard

| Input | Does |
|---|---|
| Wheel | Zooms about the pointer. |
| Drag with the middle button; with the left one once zoomed or panned | Moves the picture. |
| Click | Selects as `SelectionMode` says and raises the click events. |
| `+`, `-` | Zoom about the middle. |
| Ctrl+`0` | Fits the picture again. |
| Arrow keys | Move the picture once it is zoomed. |

## A diagram type of your own

```csharp
sealed class Steps : DiagramRenderer {
  public override DiagramType DiagramType => DiagramType.FlowChart;

  public override void Layout(DiagramLayoutContext context) {
    var x = 0f;
    foreach (var node in context.Diagram.Nodes) {
      var size = context.Measure(node.Label ?? node.Id);
      var box = new RectangleF(x, 0, size.Width + 20, size.Height + 12);
      context.Scene.Element = node;                       // what it draws can be pointed at and selected
      context.Scene.Rounded(box, 6, context.Tint(context.ColorOf(node)), context.ColorOf(node));
      context.Scene.Text(node.Label ?? node.Id, context.Font, context.Ink, box);
      x = box.Right + 24;
    }
  }
}

diagram.CustomRenderer = new Steps();
```

The built-in renderers take their options the same way:

```csharp
diagram.CustomRenderer = new NetworkTopologyRenderer { Arrangement = NetworkLayout.Tree };
```

Sizes are the least a node gets: a longer text makes it larger, so none is cut.

| Renderer | Options |
|---|---|
| `SankeyRenderer` | `NodeWidth`, `NodePadding` |
| `ChordRenderer` | `GroupGap` |
| `NetworkRenderer` | `MinNodeSize`, `MaxNodeSize` (radii) |
| `OrgChartRenderer` | `Orientation`, `NodeWidth`, `NodeHeight`, `LevelGap`, `SiblingGap` |
| `MindMapRenderer` | `RingRadius`, `RingGap`: thoughts on rings instead of to the right and left |
| `WBSRenderer` | `NodeWidth`, `NodeHeight`, `LevelGap`, `PartGap` |
| `DecisionTreeRenderer` | `Orientation`, `DecisionSize`, `NodeWidth`, `NodeHeight` |
| `FishboneRenderer` | `BoneAngle` |
| `StateDiagramRenderer`, `ActivityDiagramRenderer`, `ComponentDiagramRenderer`, `DeploymentDiagramRenderer`, `PackageDiagramRenderer` | `NodeWidth`, `NodeHeight` |
| `UseCaseDiagramRenderer` | `NodeWidth`, `NodeHeight`, `ActorHeight` |
| `ClassDiagramRenderer` | `NodeWidth`, `HeaderHeight`, `RowHeight` |
| `SequenceDiagramRenderer` | `HeaderHeight`, `LifelineSpacing`, `MessageSpacing` |
| `TimingDiagramRenderer` | `RowHeight` |

Set them before the first paint; to change one later set `CustomRenderer` again.

Coordinates are 1/96 inch before zoom. A renderer that does not read `context.Viewport` draws at its natural size: the
control centres the picture and makes it smaller until it fits. One that does is asked again when the control is resized.

## Notes

- The layout runs once per change of data or theme, not per paint. Zoom, pan, hover and animation replay the stored
  picture, which allocates nothing.
- The Sankey layout is converted from d3-sankey, the network from d3-force, the flow chart uses
  [`LayeredGraphLayout`](graphview.md) (Dagre) and routes its edges itself.
- Circle packing and the circles of a Venn diagram are the same source as in the chart package, compiled into both;
  neither package needs the other.
- The network compares all pairs of nodes; a thousand nodes take a noticeable moment.

## Differences from FrameworkExtensions

The importer converts `DiagramControl` of `FrameworkExtensions.System.Windows.Forms` to this control and swaps the package.
Types and members keep their names, except:

| FrameworkExtensions | NativeForms |
|---|---|
| `NetworkData.Nodes`, `.Edges` | `Nodes`, `Edges` |
| `DiagramNodeShape.Custom` | `Actor`: the original draws a person there |
| `node.Fields = list` and the other lists of the data | `node.FieldList = list`, an extension member; adding to `Fields` works as before |
| `DiagramRenderer`, `DiagramRenderContext` of an own renderer | `GraphicsDiagramRenderer`, `GraphicsDiagramRenderContext` of `Hawkynt.NativeForms.Diagrams.WinForms`: the same members over a GDI+ `Graphics` |
| `ToImage`, `SaveAsImage` | extension members of `Hawkynt.NativeForms.WinForms` for every owner-drawn control |
| `NodeWidth`, `LevelSpacing` and the other sizes of a built-in renderer | the same names on the renderers of `Hawkynt.NativeForms.Diagrams.WinForms` |
| `MindMapDiagramRenderer.MinRadius`, `.RadiusIncrement` | the same names, on rings as in the original; new code sets `RingRadius` and `RingGap` of `MindMapRenderer` |
| `new DiagramNodeCollection(diagram)` and a class that derives from such a collection | `DiagramList<DiagramNode>` of `Hawkynt.NativeForms.Diagrams.WinForms`: as in the original a list of its own that repaints the diagram and is not shown |
| `ElementClicked` with an object of the application's own | `e.Subject`, an extension member; `e.Element` where the code asks for one of the diagram's own types |
