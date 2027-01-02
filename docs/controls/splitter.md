# Splitter

> An owner-drawn bar docked to an edge of its parent, right beside a sibling docked to the same edge:
> dragging it resizes that sibling, and the dock layout moves the bar and the rest along with it.

![Splitter in the NativeForms demo](../screenshots/05-layout.png)

`Hawkynt.NativeForms.Splitter` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
// The designer's add order: what fills first, the docked target last, so the target docks outermost.
var folders = new Panel { Dock = DockStyle.Left, Width = 160 };
var splitter = new Splitter { MinSize = 80, MinExtra = 120 };
splitter.SplitterMoved += (_, e) => Console.WriteLine($"folders are {splitter.SplitPosition} px, bar at {e.SplitX}");
form.Controls.AddRange(new ListView { Dock = DockStyle.Fill }, splitter, folders);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `BorderStyle` | `BorderStyle` | `None` | The frame drawn around the bar: `FixedSingle` or `Fixed3D`. |
| `Dock` | `DockStyle` | `Left` | The edge the bar sits on. Moving it between a vertical and a horizontal edge keeps its thickness (3 px by default). |
| `MinSize` | `int` | `25` | The smallest size the target may be dragged to, along the split axis. |
| `MinExtra` | `int` | `25` | The room a drag must leave for the rest of the parent: its extent along the axis less every control docked to either end of that axis. |
| `SplitPosition` | `int` | `-1` | The target's size along the split axis, or -1 without a target. Setting it resizes the target within `MinSize`/`MinExtra` and raises `SplitterMoved`. Not offered by the designer: the target's own size is what a form stores. |

### Events

| Event | Description |
|---|---|
| `SplitterMoving` | `SplitterEventArgs`: raised before each step of a drag or keyboard move with the pointer (`X`/`Y`, the bar's client coordinates) and where the bar's upper-left corner is about to go (`SplitX`/`SplitY`, the parent's client coordinates). A handler may change `SplitX`/`SplitY` to move the bar elsewhere; the result is clamped again. |
| `SplitterMoved` | `SplitterEventArgs`: raised when a move is committed — on release after a drag, after a keyboard move, or when `SplitPosition` is set — with the bar's new upper-left corner. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **The target** is the visible sibling docked to the same edge whose inner side touches the bar — the
  control the dock layout placed right before it. Docking lays out the last-added control first, so add
  the target after the bar (the order the WinForms designer writes). Without a target the bar does nothing.
- **The drag is live**: the target resizes as the pointer moves, the layout moves the bar and the fill along
  with it, and `Escape` before the release puts the target back without `SplitterMoved`.
- **Keyboard**: a click focuses the bar (it is no tab stop, as in WinForms); the arrow keys across it then
  move it by 8 px, each move offered to `SplitterMoving` and committed with `SplitterMoved`.
- The bar shows the west–east sizing cursor on a left or right edge, the north–south one on a top or bottom
  edge. It paints its `BackColor` and the border; there is no grip.
- Runs on every backend from the same Core code (Win32, GTK 3, Cocoa).

## Differences from System.Windows.Forms.Splitter

- The drag is live; WinForms draws a preview bar and resizes the target on release.
- WinForms throws for `Dock = None` or `Fill`; NativeForms keeps the setting, and the bar has no target until it is docked to an edge again.
- WinForms takes no keyboard focus on a splitter; NativeForms takes focus from a click and moves the bar with the arrow keys.
- `BorderStyle`, `MinSize`, `MinExtra`, `SplitPosition`, `SplitterMoving` and `SplitterMoved` match WinForms and are imported as they are.
