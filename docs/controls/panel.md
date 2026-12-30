# Panel

> A simple owner-drawn container that fills itself with the theme's control background and optionally draws a border — a grouping surface for other controls, with themed scrollbars when `AutoScroll` children overflow.

![Panel in the NativeForms demo](../screenshots/05-layout.png)

`Hawkynt.NativeForms.Panel` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var panel = new Panel { Bounds = new(10, 10, 300, 200), BorderStyle = BorderStyle.FixedSingle, AutoScroll = true };
panel.Controls.Add(new Label { Text = "Inside", Bounds = new(8, 8, 120, 20) });
panel.Controls.Add(new Button { Text = "Below the fold", Bounds = new(8, 260, 120, 24) }); // scrollable
form.Controls.Add(panel);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoScroll` | `bool` | `false` | Whether the panel scrolls children that overflow its client area. Turning it off snaps the scroll offset back to zero. |
| `AutoScrollMargin` | `Size` | `Size.Empty` | The room kept between the children and the far edges of the scrolled content; only counts while `AutoScroll` is on. A negative component throws `ArgumentOutOfRangeException`. |
| `AutoScrollMinSize` | `Size` | `Size.Empty` | The least size the scrolled content has, however small the children are: a bar shows whenever the client area is smaller, even on an empty panel. Setting a new value turns `AutoScroll` on. |
| `AutoSize` | `bool` | `false` | Fits the panel to its children: their far edges plus their margins (an anchored child on each axis it is not stretched along), the heights of the Top/Bottom docked ones and the widths of the Left/Right docked ones, plus the `Padding`. The container the panel sits in applies it in its layout pass, so moving a child refits the panel at once; an unparented panel waits for its container. `MinimumSize`/`MaximumSize` bound the result. `AutoSizeChanged` reports a change |
| `AutoSizeMode` | `AutoSizeMode` | `GrowOnly` | `GrowOnly` grows to fit and never shrinks; `GrowAndShrink` fits exactly (an empty panel shrinks to its padding) |
| `ChildSpacing` | `ContainerSpacing` | `None` | The margins of children none was assigned: none, or with `WindowsForms` the ones they start with in Windows Forms (3 on every side for most). They count where the container arranges its children by their margins or auto-sizes. A derived class overrides `DefaultChildSpacing` |
| `ChildOrder` | `ContainerChildOrder` | `LastOnTop` | The last child is on top and a `Dock = Fill` one takes what the others leave. On Windows the first child is on top instead, unlike GTK and macOS (#1174). With `WindowsForms` the first child is on top, `BringToFront` makes a child the first one, and a filling child docks at its turn, from the last child to the first, so the docked ones before it lie over it |
| `AutoScrollPosition` | `Point` | `(0, 0)` | The scroll offset, negated exactly like its Windows Forms namesake: a panel scrolled 10 px down reports `(0, -10)`. Assigning accepts either sign and scrolls to the absolute offset, clamped to the content extent. |
| `BorderStyle` | `BorderStyle` | `BorderStyle.None` | The border drawn around the panel; changing it invalidates the control. |
| `DisplayRectangle` | `Rectangle` | — | The padded client area less the band of each visible bar (read-only). Its corner moves with `AutoScrollPosition`, as in Windows Forms. |
| `DockPadding` | `DockPaddingEdges` | — | The `Padding` edge by edge (`All`, `Left`, `Top`, `Right`, `Bottom`), the older Windows Forms spelling: `panel.DockPadding.All = 4`. |
| `HorizontalScroll` / `VerticalScroll` | `HScrollProperties` / `VScrollProperties` | — | One bar each: `Visible`, `Enabled`, `Minimum`, `Maximum`, `Value`, `SmallChange`, `LargeChange`. While `AutoScroll` is on the panel owns the bar: `Maximum` is the content size − 1, `LargeChange` the viewport, `SmallChange` 5, and assignments to `Visible`/`Minimum`/`Maximum`/`Enabled` are ignored; `Value` scrolls. With `AutoScroll` off, making a bar `Visible` shows one whose `Maximum` is the content size the application manages. |

`BorderStyle` (enum, defined alongside `Panel`): `None` (no border), `FixedSingle` (a single flat line), `Fixed3D` (a sunken 3-D edge).

### Events

| Name | Description |
|---|---|
| `Scroll` | `EventHandler<ScrollEventArgs>`: raised when the user scrolls (the thumb, a click in the track, the wheel) and when focus or `ScrollControlIntoView` brings a child into view, once per axis that moved, with `Type`, `OldValue`, `NewValue` and `ScrollOrientation`. Assigning `AutoScrollPosition` or a bar's `Value` does not raise it. |

### Methods

| Name | Description |
|---|---|
| `ScrollControlIntoView(Control?)` | Scrolls so the descendant is in view — nothing while `AutoScroll` is off or no bar shows. |
| `SetAutoScrollMargin(int, int)` | Sets `AutoScrollMargin`; negative components count as 0. |
| `protected virtual ScrollToControl(Control)` | Where the content has to sit for the control to be in view, as an `AutoScrollPosition`. Return `AutoScrollPosition` to keep the panel still when focus moves. |
| `protected SetDisplayRectLocation(int, int)` | Scrolls so the content's top-left corner sits at the given (zero or negative) point. |
| `protected HScroll` / `VScroll` | Whether each bar shows; assigning shows or hides a manual bar. |
| `protected GetScrollState(int)` / `SetScrollState(int, bool)` | WinForms' scroll state bits, with their values (`ScrollStateAutoScrolling` 0x1, `ScrollStateHScrollVisible` 0x2, `ScrollStateVScrollVisible` 0x4, `ScrollStateUserHasScrolled` 0x8, `ScrollStateFullDrag` 0x10): the auto-scroll and bar bits read and set `AutoScroll` and the bars; the user bit is set by a bar or the wheel (not by scrolling a control into view); the drag bit reads `true` (the content always follows a dragged thumb) and is only kept. |
| `protected virtual AdjustFormScrollbars(bool)` | Called with `AutoScroll` whenever the layout, a resize or a child's bounds change what the children cover; the base keeps the offset inside the content and places the children for the bars and the viewport. An override that does not call it leaves them where they were. |

`new HScrollProperties(container)` and `new VScrollProperties(container)` make bar settings over a panel's or form's scrolling, as in WinForms: while it auto-scrolls they read the live bar, even when made before it scrolled.
| `protected virtual OnScroll(ScrollEventArgs)` | Raises `Scroll`. |

Inherits the common members of [`Control`](control.md) (including `AutoScrollOffset`, added to the position a container scrolls to when it brings the control into view), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).
`BackgroundImage`/`BackgroundImageLayout` (from `Control`) paint over `BackColor` behind the children, as
they do on `TabPage`, `UserControl`, `FlowLayoutPanel` and `TableLayoutPanel`, which derive from `Panel`.

## Notes

- **Default size.** A new panel is 200×100, the Windows Forms `DefaultSize`.
- Children are real nested children: added to the inherited `Controls` collection, they realize as
  native peers inside the panel's canvas peer. The panel itself takes no focus and handles no input
  beyond its scrollbars.
- With `AutoScroll` on, themed scrollbars (the shared `ScrollBarRenderer`) paint only while the
  content overflows the client area; each bar steals room from the other's axis. The extent follows
  Windows Forms' `ScrollableControl`: the far edges of the visible children plus `AutoScrollMargin`
  and the trailing `Padding`, at least `AutoScrollMinSize`. A child docked to the bottom or right adds
  its size to the margin, and a child that stretches or follows an edge (docked, or anchored right or
  bottom) does not drive that axis. [`FlowLayoutPanel`](flowlayoutpanel.md) and
  [`TableLayoutPanel`](tablelayoutpanel.md) count every child with its `Margin`, as their WinForms
  namesakes do. The wheel scrolls three theme rows per notch (the horizontal bar when only that one
  shows), the thumb drags, and a click in the track pages by `LargeChange`.
- The wheel reaches the panel from every control inside it that has no use for it, as in Windows Forms: labels,
  buttons, plain containers, disabled controls, and a list, grid or tree whose rows all show. Each container on the
  way raises `MouseWheel`; the first one with a bar scrolls and keeps the turn, also at the end of its content. A
  handler that sets `HandledMouseEventArgs.Handled` ends it.
- Moving focus onto a control scrolls every auto-scrolling container around it, innermost first, so
  the control is in view — Tab, a click or `Focus()` alike, as in Windows Forms. Override
  `ScrollToControl` to return `AutoScrollPosition` where that jump is unwanted.
- Scrolling moves the children, as in Windows Forms: a child at y = 300 reads y = 100 after scrolling
  200 px, raises `LocationChanged` and keeps its size (only its peer is trimmed, so a native widget never
  covers a bar). To place a control at a position of the content, add `AutoScrollPosition` to it.
  Disabling `AutoScroll` resets the offset and puts the children back.
- A `BackgroundImage` lies under the whole content and scrolls with it.
- The scroll state lives in one part made on the first scroll member the panel is given, so a panel
  that never scrolls carries a single null reference for all of it.
- Painted with the platform `ITheme` (`ControlBackground`, `Border`, scrollbar colors), so the panel matches the host desktop; testable headlessly through the test backend's recording canvas.
- `Fixed3D` currently draws only the top and left sunken edges.
- [`FlowLayoutPanel`](flowlayoutpanel.md) and [`TableLayoutPanel`](tablelayoutpanel.md) build on this control and lay their children out themselves; plain `Panel` positions children by `Bounds` alone.

## Differences from System.Windows.Forms.Panel

- `Scroll` is also raised for the wheel and when focus brings a child into view; Windows Forms raises
  it only for the bars' own messages.
