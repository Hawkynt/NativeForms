# FlowLayoutPanel

> A [`Panel`](panel.md) that positions its own children: they flow in `Controls` order along

![FlowLayoutPanel in the NativeForms demo](../screenshots/05-layout.png)
> `FlowDirection`, each keeping its own `Size` and offset by its `Margin`, wrapping into a new row or
> column at the client edge.

`Hawkynt.NativeForms.FlowLayoutPanel` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var panel = new FlowLayoutPanel { Bounds = new(0, 0, 300, 100) };
panel.Controls.AddRange(
    new Button { Text = "One", Size = new(60, 24), Margin = new(3) },
    new Button { Text = "Two", Size = new(60, 24), Margin = new(3) },
    new Button { Text = "Three", Size = new(60, 24), Margin = new(3) });
form.Controls.Add(panel);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `AutoSize` / `AutoSizeMode` | `bool` / `AutoSizeMode` | `false` / `GrowOnly` | As on [`Panel`](panel.md), measured by the flow: given no width (a free-standing panel) every child stays on one line, as in Windows Forms; docked Top/Bottom/Fill or anchored Left and Right, the flow wraps at the width it gets and the height follows. Auto-sized children flow at the size they fit their content to |
| `ChildSpacing` | `ContainerSpacing` | `None` | The margins of children none was assigned: none, or those of Windows Forms (`WindowsForms`: 3 on every side for most), as on every [`Panel`](panel.md). |
| `FlowDirection` | `FlowDirection` | `LeftToRight` | The edge children flow from and the axis they advance along; changing it re-flows. |
| `WrapContents` | `bool` | `true` | Whether the flow wraps at the client edge; off keeps a single row or column. |

`FlowDirection` (enum): `LeftToRight` (rightward, wrapping into rows below), `TopDown` (downward,
wrapping into columns to the right), `RightToLeft` (leftward from the right edge, rows below),
`BottomUp` (upward from the bottom edge, columns to the right).

### Methods

| Method | Description |
|---|---|
| `SetFlowBreak(control, value)` / `GetFlowBreak(control)` | Makes a child end its row (column of a top-down or bottom-up flow), so the next one starts a new one — with `WrapContents` off too; kept in sparse slots, off by default. |
| `LayoutSettings` | Read-only `FlowLayoutSettings`: a view of `FlowDirection`, `WrapContents` and the flow breaks, as Windows Forms' tool strips hand it out. |
| `PerformLayout()` | Repositions every child along the flow in a single pass. Runs automatically whenever the panel resizes, a child joins, leaves or resizes, or a flow property changes — an explicit call is rarely needed. |

Inherits [`Panel`](panel.md) (`BorderStyle` and the scroll members: `AutoScroll`, `AutoScrollMargin`, `AutoScrollMinSize`, `AutoScrollPosition`, `HorizontalScroll`/`VerticalScroll`, `Scroll`, `ScrollControlIntoView`) and through it the
common members of [`Control`](control.md).

## Notes

- **Default size.** A new flow layout panel is 200×100, the Windows Forms `DefaultSize` (a panel's).
- The flow never resizes a child — each keeps the `Size` it was given and consumes it plus its
  `Margin` along the flow. A new row (or column) starts below (beside) the tallest (widest)
  child-plus-margin of the previous one.
- With the inherited `AutoScroll` on, an overflowing flow paints themed scrollbars and scrolls by
  moving its children; the flow starts at the corner of `DisplayRectangle`, which scrolls along.
- Re-flow triggers: panel resize (which re-wraps), `Controls.Add`/`Remove`, a child's `Bounds` or
  `Margin` change, and any change to `FlowDirection`, `WrapContents` or a child's flow break.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.2): `Anchor`/`Dock` interplay and skipping
  invisible children.

## Differences from System.Windows.Forms.FlowLayoutPanel

- **A child's `Anchor` is ignored inside the flow** (WinForms uses it for cross-axis alignment and
  stretching within a row/column); every child keeps its own `Size` at the flow position.
- **Children start without a margin** (WinForms gives most 3 on every side). `ChildSpacing = ContainerSpacing.WindowsForms`
  spaces them as WinForms does; converted forms use it.
- **A flow break also counts with `WrapContents` off**, where WinForms ignores it. The importer leaves out the breaks of a
  panel that never wraps.
- The container's `Padding` insets the flow area like WinForms, but `RightToLeft` and `BottomUp` flows start at the padded
  edge, where WinForms puts the children off by the left or top padding once more, away from that edge. The importer writes
  such a padding with all of it on the right (bottom), which looks the same; `FlowDirection`/`WrapContents` match.
