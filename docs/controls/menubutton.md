# MenuButton

> The hamburger button of a modern application shell: a flat icon button that drops a full cascading menu of secondary commands. The default glyph is the three-bar menu glyph drawn as vectors, so it needs no icon font.

`Hawkynt.NativeForms.MenuButton` · strategy: **owner-drawn** · peer: `ICanvasPeer` (the menu is the shared `ContextMenuStrip` drop-down)

## Usage

```csharp
var menu = new ContextMenuStrip();
menu.Items.Add(new ToolStripMenuItem("&New"));
var recent = new ToolStripMenuItem("Recent");
recent.DropDownItems.Add(new ToolStripMenuItem("report.txt"));
menu.Items.Add(recent);
menu.Items.Add(new ToolStripMenuItem("E&xit"));

var hamburger = new MenuButton { Bounds = new(4, 4, 32, 32), Menu = menu };   // Alt+F opens it
form.Controls.Add(hamburger);

// On a tool strip:
toolStrip.Items.Add(new ToolStripControlHost(new MenuButton { Size = new(24, 24), Menu = menu }));
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `DropDirection` | `MenuButtonDropDirection` | `Below` | `Below` (left edges aligned) or `Beside` (to the right; to the left under RTL). |
| `Image` | `IImage?` | `null` | An icon drawn in place of the three-bar glyph. |
| `IsMenuOpen` | `bool` | — | Whether the menu is open. |
| `Menu` | `ContextMenuStrip?` | `null` | The menu the button opens. |
| `ShortcutKeys` | `Keys` | `Alt \| F` | The chord that opens the menu from anywhere on the form; `Keys.None` for none. |

### Methods

| Name | Description |
|---|---|
| `CloseMenu()` | Closes the menu, if open. |
| `ShowMenu()` | Opens the menu. A no-op before realization, without a menu, while disabled or while it is open. |

### Events

| Name | Description |
|---|---|
| `MenuOpening` | Raised just before the menu opens. `ContextMenuStrip.Opening` can still cancel it. |

## Notes

- The menu opens on the **press** and stays open on the release of the same click; a second press on the button closes it.
- Keyboard: Space, Enter and Down open the menu while the button has the focus; the `ShortcutKeys` chord opens it from anywhere on the form, through the same dispatch as menu-strip shortcuts. In the menu, arrows move and Escape closes it, and the focus returns to the button.
- The glyph's size and stroke scale with the DPI; it is drawn in the theme's text colour, the selection text colour while the menu is open, and the disabled colour when disabled.
- Hosts: a form or panel directly, a `ToolStrip` through `ToolStripControlHost`, or a `Ribbon` group through `RibbonHostItem`. In the Ribbon's Quick Access Toolbar, give a `RibbonButton` a `DropDownMenu`: without an image it shows the same three-bar glyph and drops the menu on the press.
- For a navigation pane rather than a command menu, see the overlay modes of [`NavigationView`](navigationview.md).

## Differences from WinForms

No equivalent. Closest is a `ToolStripDropDownButton` with an image and no text.
