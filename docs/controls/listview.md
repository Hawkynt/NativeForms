# ListView

> An owner-drawn list view painted in the native theme, covering the full view family — `Details`

![ListView in the NativeForms demo](../screenshots/03-lists.png)
> (multi-column grid with a header row), `List`, `LargeIcon`, `SmallIcon` and `Tile` — with groups
> flattened into header rows, vetoable check boxes, extended Ctrl/Shift multi-selection, in-place
> sorting, label editing through a hosted native text box, and painting virtualized to the visible
> row window in every view.

`Hawkynt.NativeForms.ListView` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var list = new ListView { Bounds = new(0, 0, 300, 220) }; // Details by default
list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
list.Items.AddRange(
[
    new ListViewItem("File1", "1 KB"),
    new ListViewItem("File2", "2 KB"),
    new ListViewItem("File3", "3 KB"),
]);
list.SelectedIndexChanged += (_, _) => Console.WriteLine(list.SelectedItems.Count);

list.Sorting = SortOrder.Ascending; // sorts Items in place; header clicks re-sort and flip

var docs = new ListViewGroup("Documents");
list.Groups.Add(docs);
list.Items[0].Group = docs; // File1 now renders under the "Documents" header row

list.CheckBoxes = true;
list.ItemCheck += (_, e) => e.NewValue &= e.Index != 0; // veto: item 0 stays unchecked
list.ItemChecked += (_, e) => Console.WriteLine($"{e.Item.Text}: {e.Item.Checked}");

list.LabelEdit = true;              // F2 (or BeginEdit) opens the hosted editor
list.View = ListViewView.LargeIcon; // icon grid; SmallIcon and Tile flow the same way
```

## API

Inherits the common members of [`Control`](control.md).

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Activation` | `ItemActivation` | `Standard` | What activates an item: `Standard` a double-click, `OneClick` a single click (items then underline under the pointer), `TwoClick` a click on the already selected item. Enter always activates. |
| `Alignment` | `ListViewAlignment` | `Top` | How the icon views flow: `Top`/`Default`/`SnapToGrid` fill rows left to right, `Left` fills columns top to bottom (ungrouped, non-virtual lists). |
| `AllowColumnReorder` | `bool` | `false` | Whether a Details header can be dragged to another position; see `ColumnReordered` and `ColumnHeader.DisplayIndex`. |
| `AutoArrange` | `bool` | `true` | Whether the icon views re-flow on resize. Off, the number of cells per row is kept from the first layout until `ArrangeIcons` or a view change. |
| `BackgroundImage` / `BackgroundImageLayout` | `IImage?` / `ImageLayout` | `null` / `None` | From [`Control`](control.md#background-image), painted over `BackColor` behind the items. The layout defaults to `None` (untiled in the top-left corner). |
| `BackgroundImageTiled` | `bool` | `false` | WinForms' switch over the layout: `true` is `BackgroundImageLayout = Tile`, `false` is `None`; it reads `true` while the layout is `Tile`. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | The frame: `None`, or the themed border (`FixedSingle` and `Fixed3D` draw the same one). |
| `CheckBoxes` | `bool` | `false` | Whether every item shows a themed check box; see `ListViewItem.Checked`. |
| `CheckedIndices` | `CheckedIndexCollection` | (live) | The indices of the currently checked items — a live view backed by the item states, with WinForms' `Contains`, `IndexOf` and `CopyTo`; read-only. |
| `CheckedItems` | `CheckedListViewItemCollection` | (live) | The currently checked items — a live view over [`CheckedIndices`](listview.md), with `Contains`, `IndexOf`, `CopyTo` and the keyed `this[string]`/`IndexOfKey`/`ContainsKey` (item `Name`, ignoring case); read-only. |
| `Columns` | `ObservableList<ColumnHeader>` | empty | The columns for Details view. Mutating the collection repaints the control. |
| `FocusedIndex` | `int` (get) | `-1` | The caret item keyboard navigation operates on, `-1` before any interaction. |
| `FocusedItem` | `ListViewItem?` | `null` | The item at `FocusedIndex`; setting an item of this list moves the caret there without changing the selection. |
| `FullRowSelect` | `bool` | `true` | Whether the selection highlight spans the full Details row; when `false` it covers only the first column. |
| `GridLines` | `bool` | `false` | Whether Details draws grid lines between rows and columns. |
| `GroupImageList` | `ImageList?` | `null` | The icon store for the group header images (`ListViewGroup.TitleImageIndex`/`TitleImageKey`). |
| `Groups` | `ObservableList<ListViewGroup>` | empty | The groups items can join via `ListViewItem.Group`, rendered in this order. |
| `HeaderStyle` | `ColumnHeaderStyle` | `Clickable` | The Details header row: `Clickable` raises `ColumnClick` and sorts, `Nonclickable` only shows it, `None` hides it. |
| `HideSelection` | `bool` | `true` | Whether the selection highlight is hidden while the list does not have focus. |
| `HotTracking` | `bool` | `false` | Turns on hover tracking the classic way: also sets `HoverSelection` and `Activation = OneClick`. |
| `HoverSelection` | `bool` | `false` | Whether resting the pointer on an item selects it. |
| `IsEditing` | `bool` (get) | `false` | Whether a label edit is currently in progress. |
| `InsertionMark` | `ListViewInsertionMark` (get) | no bar | WinForms' insertion mark for drag-and-drop in the LargeIcon, SmallIcon and Tile views: `Index` (-1, no bar), `AppearsAfterItem`, `Color` (the list's `ForeColor` until set), `Bounds` (a 2-pixel bar at the item's leading or trailing edge, empty elsewhere) and `NearestIndex(Point)`, the item whose cell centre is nearest. |
| `ItemHeight` | `int` | theme row height | Pixel height of a row and of the header. |
| `Items` | `ObservableList<ListViewItem>` | empty | The items shown. Mutating the collection repaints; selection, caret and a pending label edit shift and prune with it. |
| `ItemSorter` | `Comparison<ListViewItem>?` | `null` | A custom item ordering — the delegate-shaped stand-in for the classic `ListViewItemSorter`. Wins over `Sorting`; assigning a non-null comparison sorts immediately. |
| `LabelEdit` | `bool` | `false` | Whether the user can edit item labels; see `BeginEdit`. |
| `ListViewItemSorter` | `IComparer?` | `null` | WinForms' sorter object: sets `ItemSorter` to its `Compare` and sorts at once; reads back `null` once `ItemSorter` is set to something else. |
| `LabelWrap` | `bool` | `true` | Whether LargeIcon labels wrap onto two lines (an ellipsis ends a longer one); off, a label stays on one line. |
| `LargeImageList` | `ImageList?` | `null` | The icon store for `LargeIcon` and `Tile` (via `ListViewItem.ImageIndex`); its image size drives those views' cell size. |
| `MultiSelect` | `bool` | `true` | Whether Ctrl/Shift gestures can select more than one item. Turning it off collapses the selection to its first index. |
| `OwnerDraw` | `bool` | `false` | Whether `DrawItem`, `DrawSubItem` and `DrawColumnHeader` paint the items and headers; see Notes. |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, columns, icons, the label editor and the scroll bar run from the right. See [right-to-left layout](control.md#right-to-left). |
| `Scrollable` | `bool` | `true` | Whether the list scrolls; off, no scroll bar shows and the wheel does nothing. |
| `SelectedIndex` | `int` | `-1` | The first selected index, `-1` for none. Setting it replaces the whole selection and scrolls the item into view; out-of-range values coerce to `-1`. |
| `SelectedIndices` | `SelectedIndexCollection` (get) | empty | The selected indices, always sorted ascending. As in WinForms, `Add(index)` selects a row (alone without `MultiSelect`), `Remove(index)` deselects it and `Clear()` deselects all, each raising `SelectedIndexChanged`; `Contains`, `IndexOf` and `CopyTo` answer as WinForms'. |
| `SelectedItem` | `ListViewItem?` | `null` | The first selected item; setting selects it alone (by `IndexOf`). |
| `SelectedItems` | `SelectedListViewItemCollection` (get) | empty | The selected items in index order — a live, allocation-free view over `SelectedIndices`, with `Contains`, `IndexOf`, `CopyTo`, the keyed `this[string]`/`IndexOfKey`/`ContainsKey` and `Clear()` (deselects all); otherwise read-only. |
| `ShowColumnHeaders` | `bool` | `true` | Whether the header row is shown (Details view only); the same switch as `HeaderStyle != None`. |
| `ShowGroups` | `bool` | `true` | Whether items render under their group's header section — in every view except `List`, like the classic control. No effect while `Groups` is empty. |
| `ShowItemToolTips` | `bool` | `false` | Whether resting on an item shows its `ListViewItem.ToolTipText`. |
| `SmallImageList` | `ImageList?` | `null` | The icon store for the remaining views and the column header icons; its image size drives the `SmallIcon` cell size. |
| `Sorting` | `SortOrder` | `None` | The automatic sort direction over the item text (or the last clicked column's text). Assigning `Ascending`/`Descending` sorts immediately; `None` stops sorting without restoring the old order. |
| `StateImageList` | `ImageList?` | `null` | Images shown before the icon by `ListViewItem.StateImageIndex`; with `CheckBoxes` on, its images 0 and 1 replace the check glyph. |
| `TileSize` | `Size` | empty | The Tile view cell size; empty derives it from the large icon size. |
| `TopIndex` | `int` (get) | `0` | Index of the first visible flattened row (scroll position). Group header rows count as rows; in the icon views a row spans a whole rank of cells. |
| `TopItem` | `ListViewItem?` | `null` | The item on the first shown row; setting an item of this list scrolls it to the top as far as the rows reach. Throws `InvalidOperationException` in the `LargeIcon`, `SmallIcon` and `Tile` views, as in WinForms. |
| `View` | `ListViewView` | `Details` | Item arrangement. Changing it commits a pending label edit. |
| `VirtualListSize` | `int` | `0` | The number of rows in `VirtualMode`. |
| `VirtualMode` | `bool` | `false` | Whether items are served on demand by `RetrieveVirtualItem` instead of held in `Items`. |

### Events

| Event | Description |
|---|---|
| `AfterLabelEdit` | Raised after a label edit finished. `LabelEditEventArgs` carries the `Item` index and the entered `Label` (`null` when the edit was cancelled); setting `CancelEdit` discards the text and keeps the item's current label. |
| `BeforeLabelEdit` | Raised before a label edit opens; setting `CancelEdit` keeps the editor closed. |
| `CacheVirtualItems` | Raised in `VirtualMode` before a paint needs rows outside the range last announced; `StartIndex`/`EndIndex` is the visible range (one reused instance too). |
| `ColumnClick` | Raised when a clickable Details column header is clicked, before any automatic sort; `ColumnClickEventArgs.Column` is the index into `Columns`. |
| `ColumnReordered` | Raised before a dragged header moves; `OldDisplayIndex`, `NewDisplayIndex` and `Header` describe the move, `Cancel` keeps the old order. |
| `ColumnWidthChanged` | Raised after a column's width changed, by a divider drag or in code. |
| `ColumnWidthChanging` | Raised while a divider is dragged; `NewWidth` can be adjusted and `Cancel` keeps the width. Code can build the arguments with WinForms' `ColumnWidthChangingEventArgs(columnIndex, newWidth, cancel)`, and a label edit's with `LabelEditEventArgs(item)` (no label). |
| `DrawColumnHeader` | With `OwnerDraw`, paints one header cell; `DrawDefault = true` leaves it to the list. |
| `DrawItem` | With `OwnerDraw`, paints one item (in Details, its row background); `DrawDefault = true` leaves it to the list. |
| `DrawSubItem` | With `OwnerDraw`, paints one Details cell; `DrawDefault = true` leaves it to the list. |
| `GroupCollapsedStateChanged` | Raised after a group was collapsed or expanded, by a click on its header glyph or in code. |
| `GroupTaskLinkClick` | Raised when a group's `TaskLink` is clicked. |
| `ItemActivate` | Raised when an item is activated — double-click or Enter on the caret item. |
| `ItemCheck` | Raised before an item's check state flips. `ItemCheckEventArgs` (the same type [`CheckedListBox`](checkedlistbox.md) uses) carries `Index`, `CurrentValue` and a writable `NewValue`; a handler vetoes the flip by resetting `NewValue` to `CurrentValue`. |
| `ItemChecked` | Raised after an item's check state flipped; `ItemCheckedEventArgs.Item` is the item. Vetoed flips raise nothing. |
| `ItemDrag` | Raised when the user starts dragging an item. |
| `ItemMouseHover` | Raised once when the pointer rests on an item. |
| `ItemSelectionChanged` | Raised for every item whose selection changed, with `Item`, `ItemIndex` and `IsSelected`; also for a selected item that is removed or replaced. |
| `RetrieveVirtualItem` | Raised in `VirtualMode` for each row painted or queried; the handler sets `Item`. The arguments are one reused instance, so do not keep them. |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |
| `SearchForVirtualItem` | Raised in `VirtualMode` by `FindItemWithText` and by letters typed on the list; the handler sets `Index` to the match. |
| `SelectedIndexChanged` | Raised once per gesture when the set of selected indices changes — a Shift range over ten rows is one event. `Items.Clear()` raises nothing, and an item added with `Selected` set is selected, as in WinForms. With [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` the selection and check events of a list that is not shown yet come when it is. |
| `VirtualItemsSelectionRangeChanged` | Raised in `VirtualMode` when a range of rows was selected or cleared at once (Shift range, Ctrl+A, clearing). |

### Methods

| Method | Description |
|---|---|
| `ArrangeIcons()` | Re-flows the icon views now; with `AutoArrange` off this takes the current width as the new cells-per-row count. |
| `ArrangeIcons(ListViewAlignment value)` | The same; the cells keep flowing as `Alignment` says. An undefined value throws. |
| `AutoResizeColumn(int columnIndex, ColumnHeaderAutoResizeStyle style)` | Sizes the column: `ColumnContent` to the longest text of its cells (in the first column with room for the check box and icon; a virtual list measures its shown rows), `HeaderSize` to its caption, the last shown column also reaching the right edge; `None` keeps the width. Before the list is shown the column keeps WinForms' -1 or -2 and fits once it is. |
| `AutoResizeColumns(ColumnHeaderAutoResizeStyle style)` | The same for every column. |
| `BeginUpdate()` / `EndUpdate()` | Bracket a batch of `Items` changes, as in WinForms; the rows re-flatten and repaint once at the next frame anyway, so the pair holds nothing back. |
| `BeginEdit(int index)` | Starts editing the given item's label: a hosted native text box appears over it, pre-filled and fully selected. Throws `InvalidOperationException` while `LabelEdit` is off. |
| `Clear()` | Removes every item and every column, as in WinForms. |
| `EndEdit(bool cancel)` | Ends a pending label edit, committing the editor's text (or discarding it when `cancel` is set), then raises `AfterLabelEdit` — whose handler may still veto the commit. A no-op with no edit in progress. |
| `EnsureVisible(int index)` | Scrolls so the given item is inside the visible row window. |
| `FindNearestItem(SearchDirectionHint dir, int x, int y)` (or a `Point`) | In the LargeIcon and SmallIcon views (else `InvalidOperationException`), the item whose cell centre lies nearest the point strictly in the direction, not counting the item under the point; `null` for none. |
| `FindItemWithText(string text, bool includeSubItemsInSearch = false, int startIndex = 0, bool isPrefixSearch = true)` | The first item from `startIndex` whose text (or, optionally, a sub-item's) starts with `text`, ignoring case; `null` for none. In `VirtualMode` it asks `SearchForVirtualItem`. |
| `GetItemAt(int x, int y)` | The item under a client point, or `null`. |
| `GetItemBounds(int index)` | The item's cell rectangle in client coordinates for the current scroll position (possibly outside the visible area). Details and List cells span the full control width. Throws for out-of-range indices. |
| `GetItemRect(int index)` | The same rectangle, under its WinForms name. |
| `GetItemRect(int index, ItemBoundsPortion portion)` | A part of the cell: `Entire` (the cell), `Icon` (zero wide in the Details, List and SmallIcon views when the item shows none), `Label`, or `ItemOnly` (icon and label). Throws for an out-of-range index and `InvalidEnumArgumentException` for an undefined portion. |
| `HitTest(int x, int y)` (or a `Point`) | A `ListViewHitTestInfo`: the `Item` under the point (the whole cell counts), in the Details view the `SubItem` (cell) of the column there, and the `Location` — `StateImage` (check box or state image), `Image`, `Label` (a later Details column is its cell's label) or `None` off every item. |
| `RedrawItems(int startIndex, int endIndex, bool invalidateOnly)` | Repaints those items' cells (at once unless `invalidateOnly`); out-of-range indices throw `ArgumentOutOfRangeException`, a start after the end `ArgumentException`. |
| `Sort()` | Sorts `Items` in place — stably — by `ItemSorter` when set, else by the active column's text in the `Sorting` direction; a no-op while neither is active. Selected items stay selected and the caret follows its item. |

### ListViewItem

Constructors: `ListViewItem()`, `ListViewItem(string text)`,
`ListViewItem(string text, params string[] subItems)`, and WinForms': `ListViewItem(string text, int imageIndex)`,
`ListViewItem(string[] items)` (the first text is the label), with an `int imageIndex` or `string imageKey`,
`ListViewItem(ListViewSubItem[] subItems, int imageIndex)` (or `string imageKey`; the cell objects become the item's
`Cells`), and each of these with a trailing `ListViewGroup group`, plus `ListViewItem(ListViewGroup group)` and
`ListViewItem(string text, ListViewGroup group)`, and `ListViewItem(string[] items, int imageIndex` (or `string imageKey`)`,
Color foreColor, Color backColor, Font font[, ListViewGroup group])` (empty colours and a `null` font keep the list's). WinForms' `ListViewItem(string text, string imageKey)` is not here:
the two-string constructor takes a column text, so the importer writes `new ListViewItem(text) { ImageKey = key }`.

| Member | Type | Default | Description |
|---|---|---|---|
| `Cells` | `ListViewSubItemCollection` (get) | the label's cell | Every cell of the row as a `ListViewSubItem`, the item's own `Text` first, as WinForms' `SubItems`: `Cells[1].Text` is the second column. See below. |
| `BackColor` | `Color` | the list's | The item's background, painted while it is not selected: the whole row in the Details view (each cell's own while `UseItemStyleForSubItems` is off), its cell in the others. It is cell 0's `BackColor`. |
| `Checked` | `bool` | `false` | The check state. Writes on an attached item run through the vetoable `ItemCheck` pipeline; detached items flip silently. |
| `Bounds` | `Rectangle` (get) | empty | The item's cell, as `GetItemBounds(Index)`; empty for an item in no list or in a collapsed group. |
| `Font` | `Font` | the list's | The font of the item's texts (of the label alone while `UseItemStyleForSubItems` is off); cell 0's `Font`. Rows keep the list's height. |
| `Focused` | `bool` | `false` | Whether the item is its list's `FocusedItem`; setting it moves the caret without changing the selection. |
| `ForeColor` | `Color` | the list's | The colour of the item's texts while it is not selected (of the label alone while `UseItemStyleForSubItems` is off); cell 0's `ForeColor`. |
| `Position` | `Point` | (-1, -1) | The cell's top-left corner, (-1, -1) for an item in no list. Setting it in the LargeIcon, SmallIcon or Tile view moves the item to the cell nearest the point (to the end past the last cell); the other views place nothing, as in WinForms. |
| `Group` | `ListViewGroup?` | `null` | The group the item renders under, `null` for the default section. Changing it re-flattens the presentation. |
| `Image` | `IImage?` | `null` | The explicit icon; `null` falls back to `ImageIndex`. |
| `ImageIndex` | `int` | `-1` | Index into the owner's image list (large or small, per view), `-1` for none. |
| `ImageList` | `ImageList?` (get) | `null` | The list's image list the icon comes from in the current view: `LargeImageList` for LargeIcon and Tile, else `SmallImageList`. |
| `IndentCount` | `int` | `0` | How many small-icon widths the label is indented in the Details view; negative values throw. |
| `Index` | `int` (get) | `-1` | The item's position in its list's `Items`; `-1` for an item in no list. |
| `ListView` | `ListView?` (get) | `null` | The list the item is in. |
| `Name` | `string` | `""` | The item's key, as WinForms' `Name`; never painted, `null` becomes `""`. |
| `Selected` | `bool` | `false` | Whether the item is selected. Writes on an attached item change the owner's selection (respecting `MultiSelect`) and raise its event; detached items just store the flag. |
| `StateImageIndex` | `int` | `-1` | Index into the owner's `StateImageList`, `-1` for none. |
| `SubItems` | `List<string>` (get) | empty | Texts for the remaining Details columns, in column order; the Tile view shows the first as its greyed second line. |
| `Tag` | `object?` | `null` | Arbitrary caller data. |
| `Text` | `string` | `""` | Primary label — first column in Details, the whole cell in every other view. Setting it repaints an attached control. |
| `ToolTipText` | `string` | `""` | The tip shown while `ShowItemToolTips` is on. |
| `UseItemStyleForSubItems` | `bool` | `true` | Every cell shows the item's colours and font; off, each Details cell shows its own `ListViewSubItem` style. |

| Method | Description |
|---|---|
| `BeginEdit()` | Starts a label edit on the owning control; throws while detached or while the owner's `LabelEdit` is off. |
| `Clone()` | A copy with the text, column texts, icon, images, tip, the same `Tag`, the group, the check state, the colours, fonts and indent; in no list, not selected, and like WinForms without a `Name`. The copy of a derived class is of that class: `CreateCloneInstance()` (protected virtual) copies its fields as they are, subscribers of its own events included, where WinForms runs the parameterless constructor; override it with `=> new MyClass()` for that. For a class without a public parameterless constructor WinForms' `Clone` throws a `MissingMethodException`; here it copies. An override of `Clone` returns `ListViewItem`. |
| `EnsureVisible()` | Scrolls the item's list until the item is on screen. |
| `FindNearestItem(SearchDirectionHint dir)` | The list's `FindNearestItem` from the centre of the item's cell. |
| `GetBounds(ItemBoundsPortion portion)` | The list's `GetItemRect(Index, portion)`; empty in no list. |
| `GetSubItemAt(int x, int y)` | The item's cell under the point in the Details view, `null` when the point is not on this item. |
| `Remove()` | Removes the item from its list; a no-op for an item in no list. |

#### Cells (ListViewSubItem, ListViewSubItemCollection)

`Cells` is WinForms' `SubItems` (the importer renames it): cell 0 is the label, cell *n* the `SubItems[n - 1]` text,
so `Count` is one more than `SubItems.Count` and never less than one. A cell object reads and writes the text it
stands for, so `Text`, `SubItems` and `Cells` always agree; cells are made the first time they are asked for and
kept, so the same cell answers every time. A change made straight to `SubItems` that adds or removes a text starts
the cells after the label afresh (the old cell objects keep their last text and style, alone); the label's cell, and so
the item's style, stays.

| Member | Description |
|---|---|
| `this[int]` | The cell; setting it puts another cell object, and its text, in that place. |
| `this[string]`, `IndexOfKey`, `ContainsKey`, `RemoveByKey` | Find a cell by `Name`, ignoring case; cell 0's `Name` is the item's. An empty key finds none. |
| `Add(string)`, `Add(string, Color, Color, Font)`, `Add(ListViewSubItem)`, `AddRange(…)`, `Insert(int, ListViewSubItem)` | Add cells (a cell object takes its text along); `null` entries of `AddRange` are skipped. |
| `Remove`, `RemoveAt`, `Clear()` | Remove cells; removing cell 0 makes the next text the label; `Clear` leaves one blank label cell. A removed cell keeps its text. |
| `IndexOf`, `Contains`, `CopyTo`, `Count`, `IsReadOnly` | As in WinForms. |

`ListViewSubItem` has `Text`, `Name`, `Tag`, `ForeColor`, `BackColor` and `Font` (its own, else the list's;
`ResetStyle()` drops its own), and `Bounds` — in the Details view the whole row for cell 0 and its
column's span of the row for the others, empty in the other views, for a cell without a column and off a list — and
the constructors `ListViewSubItem()`, `ListViewSubItem(ListViewItem owner, string text)` and
`ListViewSubItem(ListViewItem owner, string text, Color foreColor, Color backColor, Font font)`.

### ListViewGroup

Constructors: `ListViewGroup()`, `ListViewGroup(string header)`, and WinForms' `ListViewGroup(string key, string headerText)`
and `ListViewGroup(string header, ContentAlignment headerAlignment)` (WinForms' `HorizontalAlignment`, which the importer
maps). `Groups.Add(string key, string headerText)` appends a new keyed group, as in WinForms, and `Groups.GroupByKey(key)` finds the first group with that `Name`, case-sensitively (WinForms' `Groups[key]`, which the importer rewrites to it).

| Member | Type | Default | Description |
|---|---|---|---|
| `CollapsedState` | `ListViewGroupCollapsedState` | `Default` | `Default` shows no collapse glyph; `Expanded`/`Collapsed` show one, and `Collapsed` hides the group's items. |
| `Footer` | `string` | `""` | A line shown below the group's items. |
| `FooterAlignment` | `ContentAlignment` | `MiddleLeft` | Where the footer text sits across its row; only the column counts. |
| `Header` | `string` | `""` | The caption shown in the group's header row. |
| `HeaderAlignment` | `ContentAlignment` | `MiddleLeft` | Where the caption and its subtitle sit across the header row (left, centred or right); only the column counts. |
| `Items` | `GroupItemCollection` (get) | empty | The items of the group's list that are in the group, in list order. `Add`/`AddRange` put an item in the group (`ListViewItem.Group`), `Remove`/`Clear` take it out; an item still has to be in the list's `Items` to show, and a group in no list counts none (WinForms keeps its own list). |
| `ListView` | `ListView?` (get) | `null` | The list the group is one of the `Groups` of. |
| `Name` | `string` | `""` | The group's key; never painted. |
| `Subtitle` | `string` | `""` | Greyed text after the caption. |
| `Tag` | `object?` | `null` | Arbitrary caller data. |
| `TaskLink` | `string` | `""` | A link at the header's trailing edge; a click raises `GroupTaskLinkClick`. |
| `TitleImageIndex` / `TitleImageKey` | `int` / `string?` | `-1` / `null` | The header icon from `GroupImageList`; the index wins. |

### ColumnHeader

Constructors: `ColumnHeader()`, `ColumnHeader(string text)`, `ColumnHeader(string text, int width)`.

| Member | Type | Default | Description |
|---|---|---|---|
| `DisplayIndex` | `int` | its index | Where the column is shown. Setting it moves the column (the model order in `Columns` stays); set before the column is added, it is applied when it joins. |
| `ImageIndex` / `ImageKey` | `int` / `string?` | `-1` / `null` | The header icon from the owner's `SmallImageList`; the index wins. |
| `ImageList` | `ImageList?` (get) | `null` | The owner's `SmallImageList`, which the header icon comes from. |
| `Index` | `int` (get) | `-1` | The column's position in its list view's `Columns`; `-1` while it is in none. |
| `ListView` | `ListView?` (get) | `null` | The list view the column belongs to. |
| `Name` | `string` | `""` | The column's key, as WinForms' `Name`: what `Columns.IndexOfKey`, `ContainsKey` and `RemoveByKey` look it up by, ignoring case. Never painted; `null` becomes `""`. |
| `Tag` | `object?` | `null` | Arbitrary caller data. |
| `Text` | `string` | `""` | Header caption. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Alignment of header and cell text. |
| `Width` | `int` | `120` | Column width in pixels; a header divider drag changes it (see `ColumnWidthChanging`). WinForms' -1 fits the column to its content and -2 to its caption: at once on a shown list, else when it is shown. |

| Method | Description |
|---|---|
| `AutoResize(ColumnHeaderAutoResizeStyle style)` | Sizes the column as `ListView.AutoResizeColumn` does; a column in no list keeps its width. |
| `Clone()` | A copy of the caption, width and alignment, as WinForms' `Clone`; in no list. |

`Columns` also takes the shapes of WinForms' `ColumnHeaderCollection`, as extension members
(`ColumnHeaderCollectionExtensions`): `Add` with a caption; a caption and width; a caption, width and
`TextAlign`; a key and caption; a key, caption and width; or a key, caption, width, `TextAlign` and an image
index or key; each returns the new column. `Insert` takes the same shapes behind an index. `IndexOfKey`,
`ContainsKey` and `RemoveByKey` (an unknown key does nothing) work on `Name`, ignoring case. A column given no
width keeps the default width; WinForms' -1 fits it to its content and -2 to its caption, as `Width` does.
`ColumnByKey(key)` is WinForms' `Columns[key]` (`null` for no match); the importer rewrites the indexer to it.

`Items` likewise takes the shapes of WinForms' `ListViewItemCollection` (`ListViewItemCollectionExtensions`):
`Add` with a label; a label and an icon index or key; or a key, label and an icon index or key; each returns the
new item, and `Insert` takes the same shapes behind an index. `IndexOfKey`, `ContainsKey`, `RemoveByKey` and
`ItemByKey` (WinForms' `Items[key]`, which the importer rewrites to it) work on the item's `Name`, ignoring case;
`Find(key, searchAllSubItems)` returns every item so keyed, with `searchAllSubItems` also those with a cell so keyed.

### ListViewView

All five members are painted — none falls back. `Details` is the multi-column grid with the
optional header; `List` a single full-width column that never groups. The remaining three flow
cells left-to-right in rows: `LargeIcon` centers the icon above a centered label, `SmallIcon` puts
the icon beside a fixed-width label, and `Tile` puts the large icon beside a two-line block — the
label above the greyed first sub-item.

## Notes

- **Default size.** A new list view is 121×97, the Windows Forms `DefaultSize`.
**Virtualization.** Every view paints flat rows: group header rows interleaved with runs of item
cells (one item per row in Details/List, a rank of cells in the icon views). Without grouping the
rows are pure arithmetic over the item indices — nothing is materialized; with grouping the display
order is flattened lazily, so structural changes only mark it dirty and the next access rebuilds.
Painting walks only the rows intersecting the client area, so 100 000 items cost the same handful
of operations as ten — in any view, grouped or not. The wheel scrolls three rows per notch.

**Grouping.** Groups render in `Groups` order as an accent-colored caption over a separator rule,
each followed by its member items in collection order; items with no (or an unlisted) group gather
under a trailing "Default" section, and empty groups are skipped. Header rows take no selection —
clicking one selects nothing — and keyboard navigation follows the display order across groups.
`ShowGroups = false` (or the `List` view) returns to plain model order.

**Selection.** The extended model of a `SelectionMode.MultiExtended` list box: a plain click or
arrow key replaces the selection, Ctrl+click toggles membership, and Shift+click or Shift+arrow
selects the range from the anchor. `SelectedIndices` stays sorted ascending, per-item `Selected`
flags stay in sync (writes to them join or leave the selection), removing items prunes and shifts
the indices, and every gesture raises at most one `SelectedIndexChanged` and one repaint. With
`CheckBoxes` off (and `MultiSelect` on), Space toggles the caret item's membership.

**Rubber-band selection.** Pressing on empty space and dragging sweeps a band, exactly as a file
manager does — a press on an item is a press on that item, so only the gaps start one. Nothing moves
until the pointer travels four pixels, which keeps a click a click. A plain band becomes the
selection, **Shift** adds it to what was already selected, and **Ctrl** flips what it covers (an item
selected before the drag and swept by the band ends up deselected). Dragging past the top or bottom
edge scrolls a row at a time and keeps sweeping while the pointer stays outside. Only the visible
rows are tested against the band, so a band over a virtual list of a million rows costs the same as
one over ten.

**Check boxes.** Details, List and SmallIcon draw the themed glyph inline before the icon and
label; LargeIcon and Tile overlay it in the cell's top-left corner. A click on the glyph toggles
without selecting; a click past it selects without toggling; Space toggles every selected item (or
the caret item with nothing selected). Every flip — mouse, keyboard or a `Checked` write — raises
`ItemCheck` first (still unflipped, vetoable) and `ItemChecked` after.

**Sorting.** `Sort` mutates the order of `Items` itself — deliberately unlike
[`DataGridView`](datagridview.md), which sorts through an index indirection because its rows are
arbitrary bound objects the grid must not reorder. The list view owns its items, so item indices
always equal presentation order and callers observe the sorted list, exactly like the classic
control. The sort is stable: equal keys keep their relative order. A Details header click always
raises `ColumnClick`; with `Sorting` active it then sorts by the clicked column (column 0 compares
`Text`, the rest their sub-item text) and repeat clicks on the sorted column flip the direction,
while an `ItemSorter` — which ignores columns — is just re-applied. The active column carries a
themed sort arrow. Items are not kept sorted automatically — after bulk mutation, call `Sort`
again.

**Label editing.** `BeginEdit` hosts a native [`TextBox`](textbox.md) over the item's label,
pre-filled and fully selected for overtyping. The hosted native editor reports no reliable
focus-loss moment yet; edits commit at the honest points available: Enter, any
click on the list, `EndEdit`, starting another edit and changing `View`. Escape cancels (the event
reports a `null` label). `AfterLabelEdit` runs on every outcome and can still veto the commit;
removing the edited item abandons the edit without an event. F2 edits the caret item.

**Icons.** An item's explicit `Image` wins; otherwise `ImageIndex` resolves against
`LargeImageList` in the LargeIcon and Tile views and against `SmallImageList` everywhere else.
Details and List draw the icon in a box of the row height minus 4 px; the icon views draw it at the
image list's native size, and that size drives their cell geometry (defaults: 32×32 large, 16×16
small). An image-list icon is drawn like a ribbon's: pixel for pixel when the list has it at the box's
device size, otherwise from the copy the list makes at that size under its `Scaling` (xBRZ for the
default `Crisp`; a thumbnail list sets `Smooth`). A directly set `Image` is placed like any directly
set icon: enlarged by whole factors with nearest-neighbour sampling and centred, reduced smoothly.

**Keyboard.** Up/Down move by one row — one rank of cells in the icon views, where Left/Right move
by one cell. Home/End jump to the first/last item, PageUp/PageDown by one visible page. Navigation
maps through the display order, and selection changes scroll the caret into view.

**Letter search.** Typed characters less than a second apart form one text, and the first item starting with it is selected, as
in Windows Forms: `b`, `r` quickly goes to "bravo", slowly to "beta" and then "red". One character, or the same one repeated,
goes to the next item starting with it. The search ignores case, wraps, follows the item index and passes over collapsed
groups; a space typed after a letter is part of the text and toggles nothing. In `VirtualMode` it raises
`SearchForVirtualItem` with `IsPrefixSearch` off, as Windows Forms does; without a handler nothing is found.

**Sub-item mutation.** `SubItems` is a plain `List<string>` with no change notification — mutating
it in place does not repaint. Setting `Text` (or any collection or selection change) does; after
in-place sub-item edits, call `Invalidate()`.

**Owner draw.** With `OwnerDraw` on, every painted item raises `DrawItem`, every Details cell
`DrawSubItem` and every header cell `DrawColumnHeader`. The arguments carry the toolkit's `IGraphics`,
the bounds, the item and its `ListViewItemStates`, plus `DrawBackground`/`DrawText`/`DrawFocusRectangle`
helpers that paint the themed parts (`DrawText(ContentAlignment)` places the text elsewhere; the compatibility
package adds WinForms' `DrawText(TextFormatFlags)`), and `DrawListViewSubItemEventArgs.SubItem` is the cell being
drawn (`Item.Cells[ColumnIndex]`); setting `DrawDefault` hands the element back to the list. With no
handler attached the list paints as usual. The argument objects are reused, so painting allocates
nothing; do not keep them past the handler.

**Columns.** Dragging a header divider (the pointer shows the resize cursor within 3 px) resizes the
column through `ColumnWidthChanging`/`ColumnWidthChanged`. With `AllowColumnReorder`, dragging a
header moves it; an accent bar marks the drop slot and `ColumnReordered` can cancel. A drag that moves
raises no `ColumnClick`.

**Hover.** `HoverSelection`, `ItemMouseHover` and item tool tips share one timer that starts when the
pointer rests on an item and stops when it leaves; nothing runs while none of them is in use.

## Differences from System.Windows.Forms.ListView

- **`HitTest` never reports the outside-the-client locations** (`AboveClientArea` and the like): a point outside the list is `None`.
- **No `RealizeProperties` or `UpdateExtendedStyles`**: they copy settings into the Win32 list-view window; this list paints itself from its properties.
- **No `ColumnHeaderConverter`, `ListViewItemConverter` or `ListViewItemStateImageIndexConverter`**: they serve the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns and items itself, without `TypeDescriptor`.
- **`View` defaults to `Details`**, not WinForms' `LargeIcon` — the multi-column grid is the common case here. The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **`HideSelection` defaults to `true`** (WinForms since .NET 7: `false`). The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **`FullRowSelect` defaults to `true`** (WinForms: `false`). The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **Sorting is richer than the classic label-only model**: `Sorting` in WinForms compares item labels regardless of column; here a Details header click sorts by the *clicked* column, repeat clicks flip the direction, and the active column carries a themed sort glyph. `ItemSorter` is a `Comparison<ListViewItem>` delegate instead of an `IComparer` (`ListViewItemSorter`).
- **`ShowColumnHeaders`** is a `bool` shortcut next to `HeaderStyle`.
- **`DrawListViewSubItemEventArgs.Text`** carries the cell text, since sub-items are strings (WinForms: `e.SubItem.Text`); the draw arguments' `Graphics` is the toolkit's `IGraphics`.
- **No `UseCompatibleStateImageBehavior`**: there is one state image behaviour, WinForms' with it off (what its designer writes); the importer drops the setting.
- **`BorderStyle.FixedSingle` and `Fixed3D`** draw the same themed frame.
- **`Alignment = Left`** applies to ungrouped, non-virtual icon views; grouped and virtual lists keep the row flow.
- **Icons stay on a grid**: setting `ListViewItem.Position` moves the item to the cell nearest the point, so it takes that cell's place in `Items`, instead of placing it freely at the pixel.
- `ItemActivate`, `BeforeLabelEdit` and `AfterLabelEdit` exist as in WinForms. `ItemCheck` carries `CheckState`s in the shared `ItemCheckEventArgs` (see [checkedlistbox.md](checkedlistbox.md)); an item is checked only for `Checked`, a redirect to `Indeterminate` leaves it unchecked.
- **`SubItems` are the texts after the label** (a `List<string>`); WinForms' `SubItems`, the label's cell first, are `Cells`, and the importer renames them. Cells have no colours or fonts of their own yet.
- No `HitTest`/`InsertionMark` and no `RightToLeftLayout` yet.
