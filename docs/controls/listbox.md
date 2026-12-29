# ListBox

> An owner-drawn list with the full set of WinForms selection modes, optional per-item icons,

![ListBox in the NativeForms demo](../screenshots/03-lists.png)
> wheel/keyboard scrolling and a one-way `DataSource` snapshot — items are arbitrary objects rendered
> through reflection-free selector delegates.

`Hawkynt.NativeForms.ListBox` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;

var list = new ListBox { Bounds = new(0, 0, 120, 88) }; // 4 rows at the default 22 px row height
list.DisplaySelector = static item => ((Device)item!).Name;
list.ImageSelector = static item => ((Device)item!).Icon;
list.Items.AddRange([new Device("Printer", null), new Device("Scanner", null)]);
list.SelectedIndexChanged += (_, _) => Console.WriteLine(string.Join(", ", list.SelectedIndices));

// Windows-style multi-selection: plain click replaces, Ctrl toggles, Shift ranges from the anchor.
list.SelectionMode = SelectionMode.MultiExtended;

// One-way binding convenience: snapshot any sequence into Items.
list.DataSource = new[] { new Device("Camera", null) };

sealed record Device(string Name, IImage? Icon);
```

Plain values work without any selector: the default `DisplaySelector` calls `ToString()`, so
`list.Items.AddRange(["a", "b", "c"])` renders as-is.

### Owner drawing

```csharp
var swatches = new ListBox { DrawMode = DrawMode.OwnerDrawVariable };
swatches.Items.AddRange(["Red", "Green", "Blue"]);
swatches.MeasureItem += (_, e) => e.ItemHeight = 18 + (e.Index * 4); // asked once per item
swatches.DrawItem += (_, e) => {
  e.DrawBackground();                                     // selection highlight or the list's colour
  e.Graphics.DrawText((string)swatches.Items[e.Index]!, e.Font, e.ForeColor, e.Bounds, ContentAlignment.MiddleLeft);
  e.DrawFocusRectangle();                                 // the theme's focus ring on the focused row
};
```

`DrawItem` hands an `IGraphics`-based `DrawItemEventArgs` — `Graphics`, `Index`, `Bounds`, `State`
(`DrawItemState` flags), `Font`, `ForeColor`, `BackColor`, `DrawBackground()`, `DrawFocusRectangle()` —
clipped to the row. One instance is rewritten for every row, so owner drawing allocates nothing per
frame; do not keep it past the call.

A subclass can paint or measure a row with arguments of its own, as in WinForms:
`new DrawItemEventArgs(e.Graphics, e.Font, bounds, e.Index, e.State[, foreColor, backColor])` (a selected row
takes the theme's selection colours; no colours means the theme's text on the list background) and
`new MeasureItemEventArgs(e.Graphics, e.Index[, itemHeight])`. Converted GDI+ drawing code passes its
`Graphics`' `Surface`.

## API

Inherits the common members of [`Control`](control.md).

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `DataSource` | `IEnumerable?` (set) | — | Clears `Items` and copies the sequence in (one-way snapshot, not a live view). |
| `SetDataSource<T>(IEnumerable<T>, string?)` | Replaces the items and resolves `displayMember` through the `[Bindable]` generator — the Windows Forms shape, without reflection. See [MVVM](../mvvm.md#binding-a-list-by-member-name--bindable). |
| `DisplaySelector` | `Func<object?, string>` | `ToString()` | Produces the display text for an item. Setting `null` restores the default. |
| `FocusedIndex` | `int` (get) | `-1` | The caret row keyboard navigation operates on — independent of the selection in the multi modes. |
| `ImageSelector` | `Func<object?, IImage?>?` | `null` | Optional selector producing a leading icon per item; `null` result means none. The icon's box is the row height minus 4; an icon is drawn pixel for pixel when it matches the box's device size, enlarged by whole factors (nearest-neighbour, centred) when smaller, reduced smoothly when larger. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` draws no frame; `FixedSingle` and `Fixed3D` both draw the theme's field frame. |
| `CustomTabOffsets` | `ListBox.IntegerCollection` (get) | empty | The tab stops `UseCustomTabOffsets` applies, in dialog units (a quarter of the average character width), kept sorted without duplicates. One value repeats every that many units; several are positions, after the last one tabs fall back to every eight characters. |
| `ColumnWidth` | `int` | `0` | The width of each column of a `MultiColumn` list; `0` uses 120 pixels. Negative values throw. |
| `DrawMode` | `DrawMode` | `Normal` | `OwnerDrawFixed` paints every row through `DrawItem` at `ItemHeight`; `OwnerDrawVariable` asks `MeasureItem` for each item's height once and keeps it. Not combinable with `MultiColumn`. |
| `HorizontalExtent` | `int` | `0` | How wide the rows scroll sideways while `HorizontalScrollbar` is on; `0` measures the widest row (a normal list only — an owner-drawn one must set it). |
| `HorizontalScrollbar` | `bool` | `false` | Shows a bar along the bottom while the rows are wider than the list (single column). |
| `IntegralHeight` | `bool` | `true` | Only whole rows show; `false` also paints the part of the next row that fits. |
| `ItemHeight` | `int` | theme row height | Pixel height of a row; for `OwnerDrawVariable` the height `MeasureItem` starts from. |
| `MultiColumn` | `bool` | `false` | Items flow top to bottom into columns of `ColumnWidth`, scrolled sideways by a bar, the wheel and Left/Right. |
| `PreferredHeight` | `int` (get) | | The height that shows every item: the rows (each measured row for `OwnerDrawVariable`) plus the border, as in WinForms. |
| `ScrollAlwaysVisible` | `bool` | `false` | The vertical bar (for `MultiColumn` the horizontal one) shows even while everything fits. |
| `Sorted` | `bool` | `false` | Keeps the items in culture order by display text: turning it on sorts them, and every added or replaced item moves to its place; selection follows the items. |
| `UseCustomTabOffsets` | `bool` | `false` | Tabs advance to the stops in `CustomTabOffsets` instead of every eight average characters. |
| `UseTabStops` | `bool` | `true` | A tab in an item's text advances to the next stop, every eight average characters. |
| `Items` | `ObservableList<object?>` | empty | The items shown. Mutating the collection repaints the control. |
| `SelectedIndex` | `int` | `-1` | The first selected index, `-1` for none. Setting replaces the whole selection with the one item (in `None` mode it only moves the caret); out-of-range values coerce to `-1`. |
| `SelectedIndices` | `ListBox.SelectedIndexCollection` (get) | empty | The selected indices, always sorted ascending regardless of click order. As WinForms' collection: `Add(index)`/`Remove(index)`/`Clear()` select and deselect, `Contains`, `IndexOf` (the position within the selection), `CopyTo(Array, int)`, and `IsReadOnly` reads `true` as in WinForms. |
| `SelectedItem` | `object?` | `null` | The first selected item; setting selects by `IndexOf`. |
| `SelectedItems` | `ListBox.SelectedObjectCollection` (get) | empty | The selected items in index order — a live view over `SelectedIndices`, with the same members for items; assigning through the indexer throws `NotSupportedException`, as in WinForms. |
| `SelectionMode` | `SelectionMode` | `One` | How the user selects: `None`, `One`, `MultiSimple` or `MultiExtended`. Changing the mode clears the selection. |
| `TopIndex` | `int` | `0` | Index of the first visible row (scroll position); for `MultiColumn`, the first item of the first visible column. Setting it scrolls there as far as the rows reach (the last row stays at the bottom); set before the list is shown, it opens scrolled there. |

### Events

| Event | Description |
|---|---|
| `DrawItem` | `EventHandler<DrawItemEventArgs>`: paints one visible row of an owner-drawn list, background included. |
| `MeasureItem` | `EventHandler<MeasureItemEventArgs>`: answers one item's `ItemHeight` (and `ItemWidth`) in an `OwnerDrawVariable` list; asked once per item, while the list paints (or on a one-pixel off-screen surface when layout needs it first). Subscribing asks again for every item. |
| `SelectedIndexChanged` | Raised once per gesture when the set of selected indices changes — a Shift+click range is one event, not one per row. Removing or replacing a selected item raises it, `Items.Clear()` does not, as in WinForms. |

A subclass reacts to the change by overriding `OnSelectedIndexChanged`, which lives on `ListControl` as in WinForms; calling the base raises `SelectedValueChanged` and then `SelectedIndexChanged`, the order of WinForms, as in `ComboBox`.

### Methods

| Method | Description |
|---|---|
| `BeginUpdate()` / `EndUpdate()` | Bracket a batch of `Items` changes, as in WinForms. Mutations coalesce into one repaint anyway, so the pair holds nothing back. |
| `ClearSelected()` | Deselects every row. |
| `EnsureVisible(int index)` | Scrolls so the given index is inside the visible row range. |
| `FindString(string? s[, int startIndex])` | The first item after `startIndex` (-1: from the top), wrapping, whose display text starts with `s`, ignoring case; `ListBox.NoMatches` (-1) for none. |
| `FindStringExact(string? s[, int startIndex])` | The same for a display text equal to `s`. |
| `GetItemHeight(int index)` | The row's height: measured for `OwnerDrawVariable`, otherwise `ItemHeight`. |
| `GetItemRectangle(int index)` | The row's rectangle at the current scroll position, in client coordinates. |
| `GetSelected(int index)` | Whether the row at the given index is selected. |
| `IndexFromPoint(int x, int y)` / `IndexFromPoint(Point p)` | The row index at the given client coordinates, or `-1` for none. |
| `Sort()` (protected virtual) | Sorts `Items` while `Sorted` is on; turning `Sorted` on calls it, so a derived list can order its own way. |
| `SetSelected(int index, bool value)` | Adds the row to or removes it from the selection; throws `ArgumentException` while `SelectionMode` is `None`. |

Protected members inherited from `ListControl` (also on `ComboBox`), for subclasses:

| Member | Description |
|---|---|
| `AllowSelection` | Whether items can be selected; `false` on a `ListBox` whose `SelectionMode` is `None`. |
| `DataManager` | The `CurrencyManager` of the bound `BindingSource`, `null` for any other `DataSource`. |
| `FilterItemOnProperty(object? item[, string? field])` | The display member's (or the named member's) value of an item, read through its `[Bindable]` lookup; the item itself without one. |
| `RefreshItem(int index)` / `RefreshItems()` | Reads an item's (every item's) text again after it changed. |
| `SetItemCore(int index, object value)` / `SetItemsCore(IList items)` | Replaces one item, or all of them. |

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform list. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

A stock list shows rows of plain text at its own row height and carries one selection, so the control stays
owner-drawn when `SelectionMode` is anything but `One`, when `ImageSelector` would put an icon beside a
row, when `ItemHeight` has been set, while `DrawMode` is not `Normal`, and while `MultiColumn`,
`HorizontalScrollbar`, `ScrollAlwaysVisible` or `UseCustomTabOffsets` is on, `IntegralHeight` or `UseTabStops` is off, or
`BorderStyle` is `None`. `Sorted` keeps the widget: the core orders the items and hands it the sorted
list (Win32 creates the `LISTBOX` with `LBS_USETABSTOPS`, GTK's tree view expands tabs itself). [`CheckedListBox`](checkedlistbox.md) is **never** promoted: the
check box in each row is its own painting, and a platform list would drop it without a trace.

**The widget owns the scrolling.** `TopIndex`, `IndexFromPoint` and `EnsureVisible` go through it rather
than through arithmetic over a painter that is not running, so they report where the rows actually are.
`FocusedIndex` follows the selection, which is what a single-selection platform list keeps them as.

**Crossing the gate on a live control swaps the peer** in either direction, keeping the items and the
selection. Keyboard focus survives the swap — the promotion is state-transparent.
`UseNativeWidget` itself is read at realization only — a form that is already
showing should not change its rendering out from under the user. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new list box is 120×96, the Windows Forms `DefaultSize`.
**Virtualization.** `OnPaint` walks only the visible row window (`TopIndex` through
`TopIndex + VisibleRowCount`, plus one partial row while `IntegralHeight` is off); item count does not
affect paint cost. The rarely changed settings (owner drawing, columns, extents, sorting, border) live in
one part created on first use, so a plain list carries a single null reference for all of them; measured
heights, the widest row and split tabbed texts are cached there and never rebuilt per frame. The
control keeps no per-item UI state — a scroll index, the caret/anchor and the sorted selection list
besides the item list itself.

**Selection model.** The selection lives in one sorted index list; caret (`FocusedIndex`) and anchor
are tracked separately, which is what makes the multi modes work: in `MultiSimple` arrows move only
the caret and Space toggles it, in `MultiExtended` a plain click or arrow replaces the selection,
Ctrl+click toggles, and Shift+click or Shift+arrow selects the range from the anchor. `None` selects
nothing at all — clicks and arrows just move the caret. Every gesture ends in at most one repaint
and one `SelectedIndexChanged`.

**Binding.** Text and icon come from `DisplaySelector`/`ImageSelector` lambdas — no reflection, no
`TypeDescriptor`, trim/NativeAOT-safe. `Items` is an `ObservableList<object?>`; its `ListChanged`
event drives the repaint and keeps selection, caret and anchor pointing at the same items: inserts
shift the indices, removals prune and shift, and in `One` mode removing the selected row hands the
selection to its neighbor. With [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms`
it leaves none selected and is told of only once the list is shown, an unknown `SelectedItem` leaves the selection alone, and
another `SelectionMode` raises nothing and keeps what it allows. `Text` reads the selected item's text, and assigning it selects
the item with that text. `DataSource` is a set-only convenience that
snapshots any `IEnumerable` into `Items`.

**Theming.** Painted with the backend's `ITheme`: field background, selection background/text,
control text, border, default font. Every selected row gets the selection highlight. The default
`ItemHeight` is the theme row height.

**Keyboard and mouse.** Left-click focuses the control and applies the mode's gesture to the row
under the cursor. Up/Down move by one row, PageUp/PageDown by one visible page, Home/End jump to
first/last item — selecting in `One` and `MultiExtended`, caret-only in `None` and `MultiSimple`.
Space toggles the caret row in both multi modes. The wheel scrolls three rows per notch without
changing the selection. Keyboard moves call `EnsureVisible`. A typed letter goes to the next item
starting with it, or with the letter a `KeyPress` handler put into `KeyChar`, wrapping and ignoring case; it selects as the
arrows do. Each letter searches on its own, as in Windows Forms: typing `b`, `r` ends at an item starting with `r`. (An AppKit
list also follows several letters typed quickly.)

## Differences from System.Windows.Forms.ListBox

- **No `WmReflectCommand`**: there is no reflected Win32 WM_COMMAND; the list box raises its events itself.
- **Binding is selector-based**: `DisplaySelector`/`ImageSelector` replace `DisplayMember` (no reflection); `DataSource` is a set-only snapshot, not a live currency-managed binding.
- **`Sorted` moves items** within `Items` (one `Moved` notification each), so a bound `ObservableList` sees the order too. `BeginUpdate`/`EndUpdate` exist but hold nothing back: painting is virtualized and mutations coalesce into one repaint.
- **`IntegralHeight` keeps the bounds**: the strip too short for a row stays empty instead of the control shrinking to whole rows.
- **`MeasureItem` runs lazily** — on the first paint or layout query after an item arrives — rather than inside `Items.Add`, and `DrawItemEventArgs.Graphics` is the toolkit's `IGraphics`, not `System.Drawing.Graphics`.
- `ListBox.DefaultItemHeight` is WinForms' 13 pixels; the painted list uses the theme row height. `AddItemsCore` (obsolete), `CreateItemCollection` and the `ObjectCollection` constructors are out of scope: `Items` is an `ObservableList<object?>` owned by the list.
- `SetSelected`/`ClearSelected`/`GetSelected` exist as in WinForms; `SelectedIndexChanged` fires once per gesture, not once per changed row.
- **`ListControl` is not derived directly**: its constructor is not open to other assemblies, since a NativeForms list control is a `ListBox` or a `ComboBox`; a custom list derives from one of them.
