# InfoBar & Toast

> An owner-drawn inline message strip — severity stripe and icon, bold title, message, optional action links and close button — plus `Toast`, which floats transient copies in the form's bottom-right corner. The in-window notification surface WinForms never had; its only equivalent is the OS tray [`NotifyIcon`](notifyicon.md).

![InfoBar in the NativeForms demo](../screenshots/28-widgets.png)

`Hawkynt.NativeForms.InfoBar` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var bar = new InfoBar
{
    Bounds = new(16, 164, 500, 40),
    Severity = InfoBarSeverity.Warning,
    Title = "Heads up",
    Message = "Unsaved changes will be lost.",
    ActionText = "Save",
};
bar.ActionClicked += (_, _) => Save();
bar.Closed += (_, _) => form.Controls.Remove(bar);
form.Controls.Add(bar);
```

Several actions, each with its own handler and tip:

```csharp
var bar = new InfoBar
{
    Severity = InfoBarSeverity.Info,
    Message = "The file changed on disk.",
    ToolTipText = "C:\\work\\notes.txt",
};
bar.Actions.Add(new InfoBarAction("Reload") { ToolTipText = "Discard your edits and read the file again" }).Click += (_, _) => Reload();
bar.Actions.Add("Ignore").Click += (_, _) => bar.Visible = false;
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `Actions` | `InfoBarActionCollection` | empty | The action links in order, right-aligned before the close button. Created on first use. `Add`, `Insert`, `Remove`, `RemoveAt`, `Clear`; a `null` action throws `ArgumentNullException`. |
| `ActionText` | `string` | empty | A legacy single action link; empty hides it. When set it is an implicit first link, ahead of `Actions`, and raises `ActionClicked`. |
| `Message` | `string` | empty | The message text following the title. |
| `Opacity` | `double` | `1.0` | Fade level in `[0, 1]`, used by the `Toast` animation. Every drawn colour blends toward the parent background as it drops, so it fades without needing backend alpha compositing. |
| `Severity` | `InfoBarSeverity` | `Info` | `Info` (accent), `Success` (green), `Warning` (amber) or `Error` (red). Sets the stripe, disc icon and tint. |
| `ShowCloseButton` | `bool` | `true` | Whether the trailing × is drawn. |
| `Title` | `string` | empty | The bold leading title. |
| `ToolTipText` | `string?` | `null` | The tip shown while the pointer rests on the message area. |

### Events

| Name | Description |
|---|---|
| `ActionClicked` | Raised when the `ActionText` link is clicked or activated from the keyboard. |
| `Closed` | Raised after the × hides the bar. The host decides whether to remove it. |

### `InfoBarAction`

| Member | Description |
|---|---|
| `InfoBarAction(string text)` | Creates an action with the given link text. |
| `Text` | The link text; changing it re-lays out the bar. |
| `ToolTipText` | The tip shown while the pointer rests on the link. |
| `Tag` | Arbitrary caller data. |
| `Click` | Raised when the link is clicked, or activated with Enter or Space; the sender is the action. |
| `PerformClick()` | Raises `Click`. |

## Toast

`Toast` is a static helper that shows transient `InfoBar`s stacked in the form's bottom-right corner.

| Name | Description |
|---|---|
| `Toast.Show(form, title, message, severity = Info, durationMs = 3000)` | Fades a toast in above any live ones; it collapses and fades out when the duration elapses or its × is clicked. |

## Notes

- Toasts stack upward, newest at the bottom. The stack is **capped to what the form's height fits**: showing more retires the oldest immediately, so the column never climbs out of the client area.
- A toast exits by collapsing toward the bottom edge while fading, never by sliding past the client area — moving a child outside the form would otherwise grow the layout.
- `Error` uses the same red as the shared warning glyph, so severity reads consistently against the rest of the toolkit.
- Actions (#429) are laid out right to left from the close button (or one padding from the edge without it), so the last action sits next to the ×. Each link is its measured text plus padding and never shrinks. When the links leave too little room, the title and message ellipsize instead. With no actions the text runs up to the close zone.
- Tips use the same delays and popup as `ToolTip`. An action shows its own `ToolTipText` and the message area shows the bar's. Leaving the bar or pressing a button hides the tip.
- A bar with at least one action is a tab stop. Focus lands on the first link. Tab and Shift+Tab move between links, then leave the bar at either end. Enter or Space activates the focused link, which wears the theme focus ring. A bar without actions is skipped by Tab, as before.
- The bar lays out at the backend's DPI scale (#123). Each action area is the measured text plus padding, so it never clips. The stripe, icon, padding and close zone are 96-dpi lengths scaled through `LogicalToDevice`. At 150 % the close zone is 39 px instead of 26 px. Pinned by `InfoBarDpiTests`.

## Differences from WinForms

No equivalent. `NotifyIcon.ShowBalloonTip` is the closest, and that is an OS tray balloon rather than an in-window surface.

## Not yet implemented

See [docs/PRD.md](../PRD.md) §7.10: per-toast action buttons (`Toast.Show` takes none) and a queue that defers rather than retires when the stack is full.
