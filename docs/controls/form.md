# Form

> A top-level window backed by a real native window: `Text` is the title bar, `Bounds` the frame, children realize into the client area — plus window management (`StartPosition`, `FormBorderStyle`, `WindowState`, size limits, icon, `TopMost`, `Opacity`), modeless `Show`, and modal display via `ShowDialog`/`DialogResult`.

![Form in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Form` · strategy: **native** · peer: `IWindowPeer`

## Usage

```csharp
using Hawkynt.NativeForms;

var form = new Form
{
    Text = "Hello",
    Bounds = new(0, 0, 320, 160),
    StartPosition = FormStartPosition.CenterScreen,
    MinimumSize = new(240, 120),
};
var button = new Button { Text = "Click me", Bounds = new(20, 20, 140, 36) };
button.Click += (_, _) => button.Text = "Clicked!";
form.Controls.Add(button);
form.Load += (_, _) => Console.WriteLine("realized, about to show");
form.FormClosing += (_, e) => e.Cancel = HasUnsavedChanges();
form.FormClosed += (_, _) => Console.WriteLine("closed");

Application.Run(form);   // shows the window and blocks until it closes
```

Or subclass, as `NativeForms.Demo/MainForm.cs` does — set `Text`/`Bounds` and populate `Controls` in the constructor; `Application.Run(new MainForm())` does the rest.

## Scaling to the display

Lay a form out in 96-dpi pixels and let it scale to the display it opens on:

```csharp
public MainForm() {
  this.AutoScaleDimensions = new SizeF(96f, 96f);
  this.AutoScaleMode = AutoScaleMode.Dpi;
  this.Size = new(640, 480);                                   // 960×720 at 150 %
  this.Controls.Add(new Button { Bounds = new(12, 12, 90, 28) }); // (18, 18, 135, 42) at 150 %
}
```

The form scales once, just before it is first realized, so the order of the assignments does not
matter. Its size, size limits and padding scale, and so do every descendant's bounds, margins and
paddings. An auto-sized label moves but keeps the size its text measures, and fonts are not touched
(they are in points and already render at the display's DPI). Anchored and docked children land
where the scaled design puts them. The default `AutoScaleMode.None` keeps every size a device pixel,
for code that already sizes from measured fonts.

## Responsive breakpoints

`Breakpoints` are named width thresholds that switch the form between layouts at run time — a side
panel that becomes a hamburger pane on a small laptop, a ribbon that minimizes — without resize code:

```csharp
Breakpoints.Add(new Breakpoint("Narrow", 0));
Breakpoints.Add(new Breakpoint("Wide", 800));
AddBreakpointOverride("Narrow", details, "Visible", static c => c.Visible, static (c, v) => c.Visible = v, false);
AddBreakpointOverride("Narrow", nav, "PaneDisplayMode", static c => c.PaneDisplayMode,
    static (c, v) => c.PaneDisplayMode = v, NavigationViewPaneDisplayMode.Minimal);
AddBreakpointOverride("Narrow", grid.ColumnStyles[1], "Width", static c => c.Width, static (c, v) => c.Width = v, 0f);
BreakpointChanged += (_, e) => status.Text = e.Current?.Name ?? "";
```

- Widths are **logical (96-dpi) pixels**: the client width divided by the display scale, so 800 means
  the same physical width at 100 % and at 150 %. A breakpoint can also require a minimum
  `MinDpiScale` or an `Orientation` (`Landscape`/`Portrait`).
- Of the breakpoints whose conditions hold, the one with the largest `MinWidth` the width reaches is
  `ActiveBreakpoint` (`null` below every threshold).
- **Hysteresis**: once one is active, the width must move `BreakpointHysteresis` (default 4) logical
  pixels past a threshold before the layout switches, so dragging the window edge across 800 does not
  flip it on every pixel. Adding or removing breakpoints re-evaluates without the band.
- Overrides are a table of (component, property name, getter, setter, value) — delegates, no
  reflection, so it trims and AOT-compiles. Every override of a switch is applied inside one
  `SuspendLayout`/`ResumeLayout`, then the virtual `ApplyBreakpoint(Breakpoint?)` runs for anything the
  table cannot express, and `BreakpointChanged` is raised once. A property's value outside every
  breakpoint that overrides it is captured when the first override replaces it and restored when
  none applies.
- Evaluation happens when the form realizes and on every resize the backend reports — all three
  backends deliver size changes during a live resize, so the switch happens while dragging.

## Window management

All window-management state is buffered in managed fields until the form is realized, flushed into the peer when the native window is created, and forwarded live afterwards.

- **StartPosition** — applied once, just before realization, by rewriting `Bounds` in the core: `CenterScreen` centers against `IPlatformBackend.GetScreenSize()`, `CenterParent` against the owner's bounds (falling back to the screen without an owner), `Manual` (the default) leaves `Bounds` alone. The peers never see the placement policy, only the resulting rectangle. `WindowsDefaultLocation` takes the next spot of a cascade down the primary working area (one caption and frame apart, starting over at the corner when the form would leave it) and keeps the size; `WindowsDefaultBounds` also sizes the form to three quarters of the working area. Note the default differs from WinForms, whose default is `WindowsDefaultLocation`: here an unset `StartPosition` shows the form exactly at its `Bounds`, and the import writes `WindowsDefaultLocation` out for a form that leaves it unset.
- **FormBorderStyle** — `None`, `FixedSingle`, `FixedDialog`, `FixedToolWindow`, `Sizable` (default). Win32 toggles the style bits live on the HWND; GTK maps to resizable/decorated/type hints, where the window manager has the final say over the exact frame.
- **WindowState** — `Normal`/`Minimized`/`Maximized`, two-way: assigning drives the native window, and native changes (the caption buttons) flow back into the property without echoing, raising `Resize`/`SizeChanged`.
- **MinimizeBox / MaximizeBox** — Win32 toggles the caption-button style bits. GTK cannot toggle individual caption buttons, so the values are **advisory** there: both off reads as a dialog type hint and the window manager decides.
- **MinimumSize / MaximumSize** — clamp user resizing (`WM_GETMINMAXINFO` on Win32, geometry hints on GTK); `Size.Empty` or a zero component leaves that axis unconstrained. Assigning clamps the current size immediately.
- **TopMost** — keeps the window above all normal windows.
- **Owner** — an owned form stays above its owner and minimizes with it, like a tool window; it is not clipped to the owner. Win32 sets the owner window (`GWLP_HWNDPARENT`), GTK makes it transient for the owner. A form cannot own itself, and ownership cannot form a cycle (`ArgumentException`).
- **Opacity** — clamped to 0…1. Win32 uses a layered window; GTK uses `gtk_widget_set_opacity`, which **needs a compositing window manager** to show through on Linux.
- **Icon / SetIcon(width, height, argb)** — the caption/taskbar icon. `Icon` takes any `IImage` (an animated one shows its first frame); `SetIcon` builds one from raw 32-bit ARGB pixels (row-major, length = width × height), the same decoder-free pipeline as `ImageList` and `NotifyIcon`, and throws when the pixel count does not match. `ShowIcon = false` hides the caption icon on Win32 and keeps the taskbar one; other platforms draw no caption icon.
- **ControlBox** — `false` leaves no system menu and no close, minimize or maximize button (Win32 drops `WS_SYSMENU`, GTK makes the window non-deletable, Cocoa removes the closable style).
- **HelpButton** — a `?` caption button, shown only when `MinimizeBox` and `MaximizeBox` are both off, as in WinForms (Win32 only). Clicking it raises `HelpButtonClicked`; leaving `Cancel` false enters context-help mode, and the next click on a control raises that control's `HelpRequested`.
- **ShowInTaskbar** — `false` keeps the window off the taskbar (Win32 through a hidden owner, GTK through the skip-taskbar hint). An owned form has no taskbar button of its own either way.
- **SizeGripStyle** — `Show` puts a size grip in the bottom-right corner of a sizable form, `Auto` (the default) only while it is shown modally (Win32 only; GTK 3 has no grips).
- **TransparencyKey** — pixels of exactly this colour become transparent and click-through (Win32 layered window). `Color.Empty` turns it off.
- **FormScreenCaptureMode** — `HideContent` blacks the window out of screenshots and recordings, `HideWindow` leaves it out entirely (Win32; Cocoa hides it for both).
- **MaximizedBounds** — where and how large the window becomes when maximized (Win32). Not shown in the designer, as in WinForms.
- **FormBorderColor / FormCaptionBackColor / FormCaptionTextColor / FormCornerPreference** — the Windows 11 frame colours and corner rounding through the DWM. `Color.Empty` and `Default` leave the system's choice. Each raises its `…Changed` event.
- **KeyPreview** — the form sees every key first. A focused control's `KeyDown`, `KeyPress` and `KeyUp` reach the form's events before the control's own, and a form handler that sets `Handled` keeps the key from the control, native text boxes included.
- **MainMenuStrip** — the form's menu bar. Its shortcuts and Alt mnemonics are tried before those of any other strip on the form, and F10 opens its first menu. Without one, F10 opens the first `MenuStrip` found on the form.

User moves and resizes flow back from the peer into `Bounds` without echoing a `SetBounds` at the window; a size change (programmatic or native) raises `Resize` then `SizeChanged`, and a move raises `Move` then `LocationChanged`. When the user grabs the frame, `ResizeBegin` is raised; `ResizeEnd` follows when the window is released. Programmatic moves raise neither of these two. That is how an application follows a window being dragged. Win32 reports the gesture (`WM_ENTERSIZEMOVE`/`WM_EXITSIZEMOVE`). GTK's window manager does not announce it, so the GTK backend infers it: the gesture begins with the first move or resize reported while the primary pointer button is held, and ends when a poll finds the button released. A change the application requested itself (`Location`, `Bounds`) within the 250 ms before it is reported does not count as the user's. This works on X11. A Wayland compositor reports no window position, so a move there raises neither event, and `Move`/`LocationChanged` are not raised for it either. On macOS the window delegate's `windowWillMove:` starts a move and `windowWillStartLiveResize:` a resize, each only with the primary button held (a programmatic `zoom:` also runs a live resize). A resize ends at `windowDidEndLiveResize:`. A move ends at the next left mouse-up, or when the event loop finds the button released, because the window server runs the caption drag and the release may never arrive as an event. `windowDidMove:`/`windowDidResize:` raise `Move`/`LocationChanged` and `Resize`/`SizeChanged` for the user's changes, and the frame is read back before `ResizeEnd`. The decision logic is tested headlessly. The AppKit wiring compiles but has not been run on a Mac (#162).

## Lifecycle: Load, FormClosing, FormClosed

**`Load`** is raised after the form is realized and before it is first shown — the traditional home for initialization that needs live peers (measuring, focusing). Because the form unrealizes between shows, `Load` fires on *every* show: once per `Application.Run`, `Show()` or `ShowDialog()`.

**`FormClosing`** runs before the form closes — by the native close button, `Close()`, or a modal verdict — carrying a `FormClosingEventArgs` with the `CloseReason` (`UserClosing` for a platform-initiated close such as the close box or Alt+F4, `ProgrammaticClosing` while a `Close()` call — including the modal teardown a `DialogResult` verdict triggers — is on the stack, `ApplicationExitCall` when `Application.Exit()` asks every open form before it closes them all, `FormOwnerClosing` on each owned form before its `Owner` closes — any one of them can veto the owner's close, and they close with it). `WindowsShutDown` comes with the session's end (below), `TaskManagerClosing` when Windows' Task Manager or another program asks the window to close. Set `e.Cancel = true` to veto and keep the window open; under `Application.Exit()` one veto keeps every form open and the loop running, and `Application.Exit(CancelEventArgs)` reports it. **`FormClosed`** follows a committed close, with a `FormClosedEventArgs` carrying the same `CloseReason` the committed `FormClosing` saw.

**The session ends.** When the user signs out or the machine shuts down or restarts, every open form hears `FormClosing` with `CloseReason.WindowsShutDown` (the Windows Forms name, reported on every platform), up to the first that cancels. Cancelling asks the session to stay; the user can still end it. Once it ends, every form closes with that reason (`FormClosed`) without being asked again and `Application.ApplicationExit` follows. Answer quickly: a desktop reports an application that does not answer within a few seconds as hanging. Where each platform announces it, and where it does not, is in [backends.md](../backends.md#the-end-of-the-session). `CloseReason.TaskManagerClosing` is a close that neither the user nor the application asked for (Task Manager's *End task*, another program posting `WM_CLOSE`); only Windows tells it apart, GTK and Cocoa never report it.

**`Shown`** is raised once in the form's lifetime, after `Load` and after the window has painted for the first time, so a handler that starts work sees the form on screen. A form closed before its first paint never raises it. **`Activated`** and **`Deactivate`** follow the window becoming and ceasing to be the active one; `Form.ActiveForm` is the active form of this application, or `null`.

**Validation before closing.** A modeless form validates its focused control (`Validate(true)`) before it raises `FormClosing`, and an invalid one arrives as `e.Cancel = true`: the form stays open unless a handler clears `Cancel`. A modal form is not validated (the Windows Forms rule); validate in `FormClosing`, or with `ValidateChildren()` on the OK button, when it should be. See [control.md](control.md#validation).

`Close()` closes the form as the native close button would, running the `FormClosing` veto with `CloseReason.ProgrammaticClosing` first — it ends a modal loop, and ends `Application.Run` when it is the main window. A no-op before realization.

## Showing: Run, Show, ShowDialog

**Modeless — `Show()`.** Shows the form modelessly on the running application's backend: the form realizes, appears, and the call returns immediately; the window then lives on the already-pumping message loop and closes through the usual `FormClosing`/`FormClosed` path. Showing an already-realized form just re-shows its window. Throws `InvalidOperationException` when no message loop is running.

**Modal — `ShowDialog(owner)`.**

```csharp
var dialog = new Form { Text = "Confirm", Bounds = new(0, 0, 240, 120), StartPosition = FormStartPosition.CenterParent };
var ok = new Button { Text = "OK", Bounds = new(20, 40, 90, 30), DialogResult = DialogResult.OK };
var cancel = new Button { Text = "Cancel", Bounds = new(130, 40, 90, 30) };
dialog.Controls.AddRange(ok, cancel);
dialog.AcceptButton = ok;
dialog.CancelButton = cancel;   // assigns DialogResult.Cancel to the button, as in WinForms

if (dialog.ShowDialog(owner) == DialogResult.OK)
    Save();
```

`ShowDialog(owner)` shows the form modally: the owner (when given) is disabled while a nested native message loop runs, and the call blocks until the form closes. It needs a running message loop — call it from inside `Application.Run`, or it throws `InvalidOperationException`. On return the form **unrealizes** (its peer tree is disposed, managed state kept), so the same instance can be shown again.

The verdict chain is the WinForms one: a clicked `Button` whose `DialogResult` is not `None` walks to its owning form, sets `Form.DialogResult`, and that setter closes a modally shown form. A form closed without a verdict (close box, Alt+F4) reports `DialogResult.Cancel`. A verdict that `FormClosing` cancels is reset to `None`, so it does not come back when the user then closes the dialog. A dialog that calls `Close()` or sets `DialogResult` in `Load` returns without being shown.

**Enter/Escape.** The form runs a dialog-key chain — menu shortcuts, Alt+mnemonics, Tab/Shift+Tab, Enter → the focused button or else `AcceptButton`, Escape → `CancelButton`, both also with Shift held, as in Windows Forms — for the focused control, owner-drawn or a native widget (each offers its keys to the core before it acts on them); a control that consumes those keys itself (an open drop-down, a grid edit, a multi-line text box) claims them via `IsInputKey` first. Enter clicks when it goes down, Space on the release.

**Mnemonics.** Alt with the marked letter activates a control from anywhere; the letter alone does while the focused control takes no characters (`Control.IsInputChar`): from a button, check box, radio button, link or slider, never from a text box, list, combo box, grid or tree. The search starts after the focused control, so controls sharing a letter take turns, and a `UserControl` or `SplitContainer` around the focus is searched before the rest of the form. The letter of a [`GroupBox`](groupbox.md) focuses the first tab stop inside it. Menus and tool strips answer Alt, and the plain letter only while the keyboard is on them.

## Scrolling

With `AutoScroll` on (or an `AutoScrollMinSize` larger than the client area) the form scrolls its
children exactly like an auto-scrolling [`Panel`](panel.md) — the same engine computes the extent,
the bars, the viewport and the scroll-into-view on focus. The bars are an `HScrollBar` and a
`VScrollBar` the form owns outside its `Controls`, made the first time the form scrolls: platform
scroll bars where the backend offers them (`Application.PreferNativeWidgets`), owner-drawn in the
theme elsewhere. They take their band out of `DisplayRectangle`, the wheel scrolls the
form wherever the pointer is in it (see [`Panel`](panel.md#notes)) and along the horizontal bar over that one, and children move with the content: their `Location`, `DisplayRectangle` and a `BackgroundImage`
follow `AutoScrollPosition`.

## MDI: container and child forms

A form becomes an MDI container with `IsMdiContainer = true`: an [`MdiClient`](mdiclient.md) docks into it
behind the other controls (the menu bar and status bar keep their edges). Child forms join it through
`MdiParent` and open with `Show()`:

```csharp
var main = new Form { Text = "Editor", Size = new(900, 600) };
main.Controls.Add(menu);                 // File, Window, …
main.IsMdiContainer = true;
menu.MdiWindowListItem = windowMenu;     // lists the children, the active one checked

var document = new Form { Text = "Untitled", ClientSize = new(400, 300) };
document.MdiParent = main;
document.Show();
main.LayoutMdi(MdiLayout.TileVertical);
```

A child keeps its `ClientSize` and wears an owner-drawn caption and frame inside the container — the same on
Win32, GTK and Cocoa. It moves by its caption, resizes by its edges, and its caption buttons minimize,
maximize/restore and close it. `ActiveMdiChild` is the child with the highlighted caption; activation (a click,
the keyboard arriving in it, `ActivateMdiChild`, Ctrl+F6 / Ctrl+Shift+F6 or Ctrl+Tab) brings it to the front and
raises `MdiChildActivate`. The rules are the platform MDI's: while the active child is maximized, the child
activated or opened next takes the maximized state over; closing the active child activates the one behind it;
`LayoutMdi` restores a maximized child before it cascades or tiles. Minimized children line up along the bottom
edge (`MdiChildrenMinimizedAnchorBottom = false` puts them at the top).

Closing the container asks every child first (`FormClosing` with `CloseReason.MdiFormClosing`); any of them can
keep it open, and the container's own `FormClosing` sees that veto in `Cancel`. Ctrl+F4 closes the active child.

**Menus.** The active child's menu bar merges into the container's: its top-level items join the end of the
container's bar while the child is active, and the child's own bar stays hidden while it lives in the container.
A maximized child hands its caption buttons to the container's menu bar — a window icon on the left (its menu
restores, minimizes, closes or moves on) and minimize/restore/close on the right. A container without a menu bar
leaves the maximized child its caption.

## API

Everything from [`Control`](control.md) — `Text`, `Bounds`/`Location`/`Size`, `Visible`, `Enabled`, `Controls`, focus, layout, events — plus:

Properties:

| Property | Type | Default | Description |
|---|---|---|---|
| `AcceptButton` | `IButtonControl?` | `null` | The button (a `Button`, or any control implementing `IButtonControl`) Enter clicks through the dialog-key chain (see above). It shows as the default button unless a button has the focus: that one shows as the default while it has it, through the overridable `UpdateDefaultButton()` the form calls after every focus move, as in WinForms |
| `ActiveControl` | `Control?` | `null` | The child holding keyboard focus, tracked from peer focus events. Assigning focuses the control as the user would, so the control the focus leaves is validated and may keep it; assigned before the form is shown, it becomes the initial focus instead of the first tab stop — the WinForms contract |
| `AutoScaleMode` | `AutoScaleMode` | `None` | What the form scales its layout by before it is first shown: `Dpi` compares the display's DPI with `AutoScaleDimensions`, `Font` compares the form font's average character size. `None` and `Inherit` (a form has no parent) leave every size a device pixel |
| `AutoScaleDimensions` | `SizeF` | `Empty` | What the form was designed against: `96×96` for `Dpi` at 100 %, or the design font's character size for `Font` (a Windows Forms designer writes e.g. `7×15`). Empty means no scaling. After scaling, it holds the current dimensions, so the form never scales twice |
| `AutoScaleFactor` | `SizeF` | `1×1` | `CurrentAutoScaleDimensions ÷ AutoScaleDimensions` (read-only) |
| `AutoScrollMargin` / `AutoScrollMinSize` | `Size` | `Size.Empty` | The room kept past the last child, and the least size of the scrolled content; setting `AutoScrollMinSize` turns `AutoScroll` on |
| `AutoScrollPosition` | `Point` | `(0, 0)` | The scroll offset, negated: a form scrolled 10 px down reports `(0, -10)`. Assigning accepts either sign |
| `AutoScroll` | `bool` | `false` | Whether the form scrolls children that overflow its client area, with bars at the right and bottom edges (see [Scrolling](#scrolling)) |
| `AutoSize` / `AutoSizeMode` | `bool` / `AutoSizeMode` | `false` / `GrowOnly` | Fits the form's client area to its children plus its padding, re-fitted after every layout pass; `GrowOnly` never shrinks below the current size, `GrowAndShrink` fits exactly. `MinimumSize`/`MaximumSize` still bound it. `AutoSizeChanged` reports a change |
| `ChildSpacing` | `ContainerSpacing` | `None` | As on [`Panel`](panel.md): the margins of children none was assigned, which `AutoSize` counts |
| `ChildOrder` | `ContainerChildOrder` | `LastOnTop` | As on [`Panel`](panel.md): how the children stack, and whether a filling one docks last or at its turn as in Windows Forms. By default the last child is on top, but on Windows the first one, unlike GTK and macOS (#1174) |
| `AutoValidate` | `AutoValidate` | `EnablePreventFocusChange` | Whether focus changes between the form's controls validate them, and whether a cancelled `Validating` keeps the focus (`EnablePreventFocusChange`), lets it go (`EnableAllowFocusChange`) or nothing validates on a focus change (`Disable`). `Inherit` reads back as the default; see [control.md](control.md#validation) |
| `BackgroundImage` / `BackgroundImageLayout` | `IImage?` / `ImageLayout` | `null` / `Tile` | From [`Control`](control.md#background-image): the window paints the image over `BackColor` behind every child — in `WM_ERASEBKGND` on Win32, in the client layout's `draw` handler on GTK, in the content view's `drawRect:` on Cocoa — laid out exactly as a panel lays it out; a resize repaints it whole |
| `DockPadding` | `DockPaddingEdges` | — | The `Padding` edge by edge, the older Windows Forms spelling |
| `HorizontalScroll` / `VerticalScroll` | `HScrollProperties` / `VScrollProperties` | — | One bar each (`Visible`, `Enabled`, `Minimum`, `Maximum`, `Value`, `SmallChange`, `LargeChange`), as on [`Panel`](panel.md) |
| `CancelButton` | `IButtonControl?` | `null` | The button Escape clicks; assigning gives it `DialogResult.Cancel` when it has none |
| `CurrentAutoScaleDimensions` | `SizeF` | — | The open display's dimensions in `AutoScaleMode`'s unit: `96 × scale` for `Dpi`, the alphabet's width ÷ 52 rounded to a whole pixel (half to even, as Windows Forms rounds it: Segoe UI 9 pt is `7×15`, Microsoft Sans Serif 8.25 pt `6×13`) and the line height of the form font for `Font` (read-only) |
| `ActiveMdiChild` | `Form?` | `null` | The active child of an MDI container (read-only) |
| `ClientSize` | `Size` | — | The client area, which is also what `Size` means here — except on an MDI child, whose `Size` includes the caption and frame it wears inside its container: on every platform the form's size is the area its children are laid out into. Win32 grows the native window by the caption and borders measured at the window's own DPI; GTK sizes the content and leaves the frame to the window manager. `Location` is the outer top-left |
| `DialogResult` | `DialogResult` | `None` | The verdict `ShowDialog` reports; setting a non-`None` value on a modally shown form closes it |
| `FormBorderStyle` | `FormBorderStyle` | `Sizable` | The frame the native window wears; live-toggled after realization |
| `ControlBox` | `bool` | `true` | System menu and caption buttons |
| `HelpButton` | `bool` | `false` | `?` caption button, shown when both `MinimizeBox` and `MaximizeBox` are off (Win32) |
| `Icon` | `IImage?` | `null` | Caption and taskbar icon |
| `ShowIcon` | `bool` | `true` | Shows the caption icon (Win32) |
| `ShowInTaskbar` | `bool` | `true` | Gives an unowned form a taskbar button |
| `SizeGripStyle` | `SizeGripStyle` | `Auto` | Size grip in the corner: `Auto` while modal, `Show`, `Hide` (Win32) |
| `TransparencyKey` | `Color` | `Empty` | Colour that becomes transparent (Win32) |
| `FormScreenCaptureMode` | `ScreenCaptureMode` | `Allow` | Keeps the window out of screen captures |
| `MaximizedBounds` | `Rectangle` | `Empty` | Bounds of the maximized window (Win32) |
| `FormBorderColor` / `FormCaptionBackColor` / `FormCaptionTextColor` | `Color` | `Empty` | Windows 11 frame colours; `Empty` keeps the system's |
| `FormCornerPreference` | `FormCornerPreference` | `Default` | Windows 11 corner rounding |
| `KeyPreview` | `bool` | `false` | The form gets every key before the focused control |
| `MainMenuStrip` | `MenuStrip?` | `null` | The menu bar whose shortcuts win and which F10 opens |
| `static ActiveForm` | `Form?` | `null` | The active form of the application (read-only) |
| `IsMdiChild` | `bool` | `false` | Whether the form lives inside an MDI container (read-only) |
| `IsMdiContainer` | `bool` | `false` | Makes the form an MDI container: docks an `MdiClient` into it. Throws on an MDI child |
| `MdiChildren` | `Form[]` | empty | The container's child forms in the order they joined (read-only) |
| `MdiChildrenMinimizedAnchorBottom` | `bool` | `true` | Whether minimized children line up along the bottom edge rather than the top |
| `MdiClient` | `MdiClient?` | `null` | The container's client area (read-only) |
| `MdiParent` | `Form?` | `null` | The MDI container this form is a child of; the form waits hidden for `Show()`. Throws `ArgumentException` for a form that is no container |
| `MinimizeBox` / `MaximizeBox` | `bool` | `true` | Caption buttons; advisory on GTK (the window manager owns the caption) |
| `MinimumSize` / `MaximumSize` | `Size` | `Size.Empty` | Resize limits; a zero component leaves that axis unconstrained; assigning clamps the current size |
| `Modal` | `bool` (get) | `false` | Whether the form runs as a dialog now, inside `ShowDialog` |
| `Owner` | `Form?` | `null` | The form this one stays above; can change while shown. Throws `ArgumentException` on self-ownership or a cycle |
| `OwnedForms` | `Form[]` (get) | empty | The forms whose `Owner` is this one, in the order they got it |
| `WindowPeer` | `IWindowPeer?` | `null` | The native window peer once the form is shown (read-only) |
| `Opacity` | `double` | `1.0` | Overall opacity, clamped to 0…1; compositor-dependent on Linux |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, the client area runs from the right: children (and the containers inside, which follow) are placed mirrored, so a control docked or anchored left sits at the right; logical `Bounds` stay as set. Without it only the text direction changes. See [right-to-left layout](control.md#right-to-left) |
| `DesktopLocation` / `DesktopBounds` | `Point` / `Rectangle` | — | The location and bounds relative to the working area of the form's screen (without task bars and docks); assigning places the form there |
| `RestoreBounds` | `Rectangle` | — | Read-only: `Bounds` while `WindowState` is `Normal`, else the bounds the form returns to (bounds set while minimized or maximized become them) — what to save to reopen the window where the user left it |
| `StartPosition` | `FormStartPosition` | `Manual` | Placement policy applied once, at show time, by rewriting `Bounds` in the core: `Manual`, `CenterScreen`, `CenterParent`, or `WindowsDefaultLocation`/`WindowsDefaultBounds`, which cascade successive forms down the primary working area (the latter also sizes them to three quarters of it) |
| `TopLevel` | `bool` | `true` | Off, the form goes into another control's `Controls` like a panel: realized onto a canvas in the parent, painted in its `BackColor`, without caption or frame; `Show`, `Load`, `Close` work as on a window, the window members keep their values unapplied. Throws when turned on for a form inside another control |
| `TopMost` | `bool` | `false` | Keeps the window above all normal windows |
| `WindowState` | `FormWindowState` | `Normal` | Normal/minimized/maximized, synced two-way with the native window |

Events:

| Event | Description |
|---|---|
| `Activated` / `Deactivate` | Raised when the window becomes or stops being the active window |
| `AutoValidateChanged` | Raised after `AutoValidate` was assigned a different value |
| `DpiChanged` | Raised when the window moves to a display of another scale; on Win32 `Cancel` keeps the window where it is instead of taking the suggested rectangle |
| `FormBorderColorChanged` / `FormCaptionBackColorChanged` / `FormCaptionTextColorChanged` / `FormCornerPreferenceChanged` | Raised when that property changes |
| `FormClosed` | Raised after the window closed, with `FormClosedEventArgs.CloseReason` (the reason `FormClosing` reported) |
| `HelpButtonClicked` | Raised by the `?` caption button; `Cancel` skips context-help mode |
| `InputLanguageChanging` / `InputLanguageChanged` | Raised around a keyboard layout switch; cancelling refuses it (Win32) |
| `InputLanguage.CurrentInputLanguage` / `DefaultInputLanguage` / `InstalledInputLanguages` / `FromCulture` | The keyboard input languages, asked of the platform (Win32 keyboard layouts; elsewhere the current culture); assigning `CurrentInputLanguage` switches the layout on Win32. `InstalledInputLanguages` is an `InputLanguageCollection`: indexer, `Count`, `Contains`, `IndexOf`, `CopyTo`, as in WinForms |
| `MinimumSizeChanged` / `MaximumSizeChanged` / `MaximizedBoundsChanged` | Raised when that property changes |
| `Shown` | Raised once, after `Load` and the first paint |
| `FormClosing` | Raised before the form closes, with `CloseReason`; settable `Cancel` vetoes (`new FormClosingEventArgs(reason, cancel)` starts with it set) |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed |
| `MdiChildActivate` | Raised on an MDI container when `ActiveMdiChild` changes, to a child or to none |
| `Load` | Raised after realization, before first show — on *every* show, since the form unrealizes between them |
| `Scroll` | `EventHandler<ScrollEventArgs>`: the user moved a bar, or focus or `ScrollControlIntoView` brought a child into view; once per axis that moved |
| `Resize` / `SizeChanged` | Inherited from `Control`; on a form also raised on minimize/maximize/restore |
| `Move` / `LocationChanged` | Inherited from `Control`; on a form also raised while the user drags the window |
| `ResizeBegin` / `ResizeEnd` | Raised when the user grabs the window's frame to move or resize it, and when the user releases it (Win32; GTK on X11, inferred from the held pointer button; macOS from the window delegate, not yet run on a Mac) |

Methods:

| Method | Description |
|---|---|
| `Activate()` | Brings the shown window to the front and gives it focus (`SetForegroundWindow`, `gtk_window_present`, `makeKeyAndOrderFront:`) |
| `ActivateMdiChild(Form?)` | Activates a shown child of this container |
| `Close()` | Closes the form as the native close button would, running the `FormClosing` veto first; no-op before realization. An MDI child leaves its container |
| `Dispose()` | As every control, `Form` is `IDisposable`, so `using (var dialog = new AboutBox())` works: it closes the native window of a modeless form, without the `FormClosing` veto, and disposes its controls; a modal one has already unrealized when `ShowDialog` returns, and disposing it while it still runs modally does nothing |
| `Hide()` | `Visible = false`; the form stays realized |
| `LayoutMdi(MdiLayout)` | Cascades, tiles side by side (`TileVertical`) or stacked (`TileHorizontal`), or lines up the minimized children (`ArrangeIcons`) |
| `PerformAutoScale()` | Scales the form and its controls by `AutoScaleFactor` now and adopts the current dimensions. Runs by itself before the form is first realized; call it after adding a designed control tree at run time |
| `SetDesktopLocation(x, y)` / `SetDesktopBounds(x, y, width, height)` | Places the form in its screen's working area |
| `CenterToScreen()` / `CenterToParent()` | `protected`: centers the form in its screen's working area / over its `Owner` (without one, the working area) |
| `AddOwnedForm(Form?)` / `RemoveOwnedForm(Form?)` | Sets this form as the other's `Owner` / clears it when this form is the owner |
| `ShowWithoutActivation` | `protected virtual bool`, `false`: override to `true` and the window shows without taking the focus (Win32 `SW_SHOWNOACTIVATE`, GTK `gtk_window_set_focus_on_map`, Cocoa `orderFront:`) |
| `OnLoad` / `OnShown` / `OnActivated` / `OnDeactivate` / `OnFormClosing` / `OnFormClosed` / `OnResize` / `OnSizeChanged` | `protected virtual` raisers for subclasses, one per event above |
| `OnClosing(CancelEventArgs)` / `OnClosed(EventArgs)` | `protected virtual`, empty: called just before `OnFormClosing` (with the same arguments, so `Cancel` keeps the form open) and `OnFormClosed`, as Windows Forms calls the overrides of its obsolete `Closing`/`Closed` events |
| `SetIcon(int, int, ReadOnlySpan<int>)` | Replaces the caption/taskbar icon from 32-bit ARGB pixels |
| `Show()` | Shows the form modelessly and returns immediately. Throws without a running message loop |
| `ScrollControlIntoView(Control?)` / `SetAutoScrollMargin(int, int)` | As on [`Panel`](panel.md); `protected virtual ScrollToControl(Control)` decides where a focused child is scrolled to |
| `GetScrollState(int)` / `SetScrollState(int, bool)` / `AdjustFormScrollbars(bool)` | Protected, as on [`Panel`](panel.md) |
| `static FromWindowPeer(IWindowPeer?)` | The open form whose window is the given peer, or `null`. For a backend that receives an owner peer (a message box) and needs the form, without reflection |
| `ValidateChildren()` / `ValidateChildren(ValidationConstraints)` | Validates the form's controls in tab order, each container's controls before the container, whatever `AutoValidate` says; every control is validated even after one fails, and the focus stays. `Selectable` (the default) skips labels, panels and group boxes; `Enabled`, `Visible`, `TabStop` skip what they say; `ImmediateChildren` does not descend. Returns whether all are valid |
| `Validate()` / `Validate(bool checkAutoValidate)` | Validates the focused control (or the one still waiting) and its containers; `true` skips it when its container is `Disable`. A failure under `EnablePreventFocusChange` keeps the focus on it. Returns whether it is valid |
| `ShowDialog(IWin32Window? owner = null)` | Shows the form modally, blocks until it closes, returns `DialogResult` (`Cancel` when closed without a verdict). The owner is any `IWin32Window`, as in Windows Forms: a control stands for its top-level form, another window for the open form with its `Handle`. Throws without a running message loop |
| `Show(IWin32Window? owner)` | Shows the form modelessly with the owner's top-level form as its `Owner`; throws for the form itself, a form it owns, or a form already shown |

## Differences from System.Windows.Forms.Form

- **A form with `TopLevel` off has no caption or frame**, whatever its `FormBorderStyle`: Windows Forms draws a child window's caption for a bordered one. Its Tab key cycles within it, as in an MDI child, and adding a top-level form to a control is not refused.
- **`StartPosition` defaults to `Manual`**, not `WindowsDefaultLocation` (see window management above); the import writes `WindowsDefaultLocation` out for a form that leaves it unset.
- **No `AllowTransparency`, `MenuStart` or `MenuComplete`.** A backend makes the window translucent whenever `Opacity` or `TransparencyKey` asks for it, and the `MainMenu` whose native menu loop raised the menu events becomes a `MenuStrip` on import (`MenuActivate`/`MenuDeactivate`); the import drops the three.
- **`Size` is the client size, and equals `ClientSize`.** WinForms counts the frame in `Size`; here the frame is the platform's (a GTK window manager's decorations are not measurable before the window maps), so the form is sized by what it holds. A port that set `Size` to fit its content gets that content back unclipped; one that compensated for the frame by hand gets a window a frame larger.
- **An owned form never has a taskbar button**, whatever `ShowInTaskbar` says. WinForms gives it one; here that would also give every floating pane and dialog a button.
- **Chrome members a platform lacks are kept and ignored.** `HelpButton`, `SizeGripStyle`, `TransparencyKey`, `MaximizedBounds` and the frame colours act on Win32 only; [backends.md](../backends.md#window-chrome-and-window-notices) lists each platform's support.
- **`Load` fires on every show**, because the form unrealizes between shows (WinForms fires it once per handle creation — effectively the same rule, but handles die more often here).
- **`AutoScaleMode` defaults to `None`**, as on a WinForms form created in code. A WinForms designer
  writes `Font` with its own `AutoScaleDimensions`, and that works the same here. There is no
  rescale on a move to a monitor of another DPI yet.
- **`RightToLeftLayout` mirrors the client area, not the title bar.** The toolkit places the children
  mirrored itself on every backend; the caption keeps the arrangement the window manager gives it
  (WinForms' `WS_EX_LAYOUTRTL` mirrors both on Windows).
- **The scroll bars are toolkit controls** rather than the window's own `WS_HSCROLL`/`WS_VSCROLL`. `Scroll` is
  also raised for the wheel and when focus brings a child into view.
- **MDI is a non-goal** (see Notes).
- **MDI children are drawn by the toolkit** on every platform, including Win32, instead of living in a native
  `MDICLIENT`: the menu bar is owner-drawn (there is no `HMENU` for `DefFrameProc` to put a maximized child's
  buttons on), and one implementation keeps the same MDI application identical on Win32, GTK and Cocoa. Menu
  merging appends the child's top-level items (`MergeAction.Append`); the other merge actions arrive with the
  general menu-merge engine. There is no "More Windows…" dialog: the window list shows every child.

## Notes

**Realization.** A `Form` is plain managed state until `Application.Run`, `Show` or `ShowDialog`; set title, bounds, window-management properties and children in any order beforehand and they flush into the native window at realization. The whole child tree realizes depth-first — nesting under `Panel`/`GroupBox`/`TabPage` works (see [control.md](control.md)).

**Theming.** The window is fully native (an HWND on Win32, a `GtkWindow` on GTK), so the frame, title bar and background are the platform's own — nothing to configure.

**Platform limits, honestly.** GTK treats `MinimizeBox`/`MaximizeBox` as advisory and lets the window manager decide the frame `FormBorderStyle` requests; `Opacity` on Linux needs a compositing window manager. Win32 applies all of these directly.

**Testing.** Headless: `Application.Run(form, new HeadlessBackend())` returns immediately; assert against the recorded window peer (title, children, shown, border style, state) and raise its `CloseRequested`/`Closed`/`BoundsChangedByUser`/`WindowStateChanged` to test the veto and write-back — see `NativeForms.Tests/RealizationTests.cs`, `FormPolishTests.cs` and `ModalTests.cs`.
