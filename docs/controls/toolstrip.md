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

## API

### ToolStrip

| Member | Type | Description |
|---|---|---|
| `AutoSize` | `bool` | On by default, as in Windows Forms: the bar grows to one row of items (the taller of an icon and a text line, plus the button padding) on realization and on theme and font changes; a taller height stays. Off, it keeps the height it is given. `AutoSizeChanged` reports a change. Items have an `AutoSize` of their own (see the item model) |
| `HasOverflow` | `bool` (get) | Whether the bar currently needs the overflow chevron. |
| `ImageList` | `ImageList?` | The icons items without their own `ImageList` take their `ImageIndex`/`ImageKey` from, as in Windows Forms (the only image list WinForms has); an item's own list wins. Kept on `Items`, so the strip has no extra field. |
| `Items` | `ToolStripItemCollection` | The toolbar items. Mutating the collection (or any item in it) repaints the bar. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of
`OwnerDrawnControl` (`Invalidate`, `Focus`). Items share the `ToolStripItem` model documented on
the [`MenuStrip`](menustrip.md) page: `Text` (with mnemonics), `Image`/`ImageList`/`ImageIndex`,
`BackgroundImage`/`BackgroundImageLayout` (the strip's own, from `Control`, paints behind the items),
`Enabled`, `Visible`, `Command`, `Tag`, `Click`, `PerformClick()`, `TextChanged`/`EnabledChanged`/`VisibleChanged`.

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

| Member | Type | Default | Description |
|---|---|---|---|
| `ButtonClick` | event | | Raised when the main zone is clicked, before `Click` (and the `Command`). A press on the arrow zone raises neither; it only opens the drop-down. |
| `ButtonDoubleClick` | event | | Raised when the main zone is double-clicked. Only with a handler attached does the second quick click count as a double click rather than another `ButtonClick`. |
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
keeps the size it chose.

```csharp
var zoom = new ComboBox { /* … */ };
strip.Items.Add(new ToolStripControlHost(zoom) { HostWidth = 90 });
```

`Focus()` focuses the hosted control, and the host forwards its `TextChanged`, `KeyDown`, `KeyUp`,
`KeyPress`, `Enter`, `Leave`, `GotFocus`, `LostFocus`, `Validating` and `Validated` events (the sender
is the hosted control) and its `CausesValidation`.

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
- **Overflow.** Items overflow as a suffix: layout stops at the first visible item whose right edge
  would cross into the 16 px chevron zone. Clicking the chevron opens every overflowed item as a
  popup menu through the shared engine, right-aligned under the chevron; committing an overflowed
  item clicks it and closes the popup. When everything fits, no chevron is painted.
- **Drop-downs.** Drop-down and split buttons open their menu below the bar, left-aligned with the
  item, through the same `MenuDropDown` engine as [`MenuStrip`](menustrip.md) — identical row
  anatomy, cascading and light dismissal.
- Buttons are laid out as padding + 16 px icon + caption (+ 12 px arrow zone for drop-down/split
  buttons); an icon comes from `Image` or `ImageList` + `ImageIndex`/`ImageKey`, the item's own list or else the
  strip's (`ImageListVariantTests`).
- Testable headlessly: `ToolStripTests` pin painting, hover/pressed fills, the commit contract,
  toggling, command gating, both split-button zones, and the chevron geometry and popup;
  `ToolStripSplitButtonTests` the split-button events and the arrow widths.
- The standalone control-sized siblings are documented in [`SplitButton`](splitbutton.md).

## Differences from System.Windows.Forms.ToolStrip

- **No `ItemClicked`** on the bar — per-item `Click`/`Command`; the drop-downs raise theirs (see
  [menustrip.md](menustrip.md) for the shared item-model differences, including the `CheckedGroup`
  extension).
- **Hosted controls are not hosted in the overflow drop-down**: an overflowed `ToolStripControlHost`
  is listed as a menu row (its caption; a combo or text box item shows the control's text), and its
  control is hidden until the bar has room again.
- No `GripStyle`/rafting/`ToolStripContainer`; the bar is a plain docked control.
