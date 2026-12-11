# NavigationView

> An owner-drawn left navigation rail — the modern app-shell side bar: a vertical list of icon + caption items with a hamburger button that collapses the rail to icons only, an accent stripe on the selected item, and a change event so the host swaps the content beside it.

![NavigationView in the NativeForms demo](../screenshots/28-widgets.png)

`Hawkynt.NativeForms.NavigationView` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var nav = new NavigationView { Bounds = new(0, 0, 170, 400), ImageList = icons };
nav.AddItem("Home", iconHome);
nav.AddItem("Files", iconFolder);
nav.AddItem("Settings", iconGear);
nav.SelectedIndexChanged += (_, _) => ShowPage(nav.SelectedIndex);
form.Controls.Add(nav);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `Collapsed` | `bool` | `false` | Whether the rail is collapsed to an icons-only strip. Setting it **changes `Width`** — to 44 px when collapsing, back to the previous width when expanding — so the content region reflows. |
| `ImageList` | `ImageList?` | `null` | The icon source for the item images. |
| `IsPaneOpen` | `bool` | — | Whether the pane is open: `!Collapsed` in `Inline`, whether the overlay pane is shown in the overlay modes. Settable. |
| `Items` | `IReadOnlyList<string>` | empty | The item captions, top to bottom. |
| `OpenPaneLength` | `int` | `240` | The width of the open overlay pane. |
| `PaneDisplayMode` | `NavigationViewPaneDisplayMode` | `Inline` | `Inline` (the pane pushes the content aside), `CompactOverlay` (an icon rail; the open pane floats over the content) or `Minimal` (only the hamburger button; the pane slides in over the content). |
| `PreferredWidth` | `int` | — | The width the rail wants: 44 px while collapsed or in an overlay mode, otherwise its current width. |
| `SelectedIndex` | `int` | `-1` (`0` once items exist) | The selected item. Setting it repaints and raises `SelectedIndexChanged`. |

### Methods

| Name | Description |
|---|---|
| `AddItem(string text, int imageIndex = -1)` | Appends an item and returns its index. The first item added becomes selected. |

### Events

| Name | Description |
|---|---|
| `CollapsedChanged` | Raised when `Collapsed` changes. |
| `PaneClosed` / `PaneOpened` | Raised when an overlay pane closes or opens. |
| `PaneDisplayModeChanged` | Raised when `PaneDisplayMode` changes. |
| `SelectedIndexChanged` | Raised when `SelectedIndex` changes. |

## Notes

- The hamburger occupies the top row; clicking it toggles `Collapsed` (`Inline`) or `IsPaneOpen` (overlay modes).
- **Overlay modes.** Switching to `CompactOverlay` narrows the control to its 44-px icon rail; `Minimal` shrinks it to the 44 × 34 hamburger button. Returning to `Inline` restores the bounds it had there. The open pane is a light-dismiss popup over the rail and the content (down to the bottom of the parent in `Minimal`), so the content's bounds never change. A click outside, Escape, Enter or choosing an item closes it; Escape returns the focus to the rail.

  ```csharp
  nav.PaneDisplayMode = NavigationViewPaneDisplayMode.CompactOverlay;
  content.Bounds = new(nav.Width, 0, form.ClientSize.Width - nav.Width, form.ClientSize.Height);
  ```
- The overlay pane slides open and shut over 150 ms on the shared `FrameClock`, and opens at once when the desktop asks for reduced motion (`ClientAreaAnimation` off).
- For a hamburger that drops a command menu instead of a navigation pane, use [`MenuButton`](menubutton.md).
- The selected row carries a 3-px accent stripe plus a tinted background.
- Up/Down arrows move the selection while focused.

## Differences from WinForms

No equivalent. [`Accordion`](accordion.md) is the nearest shipped control but is an expander stack, not a navigation shell.
