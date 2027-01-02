# GraphView

> An owner-drawn node/port/edge diagram: cards with input and output ports, directed edges as splines, orthogonal or straight lines with arrowheads and labels, and collapsible groups. Users select by click or rubber band, drag nodes, wire ports by dragging from one to a compatible one, delete with the Delete key, zoom with the wheel, pan, and find their way with a minimap. Placement is pluggable through `IGraphLayout`. For workflow editors, node-based processing and dependency viewers.

`Hawkynt.NativeForms.GraphView` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var graph = new GraphView { Dock = DockStyle.Fill, ShowMinimap = true };

var source = graph.Nodes.Add("src", "Read file", new PointF(20, 40));
var bytes = source.Ports.AddOutput("bytes", "byte[]");

var decode = graph.Nodes.Add("dec", "Decode", new PointF(260, 40));
var input = decode.Ports.AddInput("data", "byte[]");
decode.Ports.AddOutput("image", "Image");
decode.BodyText = "PNG, JPEG, BMP";

graph.Edges.Add(bytes, input).Label = "stream";

// Only same-typed ports connect (this is also the default rule):
graph.CanConnect = (output, input) => output.TypeTag == input.TypeTag;
graph.EdgeCreated += (_, e) => Console.WriteLine($"{e.Edge.Source.Title} -> {e.Edge.Target.Title}");
graph.NodeActivated += (_, e) => OpenEditorFor(e.Node);

// Trace a path: the rest dims.
graph.HighlightPath([source, decode], [graph.Edges[0]]);
```

A graph without ports (a call or type graph) joins nodes directly with `graph.Edges.Add(nodeA, nodeB)`;
such edges leave and enter through the side of the card that faces the other end.

## Model

| Type | What it is |
|---|---|
| `GraphNode` | `Id`, `Title`, `Icon` (an icon in the header, 16 units scaled by the zoom: pixel for pixel, enlarged by whole factors nearest-neighbour, reduced smoothly), `Accent`, `BodyText`, `Ports`, `Position`, `Size` (empty = automatic), `Group`, `ToolTipText`, `Tag`, `Selected`, `IsHighlighted`, `IsVisible`, `Bounds`, `GetPortLocation(port)`. |
| `GraphPort` | `Name`, `Direction` (`Input` on the left, `Output` on the right), `TypeTag`, `Multiplicity` (`Multiple`, `Single`), `ToolTipText`, `Tag`, `Node`. |
| `GraphEdge` | `Source`/`Target` nodes, `SourcePort`/`TargetPort` (or `null`), `Label`, `LineStyle` (`DashStyle.Solid`/`Dash`/`Dot`), `Arrowheads` (`Target`, `Source`, `Both`, `None`), `Color`, `Route` (bend points), `ToolTipText`, `Tag`, `Selected`, `IsHighlighted`. |
| `GraphGroup` | `Id`, `Title`, `Parent` (nesting), `Color`, `IsCollapsed`, `Tag`, `Bounds`. Members are the nodes whose `Group` it is; a collapsed group is one box and edges to its members end there. |

Positions and sizes are value types in graph units: logical pixels at 100 % zoom.

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AllowNodeDrag` | `bool` | `true` | Whether the user may drag nodes. |
| `CanConnect` | `Func<GraphPort, GraphPort, bool>?` | `null` | Decides whether an output may be wired to an input (output first). `null` uses `DefaultCanConnect`. |
| `ContentBounds` | `RectangleF` | — | The bounds of every visible node and group. |
| `DefaultNodeWidth` | `float` | `160` | The width of nodes without an explicit `Size`. |
| `EdgeRouting` | `GraphEdgeRouting` | `Spline` | How edges without a layout route are drawn: `Spline`, `Orthogonal`, `Straight`. |
| `Edges` / `Groups` / `Nodes` | collections | empty | The model. Removing a node removes its edges. |
| `EmptySpaceDrag` | `GraphEmptySpaceDrag` | `Pan` | What a left-drag on empty space does: `Pan` (Shift/Ctrl+drag draws a band) or `Select` (the middle button pans). |
| `FocusedNode` | `GraphNode?` | `null` | The node the arrow keys and Enter work on. |
| `GraphLayout` | `IGraphLayout?` | `null` | The placement algorithm `ApplyGraphLayout` runs; without one nodes keep their positions. |
| `IsHighlightActive` | `bool` | `false` | Whether a `HighlightPath` emphasis is on. |
| `MaxZoom` / `MinZoom` | `double` | `4` / `0.05` | The zoom range. |
| `PanOffset` | `PointF` | `0, 0` | Where graph point (0, 0) is in the client area, in device pixels. |
| `ReadOnly` | `bool` | `false` | Forbids drawing and deleting edges and nodes (moving stays allowed). |
| `SelectedEdges` / `SelectedNodes` | lists | — | Snapshots of the selection. |
| `ShowMinimap` | `bool` | `false` | Draws an overview in the bottom-right corner; click or drag in it to move the view. |
| `VisibleGraphBounds` | `RectangleF` | — | The part of the graph on screen. |
| `Zoom` | `double` | `1` | The scale; setting it zooms about the centre. |

### Methods

| Name | Description |
|---|---|
| `ApplyGraphLayout()` | Runs `GraphLayout` and adopts its node positions and edge routes; group frames follow their members. |
| `CanConnectPorts(a, b)` / `ConnectPorts(a, b)` | Checks, or performs exactly like a drag, a connection between two ports in either order. |
| `CenterOn(PointF)` | Pans so a graph point is in the middle. |
| `ClearHighlight()` | Ends the emphasis. |
| `ClearSelection()` / `SelectAll()` | Selection helpers (Ctrl+A selects all). |
| `DefaultCanConnect(output, input)` | The default rule: type tags equal (or one `null`), not joined yet, `Single` ports free. Compose it into your own `CanConnect`. |
| `DeleteSelection()` | What the Delete key does: raises `SelectionDeleting`, then removes the selected nodes (with their edges) and edges. |
| `EnsureVisible(node)` | Pans the least distance that shows the node. |
| `FitToContent()` | Fits the whole graph into the view, never above 100 % (Ctrl+0). |
| `GraphToClient(PointF)` / `ClientToGraph(PointF)` | Coordinate mapping. |
| `HighlightPath(nodes, edges)` | Emphasizes a path and dims the rest. |
| `HitTest(Point)` | What is under a client point: `GraphHitTestInfo` with `Area` (`Node`, `Port`, `Edge`, `Group`, `Minimap`, `None`) and the item. |
| `ZoomAt(double, Point)` | Zooms keeping the graph point under a client pixel fixed. |

### Events

| Name | Description |
|---|---|
| `EdgeActivated` | An edge was double-clicked. |
| `EdgeCreated` | An edge the user drew (or `ConnectPorts` asked for) was added. |
| `EdgeCreating` | Before that edge is added; set `Cancel`, or edit `e.Edge` (label, style). |
| `NodeActivated` | A node was double-clicked, or Enter pressed on the `FocusedNode`. |
| `NodesMoved` | The user dragged nodes; carries the nodes and the offset. |
| `SelectionChanged` | Nodes or edges became selected or unselected. |
| `SelectionDeleting` | Before the Delete key removes the selection; cancellable. |
| `ViewportChanged` | The zoom or the pan changed. |

## Layout

`IGraphLayout.Arrange(GraphLayoutGraph)` sees three arrays of value types and nothing of the control:
`GraphLayoutNode` (`Key`, `Size`, `Position` in and out, `Group`), `GraphLayoutEdge` (`Source`, `Target`,
port offsets, `Route` out) and `GraphLayoutGroup` (`Key`, `Parent`, `Bounds` out). An algorithm can
therefore run and be tested headlessly, and serve a graph that is not in a `GraphView` at all.

### LayeredGraphLayout

The shipped layout arranges a directed graph in ranks (Sugiyama style), which suits call, type, data
flow and dependency graphs:

```csharp
graph.GraphLayout = new LayeredGraphLayout {
  Direction = LayeredGraphDirection.LeftRight, // ports sit on the left and right of a card
  EdgeRouting = LayeredEdgeRouting.Spline,
  Incremental = true,                          // keep what the user has seen while they edit
};
graph.ApplyGraphLayout();
graph.FitToContent();
```

| Property | Default | Description |
|---|---|---|
| `Direction` | `TopDown` | `TopDown`, `BottomUp`, `LeftRight` or `RightLeft`: where edges point. |
| `EdgeRouting` | `Spline` | `Spline`: a bend point per rank an edge crosses, which the view smooths; `Orthogonal`: axis-parallel segments that turn halfway between ranks (set the view's `EdgeRouting` to `Orthogonal` too). |
| `NodeSeparation` / `EdgeSeparation` / `RankSeparation` | `50` / `20` / `50` | Gaps between nodes, between edges, and between ranks. |
| `ClusterPadding` / `ClusterHeader` | `16` / `24` | Room kept around a group's members and above them for its title. |
| `Margin` | `20` | Where the drawing starts. |
| `Incremental` | `false` | Nodes laid out before (matched by `Key`) keep their layer and their order relative to each other; new nodes are fitted in. `Reset()` forgets. |

The pipeline: cycles are broken by reversing a greedy feedback arc set (Eades, Lin, Smyth); ranks come
from network simplex (Gansner et al.); crossings are reduced by alternating weighted-median sweeps,
each followed by adjacent exchanges, with a pass that makes things worse undone; x coordinates come
from Brandes-Köpf. Small graphs get several searches from both ends, exchanges that also try swaps of
no gain to get off plateaus, and sifting (each node tries every place in its rank); large ones get
one search with plain exchanges, which keeps them in budget. The result is deterministic.
Ports count: an edge's median uses where its port sits on the node, so wires leave a card in port
order. Groups become clusters: their members stay together, nested groups nest, and other nodes keep
out of the frame. `Arrange` writes `GraphLayoutGroup.Bounds` (members plus padding and title); the
view draws frames around the members anyway. Self-loops get no route.

In incremental mode an edge between two known nodes that now points against their remembered layers
cannot be honoured; the layout then starts from scratch for that call.

The budget is 200 ms for 1 000 nodes with 2 000 edges; `NativeForms.Benchmarks` gates it
(`scale.layeredLayout1000x2000`).

**Sourcing.** The pipeline is converted from [Dagre](https://github.com/dagrejs/dagre) 0.8.5 (MIT; see
`NativeForms.Core/THIRD-PARTY-NOTICE.Dagre.txt`). [MSAGL](https://github.com/microsoft/automatic-graph-layout)
(MIT) is the second reference and the oracle: the ordering search follows MSAGL's (weighted median,
exchanges, undoing worse passes; `THIRD-PARTY-NOTICE.MSAGL.txt`), and `LayeredGraphLayoutOracleTests`
lays out a set of reference graphs with both and requires our crossing count to stay within 10 % of
MSAGL's. Sifting, port-aware medians, cluster padding, orthogonal routes and incremental mode are
additions. ELK (Eclipse Layout Kernel) is EPL-2.0
without a secondary licence, so no ELK code is used.

## Interaction

- **Select:** click; Ctrl+click toggles, Shift+click adds; a click on empty space clears. A band selects
  every node it touches (Shift adds, Ctrl toggles).
- **Move:** drag a node; every selected node moves with it, and the routes of their edges are dropped.
  Dragging a group header moves the whole group. Escape during a drag puts the nodes back.
- **Connect:** drag from a port. The pointer pulls a dashed curve; a compatible port under it is ringed in
  the accent colour, an incompatible one in the disabled colour; releasing on a compatible port raises
  `EdgeCreating` and `EdgeCreated`.
- **View:** the wheel zooms about the pointer (on Windows a touchpad pinch arrives as Ctrl+wheel and
  zooms the same way); a drag on empty space or with the middle button pans; `+`/`-` zoom, Ctrl+0 fits.
- **Keyboard:** the arrows move the focused node to the neighbour along an edge that lies best in that
  direction, Enter activates it, Delete removes the selection, Escape cancels a drag or ends a highlight.
- **Context menu:** a right-click selects the item under the pointer first, so the control's
  `ContextMenuStrip` acts on it; `HitTest` tells what it was.
- **Tips:** nodes and edges show their `ToolTipText`; ports show theirs, or their name and type tag.

## Notes

- Painting is virtualized: only nodes, edges and group frames that touch the visible region are drawn,
  so 5 000 nodes stay interactive, and a repaint, a pan frame included, allocates nothing.
- Far out the cards drop their text (below about 4.5 pt) and then become tinted blocks.
- Text is drawn in the control's font scaled by the zoom and rounded to half points, so a backend's
  font cache sees a bounded set of sizes.
- Edges are drawn with `IGraphics.DrawBezier`/`DrawPolyline`, which every shipped backend draws as one
  anti-aliased native path (GDI+ on Win32, Cairo on GTK, Core Graphics on Cocoa).
- High-contrast themes get solid fills instead of tints.

## Differences from WinForms

No equivalent.
