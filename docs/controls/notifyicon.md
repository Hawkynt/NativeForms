# NotifyIcon

> A system-tray icon, the moral equivalent of `System.Windows.Forms.NotifyIcon`: an ARGB icon and

![NotifyIcon in the NativeForms demo](../screenshots/01-basics.png)
> hover text in the shell's notification area, with click and double-click events.

`Hawkynt.NativeForms.NotifyIcon` · strategy: **native** (Win32 `Shell_NotifyIconW`, Cocoa `NSStatusItem`;
notifications native on all three) · peer:
`INotifyIconPeer`

## Usage

```csharp
var icon = new NotifyIcon { Text = "Sync running" };
icon.SetIcon(16, 16, argbPixels);            // raw 32-bit ARGB, row-major, no decoder
icon.DoubleClick += (_, _) => form.Visible = true;
icon.Visible = true;                         // first show creates the native peer
// …
icon.Dispose();                              // removes the icon, releases the peer
```

Notifications:

```csharp
icon.BalloonTipTitle = "Sync";
icon.BalloonTipText = "All files are up to date.";
icon.BalloonTipIcon = ToolTipIcon.Info;
icon.BalloonTipClicked += (_, _) => form.Visible = true;
icon.ShowBalloonTip(3000);
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `BalloonTipClicked` / `BalloonTipClosed` / `BalloonTipShown` | event | | The notification was clicked, went away without a click (timed out, closed, replaced), or is on screen. |
| `BalloonTipIcon` | `ToolTipIcon` | `None` | The notification's icon: `Info`, `Warning` or `Error`. |
| `BalloonTipText` / `BalloonTipTitle` | `string` | `""` | The notification's text and title. |
| `Click` | event | | Raised when the user clicks the icon with the primary button. |
| `ContextMenuStrip` | `ContextMenuStrip?` | `null` | Opens at the pointer when the icon is right-clicked (on the right button's release, as shell tray menus do). |
| `Icon` | `IImage?` | `null` | The icon image: an `AnimatedImage` (what `AnimatedImage.Decode` and the importer make), shown by its first frame. Any other `IImage` throws `ArgumentException`: there are no pixels to hand the shell. `SetIcon` clears it. |
| `MouseDown` / `MouseMove` / `MouseUp` | event | | A mouse button went down, the pointer moved, a button was released over the icon. `MouseEventArgs.Location` is the pointer's screen position (WinForms passes 0, 0). |
| `ShowBalloonTip(int timeout)` | method | | Shows a notification from the `BalloonTip*` properties (see Notes). `timeout` is a hint the platforms may ignore. Throws `InvalidOperationException` without `BalloonTipText`, `ArgumentOutOfRangeException` for a negative timeout. |
| `ShowBalloonTip(int timeout, string? tipTitle, string tipText, ToolTipIcon tipIcon)` | method | | The same with its own content; the properties stay as they are. Throws `ArgumentException` for an empty text. |
| `Dispose()` | method | | Removes the icon from the tray and releases the native peer. |
| `DoubleClick` | event | | Raised when the user double-clicks the icon with the primary button. |
| `SetIcon(int width, int height, ReadOnlySpan<int> argb)` | method | | Replaces the icon from 32-bit ARGB pixels (row-major, length = width × height). Throws `ArgumentOutOfRangeException` for non-positive dimensions, `ArgumentException` when the pixel count does not match. |
| `Tag` | `object?` | `null` | Arbitrary caller data; the toolkit never reads it (every `Component` has it). |
| `Text` | `string` | `""` | The hover text the shell shows next to the icon. |
| `Visible` | `bool` | `false` | Whether the icon sits in the tray. The first show creates the native peer and flushes the buffered icon and text into it. |

`NotifyIcon` is a component (`IDisposable`), not a control — it has no bounds, no parent and no
window.

## Notes

- **Buffered until first shown.** Icon pixels and text set before the first `Visible = true` are
  kept in managed state and flushed into the peer on realization; afterwards changes forward
  straight to the shell. Setting `Visible = true` without a running application loop keeps the wish
  — the peer is created when the property is touched while one runs. Hiding keeps the peer for the
  next show.
- **The tray, per backend.** Win32 implements the peer over `Shell_NotifyIconW` with a message-only
  callback window; Cocoa puts an `NSStatusItem` in the menu bar. On GTK, **showing the icon throws
  `NotSupportedException`**: `GtkStatusIcon` is deprecated and ignored by many desktops, and the
  StatusNotifier (D-Bus) replacement is a tracked follow-up ([docs/PRD.md](../PRD.md) §7.7). Failing
  is more honest than adding an icon no shell will show.
- **Notifications, per backend.** `ShowBalloonTip` shows the platform's own notification:
  - **Win32:** the shell balloon (`NIF_INFO`, with the `NIIF_*` icon), a toast on Windows 10 and later.
    It belongs to the tray icon, so nothing shows while the icon is hidden, as in WinForms. The shell
    reports `NIN_BALLOONSHOW`, `NIN_BALLOONUSERCLICK` and `NIN_BALLOONHIDE`/`NIN_BALLOONTIMEOUT` as
    the three events.
  - **GTK:** a desktop notification through `org.freedesktop.Notifications` on the session bus (GIO's
    D-Bus client, asynchronous, no libnotify), so it works without a tray icon. The icon is the theme's
    `dialog-information`/`dialog-warning`/`dialog-error`; a new balloon replaces the icon's previous
    one. `ActionInvoked` (the notification's default action) is `BalloonTipClicked`,
    `NotificationClosed` is `BalloonTipClosed`.
  - **Cocoa:** a user notification through `NSUserNotificationCenter`, shown while the application is
    in front too. It needs a bundle identifier, so a process started from a terminal shows nothing.
    `BalloonTipShown` and `BalloonTipClicked` are raised; the centre does not report a notification
    going away, so `BalloonTipClosed` is not.
- **Mouse events, per backend.** Win32 relays presses, releases and movement of all three buttons
  from the tray. The macOS status item reports only releases, so `MouseDown` is raised together with
  `MouseUp`, and there is no `MouseMove`. GTK has no tray to report them.
- The decoder-free ARGB pixel contract matches the `ImageList` pipeline — no image codecs, no
  `System.Drawing.Common`.
- The Win32 tray tip holds at most 127 characters; the Windows peer truncates longer `Text`
  values when forwarding to the shell (the property itself keeps the full string).
- Testable headlessly: an internal constructor binds the icon to an explicit backend, and
  `NotifyIconTests` pin buffering, forwarding, validation, shell-event forwarding and disposal
  against the test backend's recording peer.

## Differences from System.Windows.Forms.NotifyIcon

- **`MouseClick`/`MouseDoubleClick` are not members**: the importer subscribes those handlers to `Click`
  and `DoubleClick` with WinForms' arguments (primary button, position 0, 0). `MouseDown`/`MouseMove`/
  `MouseUp` carry the pointer's screen position rather than 0, 0.
- **A notification is not tied to a visible icon on GTK and Cocoa**: `ShowBalloonTip` shows it there
  even while the icon is hidden; on Windows it needs the icon in the tray, as in WinForms.
- `Icon` is an `IImage` (an `AnimatedImage`) or `SetIcon(width, height, argb)` over raw pixels, not a
  `System.Drawing.Icon`; the Windows shell truncates hover text at 127 characters (see Notes).
