# ContextMenuStrip

> A context menu: the same item model and owner-drawn drop-down engine as a

![ContextMenuStrip in the NativeForms demo](../screenshots/19-menus.png)
> [`MenuStrip`](menustrip.md) drop-down, opened at an arbitrary screen point instead of below a bar.

`Hawkynt.NativeForms.ContextMenuStrip` · strategy: **owner-drawn** (native theme) · component, no
peer of its own — one `IPopupPeer` per open cascade level

## Usage

```csharp
var menu = new ContextMenuStrip();
var copy = new ToolStripMenuItem("Copy");
copy.Click += (_, _) => CopySelection();
menu.Items.Add(copy);
menu.Items.Add(new ToolStripMenuItem("Paste"));

var panel = new Panel { Bounds = new(10, 10, 200, 150), ContextMenuStrip = menu };
form.Controls.Add(panel);

// Or open it programmatically, at a point in the control's client space:
menu.Show(panel, new(5, 6));
```

## API

`ContextMenuStrip` derives from `ToolStripDropDownMenu`, which derives from `ToolStripDropDown` — the
same drop-down every `ToolStripDropDownItem` opens (its `DropDown`), so everything below applies to a
menu item's drop-down as well.

| Member | Type | Description |
|---|---|---|
| `AutoClose` | `bool` (default `true`) | Whether the menu closes by itself — on a click outside it, an item click, Escape. Off, only `Close()` closes it, and it takes no pointer grab, so the window underneath keeps working while it is up. |
| `Close()`, `Close(ToolStripDropDownCloseReason)` | methods | Close the menu and any submenu below it, unless a `Closing` handler keeps it open. |
| `Closed` | event (`ToolStripDropDownClosedEventArgs`) | Raised after the menu closed, with its `CloseReason`: `ItemClicked`, `AppClicked` (light dismissal), `Keyboard` (Escape), `CloseCalled`, `AppFocusChange` (the surface that opened it went away or opened another menu). |
| `Closing` | event (`ToolStripDropDownClosingEventArgs`) | Raised before the menu closes, with the reason; `Cancel` keeps it open — a cancelled light dismissal shows it again where it was. Cancel a close whose reason is `ItemClicked` to let several check items be toggled in one go. |
| `DefaultDropDownDirection` | `ToolStripDropDownDirection` (default `Right`) | The side its items' submenus open on: `Left`/`AboveLeft`/`BelowLeft` the left, the others the right; the `Above…` ones align a submenu's bottom with its row. |
| `DropShadowEnabled` | `bool` (default `true`) | Whether the platform draws a shadow under the menu: `CS_DROPSHADOW` on Win32, `hasShadow` on Cocoa; a GTK popup looks as the compositor and theme decide. |
| `IsOpen` | `bool` (get) | Whether the menu is currently open. |
| `ItemClicked` | event (`ToolStripItemClickedEventArgs`) | Raised when an item is clicked, before the menu closes and before the item's `Click`. |
| `Items` | `ToolStripItemCollection` | The menu items, sharing the [`MenuStrip`](menustrip.md) item model — icons, check/radio marks, shortcut text, nested submenus, `ICommand` wiring. `Items.Add("Exit", image, onClick)` (and `Add(text)`, `Add(text, image)`) appends and returns a `ToolStripMenuItem`, `"-"` a separator, as in Windows Forms. |
| `Opened` | event | Raised after the menu is shown. |
| `Opening` | event | Raised before the menu is measured and shown, with a settable `CancelEventArgs.Cancel` — veto to keep it closed, or populate `Items` for the context on the fly; a menu still empty afterwards does not open. |
| `OwnerItem` | `ToolStripItem?` | The item whose drop-down this is, `null` for a free-standing menu. Setting it only changes what the menu opens next to. |
| `ShowCheckMargin` | `bool` (default `false`) | A column of its own for the check and radio marks, so a checked item can show its icon too. |
| `ShowImageMargin` | `bool` (default `true`) | The column for item icons (and the marks, without a check margin). With neither margin the captions start 6 px from the edge and no icons or marks are drawn. |
| `LayoutStyle` (on `ToolStripDropDownMenu`) | `ToolStripLayoutStyle` (default `Flow`) | Kept for converted code; the menu engine stacks the rows in one column whatever the style. |
| `Show(Control control, Point clientLocation)` | method | Opens the menu at a position given in `control`'s client space. The control must be realized — only a live widget knows its screen position; before that the call is a no-op. |
| `Show(Control, Point, ToolStripDropDownDirection)` | method | As above, extending in the given direction from the point (`AboveLeft` puts the menu's bottom-right corner on it). |
| `Show(Control, int x, int y)` | method | `Show(control, new Point(x, y))`. |
| `Show(Point screenLocation)`, `Show(Point, ToolStripDropDownDirection)`, `Show(int x, int y)` | method | Opens the menu at a point on the screen, on the form of its owner item's strip, else on the active form; with no form up it does not open. |
| `Show()` | method | Opens the menu again where it was last shown (at the pointer when it never was). |
| `Visible` | `bool` | Whether the menu is open; `false` closes it, `true` opens it as `Show()` does. |
| `ShowSearchBox` | `bool` (default `false`) | Whether the menu opens with a search field as its first row, narrowing the items below it as you type. |
| `SourceControl` | `Control?` (get) | The control the menu last opened for: the one right-clicked (or asked from the keyboard), or the one passed to `Show(control, …)`; `null` until then. A show at a screen point keeps the last one, so a menu shared by several controls knows which one it serves. |

`ContextMenuStrip` is a component, not a control: it does not derive from `Control`, owns no peer
until it opens, and can serve any number of controls at once.

## Notes

- **Wiring.** Assign the menu to the inherited `Control.ContextMenuStrip` property; a right-click
  on an owner-drawn control then opens it at the cursor (the owner-drawn mouse pipeline calls
  `Show` with the click location). A left click never opens it.
- **Native-widget controls pending.** Right-click opening works on owner-drawn controls only for
  now; native-widget controls (Button, TextBox, …) need right-click events on their peers first —
  tracked in [docs/PRD.md](../PRD.md) §7.6.
- Opening, painting, hover, cascading submenus, commit-and-close and light dismissal are all the
  shared `MenuDropDown` engine — see the [`MenuStrip`](menustrip.md) page for the row anatomy and
  keyboard model. An item click commits it, closes the cascade and raises `Closed` once.
- **Type-to-filter.** With `ShowSearchBox`, the menu opens with a search field above its items —
  the same magnifier, clear glyph and field chrome a [`SearchBox`](searchbox.md) draws, from one
  renderer, so the two cannot drift into looking like different controls. Typing narrows the rows to
  the items whose caption contains what was typed, matched case-insensitively and anywhere in the
  caption; separators drop out while a filter is active, since a divider between groups that are no
  longer both there separates nothing. Backspace widens it again, Escape clears the filter before it
  closes the menu, and the arrows and Enter walk only the rows that survived. The popup re-fits itself
  in place as it narrows rather than being re-shown, which would hand the light-dismiss grab round
  mid-typing.

  It costs the menu its mnemonics — type-to-filter and mnemonic access are the same keystrokes, so
  one menu cannot offer both. That is why it is off by default: turn it on for the menus that got long
  enough to be worth searching (a column list, a set of distinct values, a recent-files list) and leave
  it off for the short verb menus where a mnemonic is faster than a substring.
- Testable headlessly: `ContextMenuTests` pin the right-click gesture, the screen-space anchor,
  item painting, commit/close and light dismissal through the test backend's popup peer;
  `ToolStripDropDownTests` the opening and closing events, close reasons, `AutoClose`, the margins,
  the submenu direction and the shadow request;
  `FilterableMenuTests` pin the search field, the narrowing, the in-place re-fit and the Escape order.

## Differences from System.Windows.Forms.ContextMenuStrip

- It is a component, not a control, so the control members WinForms' `ToolStripDropDown` inherits from
  `ToolStrip` (`ImageScalingSize`, `RenderMode`, `Size`, …) do not carry over; the drop-down members do.
- `AutoClose` off also ignores Escape: only `Close()` closes the menu.
- `Show(Control, …)` needs the control realized; a screen-point `Show` needs a form up, whose window the menu belongs to.
