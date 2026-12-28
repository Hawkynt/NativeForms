# ToolStripContainer

> A container with a tool strip panel on each edge and a content panel filling the rest: tool strips dock into
> the edge panels, in rows, and the content panel takes what they leave.

`Hawkynt.NativeForms.ToolStripContainer` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var container = new ToolStripContainer { Dock = DockStyle.Fill };
form.Controls.Add(container);

container.TopToolStripPanel.Join(new ToolStrip(new ToolStripButton("New"), new ToolStripButton("Open")));
container.LeftToolStripPanel.Join(new ToolStrip(new ToolStripButton("Pen")));   // turns vertical
container.ContentPanel.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true });
container.BottomToolStripPanelVisible = false;
```

## API

| Member | Description |
|---|---|
| `ContentPanel` | The `ToolStripContentPanel` that fills what the edge panels leave; the container's controls go here. |
| `TopToolStripPanel` / `BottomToolStripPanel` | Horizontal `ToolStripPanel`s along the top and bottom edges, the whole width. |
| `LeftToolStripPanel` / `RightToolStripPanel` | Vertical `ToolStripPanel`s along the sides, between the top and bottom panels. |
| `TopToolStripPanelVisible` … `RightToolStripPanelVisible` | Show or hide an edge panel; a hidden one takes no room, its strips with it. Default `true`. |

The default size is 150 × 175. An edge panel without strips is zero thick, so an empty container is all content.

## ToolStripContentPanel

A `Panel` for the container's controls. `Load` is raised once, when the panel first gets its native surface.
`Renderer`/`RenderMode` (default `System`, `Custom` cannot be set: assign `Renderer`) and `RendererChanged` work as
on `ToolStripPanel`; the background is painted through `Renderer.DrawToolStripContentPanelBackground` with
`ToolStripContentPanelRenderEventArgs` (`Graphics`, `ToolStripContentPanel`, `Handled`), and a renderer that sets
`Handled` keeps the panel from painting its own. The professional renderer with a colour table of its own fills
`ToolStripContentPanelGradientBegin`→`End`. A new renderer first gets the panel through `InitializeContentPanel`.

## Notes

- **Only its panels.** Adding a control to the container's own `Controls` throws `NotSupportedException`; add
  controls to `ContentPanel` and strips to the edge panels.
- Rows, joining and the panels' layout: [toolstrippanel.md](toolstrippanel.md).
- **Import and designer.** A WinForms `ToolStripContainer` converts as is: the designer's
  `toolStripContainer1.TopToolStripPanel.Controls.Add(…)` and `ContentPanel.Controls.Add(…)` fill the same panels,
  in the converted form and on the design surface. `ToolStripManager.SaveSettings`/`LoadSettings` keep where the
  strips were between runs.
- Tracked in [docs/PRD.md](../PRD.md) §7.6 (#349).

## Differences from System.Windows.Forms.ToolStripContainer

- The container's `Controls` refuses other controls with `NotSupportedException` (WinForms: a read-only collection
  that throws the same exception).
