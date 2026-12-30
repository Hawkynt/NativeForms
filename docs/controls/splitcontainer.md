# SplitContainer

> An owner-drawn container split into two panels by a draggable bar — live relayout while the mouse
> button is held, a cancelable `SplitterMoving` before every step, a single `SplitterMoved` on release,
> minimum-size clamps on both sides and arrow-key nudging when focused.

![SplitContainer in the NativeForms demo](../screenshots/05-layout.png)

`Hawkynt.NativeForms.SplitContainer` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var split = new SplitContainer { Bounds = new(0, 0, 300, 100), SplitterDistance = 100 };
split.Panel1.Controls.Add(new Label { Text = "Left", Bounds = new(8, 8, 80, 20) });
split.Panel2.Controls.Add(new Label { Text = "Right", Bounds = new(8, 8, 80, 20) });
split.SplitterMoving += (_, e) => e.Cancel = e.SplitX > 250; // keep the bar left of 250 px
split.SplitterMoved += (_, e) => Console.WriteLine($"{split.SplitterDistance} px, bar at {e.SplitX}");
form.Controls.Add(split);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `BorderStyle` | `BorderStyle` | `None` | The frame around the whole container: `FixedSingle` (1 px) or `Fixed3D` (2 px, sunken). The panels and the bar lie inside it; `SplitterDistance` counts from its inner edge. |
| `FixedPanel` | `FixedPanel` | `None` | Which panel keeps its size when the container resizes: `Panel1`, `Panel2`, or `None` (both scale proportionally). |
| `IsSplitterFixed` | `bool` | `false` | Locks the bar: no drag, no sizing cursor, no arrow-key nudge. `SplitterDistance` can still be set in code. |
| `Orientation` | `Orientation` | `Vertical` | The direction of the splitter bar: `Vertical` puts the panels side by side, `Horizontal` stacks them. |
| `Panel1` | `Panel` (get) | — | The left (or top) panel; parented by the constructor. |
| `Panel1Collapsed` | `bool` | `false` | Hides `Panel1` and gives the whole area to `Panel2`; mutually exclusive with `Panel2Collapsed`. |
| `Panel1MinSize` | `int` | `25` | The smallest size `Panel1` may be squeezed to. |
| `Panel2` | `Panel` (get) | — | The right (or bottom) panel; parented by the constructor. |
| `Panel2Collapsed` | `bool` | `false` | Hides `Panel2` and gives the whole area to `Panel1`. |
| `Panel2MinSize` | `int` | `25` | The smallest size `Panel2` may be squeezed to. |
| `SplitterDistance` | `int` | `50` | Pixel size of `Panel1` along the split axis. Assignments clamp to the minimum sizes against the current control size; one made before the container has a size (e.g. before the form is shown) is kept and clamped by the first sized layout. An assignment that differs raises `SplitterMoved`; a negative one throws `ArgumentOutOfRangeException`. |
| `SplitterIncrement` | `int` | `1` | The step the bar moves by: a drag moves it in whole steps from where it started, an arrow key by the smallest whole number of steps that is at least 8 px. Less than 1 throws `ArgumentOutOfRangeException`. |
| `SplitterWidth` | `int` | `4` | Thickness of the splitter bar; at least 1. |
| `ActiveControl` | `Control?` | `null` | The control in the panels that has the focus, or had it last, as WinForms' `ContainerControl.ActiveControl`; assigning moves the focus there while it is inside (to the splitter for `null`), otherwise it is remembered. Focusing the split container focuses its splitter, as before. The protected `ProcessTabKey(bool)`, `UpdateDefaultButton()` and `AutoScaleFactor` and the public `CurrentAutoScaleDimensions` behave as on a [`UserControl`](usercontrol.md). Validation members stay with the form or user control around it. |
| `SplitterRectangle` | `Rectangle` | — | Read-only: the bar between the panels in client coordinates, `SplitterWidth` thick; empty while a panel is collapsed. |

### Events

| Event | Description |
|---|---|
| `SplitterMoving` | `SplitterCancelEventArgs`: raised before each step of a drag or keyboard nudge with the pointer (`MouseCursorX`/`MouseCursorY`) and where the bar's upper-left corner is about to go (`SplitX`/`SplitY`, client coordinates). `Cancel` keeps the bar where it is for that step; a changed `SplitX`/`SplitY` moves it there instead (clamped like any other move). |
| `SplitterMoved` | `SplitterEventArgs`: raised when a move is committed — on mouse release after a drag, on each keyboard nudge that actually moved the bar, or after `SplitterDistance` was set to another value in code (or a minimum size pushed the bar) — with the pointer (`X`/`Y`; the bar's centre for a key or code) and the bar's upper-left corner (`SplitX`/`SplitY`). Not raised during the live drag, nor when the bar moves because the container resized. |

`OnSplitterMoving(SplitterCancelEventArgs)` and `OnSplitterMoved(SplitterEventArgs)` raise them and are public, as in Windows Forms.

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Default size.** A new split container is 150×100, the Windows Forms `DefaultSize`; a `SplitterDistance` set before the form has given it a size (while it still has the default and is not realized) is kept and clamped by the first layout with a size.
- Both panels are permanent real nested children with their own canvas peers; populate them through
  `Panel1.Controls` / `Panel2.Controls` (there is no `SplitterPanel` constructor: the container makes both). Each panel is a [`Panel`](panel.md), so `Panel1.AutoScroll`
  and the other scroll members work on it; the container itself does not scroll, as in Windows Forms,
  which hides `AutoScroll` on it. The splitter bar is the only strip of the container's own
  surface left exposed, so mouse input there drags it — layout follows the pointer live, keeping the
  grab offset, and the clamp to the minimum sizes applies throughout.
- Resizing the container re-lays the panels out at the current distance; the distance itself is
  re-clamped, so `Panel2MinSize` is honored when the container shrinks.
- Keyboard (the control is focusable, a click focuses it): with a vertical splitter Left/Right move
  the bar by 8 px (rounded up to whole `SplitterIncrement`s), with a horizontal one Up/Down do — each
  nudge is offered to `SplitterMoving` and commits with `SplitterMoved`.
- Painted with the platform `ITheme` (`ControlBackground`, `Border`) — the bar carries a subtle
  three-dot grip; testable headlessly through the test backend's recording canvas.
- Complete per [docs/PRD.md](../PRD.md) §7.2 — no pending items.

## Differences from System.Windows.Forms.SplitContainer

- The drag is live: the panels follow the pointer, where WinForms draws a preview bar and moves the panels on release.
- A canceled `SplitterMoving` vetoes only that step; the drag goes on.
- The arrow keys move the bar by at least 8 px (WinForms: one `SplitterIncrement`, 1 px by default).
- `BorderStyle`, `IsSplitterFixed`, `SplitterIncrement`, `FixedPanel` and `Panel1Collapsed`/`Panel2Collapsed` match WinForms.
