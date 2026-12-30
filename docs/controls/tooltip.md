# ToolTip

> Per-control hover text: rest the pointer on a registered control and a small themed popup appears

![ToolTip in the NativeForms demo](../screenshots/01-basics.png)
> near the cursor after `InitialDelay`, hiding again on leave, press or `AutoPopDelay`.

`Hawkynt.NativeForms.ToolTip` · strategy: **the platform's tooltip over a widget, owner-drawn
(native theme) over a canvas** · component, no peer of its own — one shared `IPopupPeer` plus a
`Timer`

## Usage

```csharp
var toolTip = new ToolTip { InitialDelay = 500, AutoPopDelay = 5000 };
toolTip.SetToolTip(panel, "Drop files here");
toolTip.SetToolTip(otherPanel, "Preview area");
// …
toolTip.SetToolTip(panel, null); // unregister
toolTip.Dispose();               // detach everything, release popup and timer
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `Active` | `bool` (get) | `false` | Whether the tip popup is currently visible. |
| `AutomaticDelay` | `int` | `500` | Sets `InitialDelay` to the value, `AutoPopDelay` to ten times it and `ReshowDelay` to a fifth of it, as WinForms does. |
| `BackColor` / `ForeColor` | `Color` | `Color.Empty` | The tip's background and text colour; empty uses the theme's. `DrawToolTipEventArgs.BackColor`/`ForeColor` carry them to an owner-drawn tip, and its `DrawBackground`/`DrawText` helpers use them. |
| `Enabled` | `bool` | `true` | Whether tips show at all; off hides a shown tip and keeps the registrations. WinForms calls this `Active`. |
| `IsBalloon` | `bool` | `false` | A rounded frame with a stem pointing up at the pointer, placed 2 px under it. |
| `AutoPopDelay` | `int` | `5000` | Milliseconds a visible tip stays up before hiding on its own; clamped to at least 1. |
| `Draw` | event | | Raised to paint the tip when `OwnerDraw` is set; `DrawToolTipEventArgs` carries `Graphics`, `Bounds` (the whole tip at the origin), `ToolTipText`, `AssociatedControl` and `AssociatedWindow`, `Theme`, `Font` and the `DrawBackground`/`DrawBorder`/`DrawText` helpers that paint the standard parts (`DrawText(TextFormatFlags)` aligns, wraps and trims as the flags ask). Code can build the arguments itself with WinForms' public constructor. |
| `Dispose()` | method | | Hides the tip, detaches every observed control and releases the native popup and timer. |
| `GetToolTip(Control control)` | method | | The registered hover text, or an empty string. |
| `Hide()` | method | | Hides the tip and stops any pending delay. |
| `Show(string? text, IWin32Window window[, int duration])` | method | | Shows a tip from code for the window: under the pointer while it is over the window, else at the window's centre; for `duration` milliseconds, or until `Hide(window)`. Nothing shows while the window's form is not the active one, as in WinForms. |
| `Show(string? text, IWin32Window window, Point point[, int duration])` / `Show(text, window, int x, int y[, int duration])` | method | | The same at a position relative to the window's top-left corner (a form's frame, another control's client origin). |
| `Hide(IWin32Window window)` | method | | Takes down the tip shown for that window; another window's stays. |
| `RemoveAll()` | method | | Forgets every control's tip and takes down the one showing. |
| `StopTimer()` | method | | Stops the timer of a tip shown for a duration, so it stays up. |
| `CanExtend(object target)` | method | | `true` for every `Control`. |
| `UseFading` | `bool` | `true` | A tip on the toolkit's own surface fades in over `ToolTip.FadeMilliseconds` (150 ms) on `FrameClock`. With animations turned off in the OS (`SystemInformation.ClientAreaAnimation` false) it appears at once. A platform tip over a native widget animates the way the platform does. |
| `OwnerDraw` | `bool` | `false` | `Draw` paints the tip instead of the standard background, border and text. An owner-drawn tip uses the toolkit's tip surface on native widgets too (a platform tip cannot be custom-painted). Without a `Draw` handler the standard tip is painted. |
| `Popup` | event | | Raised just before a tip shows: `PopupEventArgs.ToolTipSize` (the default size; set it for an owner-drawn tip, clamped to at least 1×1), `Cancel` (keep it from showing), `AssociatedWindow`/`AssociatedControl` and `IsBalloon`. |
| `ReshowDelay` | `int` | `100` | The delay before the next control's tip when the pointer moves to it from a control whose tip just went away (within `InitialDelay`). |
| `StripAmpersands` | `bool` | `false` | Reads `&` as a mnemonic prefix: a single one is left out, `&&` shows as one. |
| `InitialDelay` | `int` | `500` | Milliseconds the pointer must rest on a control before its tip appears; clamped to at least 1. |
| `SetToolTip(Control control, string? text)` | method | | Registers the hover text for a control, or removes the registration for a null/empty text. Backend-free — it may happen long before the control is realized. |
| `Tag` | `object?` | `null` | Arbitrary caller data; the toolkit never reads it (every `Component` has it). |
| `ToolTipIcon` | `ToolTipIcon` | `None` | `Info`, `Warning` or `Error`: a 16 px status disc (accent, amber, red) with a white glyph at the start of the title row. |
| `ToolTipTitle` | `string` | `""` | A bold title above the text, after the icon. |
| `UseAnimation` | `bool` | `true` | Off shows the tip at once whatever `UseFading` says. |

`ToolTip` is a component (`IDisposable`), not a control: one instance serves any number of
controls through a per-control text map, a single shared popup and a single delay timer.

## Notes

- **Lifecycle.** Pointer movement over a registered control (re)arms the `InitialDelay` timer;
  when it elapses the popup shows at the cursor position plus an 18 px vertical offset, sized to
  the text plus 4 px padding, and the timer re-arms with `AutoPopDelay`. The tip hides when the
  pointer leaves, a mouse button goes down, the auto-pop delay elapses, or the popup is dismissed.
  Leaving before the delay cancels the pending tip without ever creating a popup.
- **Every control, on either half.** Registration hooks `Control.PointerMove`, which every peer
  feeds — a canvas as well as a widget — so a registration never silently does nothing, and a
  control that moves between the two halves ([PRD §12](../PRD.md)) keeps its tip across the swap.
  An owner-drawn surface is hooked for its clicks as well, the one channel a canvas has and a
  widget does not.
- **Which surface shows the tip is decided by the half the control is on right now**, not by its
  type: a native widget gets the platform's own tooltip (`IControlPeer.ShowToolTip`), so the tip
  carries the desktop's shape, shadow and animation, while only an owner-drawn surface — which has
  no platform tip of its own — is worth floating a toolkit popup for. Asking the type instead is a
  bug this once had: a promoted `CheckBox`, `ComboBox`, `Label` or `Button` is an
  `OwnerDrawnControl` wearing a real widget, and its tip was hooked to a canvas that does not
  exist. Per-item tips in lists, trees and grids are still tracked in
  [docs/PRD.md](../PRD.md) §7.6.
- The popup paints with the theme's field background, border and control-text colors, so it matches
  the host desktop.
- **Styled tips.** A title, an icon, a balloon or a colour is drawn on the toolkit's own tip surface on
  every backend, over native widgets too, because the platform tip the peers raise is text only. That
  surface is the same one owner-drawn controls use: themed on Win32, GTK 3 and Cocoa alike. The popup
  window stays rectangular, so a balloon is its rounded frame and stem drawn on a surface of the tip's
  colour. A plain tip over a native widget keeps the platform's tip.
- **`ShowAlways`** is not a member: tips show over an inactive form too, which is what `ShowAlways = true`
  asks for. The importer drops it with that reason.
- Testable headlessly: `ToolTipTests` drive the delays through the test backend's controllable
  timer and pin the popup geometry, painting, every hide path and `Dispose`.

### Owner-drawn tips

```csharp
var tip = new ToolTip { OwnerDraw = true };
tip.SetToolTip(chart, "Revenue");
tip.Popup += (_, e) => e.ToolTipSize = new Size(160, 52);
tip.Draw += (_, e) => {
  e.DrawBackground();
  e.DrawBorder();
  e.Graphics.FillRectangle(seriesColor, new Rectangle(6, 6, 10, 10)); // swatch
  e.Graphics.DrawText(e.ToolTipText, e.Theme.DefaultFont, e.Theme.ControlText, new Rectangle(22, 4, 130, 16));
  e.Graphics.DrawText(valueText, e.Theme.DefaultFont, e.Theme.DisabledText, new Rectangle(22, 26, 130, 16));
};
```

## Differences from System.Windows.Forms.ToolTip

- **`Active` is read-only and says whether a tip is up**; WinForms' settable `Active` is `Enabled` here, and
  the importer renames it. There is no `ShowAlways` (tips always show).
- **A tip shown from code is the toolkit's surface on every backend**, a native widget's too (the platform tip
  cannot be placed); it raises `Popup` and honours `OwnerDraw`, the styles and `StripAmpersands` like a hover tip.
  `StopTimer` is public, since the component is sealed.
- **Styled tips are drawn by the toolkit**, not by the Win32 tooltip control's balloon and title styles;
  the icon is the theme's status disc, not the system icon.
- **`SetToolTip` holds a strong reference to the control** in its text map. A `ToolTip` outliving
  its controls keeps them alive until you unregister (`SetToolTip(control, null)`) or `Dispose()` —
  dispose the component with the form it serves.
- **The tip's pixels belong to whoever owns them**: over a native widget it is the platform's own
  tooltip, so `Active` means "a tip was raised", not a promise about what was drawn.
