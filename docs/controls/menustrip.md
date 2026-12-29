# MenuStrip

> The application menu bar: an owner-drawn row of top-level items whose drop-downs — icons, check

![MenuStrip in the NativeForms demo](../screenshots/08-file-menu.png)
> and radio marks, shortcut text, cascading submenus, light dismiss — open through the shared
> `MenuDropDown` popup engine.

`Hawkynt.NativeForms.MenuStrip` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer` +
`IPopupPeer` per open cascade level

## Usage

```csharp
var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };

var file = new ToolStripMenuItem("&File");
var open = new ToolStripMenuItem("Open") { ShortcutKeys = Keys.Control | Keys.O };
open.Click += (_, _) => OpenDocument();
file.DropDownItems.Add(open);
file.DropDownItems.Add(new ToolStripSeparator());
file.DropDownItems.Add(new ToolStripMenuItem("Exit"));

var size = new ToolStripMenuItem("&View");
size.DropDownItems.AddRange(
    new ToolStripMenuItem("Small") { CheckOnClick = true, CheckedGroup = "size", Checked = true },
    new ToolStripMenuItem("Large") { CheckOnClick = true, CheckedGroup = "size" });

strip.Items.AddRange(file, size);
form.Controls.Add(strip);
```

## API

### MenuStrip

| Member | Type | Description |
|---|---|---|
| `AutoSize` | `bool` | `true` | On, the bar grows to one line of items on realization and on theme and font changes, as in Windows Forms (a taller height stays); off, it keeps the height it is given. `AutoSizeChanged` reports a change |
| `CloseDropDown()` | method | Closes the open drop-down cascade, if any. |
| `ImageList` | `ImageList?` | The icons top-level items without their own `ImageList` take their `ImageIndex`/`ImageKey` from, as in Windows Forms. |
| `Items` | `ToolStripItemCollection` | The top-level items. Mutating the collection (or any item in it) repaints the bar. |
| `OpenDropDown(int index)` | method | Opens the drop-down of the item at `index` below the bar. A no-op for out-of-range indexes, disabled items, items without children, or before realization. |
| `MdiWindowListItem` | `ToolStripMenuItem?` | The menu whose drop-down lists an MDI container's child forms — a separator, then one numbered entry per shown child, the active one checked; choosing one activates it (restoring it when minimized). Only the container's own menu bar lists them. While the active child is maximized the bar also carries its window icon and caption buttons; see [form.md](form.md#mdi-container-and-child-forms). Each generated entry reports `IsMdiWindowListEntry`; the menu's own items do not. |
| `MenuActivate` | event | Raised when the bar enters menu mode: the first of its drop-downs opens. |
| `MenuDeactivate` | event | Raised when it leaves menu mode: the open drop-down closed and none replaced it. Sliding from one menu to the next raises neither. |
| `OpenIndex` | `int` (get) | Index of the top-level item whose drop-down is open, `-1` for none. |
| `ChildSpacing` | `ContainerSpacing` | With `WindowsForms` (default `None`), items without an assigned `Margin` have the one of Windows Forms, and an auto-sized bar is as high as there. Converted bars use it; a derived class overrides `DefaultChildSpacing`. |
| `Padding` | `Padding` | Keeps the top-level items off the bar's edges, 0 by default; an auto-sized bar grows by it, and a menu opens below its item. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`). The bar is focusable. It derives from `ToolStripBase`,
whose strip settings and events (`ItemClicked`, `ItemAdded`/`ItemRemoved`, `Renderer`, `AllowMerge`, …)
are documented on the [`ToolStrip`](toolstrip.md) page; a menu bar keeps its own single-row layout and
paints with the theme, so `LayoutStyle`, `GripStyle`, `CanOverflow` and `Renderer` are stored there
(for the importer and merging) without changing how it looks.

### ToolStripItem (the shared item model)

`ToolStripItem` is the abstract base of everything a strip hosts — menu items, toolbar buttons,
separators, status labels. An item is **not** a `Control`: it owns no peer and no bounds; the
hosting strip (or the drop-down engine) lays it out and paints it, and state changes bubble through
the owning collection into a repaint. The display, alignment, merge, mouse and paint members are
listed on the [`ToolStrip`](toolstrip.md#toolstripitem) page.

| Member | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `true` | Whether the strip measures the item (padding, icon, caption, drop-down arrow), the Windows Forms default. Off, the item takes the width of its `Size` (the height is always the strip's row); separators and hosted controls keep their own widths. |
| `BackgroundImage` | `IImage?` | `null` | Painted behind the item's icon and caption over its slot (a toolbar button, a menu bar entry, a drop-down row, a status panel); the hover and press highlight paints over it, as in WinForms. |
| `BackgroundImageLayout` | `ImageLayout` | `Tile` | How `BackgroundImage` is laid out over the slot (see [`Control`](control.md#background-image)). |
| `Click` | event | | Raised when the item is activated (click, Enter, shortcut). |
| `Command` | `ICommand?` | `null` | MVVM command: `PerformClick` executes it, `CanExecuteChanged` re-evaluates `Enabled` and repaints the hosting strip. |
| `Enabled` | `bool` | `true` | Whether the item reacts to the user. With a `Command` attached, its `CanExecute` gates the effective value on top of the assigned one. |
| `EnabledChanged` / `TextChanged` / `VisibleChanged` | event | | Raised after the property changed to a different value. `EnabledChanged` follows the assigned flag; a `Command` guard re-evaluating does not raise it. Their handlers live in one list allocated on the first subscription. |
| `Highlighted` | event | | Raised when the pointer, the keyboard or `Select()` highlights the item, on its strip or in its open drop-down, disabled items too — the place to show a hint in the status bar. `PerformHighlight()` raises it without moving the highlight. |
| `Image` | `IImage?` | `null` | Direct icon; wins over `ImageList` + `ImageIndex`. |
| `ImageIndex` | `int` | `-1` | Index of the icon within `ImageList`; negative for none. |
| `ImageList` | `ImageList?` | `null` | Icon store that `ImageIndex` indexes into: the item's own, else its strip's (`ToolStrip`, `MenuStrip`, `StatusStrip`). |
| `Size` | `Size` | `Empty` | The designed size: the width the strip lays the item out at while `AutoSize` is off (a zero width falls back to the measured one). Read back as stored. |
| `PerformClick()` | method | | Activates as a user click would: raises `Click`, then executes `Command` when it can. A no-op while not `Enabled`. |
| `RightToLeftAutoMirrorImage` | `bool` | `false` | Whether the icon is drawn flipped left to right while the hosting `ToolStrip` or `StatusStrip` is right to left — for icons that point somewhere (back, forward, indent). |
| `Tag` | `object?` | `null` | Arbitrary caller data. |
| `Text` | `string` | `""` | The caption. `&` marks the following character as the mnemonic; `&&` escapes a literal ampersand. |
| `UseMnemonic` | `bool` | `true` (`false` on `ToolStripStatusLabel`) | Whether `&` in `Text` marks a mnemonic. Off, the caption is shown exactly as typed — for data such as a path `F:\F&T`. |
| `Visible` | `bool` | `true` | Whether the item is shown: `Available` while the strip is visible. Setting it sets `Available`, the flag the layout reads. |

### ToolStripMenuItem

Adds the menu-specific surface on top of `ToolStripDropDownItem` (below):

| Member | Type | Default | Description |
|---|---|---|---|
| `BarBreak` | `bool` | `false` | As `Break`, with a vertical line before the new column. |
| `Break` | `bool` | `false` | Whether the item starts a new column of its drop-down. No effect on the menu bar, which has one row, or on the first item shown. |
| `Checked` | `bool` | `false` | Whether the check (or radio) mark shows: `CheckState` is not `Unchecked`. Checking a `CheckedGroup` member unchecks its sibling group members. |
| `CheckedChanged` | event | | Raised after `Checked` changes — including a group sibling being turned off. |
| `CheckState` | `CheckState` | `Unchecked` | The three-valued state. `Indeterminate` paints the mixed mark (a short bar) in the check column and reads as `Checked`. |
| `CheckStateChanged` | event | | Raised after `CheckState` changes, also between `Checked` and `Indeterminate`. |
| `CheckedGroup` | `string?` | `null` | The radio group among siblings, or `null` for an ordinary check item. Group members are mutually exclusive and paint a bullet instead of a check mark. |
| `CheckOnClick` | `bool` | `false` | Whether clicking toggles `Checked` automatically. In a `CheckedGroup`, clicking always checks (radio semantics — the checked member stays checked). |
| `DrawItem` | event (`DrawItemEventArgs`) | | Paints the item while `OwnerDraw` is on: the whole `Bounds`, to which the surface is clipped. `State` says whether it is `Selected`, `Checked`, `Disabled`/`Grayed`. The menu adds only the submenu arrow. |
| `MeasureItem` | event (`MeasureItemEventArgs`) | | Sizes the item while `OwnerDraw` is on, as the drop-down opens. `ItemWidth` is the width between the mark column and the arrow column, which the menu adds as Windows does; both sizes start at a themed row's. The menu bar grows to its tallest item. |
| `OwnerDraw` | `bool` | `false` | Whether `DrawItem` paints the item instead of the menu. |
| `PerformDrawItem(DrawItemEventArgs)`, `PerformMeasureItem(MeasureItemEventArgs)` | method | | Raise the item's `DrawItem`/`MeasureItem` with another item's arguments, so that one item can size and paint another. |
| `ShortcutKeyDisplayString` | `string?` | `null` | Overrides the shortcut text shown right-aligned in the drop-down; `null` renders the formatted chord (`"Ctrl+Shift+S"`, digits without the `D` prefix). |
| `ShortcutKeys` | `Keys` | `None` | The chord that activates the item, e.g. `Keys.Control \| Keys.S`. Dispatched by the owning `MenuStrip`. |
| `ShowShortcutKeys` | `bool` | `true` | Whether the row shows the shortcut text. Off hides the text only; the chord still fires. |

Constructors: `ToolStripMenuItem()`, `ToolStripMenuItem(string text)`, and the Windows Forms ones
`ToolStripMenuItem(string? text, IImage? image, EventHandler? onClick)` (with a `Keys shortcutKeys` overload)
and `ToolStripMenuItem(string? text, IImage? image, params ToolStripItem[] dropDownItems)`.

### ToolStripDropDownItem

The shared base of `ToolStripMenuItem`, `ToolStripDropDownButton` and `ToolStripSplitButton`,
mirroring the Windows Forms hierarchy:

| Member | Type | Description |
|---|---|---|
| `DropDown` | `ToolStripDropDown` | The drop-down the item opens — a `ToolStripDropDownMenu` created on first use, or any drop-down assigned, such as a shared `ContextMenuStrip`. Its events, margins and `AutoClose` are documented on [contextmenustrip.md](contextmenustrip.md). |
| `DropDownClosed` | event | Raised after the drop-down closed. |
| `DropDownItemClicked` | event (`ToolStripItemClickedEventArgs`) | Raised when one of its items is clicked, before that item's `Click`. |
| `DropDownItems` | `ToolStripItemCollection` | Child items shown when the drop-down opens: `DropDown.Items`. Changes bubble through the item so the strip repaints however deep they happen. |
| `DropDownDirection` | `ToolStripDropDownDirection` | Which way the drop-down extends. `Default` reads as below the item on a bar, beside it in a menu or a vertical strip. |
| `DropDownLocation` | `Point` (get) | The screen point the drop-down opens at from its strip; empty off a strip. |
| `DropDownOpened` | event | Raised after the drop-down opened. |
| `ShowDropDown()`, `HideDropDown()` | method | Open the drop-down as a click would (on a `ToolStrip` or `MenuStrip`), and close it. `OnDropDownShow`/`OnDropDownHide` run first, then `DropDownOpened`/`DropDownClosed`. |
| `DropDownOpening` | event | Raised before the drop-down's own `Opening`, before it is measured: items added here show in the same opening. An item with a handler offers its drop-down (submenu arrow, no command on the bar) even before it has children. |
| `HasDropDownItems` | `bool` (get) | Whether a drop-down would show anything, without materializing an empty one. |

### ToolStripItemCollection

`IReadOnlyList<ToolStripItem>` with `Add`, `AddRange(params ToolStripItem[])` (single change
notification), `Insert`, `Remove`, `RemoveAt`, `Clear`, `IndexOf`, `Contains`, `CopyTo`, `Count`, an
indexer, and the `Name` lookups `this[string]`, `ContainsKey`, `IndexOfKey`, `RemoveByKey` and
`Find(key, searchAllChildren)`. Adding an item that belongs to another collection moves it. The
collection never touches a surface itself — the same item tree serves menu bars, drop-downs,
toolbars and status bars.

### ToolStripSeparator

A thin dividing line between item groups. Purely visual: no clicks, no keyboard hover; keyboard
navigation skips it.

## Keyboard

While the bar has focus: Left/Right move the hover between top-level items (wrapping, skipping
invisible ones), Enter or Down opens the hovered menu, and a bare mnemonic letter opens the matching
top-level menu. While a drop-down is open: Up/Down move the hover row (skipping separators),
Enter commits or descends, Right descends into a submenu or moves to the next column, Left moves to the previous
column or closes one level (the other way round in a right-to-left menu), Escape walks the
cascade closed one level at a time, a mnemonic letter activates the matching row — and Left/Right
that fall through the cascade switch the open top-level menu live. Sliding the mouse along the bar
while a menu is open switches menus live as well, the classic menu gesture.

The bar takes the focus while a menu runs and gives it back to the control that had it once the menu closes or a
command on the bar ran, unless the focus moved elsewhere meanwhile. A derived bar overrides `RestoreFocus()` to send it
somewhere else.

A top-level `ToolStripMenuItem` with no `DropDownItems` is a command on the bar, as Win32 menu bars
allow. It runs (`Click`, plus its `Command`) when a press on it is released over it, so dragging off
cancels. Its mnemonic (Alt+letter, or the bare letter while the bar has focus) and Enter on the
hovered item run it at once. Any open menu closes first; a disabled command does nothing.

An item hears the keys first, as in Windows Forms: `ProcessDialogKey(keyData)` gets each key that goes down while
the keyboard is on it (in its open menu or on the bar) and `ProcessMnemonic(char)` its mnemonic; returning `true`
keeps the key from the menu. `IsInputKey`/`IsInputChar` claim a key or character outright, so the menu neither
moves nor treats it as a mnemonic. The bases take nothing and the menu does what it always does.

## Shortcuts

`ProcessShortcut(Keys)` (internal) hands a chord depth-first to the `ProcessCmdKey(ref Message, Keys)` of every
available item in the tree and stops at the first that takes it; a `ToolStripMenuItem` takes its own enabled
`ShortcutKeys`, so disabled items are skipped, not swallowed, and an override can take any chord. It runs from the bar's own key pipeline, so chords fire
while the bar has focus and no drop-down is open (an open cascade routes keys to the menu
navigation instead). Form-wide dispatch and Alt bar activation need the toolkit's focus/key-preview
model — tracked in [docs/PRD.md](../PRD.md) §7.1/§7.6.

## Notes

- **Height.** A new strip starts at its Windows Forms `DefaultSize` (200×24); once realized, a strip shorter than its content (a text line plus 8 px, in the largest item `Font`, or its tallest owner-drawn item) grows to it — on realization, theme and font changes and when an item changes — so a strip docked without a height is visible. A taller height is kept.

- **Owner-drawn via popups, by design.** One `MenuDropDown` engine drives menu-bar drop-downs,
  context menus, tool-strip drop-down/split buttons and the overflow chevron, so a menu looks and
  behaves identically wherever it pops up. Each cascade level is one `IPopupPeer` painting rows with
  an icon/check column, mnemonic-underlined text, right-aligned shortcut text, a submenu arrow and
  separator lines; submenus anchor right of their parent row. The native menu bar mapping (Win32
  `HMENU`, `GtkMenuBar`, `NSMenu`) is a tracked follow-up ([docs/PRD.md](../PRD.md) §7.6).
- Mnemonics are parsed once per `Text` assignment into cached display/underline metadata — the
  paint path never re-parses or allocates. Shortcut text is likewise formatted once and cached.
- Committing a click closes the whole cascade and raises `Click` once; clicking a disabled row does
  nothing and keeps the menu open. Light dismissal of any level closes the cascade and resets
  `OpenIndex`.
- Testable headlessly: `MenuStripTests` drive the bar and its popups through the test backend's
  recording canvas and popup peers — geometry, marks, hover fills, keyboard and shortcut dispatch.

## Differences from System.Windows.Forms.MenuStrip

- **`Dock` defaults to `None`**, where WinForms docks the strip at the top. The WinForms importer writes
  WinForms' `Dock` out for a strip whose form does not set it (#546).
- **`Padding` starts at 0** (WinForms: 6, 2, 0, 2). The importer writes it out and sets
  `ChildSpacing = ContainerSpacing.WindowsForms`.
- **Items are not controls**: `ToolStripItem` owns no peer — the hosting strip lays out and paints it
  and raises its mouse and paint events. `ItemClicked` is raised by the bar, a drop-down and the item
  (`DropDownItemClicked`) alike.
- `CheckOnClick` toggles `Checked`, so a mixed item turns off on a click, as in WinForms.
- `MenuActivate`/`MenuDeactivate` follow the drop-downs; Alt alone does not put the bar in menu mode.
- **`CheckedGroup` is a NativeForms extension**: sibling items sharing a group string are mutually
  exclusive and paint radio bullets — WinForms has no built-in radio grouping for menu items.
- Alt bar activation and form-wide shortcut dispatch run through the form's dialog-key chain, which
  sees the keys of owner-drawn controls and native widgets alike (see [form.md](form.md)).
