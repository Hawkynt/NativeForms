# CheckedListBox

> A [`ListBox`](listbox.md) whose rows carry a themed check square in front of the text — checking is

![CheckedListBox in the NativeForms demo](../screenshots/03-lists.png)
> independent of selection, every flip is announced through the vetoable `ItemCheck` event, and the
> check states stay index-aligned as items mutate.

`Hawkynt.NativeForms.CheckedListBox` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var list = new CheckedListBox { Bounds = new(0, 0, 120, 110) }; // 5 rows at the default 22 px row height
list.Items.AddRange(["Alpha", "Beta", "Gamma"]);
list.CheckOnClick = true; // every click toggles; the default needs a click on the already-selected row

list.ItemCheck += (_, e) =>
{
    if (e.Index == 0)
        e.NewValue = e.CurrentValue; // veto: row 0 keeps its state
};

list.SetItemChecked(1, true);
Console.WriteLine(string.Join(", ", list.CheckedItems)); // Beta
```

## API

Inherits everything from [`ListBox`](listbox.md) — items, selectors, selection modes, scrolling.

### Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `CheckedIndices` | `CheckedListBox.CheckedIndexCollection` (get) | empty | The checked (and indeterminate) indices, sorted ascending — a live, read-only view over the check states with `Contains`, `IndexOf`, `CopyTo(Array, int)` and `IsReadOnly`. |
| `CheckedItems` | `CheckedListBox.CheckedItemCollection` (get) | empty | The checked (and indeterminate) items in index order — the same view for items; assigning through the indexer throws `NotSupportedException`. |
| `CheckOnClick` | `bool` | `false` | Whether a single click toggles the check. Otherwise the first click on a row only selects it and a further click toggles. |
| `DrawMode` | `DrawMode` | `Normal` | Always `Normal`: the rows carry the check boxes, so the control paints them itself; assignments are ignored and `DrawItem`/`MeasureItem` never fire, as in WinForms. |
| `ThreeDCheckBoxes` | `bool` | `false` | Adds the classic sunken edge (two lines of shadow and light, shaded from the theme's border) around each check box; off is the theme's flat box. |

### Events

| Event | Description |
|---|---|
| `ItemCheck` | Raised before an item's check state changes. `ItemCheckEventArgs` carries `Index`, `CurrentValue` and a writable `NewValue`, both `CheckState`s; a handler vetoes the change by resetting `NewValue` to `CurrentValue` (or redirects it to any state). |

### Methods

| Method | Description |
|---|---|
| `GetItemChecked(int index)` | Whether the item at the given index is checked: `Checked` or `Indeterminate`, as in WinForms. |
| `GetItemCheckState(int index)` | The item's `CheckState`. |
| `SetItemChecked(int index, bool value)` | Checks or unchecks the item, raising `ItemCheck` first. Setting the state an item already has does nothing. |
| `SetItemCheckState(int index, CheckState value)` | Sets the item's state, `Indeterminate` included (drawn as the theme's mixed box), raising `ItemCheck` first. |

`Items` takes WinForms' `Add(object item, CheckState check)` and `Add(object item, bool isChecked)` too
(`CheckedListBoxItemsExtensions`): the item starts in that state, also where `Sorted` places it, and the
index is returned. On another list's items they throw `InvalidOperationException`.

## Notes

- **Default size.** A new checked list box is 120×96, the Windows Forms `DefaultSize` (a list box's).
**Check versus selection.** Left-click runs the normal selection gesture first (focus + select, like
the classic control), then toggles the check when the row was already selected before the press — or
on every click with `CheckOnClick`. Space toggles the check of every selected row; in the multi
selection modes this replaces the inherited Space gesture (which would toggle selection membership).
A toggle unchecks a checked or indeterminate item and checks an unchecked one, as in WinForms.
All toggling funnels through `SetItemChecked`, so the `ItemCheck` veto covers mouse, keyboard and
code alike, and the state is still unflipped while the event runs. Typed letters search as in the
[`ListBox`](listbox.md) and check nothing.

**Item mutation.** The check states are a parallel list kept aligned by the `Items` change pipeline:
inserts start unchecked, removals drop the state so surviving items keep theirs at their new index,
a move (which is how `Sorted` reorders) carries the state along, replacing an item resets its state,
and a reset clears everything.

**Painting.** Each row draws the shared themed check glyph (`GlyphRenderer`, the same 14 px square
and checkmark strokes `CheckBox` uses), vertically centered, then delegates the rest of the row —
icon and text, shifted right past the glyph — to the `ListBox` row painter. Virtualization is
inherited: only the visible row window is painted, whatever the item count.

## Differences from System.Windows.Forms.CheckedListBox

- **Multi-selection is allowed**: the control inherits every `SelectionMode` (WinForms forces `One`), and **Space toggles the check of *all* selected rows**, not just the caret item.
- **`ThreeDCheckBoxes` always shows**: WinForms ignores it under visual styles; here it adds the sunken edge in every theme. `UseCompatibleTextRendering` has no counterpart (one text renderer) and the importer drops it.
- `CheckOnClick`, `GetItemChecked`/`SetItemChecked` and `CheckedItems`/`CheckedIndices` (WinForms' `CheckedItemCollection`/`CheckedIndexCollection`) match WinForms.
