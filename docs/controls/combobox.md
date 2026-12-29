# ComboBox

> A drop-down selector: an owner-drawn field in the native theme whose list opens as a light-dismiss popup below the field, with rows painted by the same renderer as [`ListBox`](listbox.md) — icons, hover highlight, theme selection colors — so the drop-down is pixel-identical to a list.

![ComboBox in the NativeForms demo](../screenshots/03-lists.png)

`Hawkynt.NativeForms.ComboBox` · strategy: **owner-drawn** (native theme; the editable style hosts a native [`TextBox`](textbox.md)) · peer: `ICanvasPeer` + `IPopupPeer`

## Usage

```csharp
var combo = new ComboBox
{
    Bounds = new(20, 20, 160, 24),
    PlaceholderText = "pick one",
    DisplaySelector = static item => ((Fruit)item!).Name,
    ValueSelector = static item => ((Fruit)item!).Id,
};
combo.Items.AddRange([new Fruit(1, "apple"), new Fruit(2, "banana")]);
combo.SelectedIndexChanged += (_, _) => Console.WriteLine(combo.SelectedValue);
form.Controls.Add(combo);

combo.SelectedValue = 2;   // selects "banana" — the ValueMember/SelectedValue loop, reflection-free

sealed record Fruit(int Id, string Name);
```

Plain values work without any selector: the default `DisplaySelector` calls `ToString()`.

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoCompleteCustomSource` | `AutoCompleteStringCollection` | empty | The strings a `CustomSource` completion offers (`Add`, `AddRange`); assign a collection to complete from it, `null` for an empty one. |
| `AutoCompleteMode` | `AutoCompleteMode` | `None` | How the editable style completes what is typed: `Suggest` narrows the drop-down to the matches, `Append` fills the rest of the first match into the field and leaves it selected, `SuggestAppend` does both. A `DropDownList` combo ignores this: with no editor there is nothing to complete. |
| `AutoCompleteSource` | `AutoCompleteSource` | `ListItems` | Where the candidates come from: the items (committing one sets `SelectedIndex`), `CustomSource`, `FileSystem` (files and folders of the folder the typed absolute path names, at most 200), `FileSystemDirectories`, or `None`. A suggestion that is not an item sets the text and selects the item with exactly that text, if any. |
| `DrawMode` | `DrawMode` | `Normal` | `OwnerDrawFixed` paints the drop-down's rows and, in the `DropDownList` style, the closed field (`DrawItemState.ComboBoxEdit`, index `-1` while nothing is selected) through `DrawItem` at `ItemHeight`; `OwnerDrawVariable` asks `MeasureItem` once per item. Suggestions from a non-item source are always painted plainly. |
| `DropDownHeight` | `int` | `0` | The drop-down's pixel height; `0` sizes it to `MaxDropDownItems` rows. It never grows past the rows there are. |
| `DropDownWidth` | `int` | `0` | The drop-down's pixel width; never narrower than the field, `0` is exactly as wide. |
| `FlatStyle` | `FlatStyle` | `Standard` | `Standard`/`System` show the theme's field; `Flat` sets the arrow off in a flat button-coloured box; `Popup` is flat until the pointer is over it or it has the focus. |
| `IntegralHeight` | `bool` | `true` | Whether a `DropDownHeight`-sized drop-down shrinks to whole rows. |
| `ItemHeight` | `int` | theme row height | The height of an owner-drawn row (the start of `MeasureItem`'s answer); normal rows always use the theme row height. |
| `MaxLength` | `int` | `0` | The most characters the user can type into the editable style; `0` for no limit. |
| `Sorted` | `bool` | `false` | Keeps the items in culture order by display text, moving each added or replaced item to its place; the selection follows its item. |
| `DataSource` | `IEnumerable?` (set) | — | Clears `Items` and copies the sequence in (one-way snapshot, not a live view). |
| `SetDataSource<T>(IEnumerable<T>, string?, string?)` | Replaces the items and resolves `displayMember`/`valueMember` names through the `[Bindable]` generator — the Windows Forms shape, without reflection. See [MVVM](../mvvm.md#binding-a-list-by-member-name--bindable). |
| `DisplaySelector` | `Func<object?, string>` | `ToString()` | Produces the display text for an item. Setting `null` restores the default. |
| `DropDownStyle` | `ComboBoxStyle` | `DropDownList` | Closed and owner-painted (`DropDownList`) or editable through a hosted native `TextBox` (`DropDown`). `Simple` throws `NotSupportedException`. |
| `DroppedDown` | `bool` | `false` | Whether the drop-down is currently open. Settable, like its WinForms namesake. |
| `ImageList` / `ImageIndexSelector` | `ImageList?` / `Func<object?, int>?` | `null` | Icon store plus an index selector (negative index means no icon); images materialize lazily. An entry is drawn at the icon box's device size (row height minus 4) under the list's `Scaling`: its variant or, under `Crisp`, the list's xBRZ copy made once; a `Smooth` list is stretched by the platform's filter. |
| `ImageSelector` | `Func<object?, IImage?>?` | `null` | Optional selector producing an icon per item; wins over `ImageList` + `ImageIndexSelector` when both are set. Placed like any directly set icon: pixel for pixel, enlarged by whole factors (nearest-neighbour), reduced smoothly. |
| `Items` | `ObservableList<object?>` | empty | The items offered by the drop-down. Mutating the collection repaints the control and keeps the selection on the same item across inserts/removes. |
| `MaxDropDownItems` | `int` | `8` | Maximum rows the drop-down shows before it scrolls. |
| `PreferredHeight` | `int` (get) | measured | One line of the font plus the field's border and padding, as WinForms; measured by the combo box's backend (or the running one), `0` with none. |
| `PlaceholderText` | `string` | `""` | Greyed hint shown while nothing is selected (closed style) or the hosted editor is empty. |
| `SelectedIndex` | `int` | `-1` | Selected item index, `-1` for none. Out-of-range values coerce to `-1`. |
| `SelectedItem` | `object?` | `null` | The selected item; setting selects by `IndexOf`. |
| `SelectionStart`, `SelectionLength`, `SelectedText` | `int`, `int`, `string` | `0`, `0`, `""` | The selection in the editable style's field; assigning `SelectedText` replaces it. Always empty in the `DropDownList` style, which has no field to select in. |
| `SelectedValue` | `object?` | `null` | `ValueSelector` applied to `SelectedItem` (or the item itself). Assigning selects the first item whose value `Equals` the given one; no match clears the selection. |
| `ValueSelector` | `Func<object?, object?>?` | `null` | Maps an item to its binding value — the reflection-free stand-in for `ValueMember`; `null` makes the item its own value. |

The inherited `Text` property is overridden: in the editable style it mirrors the hosted editor; in the closed style it is the selected item's display text, and assigning selects the item with that text.

### Events

| Name | Description |
|---|---|
| `DrawItem` | `EventHandler<DrawItemEventArgs>`: paints one drop-down row or the closed field of an owner-drawn combo — the same `IGraphics`-based args as [`ListBox.DrawItem`](listbox.md#owner-drawing). |
| `DropDown` | Raised when the popup opens. |
| `DropDownClosed` | Raised when the popup closes — commit, cancel and light-dismiss alike. |
| `DropDownStyleChanged` | Raised when `DropDownStyle` changes. |
| `MeasureItem` | `EventHandler<MeasureItemEventArgs>`: one item's height in an `OwnerDrawVariable` combo, asked once per item. |
| `SelectedIndexChanged` | Raised when `SelectedIndex` changes — by popup commit, keyboard, assignment, or the selected item being removed or replaced — after `TextChanged` and `SelectedValueChanged`. `Items.Clear()` empties the selection without it, as in WinForms; with [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` removing the selected item does, too. |
| `SelectionChangeCommitted` | Raised after `SelectedIndexChanged` when the *user* picked the item — popup click or Enter, closed-field arrows or letters, the platform combo's own list. Never for an assignment to `SelectedIndex`, `SelectedItem`, `SelectedValue` or `Text`. |
| `TextUpdate` | Raised before `TextChanged` when the user edits the editable style's text; assignments and selections do not raise it. |

### Methods

| Method | Description |
|---|---|
| `BeginUpdate()`, `EndUpdate()` | Bracket a batch of `Items` changes. The combo repaints once per frame however many items change, so they hold nothing back. |
| `CloseDropDown()` | Closes the popup without changing the selection. |
| `FindString(s[, startIndex])` | The first item after `startIndex` (`-1`, the default, starts at the top; the search wraps) whose display text starts with `s`, ignoring case; `-1` for none or a `null` `s`. A `startIndex` outside `-1 … Count - 1` throws. |
| `FindStringExact(s[, startIndex])` | As `FindString`, for the whole display text. |
| `GetItemHeight(index)` | A row's height: what `MeasureItem` reported in an `OwnerDrawVariable` combo (asked first if it has not been), `ItemHeight` otherwise. |
| `OnSelectedItemChanged(EventArgs)` (protected virtual) | Called when code sets `SelectedIndex` or `SelectedItem` to another item, just before `OnSelectedIndexChanged`, as in WinForms; a choice in the list raises only the latter. |
| `OpenDropDown()` | Opens the popup below the field: field width, one row per item up to `MaxDropDownItems`, hover starting on the selected item. A no-op while open or before realization. |
| `Select(start, length)`, `SelectAll()` | Select in the editable style's field; nothing in the `DropDownList` style. Negative values throw. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform drop-down list. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

A stock combo box shows a flat list of strings and nothing else, so the gate is narrow. The control stays
owner-drawn when `DropDownStyle` is `DropDown` (whose editor is a hosted `TextBox`), when
`PlaceholderText` is set, when `ImageSelector`, `ImageIndexSelector` or `ImageList` would put an icon
beside a row, while `DrawMode` is not `Normal`, `FlatStyle` is `Flat` or `Popup`, or `DropDownHeight` or
`DropDownWidth` is set. `Sorted` keeps the widget: the core orders the items and hands over the sorted list.

**The widget owns the list.** `OpenDropDown`, `CloseDropDown` and `DroppedDown` drive and follow the
platform's own drop-down; `DropDown` and `DropDownClosed` still fire, but there is no popup surface of
ours on screen to inspect. `Items`, `SelectedIndex` and `SelectedIndexChanged` behave identically either
way — items are rendered through `DisplaySelector` and handed over whole whenever the collection changes.
F4 and Alt+Down open it on every platform, whatever its own widget does with them; on macOS, where the open list runs a
loop of its own, F4 does not close it again (Escape does).

**Crossing the gate on a live control swaps the peer** in either direction — assigning an
`ImageSelector`, switching to the editable style, setting or clearing a placeholder — keeping the items and
the selection. Keyboard focus survives the swap — the promotion is state-transparent.
`UseNativeWidget` itself is read at realization only — a form that is already
showing should not change its rendering out from under the user. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Height.** A new combo is 121×23 (`DefaultSize`). Once realized, a field shorter than one measured text line plus 8 px of border and padding (never sized, or docked Top/Bottom with no height) grows to that height, and again on a font or theme change; a taller height is kept.

- **Keyboard model, matching the classic control.** Alt+Down and F4 open the drop-down (F4 also closes it). While *closed*, Up/Down move the selection directly and typing a letter cycles through the items whose display text starts with it. While *open*, Up/Down move only the hover row, typing jumps the hover to the next prefix match, Enter commits the hovered row, and Escape closes without committing. The wheel scrolls the popup three rows per notch.
- **Key events.** `KeyDown`/`KeyPress`/`KeyUp` fire before the combo acts on a key, so a handler can claim one with `Handled` (F4 never opens the list, a letter never selects). In the `DropDown` style the keys typed into the hosted editor reach the combo too — `KeyDown` sees Enter, `KeyPress` each typed character (a handled one stays out of the text, and a typed letter is text, never a search of the list), `KeyUp` the release, and the keyboard model above (F4, Alt+Down, Up/Down) works while the caret is in the editor.
- **The popup is a light-dismiss surface** (`IPopupPeer`): a click outside, grab loss or Escape dismisses it without changing the selection. Committing (click or Enter) closes first, then sets `SelectedIndex` — one `SelectedIndexChanged` per commit.
- The editable `DropDown` style hosts a native `TextBox` over the field area (the arrow-button zone stays free), so caret, clipboard and IME are platform-native; its text mirrors into `Text`/`TextChanged`, selecting an item pushes the display text into the editor and `SelectedIndex = -1` empties it.
- Assigning `Text` selects the item with exactly that text in the `DropDownList` style; `SelectedItem` set to an object that is not in the list selects none. With [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` `Text` does so in either style, ignoring case if none matches exactly, and an unknown `SelectedItem` leaves the selection alone.
- Icons come from `ImageSelector` or `ImageList` + `ImageIndexSelector` and are painted by the shared `ListBox` row painter in both the closed field and the popup rows.
- **Autocomplete.** A suggestion filter narrows the drop-down to the matching items and the list re-fits itself *in place* rather than re-showing — on a backend with a pointer grab, re-showing would hand the grab round and dismiss the list mid-edit. No match closes the list instead of opening an empty box under the field, and an empty field is no filter at all rather than every row. A deletion never completes, or the text could not be shortened; it is told from an insertion by comparing against what was **typed** rather than what the field shows, since typing over a selected completion makes the field shorter and a field-length comparison would read every second keystroke as a backspace. While a filter is up, hover, hit-testing, paint and the commit all run in row space, so a click lands on the item the filter left under the pointer rather than the one that position holds unfiltered.
- `ComboBoxTests` pin the whole surface headlessly: popup geometry, hover/commit, dismissal, the keyboard model, value binding, and the hosted editor. `ComboBoxAutoCompleteTests` pin the completion rules above.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.4): the `Simple` style.

## Differences from System.Windows.Forms.ComboBox

- **`DropDownStyle` defaults to `DropDownList`** (closed, owner-painted), not WinForms' editable `DropDown`; `Simple` throws `NotSupportedException`. The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **`SelectedIndexChanged` fires on commit only** — a click or Enter in the popup commits, mere hover never does; `SelectionChangeCommitted` follows it for the user's picks alone.
- **Binding is selector-based**: `DisplaySelector`/`ValueSelector` replace `DisplayMember`/`ValueMember` (no reflection), and `DataSource` is a set-only snapshot, not a live currency-managed binding.
- **`AutoCompleteSource` defaults to `ListItems`**, not `None`: a mode alone completes against the items. The importer writes `None` out for a combo that sets a mode but no source, as WinForms then completes nothing (#546). The Windows shell sources have no cross-platform counterpart; the importer maps `HistoryList`, `RecentlyUsedList` and `AllUrl` to `None` and `AllSystemSources` to `FileSystem`. Suggestions narrow the combo's own drop-down instead of opening a second list.
- **`DropDownWidth` and `DropDownHeight` read `0` until set** (WinForms reports the field width and 106); `0` means "as wide as the field" and "`MaxDropDownItems` rows".
- **`ItemHeight` applies to owner-drawn rows only**, as in WinForms, where a normal combo's rows follow its font.
