# DataGridView

> The flagship owner-drawn control: a vertically virtualized data grid whose rows are arbitrary

![DataGridView in the NativeForms demo](../screenshots/04-grid.png)
> objects and whose cells — text, masked text, check, button, link, multi-image, progress, combo,
> numeric, domain, date, color — are produced by reflection-free selector lambdas. Sorting and
> column order run over index indirections that never touch the model, cells edit in place through
> hosted editors, popups and dialogs, and millions of rows paint at constant per-row cost in the
> native theme.

`Hawkynt.NativeForms.DataGridView` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var grid = new DataGridView { Bounds = new(0, 0, 200, 110) }; // 22 px header + 4 rows at 22 px
grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name)
{
    SortMode = DataGridViewColumnSortMode.Automatic,          // header click sorts
    TextSetter = static (o, value) => ((Person)o!).Name = value, // double-click/F2/typing edits in place
});
grid.Columns.Add(new DataGridViewColumn("Done", static _ => null)
{
    Kind = DataGridViewColumnKind.Check,
    Width = 60,
    CheckedSelector = static o => ((Person)o!).Done,
    CheckedSetter = static (o, value) => ((Person)o!).Done = value,
});

grid.Items.AddRange([new Person("Alice"), new Person("Bob")]);
grid.SelectionChanged += (_, _) => Console.WriteLine(grid.SelectedItem);

sealed class Person(string name) { public string Name = name; public bool Done; }
```

Everything a cell shows or writes goes through plain lambdas on the column — no property names, no
reflection, trim/NativeAOT-safe. One `DataGridViewColumn` class covers every kind; the kind-specific
selectors are simply unused by the other kinds.

## API

Inherits the common members of [`Control`](control.md).

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `AllowUserToAddRows` | `bool` | `true` | Whether an empty *new row*, marked with a star in its row header, follows the last row, as in WinForms. Shown while the grid is unbound, bound to an `IBindingList` that allows new items or has a `NewItemFactory`, never while `ReadOnly`; in `VirtualMode` only while `NewRowNeeded` is handled and no `RetrieveVirtualRow` handler serves the rows. Typing into it adds the item `NewItemFactory` makes (see *Rows*); `NewRowIndex` is its row index. |
| `AllowUserToDeleteRows` | `bool` | `true` | Whether the Delete key removes the selected rows from `Items`; nothing in a `ReadOnly` or virtual grid. |
| `AllowUserToResizeRows` | `bool` | `true` | Whether dragging a row's bottom edge in the row headers resizes that row (needs `ShowRowHeaders`). |
| `AllowUserToOrderColumns` | `bool` | `false` | Whether dragging a header past a neighbor reorders the display by rewriting `DisplayIndex` — `Columns` keeps its model order. |
| `AllowUserToFilterColumns` | `bool` | `false` | Whether each header shows a filter funnel that opens the column's distinct values as a searchable, checkable menu. |
| `AllowUserToResizeColumns` | `bool` | `true` | Whether dragging a column divider in the header resizes that column (±3 px grab zone). |
| `ColumnFilterChanged` | event | Raised after a column's filter changed, from the menu or from `SetColumnFilter`; `ColumnIndex` names the column. |
| `FilterButtonClick` | event | Raised for a left press on a header funnel before the built-in menu opens; carries `Column`, `ColumnIndex` and `HeaderBounds` (client coordinates). Set `Cancel` to show your own filter UI instead. |
| `CreateColumnFilterMenu(DataGridViewColumn)` | method | Builds the searchable filter menu for a column — open it from your own gesture instead of the header funnel. |
| `GetFilterValues(DataGridViewColumn)` | method | The column's distinct display values in first-seen order, computed over the rows the *other* columns' filters still admit. |
| `SetColumnFilter(DataGridViewColumn, IReadOnlyCollection<string>?)` | method | Applies a column's accepted display values (`null` clears the filter) and re-lays out. |
| `AlternatingRowColor` | `Color` | theme-derived | Background tint of alternating rows. Unset, the theme's field background moved 4% toward its text colour (`#F6F6F6` on the default light theme, a lifted dark on a dark one); the plain field background in high contrast, so rows are not striped. An explicit colour wins; `ResetAlternatingRowColor()` or `Color.Empty` returns to the theme. |
| `AlternatingRows` | `bool` | `false` | Whether every other data row (in display order) is tinted with `AlternatingRowColor`. |
| `AlternatingRowsDefaultCellStyle` | `DataGridViewCellStyle` | empty | The style of the odd rows in display order (see *Cell styles*). Its `BackColor` stripes those rows whether or not `AlternatingRows` is on. |
| `BackgroundColor` | `Color` | `Empty` | The area below the last row and right of the last column; `Empty` uses the theme's `Border` colour — the 3-D shadow grey WinForms paints there (`SystemColors.ControlDark`). |
| `BorderStyle` | `BorderStyle` | `FixedSingle` | The frame around the grid: `None`, `FixedSingle` (a line in the theme's text colour, as WinForms draws it) or `Fixed3D` (sunken). |
| `CellBorderStyle` | `DataGridViewCellBorderStyle` | `Single` | Which cell edges are drawn and how: `Single`, `Raised`, `Sunken`, their `…Vertical`/`…Horizontal` variants, or `None`. |
| `ColumnHeaderBorderStyle` / `RowHeaderBorderStyle` | `DataGridViewHeaderBorderStyle` | `Raised` | The edges of the header cells while `EnableHeadersVisualStyles` is off: `Single`, `Raised`, `Sunken` or `None`. |
| `ColumnHeaderDefaultCellStyle` / `RowHeaderDefaultCellStyle` | `DataGridViewCellStyle` | empty | The style of the header cells. Font, alignment, padding and wrap mode always apply; colours only while `EnableHeadersVisualStyles` is off. Unset members fall back to `DefaultCellStyle`. |
| `DefaultCellStyle` | `DataGridViewCellStyle` | empty | The bottom of the style chain: what a cell shows when no row, column or cell level sets a member. |
| `EnableHeadersVisualStyles` | `bool` | `true` | Whether the headers paint as the platform's native header parts. Off, they paint flat in the header styles' colours with `…HeaderBorderStyle` edges. |
| `GridColor` | `Color` | `Empty` | The colour of the lines between cells and headers; `Empty` uses the theme's `WindowFrame` colour, as WinForms does (`SystemColors.WindowFrame`). |
| `ColumnHeaderHeight` | `int` | `23` at 96 dpi | Pixel height of the column-header row; under `ColumnHeaderHeightSizeMode.AutoSize` it reads the height the header text needs — captions wrap unless the header style's `WrapMode` is `False`. Raises `ColumnHeaderHeightChanged`. |
| `ColumnHeaderHeightSizeMode` | `DataGridViewColumnHeadersHeightSizeMode` | `EnableResizing` | `EnableResizing` lets the user drag the header's bottom edge, `DisableResizing` does not, `AutoSize` fits the tallest (wrapped) header text. |
| `RetrieveVirtualRow` | `event EventHandler<RetrieveVirtualRowEventArgs>` | — | Fetches the row item at an index while `VirtualMode` is on. Called once per visible row per paint; one argument instance serves every call, so keep nothing of it past the handler. |
| `Columns` | `DataGridViewColumnCollection` | empty | The columns shown, a list that also finds a column by `Name` regardless of case (`Columns["Id"]`, `null` when none has it; `Contains(name)`, `Remove(name)`) and adds an unbound one by name and header (`Add(name, headerText)`, returning its index), as in WinForms. Mutate, then call `Invalidate()` to repaint. |
| `CurrentCell` | `DataGridViewCell?` | `null` | The current cell as a view, or `null`. Setting a cell makes its row the selected row and its column the current column; `null` leaves no current cell; a cell of another grid throws `ArgumentException`. |
| `CurrentCellAddress` | `Point` (get) | `(-1, -1)` | The current cell as (column, row): `CurrentColumnIndex` and `SelectedRowIndex`, or (-1, -1) without a current row. |
| `CurrentColumnIndex` | `int` | `0` | The column keyboard activation (Space/Enter) and F2 target; follows the last clicked cell. |
| `DataSource` | `object?` | `null` | Replaces `Items` with the source's rows in one change: any sequence, an `IListSource`, a `BindingSource`, or the list `DataMember` names; a single object is one row. A `BindingSource` (without `DataMember`) is followed: its list changes refill the rows, an item change repaints them, and `Rows.Remove`/`Clear` remove from its list; any other source is a snapshot. Reads back what was last assigned. |
| `DataMember` | `string` | `""` | The member of `DataSource` whose list the grid shows (over a `BindingSource`, the list of its current item), resolved through the items' `[Bindable]` lookup, or a `DataSet`'s table by the data set's own typed descriptors (no reflection, no System.Data reference); read when the data source or the member is set. Raises `DataMemberChanged`. |
| `EditingControl` | `Control?` (get) | `null` | The hosted editor while a `Text`/`MaskedText`/`NumericUpDown`/`TimePicker`/`DomainUpDown` cell edits — for a `Text` cell a `DataGridViewTextBoxEditingControl`, a `TextBox` implementing WinForms' `IDataGridViewEditingControl` (`EditingControlDataGridView`, `EditingControlRowIndex`, `EditingControlFormattedValue`, `EditingControlValueChanged`, `GetEditingControlFormattedValue`, `PrepareEditingControlForEdit`); popup and dialog kinds host no child control. |
| `EditMode` | `DataGridViewEditMode` | `EditOnKeystrokeOrF2` | How cells enter edit mode: keystroke/F2/double-click (default), `EditOnEnter` (a cell edits as soon as it becomes current), or `EditProgrammatically` (only `BeginEdit`). |
| `FullRowTextSelector` | `Func<object?, string?>?` | `null` | Merges a row into one full-width cell: a non-`null` result paints that text across every column (a group/separator row), skipped by selection, navigation and editing. |
| `HorizontalOffset` | `int` | `0` | Horizontal scroll in pixels, clamped so the non-frozen columns never scroll past their width; frozen columns stay put. |
| `IsCurrentRowDirty` | `bool` (get) | `false` | Whether the current row has an edited cell or stored a value since it became current; a `VirtualMode` grid asks `RowDirtyStateNeeded`. |
| `IsCurrentCellDirty` | `bool` (get) | `false` | Whether the hosted editor's content changed since the edit began; cleared when the edit ends. Popup kinds commit through their pick gesture and never report dirty. |
| `IsEditing` | `bool` (get) | `false` | Whether a cell is currently in edit mode. |
| `IsVerticalScrollBarVisible` / `IsHorizontalScrollBarVisible` | `bool` (get) | `false` | Whether the interactive scrollbar strips are currently shown (rows/columns overflow the viewport). |
| `this[column, row]` | `DataGridViewCell` (get) | — | The cell at a column index or `Name` and a row index: `grid[0, 1].Value`, `grid["Name", 1]`. |
| `Items` | `ObservableList<object?>` | empty | The row items. Mutating the collection repaints the control. |
| `NewItemFactory` | `Func<object?>?` | `null` | Makes the item typing into the new row adds; a factory also shows the new row on a bound grid that cannot add items itself. Without one an unbound grid adds an `object?[]` of one value per column and a bound grid adds nothing. |
| `NewRowIndex` | `int` (get) | — | The row index of the new row (one past the last item), or `-1` while no new row shows. |
| `ClipboardCopyMode` | `DataGridViewClipboardCopyMode` | `EnableWithAutoHeaderText` | Whether Ctrl+C copies, and when the column header texts lead the copy (see *Keyboard and clipboard*). |
| `MultiSelect` | `bool` | `false` | Whether Ctrl (toggle) and Shift (display-order range) clicks and Shift+arrows select several rows at once. |
| `OverlayImagesSelector` | `Func<object?, IReadOnlyList<IImage>>?` | `null` | Badge icons drawn over the cell icon (shortcut/shared/offline style); return only the badges that currently apply. |
| `OverlaySize` | `int` | `0` | Edge of one overlay badge; `0` uses half the host icon. |
| `ReadOnly` | `bool` | `false` | Whether every cell in the grid refuses edits and check toggling (see `IsCellReadOnly`). |
| `RowBackColorSelector` | `Func<object?, Color?>?` | `null` | Per-row background color; `null` result keeps the default. |
| `RowsDefaultCellStyle` | `DataGridViewCellStyle` | empty | The style of every row, below the alternating style on odd rows and above the column's. |
| `RowStyleSelector` | `Func<object?, DataGridViewCellStyle>?` | `null` | A row's own style, over the row item: the row level of the chain, above every default. |
| `RowTemplate` | `DataGridViewRowTemplate` | — | `Height` is `RowHeight`; `DefaultCellStyle` is a row-level style for every row, below `RowStyleSelector`. |
| `Rows` | `DataGridViewRowCollection` (get) | empty | The rows as `DataGridViewRow` views by their `Items` index, the new row last, counted as in WinForms (see *Rows*). |
| `RowCount` | `int` | `0` | The data rows (`Items`, or `VirtualRowCount` while virtual), not counting the new row. Setting it removes items from the end or adds `NewItemFactory` items — without one, `object?[]` rows of one value per column; in virtual mode it sets `VirtualRowCount`. |
| `RowHeaderWidth` | `int` | `41` at 96 dpi | Pixel width of the row-header column; under the `AutoSize…` modes the width the marker needs. Raises `RowHeaderWidthChanged`. |
| `RowHeaderWidthSizeMode` | `DataGridViewRowHeadersWidthSizeMode` | `EnableResizing` | `EnableResizing` lets the user drag the row headers' right edge, `DisableResizing` does not; the `AutoSize…` modes size the column to the marker (row headers carry no text). |
| `RowHeight` | `int` | font line + 9 | Pixel height of a data row: once realized, a line of the theme's font plus 9 pixels, as WinForms sizes its rows; the theme row height before. |
| `RowHeightSelector` | `Func<object?, int?>?` | `null` | Explicit pixel height for a row. A null result allows automatic sizing. |
| `AutoGenerateColumns` | `bool` | `true` | Whether binding `DataSource` makes a column for each field of the items that no column binds by `DataPropertyName`, as in WinForms: the items' public readable properties in declaration order through their `[Bindable]` member list (no reflection), or a `DataTable`'s or `DataView`'s columns. Each is named after its field, headed with its `[DisplayName]` (else its name), typed with `ValueType` and read-only for a read-only field; `[Browsable(false)]` and list-valued fields get none; `bool` and `CheckState` get a check box column. A new source replaces the generated columns; an emptied list keeps them; a column of the grid's own that binds a field later takes the generated one's place. Turning it off keeps the columns made so far. |
| `AutoSize` | `bool` | `false` | Whether the container sizes the grid to its row headers and columns across and its header row and rows down, plus the border, so no scroll bar shows. Offered to the designer, where Windows Forms hides it on a grid. |
| `AutoSizeColumnsMode` | `DataGridViewAutoSizeColumnMode` | `None` | The auto-size mode of every column whose own `AutoSizeMode` is `None`. |
| `AutoSizeRowsMode` | `DataGridViewAutoSizeRowsMode` | `None` | `AllCells` grows each row from `RowHeight` to fit the tallest wrapped plain text cell. The grid measures rows on demand, using the current font and column width. Virtual scroll ranges still use estimated heights. |
| `RowHiddenSelector` | `Func<object?, bool>?` | `null` | Hides rows; hidden rows are skipped by painting, hit-testing and navigation. |
| `RowSelectableSelector` | `Func<object?, bool>?` | `null` | Whether a row can be selected via mouse or keyboard; `null` means all. |
| `SelectedItem` | `object?` | `null` | The selected row item; setting selects by `IndexOf`. |
| `SelectedCells` | `DataGridViewSelectedCellCollection` (get) | empty | The selected cells as `DataGridViewCell` views, in the WinForms order (see *Selection*). A snapshot. |
| `SelectedColumns` | `DataGridViewSelectedColumnCollection` (get) | empty | The columns selected as a whole in the column modes, the most recently selected first. A snapshot. |
| `CurrentRow` | `DataGridViewRow?` (get) | `null` | The current cell's row, or `null`. |
| `SelectedRows` | `DataGridViewSelectedRowCollection` (get) | empty | The rows selected as a whole (`FullRowSelect`, or through their headers in `RowHeaderSelect`) as `DataGridViewRow` views, the most recently selected first. A snapshot. |
| `SelectedCellAddresses` | `IEnumerable<Point>` (get) | empty | The selected cells as (column, row) model indices, row by row in model order — through their rows, columns or themselves. |
| `SelectedItems` | `IEnumerable<object?>` (get) | empty | The selected items in model order: in the cell modes the rows selected through their headers, if any; otherwise the whole Ctrl/Shift set under `MultiSelect`, or the single current row. |
| `SelectedRowIndex` | `int` | `-1` | The selected row's `Items` index (`-1` for none, `NewRowIndex` for the new row) — the current row while `MultiSelect` holds a wider set. Realizing a grid with no current row makes its first displayed row current, as WinForms does. Stable under sorting; assigning collapses a multi-selection to the one row. |
| `SelectionMode` | `DataGridViewSelectionMode` | `RowHeaderSelect` | What a press selects: cells, with whole rows from their headers (the default, as in WinForms), rows, columns, or cells with columns from their headers (see *Selection*). |
| `RowErrorTextSelector` | `Func<object?, string?>?` | `null` | A row's error text; a non-empty one shows the error glyph in its row header (see *Errors*). |
| `ShowCellErrors` | `bool` | `true` | Whether a cell with error text shows the error glyph and the text as its tooltip. |
| `ShowCellToolTips` | `bool` | `true` | Whether resting the pointer on a cell whose column has a `TooltipSelector` pops that text up near the cursor. |
| `ShowEditingIcon` | `bool` | `true` | Whether the edited row's header shows a pencil instead of the current-row marker while a cell edits. |
| `ShowRowErrors` | `bool` | `true` | Whether a row with error text shows the error glyph in its row header. |
| `StandardTab` | `bool` | `false` | Whether Tab moves the focus to the next control. Off, Tab and Shift+Tab walk the cells and leave the grid only past its last (before its first) cell. |
| `ShowColumnHeaders` | `bool` | `true` | Whether the header row is painted. |
| `ShowGridLines` | `bool` | `true` | Whether grid lines are painted: `false` is `CellBorderStyle.None`, `true` restores `Single`. |
| `ScrollBars` | `ScrollBars` | `Both` | Which scroll bars show once the content overflows; a bar left out never shows, the wheel and keyboard still scroll. |
| `ShowRowHeaders` | `bool` | `true` | Whether a header column is painted at the left edge, with a marker triangle on the current row and a star on the new row. |
| `SortedColumn` | `DataGridViewColumn?` (get) | `null` | The column the grid is currently sorted by. |
| `SortOrder` | `SortOrder` (get) | `None` | The active sort direction; `None` shows `Items` order. |
| `TopRow` | `int` | `0` | Display index of the first visible data row (vertical scroll position). Settable — the value clamps into the scroll range; the vertical scrollbar thumb reads and writes it. |
| `VirtualMode` | `bool` | `false` | Whether rows are served on demand instead of from `Items`. Sorting is left to the source while on. |
| `VirtualRowCount` | `int` | `0` | The row count while `VirtualMode` is on, or `-1` to probe for an unknown size until `RetrieveVirtualRowEventArgs.EndOfRows`. |

### Events

All cell events carry **model indices** — `RowIndex` into `Items`, `ColumnIndex` into `Columns` — so
handlers stay stable while the grid is sorted or the columns are reordered.

| Event | Description |
|---|---|
| `CancelRowEdit` | Raised after cancelling the first edit of a row the new row added removed that row again. |
| `CellBeginEdit` | Raised before a cell enters edit mode; set `Cancel` to keep it read. |
| `CellClick` | Raised when a data cell is clicked — pressed and released over it, on the release as in WinForms — and on Space/Enter for the current cell. |
| `CellContentClick` | Raised when the content of a check, button, link or multi-image cell is clicked; for multi-image cells `ContentIndex` names the icon (`-1` otherwise). |
| `CellDoubleClick` | Raised when a cell is clicked twice within 500 ms. |
| `CellMouseDown` / `CellMouseUp` | Raised when any mouse button goes down or comes up over a cell, header cells included (the column header row is `RowIndex` -1, the row header `ColumnIndex` -1); carry `Button`, `Clicks`, `Modifiers`, the cell-relative `X`/`Y` and `Location`. A press that grabs a divider or a header edge to resize raises none. |
| `CellMouseClick` / `CellMouseDoubleClick` | Raised on release when the button went down over the same cell; the double click on the second release within the double-click time. |
| `CellMouseMove` / `CellMouseEnter` / `CellMouseLeave` | Raised while the pointer moves over, enters and leaves cells (leaving the grid leaves the last cell). Tracked only while one of them has a handler. |
| `CellContentDoubleClick` | Raised when the content of a check, button, link or multi-image cell is clicked twice, after its second `CellContentClick`. |
| `RowHeaderMouseClick` / `RowHeaderMouseDoubleClick` | Raised after `CellMouseClick`/`CellMouseDoubleClick` on a row header. |
| `ColumnHeaderMouseDoubleClick` | Raised after `CellMouseDoubleClick` on a column header. |
| `ColumnDividerDoubleClick` / `RowDividerDoubleClick` | Raised when the divider right of a resizable column header or below a row header is double-clicked; unless `Handled`, the left button then calls `AutoResizeColumn`/`AutoResizeRow`. |
| `CellEndEdit` | Raised after a cell leaves edit mode, whether the edit committed or was cancelled. |
| `CellErrorTextNeeded` | Raised when a cell's error text is needed (painting, tooltip, `GetCellErrorText`); `ErrorText` starts as the column's `ErrorTextSelector` result. |
| `CellFormatting` | Raised for a cell's value on its way to the screen; replace `Value` (set `FormattingApplied` when it is the final text) or change `CellStyle` (see *Cell editing*). |
| `CellPainting` | Raised before each painted cell — data cells, column header cells (`RowIndex` -1) and row header cells (`ColumnIndex` -1). `Graphics`, `CellBounds`, `ClipBounds` (the area the paint redraws), `State`, `Value`, `FormattedValue`, `ErrorText` and the by-reference `CellStyle` (after `CellFormatting`; a change paints) describe it; `PaintBackground`, `PaintContent` and `Paint(clip, parts)` have the grid paint parts of it (a header cell's caption, sort arrow, funnel and row marker are its content); `Handled` leaves the cell to the handler. One argument instance serves every cell. |
| `CellValueNeeded` / `CellValuePushed` | Raised in `VirtualMode` without a `RetrieveVirtualRow` handler: a cell needs its `Value` (on every paint), or took a new one (see *Virtualization*). One argument instance serves every `CellValueNeeded`. |
| `NewRowNeeded` | Raised when typing into the new row of such a virtual grid made it a row, before `RowCount` grows by one; the virtual new row shows only while this is handled. |
| `CellEnter` / `CellLeave`, `RowEnter` / `RowLeave` | Raised when the current cell moves: `CellLeave` for the old cell, `RowLeave` and `RowEnter` when the row changes, then `CellEnter` for the new cell, ahead of `CurrentCellChanged`. |
| `CellToolTipTextNeeded` | Raised when a cell's or a column header's tip is needed; `ToolTipText` starts as the tip it has (error text, `ImageTooltipSelector`, `TooltipSelector`, the column's `ToolTipText`) and is the one shown. |
| `CellContextMenuStripNeeded` / `RowContextMenuStripNeeded` | Raised on a right-click: the cell's handler may set `ContextMenuStrip`, else the row's, else the column's `ContextMenuStrip` opens, else the grid's. |
| `Scroll` | Raised when `TopRow` (vertical, in display rows) or `HorizontalOffset` (horizontal, in pixels) moved, with `OldValue` and `NewValue`. |
| `AllowUserToAddRowsChanged`, `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRowsChanged`, `AutoSizeColumnsModeChanged`, `AutoSizeRowsModeChanged`, `DataSourceChanged`, `EditModeChanged`, `MultiSelectChanged`, `ReadOnlyChanged` | Raised after the matching setting took a different value. |
| `ColumnAdded` / `ColumnRemoved` | Raised after a column joined or left `Columns`; carry `Column`. |
| `ColumnWidthChanged`, `ColumnNameChanged`, `ColumnDisplayIndexChanged` | Raised after a column's `Width` (set, dragged or auto-sized), `Name` or `DisplayIndex` changed. |
| `ColumnHeaderTextChanged`, `ColumnAlignmentChanged` | Raised after a column's `HeaderText` or `Alignment` changed; carry `Column` (toolkit extensions). |
| `Columns.CollectionChanged` | Raised by the column collection as in WinForms: `Add` or `Remove` with the column, one `Refresh` for `AddRange` and `Clear`. |
| `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnMinimumWidthChanged`, `ColumnSortModeChanged`, `ColumnToolTipTextChanged` | Raised after the column's matching setting took a different value; carry `Column`. |
| `AutoSizeColumnModeChanged` | Raised after a column's `AutoSizeMode` changed; carries `Column` and `PreviousMode`. |
| `ColumnStateChanged` | Raised after a column's `Frozen`, `ReadOnly`, `Resizable` or `Visible` changed, and for each column a selection change selected or deselected (`Selected`); carries `Column` and `StateChanged`. |
| `RowDefaultCellStyleChanged`, `RowErrorTextChanged`, `RowHeightChanged`, `RowContextMenuStripChanged`, `RowMinimumHeightChanged` | Raised after a row's `DefaultCellStyle`, `ErrorText`, `Height` (set, dragged or sized to its contents), `ContextMenuStrip` or `MinimumHeight` changed; carry `RowIndex` and `Item`. |
| `RowHeightInfoNeeded` / `RowHeightInfoPushed` | Raised in `VirtualMode` or with a `DataSource`: a row's height is needed while `AutoSizeRowsMode` is `None` (set `Height`, `MinimumHeight`), or a row took a new height or minimum (set `Handled` to keep it yourself). |
| `RowDirtyStateNeeded` | Raised in `VirtualMode` when `IsCurrentRowDirty` is read; set `Response`. |
| `CellStyleChanged`, `CellErrorTextChanged`, `CellToolTipTextChanged`, `CellContextMenuStripChanged` | Raised after a cell's own `Style`, `ErrorText`, `ToolTipText` or `ContextMenuStrip` changed; carry `RowIndex` and `ColumnIndex`. |
| `CellStateChanged` | Raised after a cell's own `ReadOnly` changed, and for each cell selected or deselected on its own, not through its row or column (`Selected`); carries `Cell` and `StateChanged`. |
| `RowStateChanged` | Raised after a row's `Frozen`, `ReadOnly`, `Resizable` or `Visible` changed, and for each row a selection change selected or deselected (`Selected`); carries `Row` and `StateChanged`. Freezing or thawing a row raises it for every row that changes with it. |
| `CellParsing` | Raised after `CellValidating` accepted a text or masked-text edit, before it is stored; set `ParsingApplied` to store the converted `Value` through `ValueSetter`. |
| `CellValidated` | Raised after an edit passed `CellValidating` and was stored, before `CellEndEdit`. |
| `CellValueChanged` | Raised after the user changed a cell's value: an edit stored, a check toggled, a choice, day or colour picked, a cell pasted. |
| `CurrentCellChanged` | Raised when `CurrentCellAddress` moved to another row or column. |
| `DataBindingComplete` | Raised after the rows were filled from `DataSource` and `DataMember`. |
| `DataError` | Raised when a column's setter throws while an edit is stored; `Cancel` (on by default) keeps the cell editing, `ThrowException` rethrows. Without a handler the exception propagates. |
| `DefaultValuesNeeded` | Raised when typing into the new row made its item, before it joins `Items`; fill in defaults through `Item`. |
| `EditingControlShowing` | Raised when a hosted editor is set up over the edited cell, before the user types; `Control` is the editor, `CellStyle` (by reference) the style it takes afterwards. |
| `RowsAdded` / `RowsRemoved` | Raised after rows were added to or removed from `Items` (a reset reports the old rows removed and the new ones added), or by a changed `VirtualRowCount`; carry `RowIndex` and `RowCount`. |
| `RowErrorTextNeeded` | Raised when a row's error text is needed; `ErrorText` starts as `RowErrorTextSelector`'s result. |
| `CellItemCheck` | Raised before an item's tick flips inside a `CheckedListBox` cell's popup — the grid-side sibling of `CheckedListBox.ItemCheck`, with the same veto shape (reset `NewValue` to `CurrentValue`). `Index` indexes the popup's item list; the cell is the one `SelectedRowIndex`/`CurrentColumnIndex` report while the popup is open. |
| `CellValidating` | Raised before an edit commits, carrying `ProposedValue` (typed by the column's kind: `string`, `decimal`, the chosen item, `DateTime`, or — for the set-valued kinds — the whole `IReadOnlyList<object?>` of picked items); set `Cancel` to veto the write and keep the cell in edit mode. |
| `CellValidating` | Raised before an edit commits, carrying `ProposedValue` (typed by the column's kind: `string`, `decimal`, `TimeSpan`, the chosen item, or `DateTime`); set `Cancel` to veto the write and keep the cell in edit mode. |
| `DefaultCellStyleChanged`, `AlternatingRowsDefaultCellStyleChanged`, `RowsDefaultCellStyleChanged`, `ColumnHeaderDefaultCellStyleChanged`, `RowHeaderDefaultCellStyleChanged` | Raised after the matching style property took a different value. |
| `BackgroundColorChanged`, `GridColorChanged`, `BorderStyleChanged`, `CellBorderStyleChanged`, `ColumnHeaderBorderStyleChanged`, `RowHeaderBorderStyleChanged` | Raised after the matching appearance property took a different value. |
| `ColumnHeaderHeightChanged`, `RowHeaderWidthChanged` | Raised after the header height or row-header width changed, by code or by the user dragging the header edge. |
| `ColumnHeaderHeightSizeModeChanged`, `RowHeaderWidthSizeModeChanged` | Raised after the size mode changed. |
| `DataMemberChanged` | Raised after `DataMember` changed. |
| `CurrentCellDirtyStateChanged` | Raised when `IsCurrentCellDirty` flips — on the first editor change after the edit begins, and again when the edit ends. |
| `PasteCompleted` | Raised after `Paste` processed clipboard text — every attempted cell already ran its own `CellValidating`. |
| `RowPrePaint` | Raised before each painted row with its `RowBounds` (the header included), `State`, `InheritedRowStyle`, `IsFirstDisplayedRow` and `IsLastVisibleRow`; the new row comes last, at `NewRowIndex`. Take parts out of `PaintParts` to leave them unpainted (`Background`, `ContentForeground` for the cells' content, `Border` for the grid line, `Focus`), have the grid paint parts through `PaintCells`, `PaintCellsBackground`, `PaintCellsContent`, `PaintHeader` and `DrawFocus`, or set `Handled` to leave the whole row, its header included, to the handler. |
| `RowPostPaint` | Raised for each painted row once the cells and the row headers are painted (so a handler can number the rows in their headers), with the same members as `RowPrePaint` but `Handled`; not for a row a `RowPrePaint` handler took over. |
| `RowValidated` | Raised after the current row was left without a `RowValidating` veto. |
| `RowValidating` | Raised before the current row is left for another one, carrying the row being left; set `Cancel` to keep the selection where it is. |
| `UserAddedRow` | Raised after typing into the new row added an item and began editing it; carries `RowIndex` and `Item`. |
| `UserDeletingRow` / `UserDeletedRow` | Raised before (vetoable through `Cancel`) and after the Delete key removes a row. |
| `SortCompare` | Raised for each pair of rows a sort compares when the column has no `SortComparison`: set `SortResult` (ascending order) and `Handled`; unhandled pairs keep the value order. One argument instance serves the whole sort. |
| `Sorted` | Raised after `Sort` or a header click sorted the rows; not when the sort is cleared. |
| `SelectionChanged` | Raised when `SelectedRowIndex`, the multi-selection set or the cell selection changes. |

### Methods

| Method | Description |
|---|---|
| `AutoResizeColumn(columnIndex)` | Sizes the column to its header text (with room for the sort arrow) and every row's display text, never below `MinimumWidth`. |
| `AutoResizeRow(rowIndex)` | Sizes the row to its tallest cell content, as `AutoSizeRowsMode` would. |
| `BeginEdit(rowIndex, columnIndex)` | Puts the cell into edit mode; returns whether it did (see *Cell editing*). |
| `GenerateColumnsFor<T>()` | Makes the columns `AutoGenerateColumns` makes for items of a `[Bindable]` type `T` before any item is there, so an empty typed list shows its headers; does nothing while `AutoGenerateColumns` is off. |
| `ClearSelection()` | Deselects everything; the current cell stays (in a single-row `FullRowSelect` grid the selected row is the current row, so it goes). |
| `CancelEdit()` | Leaves edit mode without writing, still raising `CellEndEdit`. |
| `CommitEdit()` | Validates and writes the active edit; `false` means a `CellValidating` veto kept the cell editing. A no-op returning `true` while nothing edits. |
| `EnsureVisible(int rowIndex)` | Scrolls so the given data row (an `Items` index) is visible. |
| `GetCellBounds(rowIndex, columnIndex)` | The client-space rectangle of a cell, honoring scroll, per-row heights, hidden rows, sorting and display order; `Rectangle.Empty` outside the visible window. |
| `GetCellErrorText(rowIndex, columnIndex)` / `GetRowErrorText(rowIndex)` | The error text of a cell or row, empty for none. |
| `GetCellTooltip(rowIndex, columnIndex)` | The cell's error text while `ShowCellErrors` is on and it has one, else the text the column's `TooltipSelector` yields, or `null` (also for out-of-range indices). |
| `GetClipboardContent()` | The selection as tab-separated text (see *Keyboard and clipboard*); throws `NotSupportedException` under `ClipboardCopyMode.Disable`. |
| `IsCellSelected(columnIndex, rowIndex)` | Whether the cell is selected through its row, its column or itself. |
| `IsCellReadOnly(rowItem, column)` | Whether the cell refuses edits and check toggling: read-only at any level (grid, column, or the column's per-cell predicate) wins, WinForms semantics. |
| `Paste(string text)` | Pastes tab-separated text starting at the current cell (see *Clipboard*); Ctrl+V feeds this from the system clipboard. |
| `ResetAlternatingRowColor()` | Clears an explicit `AlternatingRowColor` so it follows the theme again. |
| `SelectAll()` | Selects every row, column or cell the `SelectionMode` selects in; does nothing without `MultiSelect`. Ctrl+A calls it. |
| `Sort(column, order)` | Sorts the presentation by the column and direction; `null`/`SortOrder.None` clears the sort. `Items` is never mutated. |

### DataGridViewColumn

Constructors: `DataGridViewColumn(string headerText, Func<object?, object?> valueSelector)`, and
`DataGridViewColumn(string headerText)` for an unbound column, as the WinForms designer adds one: it shows its
own cell of an `object?[]` row (the rows `Rows.Add`, the new row and `RowCount` add) at its index in `Columns`,
and nothing for other items, until `ValueSelector` is set.

Core members:

| Member | Type | Default | Description |
|---|---|---|---|
| `Alignment` | `ContentAlignment` | `MiddleLeft` | Alignment of header and cell content. |
| `AutoSizeMode` | `DataGridViewAutoSizeColumnMode` | `None` | `AllCells` fits the widest cell text in the visible row window, remeasured each paint; `Fill` shares the leftover viewport width with the other fill columns by `FillWeight`, floored at `MinimumWidth`. `None` takes the grid's `AutoSizeColumnsMode`. |
| `CellStyleSelector` | `Func<object?, DataGridViewCellStyle>?` | `null` | A cell's own style, over the row item: the top of the chain (see *Cell styles*). Its colours also win over the selection colours, as before styles inherited. |
| `DefaultCellStyle` | `DataGridViewCellStyle` | empty | The column level of the chain: `Format`, `NullValue`, `Alignment`, colours, font, padding and wrap mode for every cell of the column. |
| `DisplayIndex` | `int` | `-1` | The column's position in the display order (negative = its `Columns` position). Drag-reorder rewrites it on every column; `Columns` itself is never reordered. |
| `DisplayTextSelector` | `Func<object?, string?>?` | `null` | Overrides the displayed cell text wholesale; `null` result falls back to `FormatSelector`/`ValueSelector`. |
| `FillWeight` | `float` | `100` | The column's share of the leftover viewport width under `AutoSizeMode.Fill`, relative to the other fill columns' weights. |
| `FormatSelector` | `Func<object?, string>?` | `null` | Formats the `ValueSelector` result into display text — the reflection-free `CellFormatting` seam. Shapes the displayed text only (editors still seed from the raw value); the result is cached per cell until the row changes (past 4096 rows, for a window of 4096 rows per column). |
| `Frozen` | `bool` | `false` | Pins the column at the left edge: frozen columns form the leading display run and stay put while `HorizontalOffset` scrolls the rest underneath. |
| `WrapText` | `bool` | `false` | A plain text cell breaks at words and explicit line breaks. Enable `AutoSizeRowsMode.AllCells` to grow rows, or supply an explicit height with `RowHeightSelector`. Clipped text ends in an ellipsis. |
| `HeaderText` | `string` | ctor | Text painted in the column header. |
| `HeaderCell` | `DataGridViewColumnHeaderCell` | view | The header as WinForms' header cell, a view over the column: `Value` is `HeaderText`, `ToolTipText` the column's; `Style` (over `ColumnHeaderDefaultCellStyle`), `ContextMenuStrip` and `Tag` are the header's own; `SortGlyphDirection` follows the sort unless code sets it, and the next sort clears what code set. Assigning a header cell made with `new` takes its settings and raises `ColumnHeaderCellChanged`. |
| `Index` / `DataGridView` | `int` / `DataGridView?` (get) | `-1` / `null` | The column's index in its grid's `Columns` and that grid, while it is in one. |
| `Name` | `string` | `""` | The name a row's `Cells["…"]` finds the column by, regardless of case. |
| `ImageGap` | `int` | `4` | Gap between adjacent icons of a `MultiImage` cell. |
| `ImagePadding` | `int` | `2` | Inset from the cell edges for a `MultiImage` cell's icon strip. |
| `ImageSelector` | `Func<object?, IImage?>?` | `null` | Optional per-cell icon beside the text (text kinds); `null` result means none. `TextImageRelation` picks the side. |
| `ImageScaling` | `ImageScaling` | `Crisp` | How `ImageSelector`/`ImagesSelector` images are resampled into their box. `Crisp` treats them as icons: pixel for pixel at the box's device size, enlarged by whole factors (nearest-neighbour, centred) when smaller, reduced smoothly when larger. `Smooth` is for a column of pictures (photographs, previews): they fill the box through the platform's smooth filter. Badges from `OverlayImagesSelector` are always icons and sit on the drawn icon's corner. |
| `ImageSize` | `Size` | `Empty` | Fixed box for the `ImageSelector` icon; empty sizes it to the row height. |
| `ImageTooltipSelector` | `Func<object?, int, string?>?` | `null` | Per-icon tooltip for a `MultiImage` cell, taking the row item and icon index; a `null` result falls back to `TooltipSelector`. |
| `KeepImageAspectRatio` | `bool` | `true` | Whether an icon drawn into an explicit `ImageSize` is letterboxed rather than stretched. `false` stretches it over the whole box, resampled as `ImageScaling` says. |
| `Kind` | `DataGridViewColumnKind` | `Text` | How the column renders and reacts to clicks (see *Column kinds*). |
| `MaxImageSize` | `int` | `0` | Largest edge of one icon in a `MultiImage` cell; `0` fills the row height. |
| `MinimumWidth` | `int` | `8` | The narrowest width the column accepts (floored at 2 px): the lower bound of a divider drag and of a `Fill` column's share. |
| `ReadOnly` | `bool` | `false` | Whether every cell in the column refuses edits and check toggling. |
| `ReadOnlyCellSelector` | `Func<object?, bool>?` | `null` | Per-cell read-only predicate over the row item. |
| `Filter` | `IReadOnlyCollection<string>?` | `null` | The display values this column accepts; `null` filters nothing and an empty set hides every row. |
| `Resizable` | `DataGridViewTriState` | `NotSet` | Whether the user may drag this column's divider: `True`/`False` override the grid's `AllowUserToResizeColumns`; `NotSet` inherits it — WinForms semantics. |
| `SortComparison` | `Comparison<object?>?` | `null` | Row-item comparison used when this column sorts; `null` compares the `ValueSelector` values. |
| `SortMode` | `DataGridViewColumnSortMode` | `NotSortable` | `Automatic` makes a header click toggle ascending/descending. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | Where the `ImageSelector` icon sits relative to the cell text. Side-by-side relations keep the column's `Alignment` governing the text; the stacked relations centre it. |
| `Tag` | `object?` | `null` | Data of the caller's own. |
| `ToolTipText` | `string` | `""` | The column header's tip, shown while `ShowCellToolTips` is on. |
| `ContextMenuStrip` | `ContextMenuStrip?` | `null` | The menu a right-click on the column's cells opens when no `CellContextMenuStripNeeded` or `RowContextMenuStripNeeded` handler gave one; else the grid's opens. |
| `TooltipSelector` | `Func<object?, string?>?` | `null` | Per-cell tooltip text, surfaced through `GetCellTooltip`. |
| `DataPropertyName` | `string` | `""` | The item member the column shows and edits by name, found through the items' `[Bindable]` lookup (no reflection): sets `ValueSelector`, `ValueSetter` and `TextSetter`, parsing an edit into the member's type. An item without the member shows nothing; a read-only member takes no edit. Selectors set later replace these; `""` makes the column unbound again. |
| `ValueSelector` | `Func<object?, object?>` | ctor | Maps a row item to the cell value, rendered via `ToString()`. |
| `Visible` | `bool` | `true` | A hidden column takes no space, paints, hit-tests and copies nothing; the current cell leaves it. |
| `ValueType` | `Type?` | `null` | The type a text edit stores: the text is converted to it (with the cell's `FormatProvider` and `NullValue`) and stored through `ValueSetter`; it is `CellParsing`'s `DesiredType`. `null` stores the text through `TextSetter`. |
| `Width` | `int` | `100` | Column width in pixels. |

Kind-specific content and editing members:

| Member | Type | Used by | Description |
|---|---|---|---|
| `CheckedItemsSelector` | `Func<object?, IReadOnlyList<object?>>?` | `CheckedListBox`, multi-select `ListBox` | The items currently in the cell's set. Their display texts, joined with `", "`, are the closed cell's text — cached per row, so this never runs on the paint path. |
| `CheckedItemsSetter` | `Action<object?, IReadOnlyList<object?>>?` | `CheckedListBox`, multi-select `ListBox` | Writes the whole picked set back. The grid hands over a freshly allocated array in `ItemsSelector` order and keeps no reference to it. |
| `CheckedSelector` | `Func<object?, bool>?` | `Check` | The cell's check state. Unset, the cell reads its value the WinForms way: a `bool` or `CheckState`, else `TrueValue`, `FalseValue` or `IndeterminateValue`; anything else is unchecked. |
| `CheckedSetter` | `Action<object?, bool>?` | `Check` | Writes the toggled state back on click unless the cell is read-only; `null` with a `CheckedSelector` makes the glyph display-only, and with neither the click stores the next state's value (`TrueValue`/`FalseValue`/`IndeterminateValue`, else a `CheckState` or `bool`) through the cell, as an unbound row does. |
| `ThreeState` / `TrueValue` / `FalseValue` / `IndeterminateValue` | `bool` / `object?` | `Check` | A third, indeterminate state (a click cycles unchecked, checked, indeterminate) and the cell values that stand for each state. |
| `ColorSelector` / `ColorSetter` | `Func<object?, Color>?` / `Action<object?, Color>?` | `Color` | The swatch color and the write-back of the picked color; both are required for the cell to edit. |
| `DateSelector` / `DateSetter` | `Func<object?, DateTime>?` / `Action<object?, DateTime>?` | `DateTime` | Seed and write-back of the popup calendar; the picked day keeps the seed's time of day. |
| `Text` / `UseColumnTextForValue` | `string?` / `bool` | `Button`, `Link` | A fixed caption every cell shows instead of its own value while `UseColumnTextForValue` is on. |
| `EnabledSelector` | `Func<object?, bool>?` | `Button` | Whether the button is enabled; `null` means always. Disabled buttons grey their text and raise no `CellContentClick`. |
| `ImagesSelector` | `Func<object?, IReadOnlyList<IImage>>?` | `MultiImage` | The icons painted side by side. Return a cached list — the selector runs on the paint path. |
| `Image` | `IImage?` | `Image` | The image of the cells whose value is no image; `null` shows nothing. |
| `ImageLayout` | `DataGridViewImageCellLayout` | `Image` | `Normal` (the default: its own size, centred, cut off at the cell), `Stretch` (over the whole cell) or `Zoom` (as large as fits, proportions kept). |
| `Description` | `string` | `Image` | The words assistive technology reads for the cells' image. |
| `ItemDisplaySelector` | `Func<object?, string>?` | `ComboBox`, `DomainUpDown`, `ListBox`, `CheckedListBox` | A choice's display text in the popup. `null` falls back to `ToString()`. For the two list kinds it also shapes the closed cell's text, so writing it drops the cached display text. |
| `ItemsSelector` | `Func<object?, IReadOnlyList<object?>>?` | `ComboBox`, `DomainUpDown`, `ListBox`, `CheckedListBox` | The choices the popup (or spinner) offers, per row. Return a cached list. Without it the choices are `DataSource`'s, else `Items`; one of the three is required to enter edit mode. |
| `Items` | `ObservableList<object?>` | `ComboBox`, `DomainUpDown`, `ListBox`, `CheckedListBox` | The choices while neither `ItemsSelector` nor `DataSource` is set, made on first use. |
| `DataSource` | `object?` | `ComboBox`, `DomainUpDown`, `ListBox`, `CheckedListBox` | The choices while no `ItemsSelector` is set: a list (read live), an `IListSource` such as a `DataTable` (its list), or any other sequence (read when set). |
| `ItemValueSelector` | `Func<object?, object?>?` | `ComboBox`, `DomainUpDown`, `ListBox` | Maps a choice to the value the cell holds and a pick stores, as WinForms' `ValueMember`; `null` stores the choice itself. With it the closed cell shows the text of the choice whose value it holds, and editing starts on that choice. |
| `DisplayMember`, `ValueMember` | `string` | `ComboBox`, `DomainUpDown`, `ListBox` | The choice members, by name, through the choices' `[Bindable]` lookup: set `ItemDisplaySelector` and `ItemValueSelector`, either member standing in for the other when only one is named, as in WinForms. |
| `Sorted` | `bool` | `ComboBox`, `DomainUpDown`, `ListBox`, `CheckedListBox` | Offers the `Items` choices sorted by display text; `DataSource` and `ItemsSelector` choices keep their order. |
| `MaxDropDownItems` / `DropDownWidth` | `int` ×2 | `ComboBox` | The popup's row budget before it scrolls (8) and its width, never narrower than the cell (1, the cell's width). |
| `AutoComplete` | `bool` | `ComboBox` | Typing while the popup is open moves to the first choice whose display text starts with the typed text, ignoring case; a keystroke that matches nothing any more starts a new search (`true`, as in WinForms). |
| `MaxInputLength` | `int` | `Text` | The most characters the hosted editor takes (32767, as in WinForms; 0 for no limit); values code or a selector stores are not cut. |
| `DisplayStyle` / `DisplayStyleForCurrentCellOnly` | `DataGridViewComboBoxDisplayStyle`, `bool` | `ComboBox` | Whether the cell draws its drop-down arrow (`DropDownButton`, the default, and `ComboBox`) or only its text (`Nothing`), and whether that applies to the current cell alone. |
| `Mask` | `string` | `MaskedText` | The input mask the hosted [`MaskedTextBox`](maskedtextbox.md) editor forces; empty hosts a plain masked box. Commits through `TextSetter`. |
| `Minimum` / `Maximum` / `Increment` / `DecimalPlaces` | `decimal` ×3, `int` | `NumericUpDown` | Editor range (0..100), spinner/arrow step (1) and displayed digits (0). |
| `MinTime` / `MaxTime` / `ShowSeconds` / `Use24HourClock` | `TimeSpan` ×2, `bool` ×2 | `TimePicker` | Editor window (`00:00:00`..`23:59:59`) and layout (seconds shown, 24-hour clock). |
| `NumberSelector` / `NumberSetter` | `Func<object?, decimal>?` / `Action<object?, decimal>?` | `NumericUpDown` | Seed and write-back of the hosted numeric editor; the written value is already clamped into [`Minimum`, `Maximum`]. |
| `ProgressSelector` | `Func<object?, int>?` | `Progress` | The 0..100 fill; out-of-range values clamp. |
| `SelectionMode` | `SelectionMode` | `ListBox` | `One` (default) makes the cell single-valued; `MultiSimple`/`MultiExtended` make it set-valued; `None` makes it display-only. Ignored by every other kind. |
| `TextSetter` | `Action<object?, string>?` | `Text` | Writes a committed edit back; `null` (the default) keeps the cell display-only, unless the column has a `ValueType` and a `ValueSetter` or is unbound. |
| `TimeSelector` / `TimeSetter` | `Func<object?, TimeSpan>?` / `Action<object?, TimeSpan>?` | `TimePicker` | Seed and write-back of the hosted time editor; the written value is already inside [`MinTime`, `MaxTime`]. |
| `ValueSetter` | `Action<object?, object?>?` | `ComboBox`, `DomainUpDown`, single-select `ListBox`, `Text` | Writes the picked choice back to the row item, and a text edit's parsed or `ValueType`-converted value. |

### Column kinds

| `DataGridViewColumnKind` | Renders | Click / edit behavior |
|---|---|---|
| `Text` | `ValueSelector` text, optional `ImageSelector` icon placed by `TextImageRelation` | Edits in a hosted `TextBox` when `TextSetter` is set. |
| `Check` | Themed check glyph from `CheckedSelector` | Click raises `CellContentClick` and toggles through `CheckedSetter` unless read-only. |
| `Button` | Themed button face with the cell text | Click raises `CellContentClick` while `EnabledSelector` allows it. |
| `Link` | Accent-colored, underlined text | Click raises `CellContentClick`. |
| `MultiImage` | Icons from `ImagesSelector` side by side | Each icon hit-tests individually; the index arrives in `ContentIndex`. Clicks between or past icons raise nothing. |
| `Image` | The cell's value as an `IImage`, else the column's `Image`, laid out by `ImageLayout` | A click on the image raises `CellContentClick`; no text, no edit. WinForms' `DataGridViewImageColumn`. |
| `Progress` | Themed 0..100 fill from `ProgressSelector` | Display-only. |
| `ComboBox` | The value text plus a drop arrow | Edits in a popup choice list; the pick commits through `ValueSetter`. |
| `NumericUpDown` | The value as text | Edits in a hosted `NumericUpDown` clamped and stepped by the column. |
| `DateTime` | The formatted date as text | Edits in the popup month calendar (the `DateTimePicker` engine, title drill-down included); the pick commits through `DateSetter`. |
| `TimePicker` | The formatted time of day as text | Edits in a hosted [`TimePicker`](timepicker.md) over the cell; Up/Down step the part under its caret, Left/Right move that caret, Enter commits through `TimeSetter`. |
| `MaskedText` | The value text | Edits in a hosted [`MaskedTextBox`](maskedtextbox.md) forcing the column's `Mask`; commits through `TextSetter`. |
| `DomainUpDown` | The value as text | Edits in a hosted [`DomainUpDown`](domainupdown.md) over `ItemsSelector`'s choices; commits through `ValueSetter`. |
| `Color` | A color swatch from `ColorSelector` | Edits through the platform's modal color dialog; the pick commits through `ColorSetter`, cancel writes nothing. |
| `ListBox` | The picked value — or, when `SelectionMode` admits several, the comma-joined summary of the picked set — plus a drop arrow | Edits in a taller, scrollable popup list. A single-select cell commits the clicked row through `ValueSetter` at once; a multi-select one gathers the picks and commits them as a whole set through `CheckedItemsSetter`. |
| `CheckedListBox` | The comma-joined summary of `CheckedItemsSelector`'s items, plus a drop arrow | Edits in a popup checked list; every tick runs the vetoable `CellItemCheck`, and the whole set commits through `CheckedItemsSetter`. |

## Building columns from a model's attributes

A `[GridEditable]` model emits `PopulateColumns(DataGridView)` at compile time, so the columns come from
the annotations rather than from hand-written code:

```csharp
[GridEditable]
internal partial class Task
{
    [GridIgnore] public IImage? Icon { get; set; }
    [GridIgnore] public bool IsArchived { get; set; }

    [GridColumnImage(nameof(Icon))]
    [GridColumnWidth(180)]
    public string Title { get; set; } = "";

    [GridColumnReadOnlyWhen(nameof(IsArchived))]
    public int Estimate { get; set; }

    [GridColumnKind(DataGridViewColumnKind.Progress)]
    public int Done { get; set; }
}

var grid = new DataGridView();
Task.PopulateColumns(grid);          // kinds, headers, widths, images, per-row rules
grid.SetDataSource(tasks);
```

Every one of this control's column kinds is reachable: the kind is inferred from the property's type
where the type implies one, and `[GridColumnKind]` pins it otherwise. The full vocabulary — column kinds,
widths, sort modes, images and per-row rules — is tabulated on the
[`PropertyGrid` page](propertygrid.md#grid-column-attributes), because the same annotations drive the
inspector, this grid and a [`ListView`](listview.md).

**Porting from `Hawkynt.WindowsFormsExtensions`.** The reference library resolves these names by
reflection at run time; here they are resolved by the generator at compile time, so a typo is a build
error (`NFG002`) rather than a silent no-op.

| There | Here |
|---|---|
| `DataGridViewCheckboxColumnAttribute` | inferred from `bool`, or `[GridColumnKind(Check)]` |
| `DataGridViewComboboxColumnAttribute` | inferred from an `enum`, or `[GridColumnKind(ComboBox)]` |
| `DataGridViewProgressBarColumnAttribute` | `[GridColumnKind(Progress)]` |
| `DataGridViewButtonColumnAttribute` | `[GridColumnKind(Button)]` |
| `DataGridViewImageColumnAttribute` | `[GridColumnImage]` |
| `DataGridViewMultiImageColumnAttribute` | `[GridColumnKind(MultiImage)]` + `[GridColumnImages]` |
| `SupportsConditionalImageAttribute` | `[GridColumnOverlayImages]` (one selector returns the badges that apply, so conditions compose) |
| `DataGridViewImageAndTextColumnAttribute` | `[GridColumnImage]` + `[GridColumnTextImageRelation]` |
| `DataGridViewColumnWidthAttribute` | `[GridColumnWidth]` |
| `DataGridViewColumnSortModeAttribute` | `[GridColumnSortMode]` |
| `DataGridViewReadOnlyAttribute` | `[GridColumnReadOnlyWhen]`, or a get-only property |
| `DataGridViewRowHeightAttribute` | `[GridRowHeightFrom]` |
| `DataGridViewRowSelectableAttribute` | `[GridRowSelectableWhen]` |
| `DataGridViewRowVisibleAttribute` | `[GridRowHiddenWhen]` |
| `ListViewRepeatedImageAttribute` | not modelled — use `[GridColumnImages]` with a list of the right length |

## Notes

- **Default size.** A new grid is 240×150, the Windows Forms `DefaultSize`.
### Virtualization

Painting, hit-testing and the presentation selectors walk linearly over the visible row window only
— the grid holds no cell objects, no row views and no cached layout, so its own memory stays
constant regardless of row count. The test suite bounds it: 100 000 rows paint fewer than 32 text
operations, with the row-hidden/height/color selectors active. The sort map is the one O(n)
allocation and exists only while a sort is active; the scroll range under per-row heights is
approximated from the default `RowHeight`.

`VirtualMode` serves rows the grid never holds. With a `RetrieveVirtualRow` handler each row is an item fetched on
demand, and the columns' selectors read it. Without one the grid works as WinForms' virtual mode does: each of the
`RowCount` rows stands for its index, every painted cell asks `CellValueNeeded` for its value on every paint (so
changed data shows after a repaint; nothing is cached), an edit, a toggle, a paste or `DataGridViewCell.Value` hands
the new value to `CellValuePushed`, and while `NewRowNeeded` is handled the new row shows — typing into it raises
`NewRowNeeded`, grows `RowCount` by one and pushes the typed values; cancelling that first edit shrinks it again and
raises `CancelRowEdit`. A combo box or domain up-down cell hands the picked choice to `CellValuePushed` too, as it
stores the pick in the row's cells in an unbound grid.

A virtual or bound grid exchanges row heights the WinForms way: while `AutoSizeRowsMode` is `None` it asks
`RowHeightInfoNeeded` for each row it lays out or paints (`Height` starts as the height the grid would give it and
never goes below `MinimumHeight`; one argument instance serves every row), and a row's height or minimum set or
dragged goes out through `RowHeightInfoPushed` first — a handled push leaves nothing with the grid, so the next ask
gives the handler's answer. `IsCurrentRowDirty` reads whether the current row has an edited cell or stored a value
since it became current; a virtual grid asks `RowDirtyStateNeeded`, its `Response` starting from that.

### Binding and the model-index contract

Rows are plain objects in an `ObservableList<object?>`; mutations repaint, clamp selection and
scroll, re-sort lazily and commit-or-cancel an edit whose row vanished. `DataSource` is a snapshot,
except that a `BindingSource` is followed (the getter returns the assigned source, not the rows). Binding is one-way for display — the write path is explicit, through the column setters
(`TextSetter`, `CheckedSetter`, `ValueSetter`, `NumberSetter`, `DateSetter`). Everything public
speaks model indices: `SelectedRowIndex`, all cell events and `BeginEdit`/`GetCellBounds` refer to
`Items`/`Columns` positions, unaffected by sorting or column reorder. Only `TopRow` is a display
index.

### Sorting

A click on a header whose `SortMode` is `Automatic` sorts ascending, a second click descending; the
sorted header paints a themed arrow. Sorting reorders a display→model index map — `Items` keeps
insertion order, selection follows the item, keyboard navigation follows the display order. Ties
keep model order. The map is rebuilt lazily after item changes, before the next paint. Rows compare
via `SortComparison` when set, else through a handled `SortCompare`, else via the `ValueSelector`
values (`IComparable` when both sides are the same type, ordinal strings otherwise); `SortCompare`
hands over the two values and their `Items` indices, and its `SortResult` is reversed for descending.
`Sorted` follows each applied sort, with the new order already in place. `Sort(null, SortOrder.None)`
restores `Items` order.

`ColumnHeaderMouseClick` reports every click on a header cell — pressed and released over the same
header with any button, as in WinForms, with the column index, `RowIndex` -1 and the point relative to
the cell — before the grid sorts on that release. To replace the built-in sort, leave the column
`NotSortable` and call `Sort` (or anything else) from the handler; a right click is where a column menu
goes. Presses on a column divider (resizing) and on the filter funnel, a release over another header and
a drag that reorders the columns are not header clicks.

### Selection

`SelectionMode` picks what a press selects, and a selected row highlights across its columns while a
selected cell highlights on its own. The default `RowHeaderSelect` selects the pressed cell, and the
whole row from its row header; `FullRowSelect` selects whole rows. While the grid has the focus, the
current cell carries a focus ring. When a grid is realized without a current row, its first displayed
row (or, empty, the new row) becomes current with the first displayed column, as in WinForms.

In `FullRowSelect`, a click below the header selects (clicks inside the header sort/resize/reorder instead),
subject to `RowSelectableSelector`; merged rows take no selection. With `MultiSelect`, Ctrl+click
toggles a row in the set, Shift+click selects the display-order range from the anchor (skipping
hidden, unselectable and merged rows), a plain click collapses to the clicked row, and Shift+arrow
extends the range; `SelectedRowIndex` stays the current row, `SelectedItems` enumerates the set in
model order. With `ShowRowHeaders`, a click on the row-header strip selects the row without raising
`CellClick`.

Pressing on a row and dragging sweeps a rubber band over the rows it crosses. A grid row spans the
full width, so only the band's vertical extent decides — a band drawn inside one column still selects
whole rows. Nothing moves until the pointer travels four pixels, which keeps a click a click; a plain
band becomes the selection, **Shift** adds it to what was already selected, and **Ctrl** flips what it
covers. The current row follows the edge being dragged, so a downward band leaves it on the bottom
row and an upward one on the top. Dragging past the top or bottom edge scrolls a row at a time and
keeps sweeping. Hidden, unselectable and merged rows are skipped, as they are for every other
selection gesture.

The paragraphs above describe `FullRowSelect`. `CellSelect` selects the pressed cell; with `MultiSelect`, Ctrl toggles a cell and Shift selects the
display-order rectangle from the anchor (the last plain or Ctrl press), and Left/Right move the current
cell along the display columns (Shift extends). `RowHeaderSelect` does the same on the cells and selects
whole rows from the row headers; `ColumnHeaderSelect` selects whole columns from the column headers, and
`FullColumnSelect` selects the pressed cell's whole column. In the two column modes a header press
selects instead of sorting. Moving the current cell by keyboard or code collapses the selection onto it;
changing the mode collapses it to the current cell. `IsCellSelected` and `SelectedCellAddresses` read the
cell selection; `SelectedItems` and the Delete key take the rows selected through their headers. The
band drag is a row gesture and stays off in the cell modes.

`SelectedRows`, `SelectedCells` and `SelectedColumns` read the selection the WinForms way. Each read is a
snapshot of views: a `DataGridViewRow` over the row item at its `Index` into `Items` (`DataBoundItem`,
`Cells`, `IsNewRow`, a settable `Selected`) and a `DataGridViewCell` over one column of it (`Value`,
`FormattedValue`, `OwningRow`, `OwningColumn`, `Selected`), so `grid.SelectedRows[0].Cells["Id"].Value`
reads the column named `Id`. The grid keeps no row or cell objects: two views of the same row or cell are
equal, not the same object. As in WinForms the most recently selected comes first, and a range selected at
once is added top to bottom, so it reads back bottom first; a cell range is added column by column.
`SelectedRows` holds whole rows only — in `RowHeaderSelect` the rows selected through their headers, in the
cell and column modes none. Setting a cell's `Value` stores through the column's `ValueSetter`, else its
`TextSetter`, else into an unbound `object?[]` row, and raises `CellValueChanged`.

### Read-only

Three levels — grid `ReadOnly`, column `ReadOnly`, per-cell `ReadOnlyCellSelector` — and any level
wins. Read-only blocks editing and check toggling; `CellContentClick` still fires, so a handler can
react to the click without the state changing.

### Presentation selectors

Per row: `RowBackColorSelector` (selection wins over it, it wins over `AlternatingRows`),
`RowHeightSelector`, `RowHiddenSelector`, `RowSelectableSelector`. Per cell:
`CellStyleSelector`, `DisplayTextSelector`, `TooltipSelector`. `FullRowTextSelector` turns a row
into a group/separator: one full-width text cell, no per-column cells, no vertical grid lines
through it, skipped by selection, keyboard navigation and editing. All of these run on the paint
path — return cached values and capture nothing.

### Cell editing

`BeginEdit` hosts a `TextBox` (`Text`), `MaskedTextBox` (`MaskedText`), `NumericUpDown` or
`DomainUpDown` over the cell, floats a popup below it — the choice list of a `ComboBox` cell, the
taller list of a `ListBox` or `CheckedListBox` cell, the month calendar of a `DateTime` cell — or
opens the platform's modal color dialog (`Color`). It
`BeginEdit` hosts a `TextBox` (`Text`), `MaskedTextBox` (`MaskedText`), `NumericUpDown`,
`TimePicker` or `DomainUpDown` over the cell, floats a popup below it — the choice list of a `ComboBox` cell, the
month calendar of a `DateTime` cell — or opens the platform's modal color dialog (`Color`). It
refuses (returning `false`) for read-only cells, kinds whose edit selectors/setters are unset (a
`Text` column without `TextSetter` is display-only), merged or hidden rows, cells outside the
visible window, a `CellBeginEdit` veto, or popup/dialog kinds before realization. An edit already
active on another cell is committed first; its validation veto also refuses the new edit. Entry
gestures follow `EditMode`: with the default `EditOnKeystrokeOrF2` a double-click, F2 on the current
cell, or typing a character (text/numeric kinds; the character seeds the editor) begins the edit — a
`TimePicker` cell has no text to seed, so a double-click or F2 opens it;
`EditOnEnter` additionally edits a cell the moment it becomes current; `EditProgrammatically`
ignores every gesture. While an edit is open, the first editor change flips `IsCurrentCellDirty`
(raising `CurrentCellDirtyStateChanged`); the flag clears when the edit ends.

A hosted native editor cannot preview keys yet, so edits commit at the honest points available:
Enter on the grid surface (Escape cancels), a press on the grid outside the editor (click-away —
commit first, then the click), the edited row scrolling out of the visible window (commit, matching
the classic grid; a validation veto abandons instead so scrolling never wedges), and explicit
`CommitEdit`/`CancelEdit`. The popup kinds commit through their own pick gestures — clicking or
Enter on a combo choice, picking a day in the calendar — and light dismissal cancels. Every commit
runs `CellValidating` first; a veto keeps the cell (or popup) editing and writes nothing.
`CellEndEdit` always closes the cycle. While a cell edits, the keyboard belongs to the edit; the
hosted editor's bounds follow the cell under scroll and resize.

The two set-valued kinds — `CheckedListBox`, and `ListBox` under `MultiSimple`/`MultiExtended` —
accumulate their ticks in the popup and write nothing until the edit ends: **Enter commits the whole
set, and light dismissal (Escape, a click outside) abandons it**, like every other popup kind.
Committing on dismissal would read better for a mouse-only user, but the backends disagree on what
dismissal is — a popup surface swallows Escape at its own top-level on some of them and routes it to
the grid on others — so it would make Escape save the edit on one platform and abandon it on the
next. Inside the popup a click toggles an item under `CheckedListBox` and `MultiSimple`;
under `MultiExtended` a plain click replaces the picked set, Ctrl+click toggles and Shift+click
picks the run from the anchor — the `ListBox` control's own gestures. Space toggles the row under
the caret, Up/Down move it. The committed value is a freshly allocated `IReadOnlyList<object?>`
holding the picked items in `ItemsSelector` order; the grid keeps no reference to it, so the setter
may store it as-is. A single-select `ListBox` cell behaves exactly like a `ComboBox` one: the click
commits at once and dismissal cancels.

A commit runs WinForms' pipeline: `CellValidating` (a veto keeps the cell editing), for a text or
masked-text cell `CellParsing` (its `DesiredType` is the column's `ValueType`, else `string`; a
handler that converts the text and sets `ParsingApplied` has the value stored as it is through the
column's `ValueSetter`; otherwise a column with a `ValueType` converts the text to it — with the
cell's `FormatProvider`, empty text or the `NullValue` text standing for no value, which stores the style's
`DataSourceNullValue` (unset: `null` for a reference type, `DBNull` for any other) — and stores that
through `ValueSetter`, and one without gives its `TextSetter` the text, or whatever string the
handler left; a cell of an unbound row takes the value itself, so unbound text columns edit without
setters), the setter, `CellValueChanged`, `CellValidated`, and
`CellEndEdit`. A setter that throws raises `DataError` with `Parsing | Commit`: the cell keeps
editing while `Cancel` stays on (the default), clearing it ends the edit without a write, and
`ThrowException` or no handler at all lets the exception propagate. `EditingControlShowing` hands
the hosted editor and the cell's inherited `CellStyle` (by reference) over before the user types;
the font, colours and alignment the style ends with are then given to the editor, as WinForms does.
On the way to the screen `CellFormatting` sees the value the column selects and the style the cell
inherited: the text it formats is kept until the row changes (and is what copying, filtering and auto-sizing see), the style it sets applies at every
paint. `CellStyle` is returned by reference, so `e.CellStyle.BackColor = c` works as in WinForms.

While a cell edits, the edited row's header shows a pencil instead of the marker (`ShowEditingIcon`).

Row-level validation piggybacks on the current row: leaving it for another one raises the vetoable
`RowValidating` (a `Cancel` keeps the selection where it is), then `RowValidated` once the move
committed.

### Columns: resize, auto-size, frozen, reorder

### Filtering

With `AllowUserToFilterColumns`, every header carries a funnel glyph in its right-hand 16 px, drawn
solid and in the accent colour once that column is actually narrowing the rows. Clicking it opens the
column's distinct values as a checkable [context menu](contextmenustrip.md) with `ShowSearchBox` on —
which is the point of building type-to-filter into the menu engine rather than into the grid: a column
of four values needs no search box and a column of four hundred is unusable without one, and the same
menu serves both. The rest of the header keeps its click, so filtering never costs the column its sort.

`FilterButtonClick` fires before that menu opens. Setting `Cancel` keeps the built-in menu closed so
an application can open its own (value check boxes plus text or number conditions, say) at the event's
`HeaderBounds`, and apply the outcome with `SetColumnFilter`.

A column's filter is a set of accepted *display* values (`Filter`, or `SetColumnFilter`), so it
round-trips through a saved layout and matches what the menu offers. Filters on several columns all
apply, and a filtered row is hidden exactly as `RowHiddenSelector` hides one — it takes no selection,
no keyboard navigation and no place in the scroll range. Unchecking every value hides every row, which
is what unchecking every value means and is deliberately not corrected to "no filter"; re-checking the
last missing value clears the filter outright, so the funnel stops claiming one is active.

`GetFilterValues` builds a column's menu from the rows the *other* columns' filters still admit, while
leaving the column being filtered offering all of its own values — otherwise narrowing a column would
empty its own menu and the filter could never be widened again.

Dragging a header divider resizes down to a minimum of 8 px (`AllowUserToResizeColumns` disables
it). `AutoSizeMode.AllCells` fits the widest visible cell text (plus icon and padding), remeasured
each paint — deliberately window-scoped, so the width may adapt as the grid scrolls. Frozen columns
form the leading run of the display order and stay pinned while the rest scroll underneath, sealed
by a seam line; `HorizontalOffset` clamps against the scrolling columns only, and hit-testing gives
the pinned run priority over columns scrolled beneath it. With `AllowUserToOrderColumns`, dragging a
header past a neighbor reorders the display by rewriting every column's `DisplayIndex` — the drag
never crosses the frozen boundary, and the model `Columns` list is never touched.

### Scrolling

When the rows or columns overflow the viewport, the grid paints interactive themed scrollbar strips
(`IsVerticalScrollBarVisible`/`IsHorizontalScrollBarVisible`): the arrows step, a channel click
pages, and dragging a thumb scrubs `TopRow` (vertical) or `HorizontalOffset` (horizontal) live —
the shared `ScrollBarRenderer` geometry, so they match the standalone
[scrollbars](scrollbar.md). The wheel scrolls three rows per notch (selection untouched);
Shift+wheel scrolls horizontally by 30 px per notch, clamped. `TopRow` is settable for programmatic
vertical scrolling; `EnsureVisible` targets a row. `ScrollBars` leaves a bar out: it never shows and
never narrows the viewport, while the wheel, the keyboard and `TopRow`/`HorizontalOffset` still scroll.
`AutoSize` sizes the grid to its content instead, so no bar is needed.

### Rows

With `AllowUserToAddRows` on (the default), the new row shows below the last row of an unbound grid,
one bound to an `IBindingList` that allows new items, or one with a `NewItemFactory`, its header marked with an asterisk. It can
be made current by a click or Down from the last row; typing into it (or F2, a double-click) makes
the item — `NewItemFactory`'s, or for an unbound grid without one an `object?[]` of one value per
column; a bound grid without a factory adds nothing — raises `DefaultValuesNeeded`, adds it to
`Items` (`RowsAdded`), begins the edit and raises `UserAddedRow`, and a fresh new row follows.
Cancelling that first edit removes the row again and raises `CancelRowEdit`; a committed value
keeps it. `NewRowIndex` is its index, one past the last item; `RowCount` does not count it.

The Delete key removes the selected rows (`AllowUserToDeleteRows`), last first, each behind a
vetoable `UserDeletingRow` and followed by `UserDeletedRow`; the row that took the first one's place
becomes current. Dragging a row's bottom edge in the row headers (`AllowUserToResizeRows`) gives
that row its own height, which follows the item through sorting.

`Rows` reads and changes the rows the WinForms way, over `Items`: `Rows[i]` is the row of `Items[i]` (indexes
follow `Items`, not the sorted order, as every row index of the grid does), `Rows.Count` counts the new row as
WinForms does, so `Rows[Rows.Count - 1].IsNewRow` while it shows, and `foreach (DataGridViewRow row in grid.Rows)`
visits it last. `Rows.Add(values)`, `Add()`, `Add(count)` and `Insert` store unbound rows before the new row — the
`NewItemFactory`'s item with the values stored through the column setters, else an `object?[]` of one value per
column (values beyond the last column are left out) — and throw as WinForms does for a bound grid, a grid without
columns, an insert after the new row, and values in virtual mode. `RemoveAt`, `Remove` and `Clear` remove from
`Items`; a bound grid also removes the item from the bound list, which must be an `IBindingList` that reports
changes and allows removal (or a `BindingSource` that allows it), as in WinForms. The new row cannot be removed.
`CurrentRow`, `CurrentCell` and `grid[column, row]` hand out the same views.

A row view also carries the row's own settings, kept with its item — so they follow it through sorting and go
with it when it is removed — and made only for a row that is given one: `Height` (at least `MinimumHeight`; the
height the user drags it to is the same setting), `MinimumHeight` (at least 2, 4 pixels while unset; raising it above
the height raises the height), `Visible` (a hidden row takes no space, as with `RowHiddenSelector`),
`ReadOnly` (reads `true` on a read-only grid), `Resizable` (`NotSet` follows `AllowUserToResizeRows`), `ErrorText`
(before `RowErrorTextSelector`), `Tag`, and `DefaultCellStyle`, the row level of the style chain over
`RowStyleSelector` — a value, so assign a changed copy — and `ContextMenuStrip` (see below). The new row keeps the
settings it is given, as code that walks every row gives them, until it becomes a row: then they go with its item
and a fresh new row starts without them.

A row view's `HeaderCell` is a `DataGridViewRowHeaderCell`: its `Value` (a row number, say), `ToolTipText`, `Style`
(over `RowHeaderDefaultCellStyle`), `ContextMenuStrip` and `Tag` are kept with the row item, and `ErrorText` is the
row's. The value paints as text beside the current-row marker, formatted once when it is set; the tip shows over the
row header after the row's error text. Header cells are always `ReadOnly`; a right-click on a header starts
`CellContextMenuStripNeeded` from the header's own menu. A header cell's `InheritedStyle` is its own `Style`, then
`ColumnHeaderDefaultCellStyle` or `RowHeaderDefaultCellStyle`, then `DefaultCellStyle`.

A cell view carries the cell's own settings the same way, kept with the row item and the column and made only for a
cell that is given one: `Style`, the top of the style chain over the column's `CellStyleSelector` (a value: assign a
changed copy); `ErrorText`, before the column's `ErrorTextSelector`; `ToolTipText`, before its `TooltipSelector`;
`ReadOnly`, which sets the cell's own and reads `true` as well in a read-only grid, column or row; `Tag`; and
`ContextMenuStrip`. A right-click raises `CellContextMenuStripNeeded` starting from the cell's menu, then
`RowContextMenuStripNeeded` starting from the row's, then opens the column's, then the grid's. A grid whose cells
have no settings of their own pays one flag test per painted cell.

`Frozen` pins rows under the column headers as WinForms does: freezing a row freezes every row above it, thawing
one thaws every row below it, counted in display order (so a sort leaves the leading rows frozen, whichever items
they show). The rows scroll beneath the frozen ones, sealed by a seam line; `TopRow` names the first scrolling row
and never goes above it, and making a frozen row visible scrolls nothing.

### Errors

A column's `ErrorTextSelector` and the grid's `RowErrorTextSelector` give cells and rows error text;
`CellErrorTextNeeded` and `RowErrorTextNeeded` supply or override it. While `ShowCellErrors` is on a
cell with error text paints the error glyph (the `ErrorProvider` one) at its right edge, and the text
is its tooltip, ahead of the column's `TooltipSelector`; while `ShowRowErrors` is on a row with error
text paints the glyph in its row header. Both run on the paint path only while a selector or handler
is set, and the events reuse one argument instance.

### Keyboard and clipboard

Up/Down move the selection by one display row, PageUp/PageDown by one visible page, Home/End to the
edges — always skipping hidden, unselectable and merged rows; Shift extends under `MultiSelect`.
Space/Enter raise `CellClick` on the current cell, F2 edits it, printable characters start a text or
numeric edit. Tab and Shift+Tab move the current cell through the display columns, wrapping over the
row edges, and leave the grid past its last (before its first) cell; `StandardTab` hands Tab to the
form's focus navigation instead. While a cell edits, Tab commits and moves to the next editable cell.

Copy and paste round-trip the set-valued kinds through the same summary the cell shows: `Paste`
splits the text on commas, trims each piece and maps it onto a choice, writing the whole set at
once. One unrecognised piece fails the cell, so a partial set is never written.

`GetClipboardContent()` renders the selection as text: one line per row in display order, lines
joined with CR LF, the cells in display column order through the usual display selectors, joined with
tabs; empty without a selection. Whole rows copy every column, and merged rows their full-row text as
the whole line; selected columns copy every row; cells copy the rectangle around them, with the
unselected cells inside it left empty. Ctrl+C puts exactly this on the system clipboard through the
backend, and Ctrl+A selects everything first.

`ClipboardCopyMode` decides when a line of column header texts leads the copy, by the WinForms rules:
`EnableWithAutoHeaderText` (the default) adds it when the selection takes in whole columns — always in
`FullColumnSelect`, in `ColumnHeaderSelect` once a column is selected, in `FullRowSelect` once every
row is; `EnableAlwaysIncludeHeaderText` always adds it, `EnableWithoutHeaderText` never, and hidden
column headers are never copied. `Disable` turns Ctrl+C off. Row header cells lead each line (and the
empty top-left cell the header line) by the WinForms rules too: always in `FullRowSelect` under the
auto mode, in `RowHeaderSelect` once a row is selected, with `EnableAlwaysIncludeHeaderText` in every
mode, and never while `ShowRowHeaders` is off. A row header cell copies its `Value` (`DataGridViewRow.HeaderCell`),
empty while it has none.

`Paste(string)` is the reverse — the Excel-style block paste every WinForms grid hand-rolls: lines
map onto display rows from the current row downward (skipping hidden, unselectable and merged
rows), tab-separated cells onto display columns from the current column rightward; content past the
last row or column is dropped. Each target cell converts its text to the column kind's value and
writes through that kind's setter (a `TimePicker` cell parses invariant `hh:mm[:ss]` and rejects
anything outside [`MinTime`, `MaxTime`]) — read-only cells, display-only columns and unparseable
text are skipped, their position still consumed, and every write runs `CellValidating` first (a veto skips
that one cell). `PasteCompleted` closes the operation. Ctrl+V feeds it from the system clipboard.

### Cell styles

`DataGridViewCellStyle` is a value type; every member left at its default inherits. A cell resolves
each member separately, WinForms order: the cell's own style (`CellStyleSelector`), the row's
(`RowStyleSelector`, a `RowBackColorSelector` colour, `RowTemplate.DefaultCellStyle`),
`AlternatingRowsDefaultCellStyle` on odd display rows, `RowsDefaultCellStyle`, the column's
`DefaultCellStyle`, the grid's `DefaultCellStyle`, and finally the theme. Resolving copies structs
only, so a styled grid repaints without allocating. A cell's `InheritedStyle` reads that chain without the theme, and a row's
the same without the cell and column levels, so a member none of them sets reads empty.

| Member | Inherits when | Effect |
|---|---|---|
| `ForeColor` / `BackColor` | `Color.Empty` | Text and fill of an unselected cell. |
| `SelectionForeColor` / `SelectionBackColor` | `Color.Empty` | Text and fill of a selected cell. |
| `Font` | `null` | The font of the cell text; row heights follow it under `AutoSizeRowsMode.AllCells`. |
| `Alignment` | `null` | Content alignment, over the column's `Alignment`. |
| `WrapMode` | `NotSet` | `True` wraps text like `WrapText`, `False` keeps one line. |
| `Padding` | `Padding.Empty` | Insets the content inside the cell. |
| `Format` / `FormatProvider` | `""` / `null` | Composite format of an `IFormattable` value (`"N2"` shows 3.14159 as `3.14`), in the provider's culture. `FormatSelector` still wins. |
| `NullValue` | unset | Shown for a `null` or `DBNull` value. |
| `DataSourceNullValue` | unset (reads `DBNull`) | What an edit that leaves the cell showing `NullValue` stores; unset, `null` for a reference type and `DBNull` for any other. |
| `Tag` | `null` | Your own data. |

A style held by a property is a copy: change one member with
`grid.DefaultCellStyle = grid.DefaultCellStyle with { BackColor = Color.Beige };`.
`InheritFrom(fallback)` merges two styles the way the chain does.

```csharp
grid.AlternatingRowsDefaultCellStyle = new() { BackColor = Color.LightGray }; // rows 1, 3, 5, …
price.DefaultCellStyle = new() { Format = "N2", Alignment = ContentAlignment.MiddleRight, NullValue = "–" };
grid.EnableHeadersVisualStyles = false;
grid.ColumnHeaderDefaultCellStyle = new() { BackColor = Color.Navy, ForeColor = Color.White };
```

The `…Changed` event of each style and appearance property fires once per real change, never for an
equal value.

### Theming

The defaults follow WinForms' look with the theme standing in for `SystemColors`: header band and row
headers in the theme's header colors, rows and headers only as wide as the columns, the area outside
them in `BackgroundColor` (the theme's `Border`, WinForms' `ControlDark`), data rows over field
background with selection background/text, lines between cells and headers in `GridColor` (the theme's
`WindowFrame`), the `FixedSingle` frame in the text colour, sort arrows, the row marker and the
new-row star in header text color, links and progress fills in the accent color. `AlternatingRows` tints odd
display rows with a stripe derived from the theme, so it stays subtle in a dark theme too.

**Not yet implemented** (per `docs/PRD.md` §7.4): DPI + dark mode polish.

### Accessibility

The grid's element is a `DataGridView.DataGridViewAccessibleObject`: a table whose children are the column headers
(`DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject`), then one
`DataGridViewRow.DataGridViewRowAccessibleObject` per shown row, each holding one element per cell in display order.
A cell's element is its cell class's: `DataGridViewTextBoxCellAccessibleObject` and `DataGridViewComboBoxCellAccessibleObject`,
`DataGridViewCheckBoxCellAccessibleObject` (a check button, checked or mixed as painted, toggled by `DoDefaultAction`),
`DataGridViewButtonCellAccessibleObject` and `DataGridViewLinkCellAccessibleObject` (their action raises
`CellContentClick`), `DataGridViewImageCellAccessibleObject` (a graphic named by the column's `Description`).
`row.AccessibilityObject` and `cell.AccessibilityObject` hand out the elements in that tree; `Select` selects the
cell or row, setting a cell element's `Value` stores it, `HitTest` finds the cell under a point, and a derived grid's
`AccessibilityNotifyCurrentCellChanged(Point)` focuses a cell's element. `DataGridViewTopRowAccessibleObject` and
`DataGridViewRowHeaderCellAccessibleObject` can be made for code that asks for them; the tree itself keeps the
headers in the table and the cells alone in a row, as UI Automation and ATK read a table.

## Differences from System.Windows.Forms.DataGridView

The grid keeps the WinForms *shape* — columns, cell events, in-place editing, header sort — but its
data model is deliberately different, in service of trim-safety and constant memory:

- **No row or cell objects.** Rows are your own objects in `Items`
  (`ObservableList<object?>`); every cell reads and writes through the column's selector/setter
  lambdas. `Rows`, `Cells` and `grid[column, row]` hand out views; a row's or cell's own settings are
  kept with the row item, and the selectors (`RowStyleSelector`, `CellStyleSelector`, …) give the rest.
  `RowTemplate` is a `DataGridViewRowTemplate` holding the height and a style for every row.
- **Styles are values.** `DataGridViewCellStyle` is a struct, so `grid.DefaultCellStyle.BackColor = c`
  does not compile; assign a copy (`with { … }`). The importer rewrites the WinForms form: a member set through a
  grid's, column's, row's or cell's style becomes `x.Style = x.Style with { … }`, and one set through a local that
  holds a style read from them, or given to them, writes the copy back to each (`a.Style = b.Style = s = s with { … }`).
  `ApplyStyle(other)` becomes `s = other.InheritFrom(s)`, written back the same way, and `Clone()` and the copy
  constructor become plain copies. What it cannot write back is reported: a local read through a call, assigned again
  or given to a target out of reach, a style parameter the method changes (the caller's style would have changed), and
  a style field given to or read from a property. Colours use
  `Color.Empty` for "inherit". `DataSourceNullValue` applies to an edit parsed to the column's `ValueType`; unset, a
  reference-type member gets `null` where WinForms' DBNull default would store `DBNull`.
- **No `CurrentCell` object.** The current position is the pair `SelectedRowIndex` (model index
  into `Items`) + `CurrentColumnIndex` (model index into `Columns`), read together as
  `CurrentCellAddress`.
- **The edit pipeline writes through the column's setters.** `CellParsing` stores a parsed value
  through `ValueSetter`; `CellFormatting` passes no `DesiredType`, `ValueType` is set by hand rather than taken
  from the bound member, and the text it formats is kept
  until the row changes; `DataError` covers a throwing setter while an edit is stored, and without a
  handler the exception propagates where WinForms shows a message box. Error text comes from
  selectors and the `…ErrorTextNeeded` events, which fire in every mode, not only virtual or bound.
- **Selection readout.** `MultiSelect` defaults to `false` (WinForms: `true`; the importer writes `true`
  out where a form leaves it unset, #546). `SelectedRows`, `SelectedCells` and
  `SelectedColumns` hand out views over the row items rather than the grid's own row and cell objects;
  the settings a view carries are kept with the row item. `DataGridViewColumn.SelectionMode` is unrelated: it governs
  how a `ListBox` cell's *popup* picks.
- **The new row's item comes from a factory.** Typing into the new row adds the item `NewItemFactory`
  makes, the reflection-free stand-in for WinForms creating it from the data source; an unbound grid
  without one adds an `object?[]` of one value per column, a bound grid nothing. The row events carry
  `RowIndex` and `Item` instead of a row object, and `RowCount` excludes the new row.
- **Virtualization is paint-only and always on.** Only the visible row window is painted and
  measured, whatever the row count. `VirtualMode` serves rows the grid never holds: as row items through
  `RetrieveVirtualRow`, or, without a handler for it, cell by cell through `CellValueNeeded` as WinForms does. The
  virtual new row shows only while `NewRowNeeded` is handled.
- **`CellEnter`, `CellLeave`, `RowEnter` and `RowLeave` follow the current cell**, not the focus: they are raised when
  the current cell moves, after a `RowValidating` veto had its say, and not when the grid gains or loses the focus.
  `CellToolTipTextNeeded`, `CellContextMenuStripNeeded` and `RowContextMenuStripNeeded` are raised for every grid,
  not only for a bound or virtual one.
- **`ColumnStateChanged`, `RowStateChanged` and `CellStateChanged` report `Frozen`, `ReadOnly`, `Resizable`, `Visible`
  and `Selected`**: a selection change reports what it deselected, then what it selected, before `SelectionChanged`,
  from a snapshot the grid keeps only while one of them is handled. Header cells are
  views, so `ColumnHeaderCellChanged` and `RowHeaderCellChanged` are raised only when a header cell is assigned whole;
  `RowUnshared` is not raised;
  a style is a value assigned whole, so `CellStyleContentChanged` is not raised either. A row's `MinimumHeight` is
  4 pixels while unset, where WinForms' is 3.
- **The paint events draw on the toolkit's `IGraphics`**, not on a GDI+ `Graphics`; their `ClipBounds` is the
  invalidated rectangle, as in WinForms.
- **`EditingControlShowing`'s `CellStyle` is a struct returned by reference**, so
  `e.CellStyle.BackColor = c` works; the active hosted editor is also exposed directly through the
  `EditingControl` property. A combo box cell picks in the grid's popup list: its edit hands out a
  `DataGridViewComboBoxEditingControl` that is not shown, with the cell's choices as `Items` and `SelectedIndex`
  following the pick (`SelectedIndexChanged` comes before the value is stored); setting `SelectedIndex` or
  `EditingControlFormattedValue` in code selects a choice that `CommitEdit` stores. Its `DropDownStyle` changes nothing.
  Both take the cell style `EditingControlShowing`'s handlers leave through `ApplyCellStyleToEditingControl`,
  and `EditingControlWantsInputKey` keeps the keys they use (the text box: Left/Right while the caret can move,
  Home/End/Delete; the combo: the arrows, page keys and F4); `NotifyCurrentCellDirty` marks the edit dirty from code.
- **`SharedRow` is the row view** (rows are never shared or unshared), and `AutoResizeRowHeadersWidth` sizes the row
  header column once to the `HeaderCell` values, never narrower than the current-row marker needs.
- **The display geometry is WinForms'**: `HitTest` names the cell, header or scroll bar under a point, the
  `Get…DisplayRectangle` calls give what shows of a cell, row or column (empty once scrolled out, clipped with
  `cutOverflow`), and `FirstDisplayedScrollingRowIndex`/`…ColumnIndex` and `HorizontalScrollingOffset` read and set
  the same scroll state as `TopRow` and `HorizontalOffset`. The grid keeps the text it formatted, so a value changed
  outside it shows after `UpdateCellValue`, `InvalidateCell`, `InvalidateRow` or `InvalidateColumn`.
- **`CommitEdit()` ends the edit, as WinForms' `EndEdit` does** (`EndEdit` is there too); WinForms'
  `CommitEdit(context)` stores the value and keeps the cell in edit mode, and `RefreshEdit` puts the stored value back
  into the editor. `Sort(IComparer)` compares `DataGridViewRow`s and holds, rows added later sorted in, until a column
  sorts; like every sort it leaves `Items` in its order.
- **A cell is its WinForms cell class**: `Cells[i]`, `grid[c, r]`, `CurrentCell` and `SelectedCells` hand out a
  `DataGridViewTextBoxCell`, `DataGridViewCheckBoxCell`, `DataGridViewComboBoxCell`, `DataGridViewButtonCell`,
  `DataGridViewLinkCell` or `DataGridViewImageCell` by the column's `Kind` (a plain `DataGridViewCell` for the kinds
  WinForms has no class for). Their kind settings (`MaxInputLength`, `TrueValue`, `DisplayMember`, …) are the column's
  and read only on the cell. A combo box cell's `Items` is its own: while it holds any, the cell offers them instead of
  the column's choices, and a column with no choices of its own edits only the cells that have some.
- **Element states are read when asked**: a row's, column's or cell's `State`, `Displayed` and `InheritedState` and the
  collections' `GetRowCount`, `GetFirstRow`, `GetNextColumn`, … come from the grid's settings and the visible window;
  nothing is stored per element. Rows are walked in index order, columns in display order. `AddCopy` and `InsertCopy`
  add empty unbound rows with the source row's own style and height.
- **Rows, cells and their collections are views**: nothing constructs, clones, replaces or disposes one, and they
  cannot be derived from. Rows come from `Rows.Add`, `AddCopies` or `Items`; custom drawing goes through
  `CellPainting`/`RowPrePaint`/`RowPostPaint`, custom editors through `IDataGridViewEditingControl`. A row event's
  `Row` is the row view (`null` once the row is deleted, in `UserDeletedRow`; `Item` remains). Advanced border styles, element base classes (`DataGridViewElement`, `DataGridViewBand`,
  `DataGridViewHeaderCell`), flat styles and link colours have no counterpart; the API coverage report gives each
  member's reason.
- **`SortMode` defaults to `NotSortable`** (WinForms text columns: `Automatic`) — opt each sortable column in.
  Sorting reorders a display map; `Items` is never mutated (unlike WinForms' bound-list sort).
- **`FilterButtonClick` has no WinForms counterpart** (WinForms headers carry no filter); it fires on the
  press. The other clicks land on the release, as in WinForms: selection follows the press, while
  `CellClick`, `CellContentClick` (a check cell toggles there), `CellMouseClick`, `ColumnHeaderMouseClick`
  (with the sort), `RowHeaderMouseClick` and the double clicks fire when the button comes up over the
  pressed cell.
- **Naming**: `GetCellBounds` (WinForms: `GetCellDisplayRectangle`), `TopRow` (WinForms:
  `FirstDisplayedScrollingRowIndex`), `ShowColumnHeaders`/`ShowRowHeaders` (WinForms:
  `ColumnHeadersVisible`/`RowHeadersVisible`), and the singular `ColumnHeader…`/`RowHeader…` for
  WinForms' `ColumnHeaders…`/`RowHeaders…` members (`ColumnHeaderDefaultCellStyle`,
  `ColumnHeaderHeight`, `RowHeaderWidthSizeMode`, …); all cell events carry model indices.
