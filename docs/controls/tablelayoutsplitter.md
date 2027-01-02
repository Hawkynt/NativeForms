# TableLayoutSplitter

> A bar in a cell of a [`TableLayoutPanel`](tablelayoutpanel.md): dragging it resizes the columns or the rows beside
> it. The counterpart of WPF's `GridSplitter`.

`Hawkynt.NativeForms.TableLayoutSplitter` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50) { MinimumSize = 80 });
table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 5)); // the bar's own column
table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
var splitter = new TableLayoutSplitter();
splitter.SplitterMoved += (_, _) => Console.WriteLine(string.Join(" | ", table.GetColumnWidths()));
table.Controls.Add(new TreeView { Dock = DockStyle.Fill }, 0, 0);
table.Controls.Add(splitter, 1, 0);
table.Controls.Add(new ListView { Dock = DockStyle.Fill }, 2, 0);
form.Controls.Add(table);
```

## API

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Dock` | `DockStyle` | `Fill` | The bar fills its cell. `Dock` or `Anchor` put it at an edge of a cell it shares with other controls, which also decides what it resizes. |
| `DragIncrement` | `int` | `1` | The steps a drag moves in, in pixels; `ArgumentOutOfRangeException` below 1. |
| `KeyboardIncrement` | `int` | `10` | How far an arrow key moves the bar, in pixels; `ArgumentOutOfRangeException` below 1. |
| `ResizeBehavior` | `TableResizeBehavior` | `BasedOnAlignment` | Which two tracks it resizes: `PreviousAndNext`, `PreviousAndCurrent`, `CurrentAndNext`, or by its place in the cell. |
| `ResizeDirection` | `TableResizeDirection` | `Auto` | `Columns`, `Rows`, or by its place in the cell and its shape. |

### Events

| Event | Description |
|---|---|
| `SplitterMoved` | `SplitterEventArgs`: raised once when a drag that moved something ends, and after each move by a key, with the pointer (`X`/`Y`, the bar's client coordinates) and the bar's upper-left corner (`SplitX`/`SplitY`, the table's client coordinates). |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Direction.** With `Auto` a bar that does not stretch across the width of its cell resizes columns; else one that does
  not stretch across the height resizes rows; else its shape decides: taller than wide, or square, resizes columns.
- **Tracks.** With `BasedOnAlignment` a bar at the left or top of its cell resizes the track before its own and its own, one
  at the right or bottom its own and the next, one that fills or is centred those before and after. It does nothing
  where one of the two does not exist, or where it spans several tracks of that direction.
- **Percent tracks on both sides** share what they have together anew. Every percent track of that direction then has
  its size in pixels as its weight, so all keep their ratio when the table is resized, and the others stay as they are.
- **Any other track**, fixed or auto-sized, changes by the distance and becomes `Absolute` (an auto-sized one leaves its
  `SharedSizeGroup` by that). With two of them only the first one changes, and what follows moves along.
- **Limits.** `MinimumSize` and `MaximumSize` of the tracks hold. The bar's own track gets no smaller than the bar. A fixed track
  grows only into what the percent tracks can give; without any, until the bar is at the edge of the table.
- **Sharing a cell.** A bar pinned to a cell another control is pinned to stays there, in both
  [`CellLayout`](tablelayoutpanel.md#cells-as-in-windows-forms)s, and lies over it when it is added later.
- **The drag is live**; `Escape` before the release, or losing the focus, restores the tracks, without `SplitterMoved`.
- **Keyboard**: the bar is a tab stop; the arrow keys along its direction move it while it has the focus.
- The pointer shows the west–east or north–south sizing cursor. The bar paints its `BackColor`, and a focus ring.
- Runs on every backend from the same Core code (Win32, GTK 3, Cocoa).

## Differences from WPF's GridSplitter

- It stretches in its cell by default, so a bar in a column of its own needs no setting; `GridSplitter` is right-aligned.
- There is no `ShowsPreview`: the tracks follow the pointer.
- WPF lets a fixed track grow until the bar is out of sight.
- WPF restores only the two tracks on `Escape`, not the weights of the others.
