# ToolStripPanel

> A panel that keeps tool strips in rows: strips stand side by side at the offsets they ask for, rows stack across
> the panel, the panel is exactly as thick as its rows, and a vertical panel turns its tool strips.

`Hawkynt.NativeForms.ToolStripPanel` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var top = new ToolStripPanel { Dock = DockStyle.Top };     // horizontal: rows top to bottom
var left = new ToolStripPanel { Dock = DockStyle.Left };   // vertical: columns left to right
form.Controls.AddRange(left, top);

var file = new ToolStrip(new ToolStripButton("New"), new ToolStripButton("Open"));
var edit = new ToolStrip(new ToolStripButton("Cut"), new ToolStripButton("Copy"));
top.Join(file);                      // first row, at its start
top.Join(edit, 200, 0);              // the row at (200, 0), 200 px in
left.Join(new ToolStrip(new ToolStripButton("Pen")), 0);   // turns vertical
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Orientation` | `Orientation` | `Horizontal` | The way the rows run. `Dock = Left`/`Right` makes it `Vertical`, any other dock `Horizontal`. A change flips `RowMargin` and turns the tool strips in the panel. |
| `RowMargin` | `Padding` | `3, 0, 0, 0` | The space around each row; a row whose first strip stretches (a `MenuStrip`) has no margin at its ends. |
| `Rows` | `ToolStripPanelRow[]` | — | The rows, first first, as a copy. |
| `Locked` | `bool` | `false` | No strip of the panel can be moved by its grip, nor dragged into it. |
| `RenderMode` | `ToolStripRenderMode` | `ManagerRenderMode` | Which renderer paints the background; `Custom` cannot be set (assign `Renderer`). |
| `Renderer` | `ToolStripRenderer` | the mode's | The renderer of the background; assigning one makes `RenderMode` `Custom`. |
| `AutoSize` | `bool` | `true` | Sizes the panel to its rows: as thick as they are together (nothing while it holds no strip), as long as the longest. |

### Methods

| Method | Description |
|---|---|
| `Join(ToolStripBase)` | Joins the strip to the first row, at its start (a new row when there is none). |
| `Join(ToolStripBase, int row)` | Joins it at the end of that row, or a new last row when there is no such row; a negative row throws. |
| `Join(ToolStripBase, Point)` / `Join(ToolStripBase, int x, int y)` | Joins it at that client point: into the row there at that offset, or a new row before or after the others. A strip of another parent moves here. |
| `PointToRow(Point)` | The row at the client point, its margin included, or `null`. |
| `BeginInit()` / `EndInit()` | Strips added in between join their rows at their locations on `EndInit`, as a designer file sets them up. |

### Events

| Event | Description |
|---|---|
| `RendererChanged` | After `Renderer` or `RenderMode` changed; `OnRendererChanged(EventArgs)` raises it after handing the panel to the renderer's `InitializePanel`. |

## ToolStripPanelRow

A row (a column of a vertical panel). `Bounds` (panel coordinates, without the margin), `DisplayRectangle` (less
the `Padding`), `Controls` (the strips, first first), `Margin` (the panel's `RowMargin` until set), `Padding`,
`Orientation` (the panel's), `ToolStripPanel`, `LayoutEngine` (the panel's rafting) and `CanMove(ToolStripBase)`
(false while the panel is locked). The protected `OnBoundsChanged`, `OnControlAdded`, `OnControlRemoved`,
`OnLayout` and `OnOrientationChanged` are called as the panel arranges it. Disposing a row takes it out of its
panel; its strips join rows again at their locations. The panel's `ToolStripPanel.ToolStripPanelRowCollection`
holds the rows (`Add`, `AddRange`, `Insert`, `Remove`, `RemoveAt`, `Clear`, `Contains`, `IndexOf`, `CopyTo`, the
indexer); a row taken out lets its strips go the same way.

## Notes

- **The layout.** Each strip keeps the offset along its row it asked for (its location, a `Join` point), unless
  the strip before it reaches further, so a strip pushed along by a neighbour springs back when the neighbour
  leaves. When a row is too short the gaps close from the end, then the last strips shrink and send their items to
  the overflow. A tool strip takes its items' length and one row of items' thickness; a `MenuStrip` or
  `StatusStrip` stretches across what the other strips leave.
- **Joining.** Adding a strip to `Controls` joins the row at its `Location`; moving a strip in code (`Location`)
  moves it to the row there; removing it or hiding the last strip of a row gives the room back. Only strips go into
  a panel: adding another control throws `NotSupportedException`.
- **The grip.** A `ToolStrip` in a panel shows its grip unless `GripStyle` was set; outside one it hides it.
- **Dragging by the grip.** Over the grip the pointer turns into the move cursor. Dragging it (past a few pixels;
  `BeginDrag` then, `EndDrag` on release) moves the strip with the pointer: along its row, pushing the next strip
  along and swapping with it past its middle, and into the row under the pointer, or a new row before or after the
  others. Released over another panel of the form (within 10 px of it, so an empty panel takes a strip too), the
  strip joins that panel there and turns with it; released elsewhere it stays where the drag left it. The strip
  changes panels on release only. A locked panel neither lets its strips go nor takes others.
- **Painting.** `Renderer.DrawToolStripPanelBackground` paints the background with `ToolStripPanelRenderEventArgs`
  (`Graphics`, `ToolStripPanel`, `Handled`); a renderer that sets `Handled` keeps the panel from painting its own.
  The professional renderer with a colour table of its own fills `ToolStripPanelGradientBegin`→`End`.
- Tracked in [docs/PRD.md](../PRD.md) §7.6 (#349).

## Differences from System.Windows.Forms.ToolStripPanel

- `Join` and `CanMove` take any strip (`ToolStripBase`), so a `MenuStrip` or `StatusStrip` joins as in WinForms,
  where those derive from `ToolStrip`.
- `Join(strip, row)` joins at the end of the row; WinForms aims at a point at the row's lower edge.
- Rows do not refuse a strip for want of room: the strips of a full row shrink instead.
