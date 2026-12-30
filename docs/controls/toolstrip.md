# ToolStrip

> An owner-drawn toolbar: icon+text buttons with hover/pressed/toggled states, separators, and

![ToolStrip in the NativeForms demo](../screenshots/20-toolbars.png)
> drop-down/split buttons whose menus open through the shared `MenuDropDown` engine — trailing items
> that no longer fit collapse behind an overflow chevron.

`Hawkynt.NativeForms.ToolStrip` · strategy: **owner-drawn** (native theme) · peer: `ICanvasPeer` +
`IPopupPeer` per open drop-down

## Usage

```csharp
var strip = new ToolStrip { Bounds = new(0, 0, 300, 28) };

var run = new ToolStripButton("Run") { Image = runIcon, Command = viewModel.RunCommand };
var wrap = new ToolStripButton("Wrap") { CheckOnClick = true };

var open = new ToolStripSplitButton("Open");           // main zone clicks, arrow zone drops down
open.Click += (_, _) => OpenLast();
open.DropDownItems.Add(new ToolStripMenuItem("A.txt"));

strip.Items.AddRange(run, new ToolStripSeparator(), wrap, open);
form.Controls.Add(strip);
```

The items take the Windows Forms constructors: a caption and an icon (`new ToolStripButton("Open", openIcon)`), a
click handler, a `Name` as the last argument, a drop-down's items (`new ToolStripDropDownButton("Open", icon, a, b)`)
and, on a `ToolStripLabel`, the link flag; `ToolStripComboBox`, `ToolStripTextBox`, `ToolStripProgressBarItem` and
`ToolStripControlHost(control, name)` take the name. `new ToolStrip(items)` makes a bar holding them, and
`new ToolStripItemCollection(strip, items)` a list of items that stay on their own strip.

## API

### ToolStrip

`ToolStrip`, [`MenuStrip`](menustrip.md) and [`StatusStrip`](statusstrip.md) share `ToolStripBase`, which
holds the members below; the defaults in brackets are the ones `MenuStrip`/`StatusStrip` use where they differ.

| Member | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `true` | On by default, as in Windows Forms: the bar grows to one row of items (the taller of an icon and a text line, plus the button padding) on realization and on theme and font changes; a taller height stays. Off, it keeps the height it is given. `AutoSizeChanged` reports a change. Items have an `AutoSize` of their own (see the item model) |
| `Items` | `ToolStripItemCollection` | | The items. Mutating the collection (or any item in it) relays out and repaints the bar. `Items["name"]`, `ContainsKey`, `IndexOfKey`, `RemoveByKey` and `Find(key, searchAllChildren)` look items up by `Name`; adding an item that sits on another strip moves it. `Add(item)` returns the index; `Add(text)`, `Add(image)`, `Add(text, image)` and `Add(text, image, onClick)` append and return the strip's default item (`CreateDefaultItem`: a `ToolStripButton` here, a `ToolStripMenuItem` on a `MenuStrip` or a menu drop-down, a `ToolStripStatusLabel` on a `StatusStrip`, a `ToolStripSeparator` for `"-"`), as in Windows Forms; `AddRange` takes items or another strip's collection. |
| `LayoutStyle` | `ToolStripLayoutStyle` | `StackWithOverflow` (`HorizontalStackWithOverflow`, `Table`) | `StackWithOverflow` runs horizontally, or vertically when docked left or right; `HorizontalStackWithOverflow` and `VerticalStackWithOverflow` fix the direction; `Flow` wraps rows; `Table` stacks one column until its `LayoutSettings` give it more. `LayoutStyleChanged` follows a change. |
| `LayoutSettings` | `LayoutSettings` | `null` (`TableLayoutSettings`) | The settings of the style, as in Windows Forms: `FlowLayoutSettings` for `Flow` (`FlowDirection`, `WrapContents`, `Get`/`SetFlowBreak(item)`), `TableLayoutSettings` for `Table` (`ColumnCount`/`RowCount`, default 0/0 — one column —, `ColumnStyles`/`RowStyles` absolute, auto-size or percent, `SetCellPosition`/`SetColumn`/`SetRow`/`SetColumnSpan`/`SetRowSpan` of an item; `CellBorderStyle` and `GrowStyle` are kept, no grid lines are drawn), `null` for the stacks. The same object until the style changes; the protected virtual `CreateLayoutSettings(style)` makes it. Assigning another strip's or panel's settings copies them. Menu and status strips hand them out too but keep their own arrangement. |
| `CanOverflow` | `bool` | `true` (`false`) | Whether items that do not fit move behind the overflow chevron; off, they are left off the bar (an item that starts inside the bar stays, clipped). |
| `HasOverflow` | `bool` (get) | | Whether the bar currently shows the chevron. |
| `OverflowButtonBounds` | `Rectangle` (get) | | Where the chevron is; empty without one. |
| `OverflowButton` | `ToolStripOverflowButton` (get) | | The chevron as an item: its `Bounds` and `Placement` follow the overflow, `ShowDropDown()` opens it, its `DropDown` is a `ToolStripOverflow`. The strip's own, not one of its `Items` (`Owner` is `null`). |
| `GripStyle` | `ToolStripGripStyle` | `Hidden` | `Visible` paints a dotted grip at the leading edge and moves the items past it. A derived strip changes the default with `DefaultGripStyle`. |
| `GripMargin` | `Padding` | `2` | The space around the grip; a derived strip changes the default with `DefaultGripMargin`. |
| `GripRectangle` | `Rectangle` (get) | | Where the grip is; empty while hidden. |
| `ImageList` | `ImageList?` | `null` | The icons items without their own `ImageList` take their `ImageIndex`/`ImageKey` from, as in Windows Forms (the only image list WinForms has); an item's own list wins. Kept on `Items`, so the strip has no extra field. |
| `ImageScalingSize` | `Size` | `16×16` | The icon box of items with `ImageScaling = SizeToFit`. Icons scale by whole factors only, so they stay crisp. |
| `ChildSpacing` | `ContainerSpacing` | `None` | With `WindowsForms`, items without an assigned `Margin` have the one of Windows Forms (0, 1, 0, 2 for most), and rows and the grip are as large as there. Converted strips use it; a derived class overrides `DefaultChildSpacing`. |
| `Padding` | `Padding` | `0` | Keeps the items, the grip and the overflow button off the strip's edges, inside a `BorderStyle`; an auto-sized strip grows by it. |
| `RenderMode` | `ToolStripRenderMode` | `ManagerRenderMode` | `Professional` or `System` picks a stock renderer, `ManagerRenderMode` follows `ToolStripManager.Renderer`. Setting `Custom` throws; assigning a renderer sets it. |
| `Renderer` | `ToolStripRenderer` | | The renderer that paints the bar. Assigning `null` returns to `ManagerRenderMode`. `RendererChanged` follows. |
| `ShowItemToolTips` | `bool` | `true` (`false`) | Whether hovering an item shows its `ToolTipText`. A derived strip changes the default with `DefaultShowItemToolTips`. |
| `Stretch` | `bool` | `false` (`true`) | Whether the strip fills its row in a container (stored for the importer and layout hosts). |
| `TextDirection` | `ToolStripTextDirection` | `Horizontal` | The text direction items inherit: `Vertical90` and `Vertical270` turn captions a quarter. |
| `AllowItemReorder` | `bool` | `false` | Whether dragging an item with Alt held moves it along the bar, between `BeginDrag` and `EndDrag`. |
| `AllowUserToOrderItems` | `bool` | `false` | The same without Alt (toolkit extension, PRD §14); `ItemOrderChanged` reports the move. |
| `AllowMerge` | `bool` | `true` | Whether `ToolStripManager.Merge` may merge into or out of the strip. |
| `DefaultDropDownDirection` | `ToolStripDropDownDirection` | `Default` | Where the strip's drop-down items open unless an item sets `DropDownDirection`. `Default` resolves as in WinForms: below (above when docked at the bottom), right of a vertical strip (left when docked right), mirrored right to left. |
| `IsVertical` | `bool` (get) | | Whether the items run down a column. |
| `GripDisplayStyle` | `ToolStripGripDisplayStyle` (get) | | Which way the grip's dots run: `Vertical` on a horizontal strip. |
| `DisplayedItems` | `IReadOnlyList<ToolStripItem>` (get) | | The items the last layout put on the strip itself, without the overflowed and hidden ones. |
| `IsCurrentlyDragging` | `bool` (get) | | Whether an item is being dragged to reorder it. |
| `DefaultDock` | `DockStyle` (protected, virtual) | `None` | The dock a new strip takes; a derived strip that returns another one is docked from its construction. The import writes WinForms' `Top`/`Bottom` out. |
| `MaxItemSize` | `Size` (protected internal, virtual) | | The largest an item can be: the item area, less the grip on a `ToolStrip`. |
| `ResetMinimumSize()` | method | | Clears `MinimumSize`. |
| `SetItemLocation(item, location)` | method (protected internal) | | Moves one of the strip's own items through its `SetBounds`, at its size; another strip's item throws `NotSupportedException`. |
| `SetDisplayedItems()` | method (protected, virtual) | | Called after each `ToolStrip` layout pass, once `DisplayedItems` and the items' `Placement` are known. |
| `GetItemAt(x, y)`, `GetItemAt(point)` | `ToolStripItem?` | | The item under a point in strip coordinates (also on `MenuStrip` and `StatusStrip`). |
| `GetNextItem(start, direction)` | `ToolStripItem?` | | The item the keyboard moves to: next for `Right`/`Down`, previous for `Left`/`Up`, wrapping and skipping separators and unavailable items. |
| `ItemAdded`, `ItemRemoved` | `ToolStripItemEventArgs` | | Raised as the collection changes. |
| `ItemClicked` | `ToolStripItemClickedEventArgs` | | Raised before the item's own `Click`. |
| `BorderStyle` | `BorderStyle` | `None` | The bar's border: `FixedSingle` a line, `Fixed3D` a sunken two-pixel edge. The items keep inside it and an auto-sized bar grows by it. |
| `ItemDropDownOpening` | `ToolStripItemClickedEventArgs` | | Raised before a drop-down or split button opens its drop-down, ahead of the item's `DropDownOpening`; override `OnItemDropDownOpening` in a derived bar. |
| `LayoutCompleted` | event | | Raised after every layout pass. |
| `PaintGrip` | `PaintEventArgs` | | Raised after the grip is painted, with the grip rectangle as clip. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`). `BackgroundImage`/`BackgroundImageLayout` (the strip's own, from `Control`)
paint behind the items.

### ToolStripItem

The members every item kind shares; `Text` (with mnemonics), `Image`/`ImageList`/`ImageIndex`, `Command`,
`Tag`, `Click`, `PerformClick()`, `BackgroundImage`/`BackgroundImageLayout` and `RightToLeftAutoMirrorImage` are
described on the [`MenuStrip`](menustrip.md) page.

| Member | Type | Default | Description |
|---|---|---|---|
| `Name` | `string` | `""` | The key the collection lookups use. |
| `DataBindings` | `ControlBindingsCollection` | empty | The item's simple data bindings, as a control's (see [MVVM](../mvvm.md)); made on first use. |
| `BindingContext` | `BindingContext?` | the strip's | The currencies the bindings follow: set here, else the strip's (a drop-down's items: the drop-down's, which is the owning item's or, for a `ContextMenuStrip`, one its items share); an item on no strip makes its own. Raises `BindingContextChanged`. |
| `DisplayStyle` | `ToolStripItemDisplayStyle` | `ImageAndText` | `None`, `Text`, `Image` or `ImageAndText`. With `Image` the caption becomes the tooltip (`AutoToolTip`). `DisplayStyleChanged` follows. |
| `Alignment` | `ToolStripItemAlignment` | `Left` | `Right` lays the item out from the far end of the bar (status strips: right of every spring). |
| `ImageAlign`, `TextAlign` | `ContentAlignment` | `MiddleCenter` | Where the icon and caption sit in the item. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | How icon and caption are arranged; mirrored right to left. |
| `ImageScaling` | `ToolStripItemImageScaling` | `SizeToFit` | `SizeToFit` boxes the icon in the strip's `ImageScalingSize`, `None` draws it at its own size. |
| `ImageTransparentColor` | `Color` | `Empty` | A colour keyed out of a decoded `Image` (made once per image and colour). |
| `BackColor`, `ForeColor` | `Color` | `Empty` | Overrides of the item fill and caption colour; `…Changed` events follow. |
| `Font` | `Font?` | `null` | The caption font; `null` takes the theme font. |
| `Margin`, `Padding` | `Padding` | `0` | The space around and inside the item. |
| `TextDirection` | `ToolStripTextDirection` | `Inherit` | The caption direction; `Inherit` takes the strip's. |
| `RightToLeft` | `RightToLeft` | `Inherit` | Mirrors the icon and caption order. `RightToLeftChanged` follows. |
| `Overflow` | `ToolStripItemOverflow` | `AsNeeded` | `Always` keeps the item in the overflow menu, `Never` keeps it on the bar. |
| `Placement` | `ToolStripItemPlacement` (get) | | `Main`, `Overflow` or `None` after the last layout. |
| `Bounds` | `Rectangle` (get) | | The slot on the strip; empty when not on it. `LocationChanged` follows a move. |
| `Width`, `Height` | `int` | | The slot's size once laid out, else `Size`'s; setting them sets `Size` (the width counts while `AutoSize` is off). |
| `ContentRectangle` | `Rectangle` (get) | | Where image and caption go: inside a two-pixel edge, in the item's own coordinates (0, 0 is its corner), as in WinForms. |
| `IsOnDropDown`, `IsOnOverflow` | `bool` (get) | | Whether the item lists in a drop-down (a menu's, a context menu or the overflow), and whether it is in the overflow. |
| `AllowDrop` | `bool` | `false` | Whether drags over the item go to the item (`DragEnter`, `DragOver`, `DragLeave`, `DragDrop`) instead of its strip; the strip takes drags for it without its own `AllowDrop`. Not for items in an open drop-down. |
| `DoDragDrop(data, effects[, completed])` | method | | Starts a drag carried by the item's strip; the item hears `GiveFeedback` and `QueryContinueDrag`, and `completed` gets the final effect. |
| `DoDragDrop(data, effects, dragImage, cursorOffset, useDefaultDragImage)` | method | | The same drag with an image next to the pointer, as `Control.DoDragDrop` gives one: the item's `GiveFeedback` carries it and a handler may change it. |
| `SetBounds(bounds)` | method (protected internal, virtual) | | How a `ToolStrip`'s layout pass places the item; an override can adjust the slot. Called from code it moves the slot until the next pass. A changed slot raises `OnBoundsChanged`, `OnLayout` and `LocationChanged`. Menu and status bars place their items themselves. |
| `DefaultSize` | `Size` (protected, virtual) | empty | The `Size` until one is set; empty lets the strip measure the item. |
| `Anchor`, `Dock` | `AnchorStyles`, `DockStyle` | `Top, Left`, `None` | Kept for converted code; the strip's row, column and flow layouts place the item whatever they say. |
| `SetVisibleCore(visible)` | method (protected internal, virtual) | | What `Visible` and `Available` set. |
| `AutoToolTip` | `bool` | `true` for buttons, `false` otherwise | Whether an empty `ToolTipText` reads as the caption. A derived item changes the default with `DefaultAutoToolTip`, and `DisplayStyle`'s with `DefaultDisplayStyle`. |
| `DoubleClickEnabled` | `bool` | `false` | Whether two quick clicks raise `DoubleClick` (the first still clicks). |
| `Available` | `bool` | `true` | Whether the item takes part in the layout; `AvailableChanged` and `VisibleChanged` follow. |
| `Visible` | `bool` | | `Available` while the strip is visible; `false` while the strip is hidden. Setting it sets `Available`. |
| `Dispose()`, `IsDisposed`, `Disposed` | method, `bool` (get), event | | Takes the item off its strip (through the overridable `Dispose(bool)`), once; a drop-down item disposes the drop-down it made itself (`DropDown.IsAutoGenerated`), not one code assigned; a host disposes its control. |
| `Owner`, `OwnerItem` | `IToolStrip?`, `ToolStripItem?` (get; `Owner` settable) | | The strip or drop-down holding the item, and the item whose drop-down that is. `OwnerChanged` follows. Setting `Owner` moves the item to the end of that strip's `Items`; `null` takes it off. |
| `Selected`, `Pressed` | `bool` (get) | | Whether the pointer is over the item, and whether it is held down. `SelectedChanged` follows, and `Highlighted` when the highlight arrives. `Selected` also covers an open drop-down's highlighted row. |
| `CanSelect` | `bool` (get, virtual) | `true` | Whether the item can take the highlight: `false` for a separator and a label that is not a link. |
| `GetCurrentParent()` | `ToolStripBase?` | | The strip the item is on; `null` in a drop-down or detached. A derived item hears of a move in `OnParentChanged(old, new)`. |
| `Reset…()` | method | | `ResetBackColor`, `ResetForeColor`, `ResetFont`, `ResetImage`, `ResetDisplayStyle`, `ResetMargin`, `ResetPadding`, `ResetRightToLeft`, `ResetTextDirection` put a setting back to its default; a derived item sets those of margin and padding with `DefaultMargin`/`DefaultPadding`. |
| `DismissWhenClicked` | `bool` (protected, virtual) | `true` | Whether a click in a drop-down closes the menu; override to keep it open. |
| `MergeAction`, `MergeIndex` | `MergeAction`, `int` | `Append`, `-1` | How `ToolStripManager.Merge` treats the item. |
| `AccessibilityObject`, `AccessibleDefaultActionDescription` | `AccessibleObject` (get), `string?` | | The item's element for assistive technology, a child of its strip's (separators and hosted controls are not), named by `AccessibleName`, the caption or, for an icon-only item, `ToolTipText`; made on the first request by `CreateAccessibilityInstance` (override it to return your own `ToolStripItemAccessibleObject`). Its default action ("Press", "Open" with a drop-down, or the description set) clicks or opens the item. |
| `CommandParameter` | `object?` | `null` | Passed to the `Command`'s `CanExecute`/`Execute`. `CommandChanged`, `CommandParameterChanged`, `CommandCanExecuteChanged` follow. `OnRequestCommandExecute` runs the command after a click; an override can hold it back. |
| `AccessibleName`, `AccessibleDescription`, `AccessibleRole` | | | The accessibility overrides; `QueryAccessibilityHelp` lets a handler supply help. |
| `OnParentEnabledChanged`, `OnParentBackColorChanged`, `OnParentForeColorChanged`, `OnParentRightToLeftChanged`, `OnOwnerFontChanged` | protected virtual | | Called on each item when its strip's setting changes; the item raises its own `…Changed` event where it inherits that setting (and `EnabledChanged` always). `OnFontChanged` follows a change of the item's font. |
| `MouseDown`, `MouseUp`, `MouseMove` | `MouseEventArgs` | | Pointer events in item coordinates, raised only while a handler listens. |
| `MouseEnter`, `MouseLeave`, `MouseHover` | event | | Hover tracking; `MouseHover` after the system hover time. |
| `Paint` | `PaintEventArgs` | | Raised after the item is painted. The graphics draw in strip coordinates; `ClipRectangle` is the item's `Bounds`. |

### ToolStripRenderer and ToolStripManager

A `ToolStripRenderer` paints a strip part by part through the WinForms pairs: the public
`DrawToolStripBackground`, `DrawToolStripBorder`, `DrawGrip`, `DrawButtonBackground`,
`DrawDropDownButtonBackground`, `DrawSplitButton`, `DrawOverflowButtonBackground`, `DrawItemBackground`,
`DrawItemImage`, `DrawItemText`, `DrawSeparator` and `DrawArrow` call the protected virtual
`OnRender…` methods a subclass overrides. The arguments (`ToolStripRenderEventArgs`,
`ToolStripItemRenderEventArgs`, `ToolStripItemTextRenderEventArgs`, …) carry the graphics, the
`ITheme`, the item and its state; a strip reuses one set for every part, so painting allocates nothing.
Code that drives a renderer itself builds them with the public constructors —
`new ToolStripRenderEventArgs(g, strip)`, `new ToolStripItemRenderEventArgs(g, item)`, the text, image,
separator, arrow and grip ones — which fill the theme, slot and state from the strip or item.
The text arguments carry WinForms' `TextFormatFlags` as `TextFormat`: the strip fills it from the item's `TextAlign`,
the constructor takes either an alignment or the flags, and the stock renderers place a caption other than the item's
own by it (`EndEllipsis` and the other ellipsis flags trim it).
`ToolStripProfessionalRenderer` is the toolkit look and `ToolStripSystemRenderer` a bevelled one; both
take their colours from the theme.
`ToolStripRenderer.CreateDisabledImage(image)` hands out the greyed copy a disabled item shows: the image's own
`DisabledImage`, or the image itself when it has none.

The menu, label and status parts have their pairs too: `DrawMenuItemBackground` (the menu bar's items),
`DrawLabelBackground`, `DrawToolStripStatusLabelBackground` and `DrawStatusStripSizingGrip`, with `DrawImageMargin` and
`DrawItemCheck` for drop-down menus. Every `Draw…` raises a `Render…` event after the part is painted
(`RenderButtonBackground`, `RenderItemText`, …), so code can draw over a part without deriving. A renderer that takes
a realized tool strip over gets it in `Initialize(ToolStrip)`, and each item, and every item added later, in
`InitializeItem`; that is where a theme sets strip and item colours. Drop-down rows are painted by the menu engine and
do not go through the renderer yet.

```csharp
sealed class CapsRenderer : ToolStripProfessionalRenderer {
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
      => e.Graphics.DrawText(e.Text.ToUpperInvariant(), e.TextFont, e.TextColor, e.TextRectangle, ContentAlignment.MiddleLeft);
}

strip.Renderer = new CapsRenderer();
```

A `ProfessionalColorTable` names the professional look's colours as in WinForms (`ButtonSelectedGradientBegin`,
`ButtonPressedBorder`, `ToolStripGradientMiddle`, `SeparatorDark`, … 57 of them), each a theme colour by default and
overridable; `ProfessionalColors` reads the same values statically. A renderer created with a table of its own paints
buttons, the overflow button, the strip's background, bottom border and grip and the separators from it, gradients
from `…Begin` over `…Middle` to `…End`; `RoundedEdges` (default on) leaves the border's corners out and
`UseSystemColors` fills buttons with the solid `…Highlight` colours of the desktop's theme. Without a table the
renderer keeps the theme look, and `ColorTable` hands out the theme's table.
A menu strip fills from `MenuStripGradientBegin` on its leading edge to `MenuStripGradientEnd` on its trailing one,
without a border; a status strip does the same with the `StatusStripGradient…` pair and draws its top line in
`StatusStripBorder`.

```csharp
sealed class Ocean : ProfessionalColorTable {
  public override Color ButtonSelectedGradientBegin => Color.LightSkyBlue;
  public override Color ButtonSelectedGradientEnd => Color.DeepSkyBlue;
  public override Color ButtonSelectedBorder => Color.SteelBlue;
}

strip.Renderer = new ToolStripProfessionalRenderer(new Ocean()) { RoundedEdges = false };
```

`ToolStripManager` holds the application-wide `Renderer` (and `RenderMode`, `RendererChanged`) that
strips in `ManagerRenderMode` use, and merges strips the way an MDI parent merges a child's menu:

```csharp
ToolStripManager.Merge(childMenu, parentMenu);   // child items move into the parent
ToolStripManager.RevertMerge(parentMenu);        // every merge undone, items back home
```

`SaveSettings(form[, key])` stores where the form's named strips are (their panel, location, visibility and item
order) in a file under `Application.LocalUserAppDataPath`, keyed by the form's type name unless a key is given, and
`LoadSettings(form[, key])` puts them back; item order is restored for strips with `AllowItemReorder`.

`FindToolStrip(name)` finds a strip on an open form by its `Name`, and `Merge(source, targetName)` /
`RevertMerge(targetName)` merge into it by name. `IsValidShortcut(keys)` applies WinForms' rule (Delete, Insert and the
function keys alone, any other key with Control or Alt) and `IsShortcutDefined(keys)` tells whether a menu item of an
open form already uses the chord. A strip's `Orientation` is `Vertical` while it lays its items out in a column.

`Merge(source, target)` follows each source item's `MergeAction`: `Append` adds it at the end, `Insert`
puts it at `MergeIndex`, `Replace` swaps it for the matching target item, `Remove` takes the match
out, `MatchOnly` merges only its drop-down items into the match. Items match by text (ignoring case and
`&`), or else by `MergeIndex`. Both strips need `AllowMerge`, and any two `IToolStrip`s merge —
`ToolStripDropDown` included. `RevertMerge(target, source)` undoes one source and reapplies the merges
made after it.

### ToolStripButton

| Member | Type | Default | Description |
|---|---|---|---|
| `Checked` | `bool` | `false` | Whether the button is latched down (toggle state); painted as a themed fill with an accent frame. |
| `CheckedChanged` | event | | Raised after `Checked` changes. |
| `CheckOnClick` | `bool` | `false` | Whether clicking toggles `Checked` automatically. |
| `CheckState` | `CheckState` | `Unchecked` | The three-valued state; `Indeterminate` latches the button like `Checked` (a toolbar button has no mixed look) and reads back as set. |
| `CheckStateChanged` | event | | Raised after `CheckState` changes. |

Constructors: `ToolStripButton()`, `ToolStripButton(string text)`.

### ToolStripDropDownButton

A button whose whole surface opens a drop-down of its `DropDownItems` (inherited from
`ToolStripDropDownItem`); the trailing arrow zone just makes the affordance visible.
`ShowDropDownArrow` (default `true`) off drops the arrow and its 12 px zone, so the button looks like a
plain one and still opens the drop-down. Constructors: `ToolStripDropDownButton()`,
`ToolStripDropDownButton(string text)`.

### ToolStripSplitButton

A two-zone button: the main zone clicks like a plain `ToolStripButton`, while the separate arrow zone —
marked off by a separator line — opens the `DropDownItems` drop-down. Constructors:
`ToolStripSplitButton()`, `ToolStripSplitButton(string text)`.
`ButtonBounds`, `SplitterBounds` and `DropDownButtonBounds` give the zones in item coordinates;
`ButtonPressed`, `ButtonSelected` (also while the drop-down is open), `DropDownButtonPressed` (the
drop-down is open) and `DropDownButtonSelected` their state, as a ported renderer reads them.
`ResetDropDownButtonWidth()` puts the arrow zone back to 12 px.

| Member | Type | Default | Description |
|---|---|---|---|
| `ButtonClick` | event | | Raised when the main zone is clicked, before `Click` (and the `Command`). A press on the arrow zone raises neither; it only opens the drop-down. |
| `ButtonDoubleClick` | event | | Raised when the main zone is double-clicked. Only with a handler attached does the second quick click count as a double click rather than another `ButtonClick`. `OnButtonDoubleClick(e)` is public, as in Windows Forms, and raises it. |
| `DefaultItem` | `ToolStripItem?` | `null` | The item a main-zone click runs first — the "repeat the last choice" button. |
| `DefaultItemChanged` | event | | Raised after `DefaultItem` changes. |
| `DropDownButtonWidth` | `int` | `12` | The arrow zone's width (WinForms draws 11). |
| `PerformButtonClick()` | method | | Clicks the main zone: `DefaultItem`, `ButtonClick`, then `Click` and the command. |

### ToolStripLabel

A caption with an optional icon and no hover or pressed look — the "Find:" in front of a search box.
A press and release still raises `Click`. `ToolStripStatusLabel` ([statusstrip.md](statusstrip.md))
derives from it. Constructors: `ToolStripLabel()`, `ToolStripLabel(string text)`.

| Member | Type | Default | Description |
|---|---|---|---|
| `IsLink` | `bool` | `false` | Makes the label a hyperlink: link colours, underline, the hand cursor while the pointer rests on it. |
| `LinkBehavior` | `LinkBehavior` | `SystemDefault` | When the link is underlined: `AlwaysUnderline` (and `SystemDefault`), `HoverUnderline`, `NeverUnderline`. |
| `LinkColor` | `Color` | `Empty` | The colour of an unvisited link; `Empty` takes the theme accent. |
| `ActiveLinkColor` | `Color` | `Empty` | The colour while the link is pressed; `Empty` darkens the accent toward the text colour. |
| `VisitedLinkColor` | `Color` | `Empty` | The colour once `LinkVisited` is set; `Empty` greys the accent. |
| `LinkVisited` | `bool` | `false` | Whether the link was followed. The application sets it, usually in `Click`. |

A disabled link is drawn as disabled text, without underline or hand cursor.

### ToolStripSeparator

A vertical dividing line, 7 px wide. Takes no clicks and no hover.

### ToolStripControlHost

Hosts a real `Control` — a `ComboBox`, `DateTimePicker`, `TimePicker`, `CheckBox`, a colour button —
among the buttons, the toolbar counterpart of WinForms `ToolStripControlHost` (and of the ribbon's
`RibbonHostItem`). The bar parents the control into its own `Controls`, positions it in the item's
slot (inset by the button padding, filling the bar height) and hides its peer while the item is pushed
into the overflow. `HostWidth` (default 120) reserves the slot; constructor
`ToolStripControlHost(Control)`.

The hosts are placed by the bar's layout pass — when it is realized, resized, or an item, the font or
the theme changes — so they are in their slots before `Form.Load`, and painting never moves them. A
composite control that answers its slot by resizing itself (keeping the height its text box wants)
keeps the size it chose, and sits in the slot where `ControlAlign` says (default `MiddleCenter`). A control that
resizes itself later calls `OnHostedControlResize`, whose base lays the bar out again.

```csharp
var zoom = new ComboBox { /* … */ };
strip.Items.Add(new ToolStripControlHost(zoom) { HostWidth = 90 });
```

In a `ToolStripDropDown` or `ContextMenuStrip` the control is shown in the popup at its own size and margin, and
the popup follows when it resizes itself. Opening leaves the focus where it was; a click or Tab takes it into the
popup, and closing gives it back. Escape and a press outside close the popup, unless `AutoClose` is `false`: then it
stays until `Close()`, which is what a completion list under a text box wants. A hosted control is on no form there
(`FindForm()` is `null`, as in Windows Forms), so the form neither loses its `ActiveControl` nor validates it.

```csharp
var list = new ListBox { Size = new(200, 120) };
var popup = new ToolStripDropDown { AutoClose = false };
popup.Items.Add(new ToolStripControlHost(list));
popup.Show(textBox, 0, textBox.Height);
```

A drop-down of your own can override `ProcessDialogKey(Keys)`: it gets each key the hosted control with the focus did
not keep, before Tab moves on and Escape closes.

`Focus()` focuses the hosted control, and the host forwards its `TextChanged`, `KeyDown`, `KeyUp`,
`KeyPress`, `Enter`, `Leave`, `GotFocus`, `LostFocus`, `Validating` and `Validated` events (the sender
is the item, as in Windows Forms; so it is for the events of `ToolStripComboBox` and `ToolStripTextBox`) and its `CausesValidation`.
`Focused` reports the hosted control's focus. A derived host hooks its control's own events in
`OnSubscribeControlEvents` (called from the constructor) and unhooks them in `OnUnsubscribeControlEvents`
(called from `Dispose()`, which then disposes the control).

An item's `Invalidate()` repaints its slot, `Select()` highlights it as the keyboard would, and
`GetPreferredSize(Size)` returns the size the strip measures it at. A drop-down item's `HasDropDown`
tells whether its drop-down exists yet; override `CreateDefaultDropDown()` to open your own kind.

### ToolStripComboBox and ToolStripTextBox

Ready-made hosts for the two most common toolbar fields, with the WinForms surface forwarded to the
hosted control: [`ToolStripComboBox`](toolstripcombobox.md) (`Items`, `SelectedIndex`,
`DropDownStyle`, `SelectedIndexChanged`, …) and [`ToolStripTextBox`](toolstriptextbox.md) (`Text`,
`ReadOnly`, `MaxLength`, `TextBoxTextAlign`, …). In the overflow menu they are listed with the
control's text.

## Notes

- **Height.** A new strip starts at its Windows Forms `DefaultSize` (100×25); once realized, a strip shorter than its content (a 16 px icon or a text line, whichever is taller, plus padding) grows to it — on realization, theme and font changes — so a strip docked without a height is visible. A taller height is kept.

- **Click contract.** A press arms the item and paints the pressed fill; the click commits on mouse
  up **over the same item only** — releasing elsewhere cancels. Hover and pressed states use
  distinct theme fills; disabled items paint greyed text and never arm.
- **Command gating.** A `Command` whose `CanExecute` returns false disables the button (greyed,
  never arms); `CanExecuteChanged` re-evaluates and repaints — the same wiring as menu items and a
  bound `Button`.
- **Overflow.** The stack layouts follow the WinForms split-stack layout: items are placed from the
  leading end (right-aligned ones from the far end); when the row does not fit, items with
  `Overflow = AsNeeded` move behind the 16 px chevron from the end of the list backwards. Clicking the
  chevron opens every overflowed item as a popup menu through the shared engine, right-aligned under
  the chevron; committing an overflowed item clicks it and closes the popup. When everything fits, no
  chevron is painted.
- **Drop-downs.** Drop-down and split buttons open their menu below the bar, left-aligned with the
  item, through the same `MenuDropDown` engine as [`MenuStrip`](menustrip.md) — identical row
  anatomy, cascading and light dismissal.
- Buttons are laid out as padding + icon box + caption (+ 12 px arrow zone for drop-down/split
  buttons) plus the item's `Margin`/`Padding`; an icon comes from `Image` or `ImageList` + `ImageIndex`/`ImageKey`,
  the item's own list or else the strip's (`ImageListVariantTests`).
- Testable headlessly: `ToolStripTests` pin painting, hover/pressed fills, the commit contract,
  toggling, command gating, both split-button zones, and the chevron geometry and popup;
  `ToolStripSplitButtonTests` the split-button events and the arrow widths; `ToolStripLayoutTests`
  the layout styles, overflow, grip, renderers, reordering and merging; `ToolStripItemBehaviorTests`
  the item settings and events.
- The standalone control-sized siblings are documented in [`SplitButton`](splitbutton.md).

## Differences from System.Windows.Forms.ToolStrip

- **`Dock` defaults to `None`**, where WinForms docks the strip at the top. The WinForms importer writes
  WinForms' `Dock` out for a strip whose form does not set it (#546).
- **Paddings and item margins start at 0** (WinForms: a `Padding` of 0, 0, 1, 0 and items with 0, 1, 0, 2). The importer
  writes the padding out and sets `ChildSpacing = ContainerSpacing.WindowsForms`, so a converted strip looks the same.
- **`GripStyle` defaults to `Hidden` outside a `ToolStripPanel`** (WinForms: `Visible`): only a strip in a panel
  (a `ToolStripContainer`'s edges included) can be dragged by it, so only there does it show one unless set.
  The importer writes `Visible` out where the original does not set it, as the items start behind the grip.
- **An item's `Paint` handler draws in strip coordinates**, with the item's `Bounds` as
  `ClipRectangle`; WinForms translates the graphics to the item.
- **Icons scale by whole factors** to `ImageScalingSize`, so a 16 px icon in a 24 px box stays 16 px
  and sharp instead of being blurred to 24.
- **A table strip draws no cell borders**: `TableLayoutSettings.CellBorderStyle` is kept, but the strip paints its
  background and items only.
- **Hosted controls are not hosted in the overflow drop-down**: an overflowed `ToolStripControlHost`
  is listed as a menu row (its caption; a combo or text box item shows the control's text), and its
  control is hidden until the bar has room again.
- **A drop-down that hosted nothing when it opened** shows a host added to it from its next opening on.
- `AllowClickThrough` is not offered: every backend's canvas already takes the click that activates
  its window.
