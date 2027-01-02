# TableLayoutPanel

> A [`Panel`](panel.md) that slices its client area into a `ColumnCount` × `RowCount` grid and fills
> each child into its cell minus the child's `Margin` — tracks sized by absolute, percent or
> auto-size styles, explicit cell positions and spans, row-major auto-placement for the rest, rows or
> columns added when the grid is full, per-cell painting, and an optional themed cell grid.

![TableLayoutPanel in the NativeForms demo](../screenshots/05-layout.png)

`Hawkynt.NativeForms.TableLayoutPanel` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var table = new TableLayoutPanel { Bounds = new(0, 0, 300, 100), ColumnCount = 2, RowCount = 2 };
table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
table.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
table.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

var wide = new Button { Text = "Spans both columns", Margin = new(3) };
table.Controls.AddRange(wide, new Button { Text = "A", Margin = new(3) }, new Button { Text = "B", Margin = new(3) });
table.SetColumnSpan(wide, 2);           // row 0 entirely; A and B auto-place into row 1
table.Controls.Add(new Button { Text = "C", Margin = new(3) }); // GrowStyle.AddRows lays out a third row for it
table.CellPaint += (_, e) => {
  if (e.Row == 0)
    e.Graphics.FillRectangle(Color.LightYellow, e.CellBounds);
};
form.Controls.Add(table);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `AutoSize` / `AutoSizeMode` | `bool` / `AutoSizeMode` | `false` / `GrowOnly` | As on [`Panel`](panel.md), measured by the grid: an absolute track counts its size, an auto-sized or percent track its largest single-span child plus that child's margin, plus the grid lines and the padding. An auto-sized child counts at its preferred size |
| `CellBorderStyle` | `TableLayoutPanelCellBorderStyle` | `None` | The grid lines painted between cells; `Single` insets every cell by one pixel per line. |
| `CellLayout` | `TableLayoutPanelCellLayout` | `FillCells` | How children sit in their cells and what a track without a style takes: the toolkit's way (`FillCells`), or as in Windows Forms (`WindowsForms`), see [Cells as in Windows Forms](#cells-as-in-windows-forms). A derived class changes the default by overriding `DefaultCellLayout`. |
| `ColumnCount` | `int` | `1` | The number of columns; coerced to at least one. With `CellLayout.WindowsForms` it starts at 0 (no columns until a child needs one) and a negative count throws `ArgumentOutOfRangeException`. |
| `ColumnStyles` | `TableLayoutStyleCollection<ColumnStyle>` | empty | The sizing rules per column, in track order: `Add`, `Insert`, `Remove`, `RemoveAt`, `Clear`, `IndexOf`, `Contains` and an assignable indexer, each laying the grid out again. |
| `LayoutSettings` | `TableLayoutSettings` | — | The grid settings as Windows Forms hands them out — a view of the counts, `GrowStyle`, `CellBorderStyle`, the styles and the cell positions (`Get`/`SetColumn`, `Row`, `CellPosition`, `ColumnSpan`, `RowSpan` taking an `object`); assigning another table's settings copies its counts, `GrowStyle`, `CellBorderStyle` and styles (bounds and `SharedSizeGroup` included). |
| `GrowStyle` | `TableLayoutPanelGrowStyle` | `AddRows` | What a child no free cell can hold does: `AddRows` lays out rows below, `AddColumns` columns to the right (`ColumnCount`/`RowCount` keep their values, as in WinForms); with `FixedSize` laying out a table too small for its controls throws `ArgumentException`. |
| `RowCount` | `int` | `1` | The number of rows; as `ColumnCount`. |
| `RowStyles` | `TableLayoutStyleCollection<RowStyle>` | empty | The sizing rules per row, in track order. |

### Events

| Event | Description |
|---|---|
| `CellPaint` | `TableLayoutCellPaintEventArgs`: raised for every laid-out cell, row by row, after the background and before the grid lines, with `Graphics` (the toolkit's `IGraphics`, clipped to the grid's area), `ClipRectangle`, `CellBounds` (inside the grid lines, scrolled with the content), `Column` and `Row`. One argument instance is reused for every cell and frame. |

### Methods

| Method | Description |
|---|---|
| `Controls.Add(control, column, row)` | Adds a child pinned to a cell (`TableLayoutControlCollection`); `-1` auto-places that coordinate, below `-1` throws. |
| `GetCellPosition(control)` | The `TableLayoutPanelCellPosition` a control was pinned to, or `(-1, -1)` while it auto-places. |
| `GetColumn(control)` / `GetRow(control)` | The column or row a control was pinned to, or -1. |
| `GetColumnWidths()` / `GetRowHeights()` | The track sizes in pixels the last layout used. |
| `GetControlFromPosition(column, row)` | The child laid out in that cell, its span included, or `null`. |
| `GetPositionFromControl(control)` | The cell a child is laid out in, pinned or auto-placed; `(-1, -1)` for a control the table does not place. |
| `PerformLayout()` | Recomputes the grid and repositions every child. Runs automatically on every structural change — an explicit call is rarely needed. |
| `SetCellPosition(control, column, row)` / `SetCellPosition(control, position)` | Pins a control to the given cell; auto-placement flows the other children around it. |
| `SetColumn(control, column)` / `SetRow(control, row)` | Pins one axis; a control pinned along one axis only takes the first free cell of that column or row, in flow order. -1 unpins the axis. |
| `SetColumnSpan(control, value)` / `GetColumnSpan(control)` | Stretches a control across neighboring columns; 1 by default. |
| `SetRowSpan(control, value)` / `GetRowSpan(control)` | Stretches a control across neighboring rows; 1 by default. |

Inherits [`Panel`](panel.md) (`BorderStyle` and the scroll members: `AutoScroll`, `AutoScrollMargin`, `AutoScrollMinSize`, `AutoScrollPosition`, `HorizontalScroll`/`VerticalScroll`, `Scroll`, `ScrollControlIntoView`) and through it the
common members of [`Control`](control.md).

### Styles

`ColumnStyle` / `RowStyle` (both `TableLayoutStyle`) carry a `SizeType`, a size (`Width` /
`Height`), optional pixel bounds (`MinimumSize` and `MaximumSize`, 0 for unbounded, throwing
`ArgumentOutOfRangeException` when negative; `MinimumSize` wins where the two cross), and an
optional `SharedSizeGroup` name (`string?`, empty treated as `null`). The parameterless
constructors create auto-sized styles. Editing a style that belongs to a live panel — including its
`Width`/`Height`, `MinimumSize`, `MaximumSize` or `SharedSizeGroup` — re-lays the grid out
immediately, as does every mutation of the style collections (`Add`, `RemoveAt`, `Clear`).

`SizeType` (enum): `AutoSize` (sized to the largest child in the track, plus that child's margin),
`Absolute` (fixed pixels), `Percent` (a weighted share of the space left after absolute and
auto-sized tracks). Tracks beyond the styled ones share the remaining space equally.

- **Least and greatest track sizes.** `MinimumSize` and `MaximumSize` clamp `Absolute`, `AutoSize`
  and `Percent` tracks in both `FillCells` and `WindowsForms` layouts, as well as
  `GetPreferredSize`. When a `Percent` track hits its `MinimumSize` or `MaximumSize`, it keeps that
  bound and the remaining `Percent` tracks redistribute the leftover space. Under
  `CellLayout.WindowsForms`, extra space handed to the last track respects its `MaximumSize`, and
  `ScaleControl` scales track bounds with the absolute tracks.
- **Shared size groups.** `AutoSize` tracks with the same non-empty `SharedSizeGroup` within a
  scope take the largest measured size among them, both within one table and across tables, and
  re-lay out peers when content, styles, visibility or parentage change. Any `Control` with
  `IsSharedSizeScope = true` bounds a scope for itself and its descendants; without one, the
  topmost ancestor `Control` in the tree acts as the scope. Tables without track bounds or shared
  groups keep their layout and zero-allocation warm pass.

## Notes

- **Resizing by the user.** A [`TableLayoutSplitter`](tablelayoutsplitter.md) in a cell drags the columns or rows beside it.
- **Default size.** A new table layout panel is 200×100, the Windows Forms `DefaultSize` (a panel's).
- **Placement.** Explicit cell assignments are clamped into the grid and marked first; then children
  without one scan row-major for the next run of free cells their spans fit into. A child no free
  cell can hold keeps its bounds untouched.
- **Inside the cell** (or span, less the child's `Margin`) an assigned `Dock` or `Anchor` counts: a dock takes
  that cell edge at the child's own size (`Fill` the whole cell); an anchor pins the child to the anchored
  edges, stretches it between opposing ones and centres it on an axis with neither. A child with neither
  assigned fills the cell.
- **Growing.** With `AddRows` the layout adds rows until every auto-placed child has a cell. With
  `AddColumns` it starts from as many columns as the children's cells need for `RowCount` rows (at
  least the widest span or pinned column) and adds one until they all fit, filling row by row, then
  lays out at least `ColumnCount` columns — WinForms' own algorithm, so a `1 × 2` table with three
  children puts them in two columns. The added tracks are unstyled and share the space left. `FixedSize`
  checks at the start of every layout pass, as WinForms does: if the cells the visible children take (spans
  included) outnumber the grid's, or one is pinned to a cell or span beyond it, the pass throws
  `ArgumentException`. The control stays in `Controls`. Between `SuspendLayout` and `ResumeLayout` nothing is
  checked, so designer code may add the controls before it sets `ColumnCount`/`RowCount`.
- **Track sizing.** Auto-sized tracks measure each single-span child's *externally set* size — the
  layout pass itself resizes children to their cells, so the size a child had when it joined or was
  last resized from outside is what counts. Percent tracks split the leftover by weight, the last
  one absorbing the rounding remainder.
- **Cell borders.** `Single` paints a themed grid line around every cell, offsets every track by one
  pixel per line, and shifts the grid along with the content when the inherited `AutoScroll`
  scrolls.
- An overflowing grid paints themed scrollbars with `AutoScroll` and scrolls by moving its children;
  the tracks are kept in content coordinates, so a scroll measures nothing again.
- Re-layout triggers: panel resize, `Controls.Add`/`Remove`, a child's `Bounds` or `Margin` change,
  `ColumnCount`/`RowCount`, `CellBorderStyle`, style edits and cell/span assignments. The pass is a
  single deterministic sweep over reused buffers — no per-layout allocation once warm.

## Cells as in Windows Forms

`CellLayout = TableLayoutPanelCellLayout.WindowsForms` lays a table out as `System.Windows.Forms.TableLayoutPanel` does,
pixel for pixel. A converted form sets it on every table it creates, so a child, a style or a visibility that code
changes at run time follows the same rules as in the original.

```csharp
var table = new TableLayoutPanel { CellLayout = TableLayoutPanelCellLayout.WindowsForms, ColumnCount = 2 };
table.Controls.Add(new Button { Text = "Own size" });                            // (3, 3) in its cell, not stretched
table.Controls.Add(new Button { Text = "Fills", Dock = DockStyle.Fill });
table.Controls.Add(new Button { Text = "Takes no cell", Visible = false });
```

| | `FillCells` (default) | `WindowsForms` |
|---|---|---|
| A child without an assigned `Dock` or `Anchor` | fills its cell | keeps its own size in the cell's top-left corner |
| An invisible child | keeps its cell | takes none; the next child moves up |
| A track without a style | shares the space left | is auto-sized; the last track takes what is left |
| A child whose `Margin` was never assigned | touches its cell | keeps the margin controls have in Windows Forms: 3 (labels 3 left and right, tool strips and scroll bars none, `MonthCalendar` 9); its `Margin` still reads as zero |
| A cell past the grid | is clamped into it (`AddColumns` grows) | `AddRows` adds rows for it, `AddColumns` columns |
| A child pinned to a taken cell | overlaps | moves on to the next free one; a `TableLayoutSplitter` stays and lies over the cell |
| Scaling (`AutoScaleMode`) | leaves the styles alone | scales the absolute tracks with the children |

The rules and the order children are placed and measured in are converted from Windows Forms' layout engine.
`tests/table-cells` lays 432 tables out in the original; `TableLayoutWinFormsCellsTests` compares every cell rectangle,
track and preferred size with what it measured.

## Differences from System.Windows.Forms.TableLayoutPanel

- Explicit cell positions past the grid are clamped into it; WinForms' `AddRows`/`AddColumns` grow
  the grid to reach them in the growing direction (NativeForms does so only for `AddColumns`). `CellLayout.WindowsForms` grows.
- **`CellPaint` draws on the toolkit's `IGraphics`**, not a GDI+ `Graphics`.
- Assigning `LayoutSettings` copies another table's grid (counts, `GrowStyle`, `CellBorderStyle`, styles), not
  its cell positions; WinForms' serialized settings of a localizable form are written out as those properties.
- The three defaults that differ (a child without `Anchor` or `Dock` fills its cell, an invisible child keeps its cell, a
  track without a style shares the space left) follow WinForms with `CellLayout = TableLayoutPanelCellLayout.WindowsForms`;
  the importer writes that for every table.
- `RightToLeft` does not mirror the columns; WinForms lays them out from the right.
