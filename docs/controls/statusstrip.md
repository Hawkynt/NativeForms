# StatusStrip

> An owner-drawn status bar: a row of text+icon panels, embedded progress gauges and an optional

![StatusStrip in the NativeForms demo](../screenshots/01-basics.png)
> size grip — fixed panels take their measured width, `Spring` panels share whatever is left over.

`Hawkynt.NativeForms.StatusStrip` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
var strip = new StatusStrip { Bounds = new(0, 0, 300, 24) };
var message = new ToolStripStatusLabel("Ready") { Spring = true };
var progress = new ToolStripProgressBarItem { Width = 100 };
var clock = new ToolStripStatusLabel("12:00");
strip.Items.AddRange(message, progress, clock);
form.Controls.Add(strip);

progress.Value = 50; // repaints the embedded gauge
```

## API

### StatusStrip

| Member | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `true` | On, the bar grows to one row of panels, as in Windows Forms; off, it keeps the height it is given. A panel with `AutoSize` off takes the width of its `Size`. `AutoSizeChanged` reports a change |
| `DrawItem` | event (`StatusStripDrawItemEventArgs`) | | Paints the content of each `OwnerDraw` panel: `Panel`, its `Index` and the `Bounds` inside its border, to which the surface is clipped. The bar draws the border. The arguments are reused, so a handler must not keep them. |
| `GetItemWidth(int index)` | method | | The pixel width panel `index` currently occupies — fixed panels their measured width, springs their equal share of the leftover. |
| `ImageList` | `ImageList?` | `null` | The icons panels without their own `ImageList` take their `ImageIndex`/`ImageKey` from, as in Windows Forms. |
| `Items` | `ToolStripItemCollection` | empty | The panels. Mutating the collection (or any item in it) repaints the bar. |
| `ChildSpacing` | `ContainerSpacing` | `None` | With `WindowsForms`, items without an assigned `Margin` have the one of Windows Forms (0, 3, 0, 2 for a status label), and the right `Padding` holds the size grip instead of adding to it. Converted bars use it; a derived class overrides `DefaultChildSpacing`. |
| `Padding` | `Padding` | `0` | Keeps the panels off the bar's edges, on the right in addition to the size grip; an auto-sized bar grows by it. |
| `SizingGrip` | `bool` | `true` | Whether the diagonal-dot resize grip is painted in the bottom-right corner. Its 14 px square is reserved from the spring budget; hiding it returns the width to the springs. |
| `SizeGripBounds` | `Rectangle` (get) | | The grip's square at the right end in strip coordinates; empty without a grip. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`). Panels share the `ToolStripItem` model documented on
the [`MenuStrip`](menustrip.md) and [`ToolStrip`](toolstrip.md#toolstripitem) pages, and the bar the
`ToolStripBase` settings and events (`ItemClicked`, `ItemAdded`, `Renderer`, …). A panel with
`Alignment = Right` sits at the right end, right of every spring and left of the grip; the first
right-aligned panel is the outermost. `LayoutStyle` defaults to `Table`; the bar keeps its own panel row and
theme painting whatever `LayoutStyle` or `Renderer` say.
In the `Table` layout the springs are shared out by the overridable `OnSpringTableLayoutCore()`, run each time the
bar lays its panels out; a derived bar that does not call the base keeps every panel at its measured width.

### ToolStripStatusLabel

| Member | Type | Default | Description |
|---|---|---|---|
| `BorderSides` | `ToolStripStatusLabelBorderSides` | `None` | Which edges of the panel carry a border (`Left`, `Top`, `Right`, `Bottom`, `All`, combinable). |
| `BorderStyle` | `Border3DStyle` | `Flat` | How those edges are drawn: `Flat` (and `Adjust`) one line in the theme border colour; the bevels use the border colour as shade and the field background as light, one line for `RaisedInner`/`RaisedOuter`/`SunkenInner`/`SunkenOuter`, two for `Raised`, `Sunken`, `Etched` and `Bump`. |
| `LiveSetting` | `AutomationLiveSetting` | `Off` | Whether a screen reader announces the panel's new text when it changes — the status line as a live region. The strip announces it through its canvas, as [`Label.LiveSetting`](label.md) describes. |
| `OwnerDraw` | `bool` | `false` | Whether the bar's `DrawItem` paints the panel instead of its icon and caption. The panel's width is still that of its caption, its `Width` or its spring share. Only a `StatusStrip` raises it. |
| `Spring` | `bool` | `false` | Whether the panel stretches to absorb the width the fixed panels leave unused. Several springs share the leftover equally, the first springs taking any odd pixels, so the panels always tile the full width exactly. |

Constructors: `ToolStripStatusLabel()`, `ToolStripStatusLabel(string text)`. A panel paints its
optional icon (`Image` or `ImageList` + `ImageIndex`, 16 px, vertically centered) followed by its
caption, at the left unless `TextAlign` was set: then its horizontal part puts the caption at the left, in
the middle or at the right of the panel. A press and release on a panel also calls the strip's
`OnItemClicked`, which a derived strip may override. It is a [`ToolStripLabel`](toolstrip.md#toolstriplabel), so `IsLink` and the
link colours work here too: a press and release on a panel raises its `Click`, and a link panel shows
the hand cursor.

### ToolStripProgressBarItem

| Member | Type | Default | Description |
|---|---|---|---|
| `Maximum` | `int` | `100` | The highest value the gauge can represent. Lowering it below `Minimum` pulls `Minimum` down; `Value` is re-clamped. |
| `Minimum` | `int` | `0` | The lowest value the gauge can represent. Raising it above `Maximum` pulls `Maximum` up; `Value` is re-clamped. |
| `MarqueeAnimationSpeed` | `int` | `100` | Milliseconds between two marquee steps; 0 or less holds the sweep still. |
| `PerformStep()`, `Increment(int)` | methods | | Advance `Value` by `Step` or by the given amount, clamped to the range. |
| `RightToLeftLayoutChanged` | event | | Raised after `RightToLeftLayout` changed. |
| `RightToLeftLayout` | `bool` | `false` | Whether the gauge fills from the right while the strip is right to left. |
| `Step` | `int` | `10` | The amount `PerformStep` advances `Value` by. |
| `Style` | `ProgressBarStyle` | `Blocks` | `Blocks` fills in proportion to `Value`; `Marquee` sweeps a quarter-track segment along the track for work of unknown length. |
| `Value` | `int` | `0` | The current progress, clamped to [`Minimum`, `Maximum`] on assignment. |
| `Width` | `int` | `100` | The fixed pixel width the gauge occupies in the strip; clamped to at least 1. |

The gauge paints through the same renderer as the standalone
[`ProgressBar`](progressbar.md) control, so the fill math and theming are identical — only the
hosting differs. It is inset 2 px horizontally and 3 px vertically within its panel (2 by 4 on a
`ToolStrip`, which hosts the item too). An item owns no timer: the strip runs one clock for all its
marquee gauges, at the shortest speed among them, and only while one of them sweeps on a realized
strip.

### Hosting a control

A `ToolStripControlHost` puts a real control — a zoom `TrackBar`, a small `TextBox` — among the
panels, exactly as on a [`ToolStrip`](toolstrip.md). The strip adopts the control as its child,
gives it a fixed slot of `HostWidth` pixels (inset 2 px on every side, so it spans the strip's
height minus 4) and lays it out in item order; a `Spring` label before it pushes it to the right
edge, just before the size grip. With `HostWidth = 0` the slot is the control's own width plus the
inset. Hiding the item hides the control.

The hosts are placed by the strip's layout pass — when it is realized, resized, or an item changes —
so they are in their slots before `Form.Load`, and painting never moves them. A composite control that
answers its slot by resizing itself (keeping the height its text box wants) keeps the size it chose.

```csharp
var zoom = new TrackBar { Minimum = 10, Maximum = 400, Value = 100 };
strip.Items.AddRange(new ToolStripStatusLabel("Ready") { Spring = true },
                     new ToolStripControlHost(zoom) { HostWidth = 120 });
```

As on `ToolStrip`, removing the item does not remove the control from the strip's `Controls`; remove
it there too when you take the item out for good.

## Notes

- **Ampersands.** A `ToolStripStatusLabel` shows `&` as typed (`UseMnemonic` defaults to `false`), so a path like `F:\F&T
eport.ftv` reads correctly; set `UseMnemonic = true` to get a mnemonic underline.

- **Height.** A new strip starts at its Windows Forms `DefaultSize` (200×22); once realized, a strip shorter than its content (a 16 px icon or a text line, whichever is taller, plus 6 px) grows to it — on realization, theme and font changes — so a strip docked without a height is visible. A taller height is kept.

- The classic "message area | details | clock" layout is one spring panel between fixed ones; the
  spring math is pinned by `StatusStripTests` down to the odd-pixel distribution.
- The size grip is the classic three-diagonal-row dot pattern, painted in the theme's disabled-text
  color; it is purely visual — the resize drag itself is the window frame's business.
- Any panel state change (`Text`, `Spring`, `Value`, …) bubbles through the item collection into a
  repaint; the bar draws a theme border line along its top edge.
- Testable headlessly through the test backend's recording canvas.

## Differences from System.Windows.Forms.StatusStrip

- **`Dock` defaults to `None`**, where WinForms docks the strip at the bottom. The WinForms importer writes
  WinForms' `Dock` out for a strip whose form does not set it (#546).
- **`Padding` starts at 0** (WinForms: 1, 0, 14, 0). The importer writes it out and sets
  `ChildSpacing = ContainerSpacing.WindowsForms`. A panel that reaches under the size grip stays visible, where WinForms hides it.
- **`ToolStripProgressBarItem` replaces `ToolStripProgressBar`** — an owner-drawn item painting
  through the shared gauge renderer, not a hosted `ProgressBar` control; its marquee runs on the
  strip's clock.
- The border lies inside the panel; WinForms widens the panel by it.
- The shared item-model differences apply (items are not controls — see
  [menustrip.md](menustrip.md)); the size grip is visual only, the frame handles the actual resize.
