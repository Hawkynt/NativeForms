# Backends: what differs, and what it looks like

One `Control` tree, three native implementations. This page is the honest account of where they
diverge — because they do, and a toolkit that claims otherwise is hiding something you will find on
the day you ship.

The screenshots are the same gallery, the same page, taken by the same walkthrough on each platform:
`dotnet run --project NativeForms.Demo -- --shoot <dir>` writes one PNG per page using each backend's
own in-process capture. Nothing is staged, and nothing is a mock-up.

## At a glance

|                                           | **GTK 3** (Linux)             | **Win32** (Windows)                      | **Cocoa** (macOS)                                                                                                                            |
| ----------------------------------------- | ----------------------------- | ---------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------- |
| Status                                    | Complete                      | Complete                                 | **Under construction**                                                                                                                       |
| Owner-drawn painting                      | Cairo                         | GDI, GDI+ for anti-aliased shapes        | CoreGraphics                                                                                                                                 |
| Text measurement & drawing                | Pango                         | GDI, DirectWrite for colour glyphs       | CoreText                                                                                                                                     |
| Native widget promotion (§12)             | 9 controls                    | 9 controls                               | 9 controls; a slider keeps no step sizes and a drop-down opens modally                                                                       |
| Colour emoji in owner-drawn text          | via Pango                     | via Direct2D/DirectWrite                 | via CoreText                                                                                                                                 |
| Accessibility                             | ATK                           | MSAA, borrowed from a shadow control     | NSAccessibility                                                                                                                              |
| Mouse & keyboard                          | complete                      | complete                                 | press, drag, wheel, keys, focus; CI witnesses posted clicks toggling and focusing controls and posted keys reaching editors, hover only wired |
| Dialogs (message box, file, colour, font) | complete                      | complete                                 | all four native (`NSAlert`, `NSOpen`/`NSSavePanel`, `NSColorPanel`, `NSFontPanel`); the two panels have no Cancel, so cancelling is inferred |
| Drag files out to the OS                  | `text/uri-list`, verified     | shell drag, needs `[STAThread]`          | `NSDraggingSession`, not verified                                                                                                            |
| Virtual files out (`VirtualFile[]`)       | XDS + URI list, verified      | descriptors + `IStream`, verified        | file promises; delegate tested, drag not verified                                                                                            |
| Drops in                                  | final drop, file URIs         | OLE `IDropTarget`: hover + virtual files | final drop, file URLs + file promises (promises not verified)                                                                                |
| CI verification                           | autopilot, 160 checks, gating | 16-page shoot + real `SendInput`, gating | 16-page shoot + `NSEvent`s posted into the application's own queue (no Accessibility grant needed), reporting                                 |

## Runtimes

The packages are libraries, so they build for every runtime a consumer may still be on; the demo,
the designer and the probes are applications and target the newest .NET only.

| Package                              | Target frameworks                                                                 | Runs on                                                                 |
| ------------------------------------ | --------------------------------------------------------------------------------- | ----------------------------------------------------------------------- |
| `Hawkynt.NativeForms` (core), `.Flags` | net11.0 – net5.0, netcoreapp3.1, netstandard2.1, netstandard2.0, net47, net45    | .NET Framework 4.5+, .NET Core 3.1, .NET 5 – 11, any .NET Standard 2.0 host |
| `.WinForms`, `.Charting`, `.Diagrams`, `.Charting.WinForms`, `.Diagrams.WinForms`, `.FastColoredTextBox` | the same                                               | the same; painting and charts need a backend below                      |
| `Hawkynt.NativeForms.Backends.Windows` | the same                                                                        | Windows: .NET Framework 4.5+ and .NET Core 3.1 / .NET 5+                |
| `Hawkynt.NativeForms.Backends.Gtk`     | the same                                                                        | Linux (GTK 3): .NET Core 3.1 / .NET 5+, and Mono for the .NET Framework assets |
| `Hawkynt.NativeForms.Backends.MacOS`   | the same without .NET Framework                                                 | macOS: .NET Core 3.1 / .NET 5+ — no .NET Framework runs on macOS        |

What changes between them is how the toolkit reaches the platform, never what it does:

- **Native callbacks.** From .NET 5 a callback is an `[UnmanagedCallersOnly]` method handed over by
  address: no delegate, nothing to keep alive. Before that the same method is wrapped in a delegate
  of the same signature and calling convention, `Marshal.GetFunctionPointerForDelegate` makes the
  thunk, and the delegate is held for the life of the process. The `NativeForms.DownLevel.Generators`
  analyzer writes both forms from the one method.
- **P/Invoke.** `[LibraryImport]` from .NET 8; before that (.NET 7 included, whose generator cannot
  marshal `in Guid`) the same declarations compile to `[DllImport]` with the identical native
  signature (UTF-8 strings are encoded and pinned by hand).
- **Interfaces.** The backend and drawing interfaces give optional members a default body from
  .NET Core 3.0 and .NET Standard 2.1. Before that they are abstract and the analyzer gives each
  implementing class the same default, so a custom backend or `IGraphics` must be `partial` there.
- **BCL surface.** Below .NET 10 the missing APIs come from
  [FrameworkExtensions.Backports](https://www.nuget.org/packages/FrameworkExtensions.Backports);
  .NET 10 and 11 consumers carry no extra dependency.
- **Trimming and Native AOT.** Every package is marked AOT-compatible from .NET 7, and CI publishes
  a consumer of all of them with Native AOT, warnings as errors, and runs it on each platform.

Three members are narrower on older runtimes: `MaskedTextBox.ValidatingType` takes only the types it knows by name
below .NET 8 (`IParsable<T>` covers `string` only from there), file dialogs hand back a symbolic link itself instead of
its target below .NET 6, and `SystemColors.UseAlternativeColorSet` of `.WinForms` needs .NET 9.

.NET Framework 3.5 and 4.0 are not supported: the public API is built on `IReadOnlyList<T>` and
`IReadOnlyCollection<T>`, which those runtimes lack.

## Side by side

Every page of the gallery, left to right: GTK 3, Win32, Cocoa. Nothing is scaled — each panel is that
backend's own capture at its own pixels, padded to a common height — so a control that comes out a
different width is one the platform measured differently rather than one a resize moved. The GTK
window is the largest of the three, which is why its column shows more of whatever fills the space it
is given.

### Basics

![The Basics page on all three backends](screenshots/backends/00-basics.png)

The mnemonic's underline is drawn on macOS and on neither of the other two. GTK and Windows hide it
until Alt is held, which is their desktops' convention; this one has no such convention and no
message that reports the modifier, so the line is simply drawn.

The last row of that group is the exception, and it is the same on all three. A label carrying an
image cannot stay on a platform static — none of the three renders a bitmap and a caption in one
widget — so it is painted instead, which is why its underline shows everywhere the widget's does not.

### Input

![The Input page on all three backends](screenshots/backends/01-input.png)

GTK and Windows both show the multiline placeholder now; macOS does not. No platform offers one —
`EM_SETCUEBANNER` is a single-line message a multiline `EDIT` ignores and `NSTextView` carries none at
all — so each backend paints it over the empty editor after the widget's own draw. Cocoa has not been
wired for it yet.

The standalone scroll bars are the page's other tell, and the cause is still open. Their windows are
the full size the control asked for, measured off the widget on the runner itself, so what is missing
happens between the bar and the PNG: either Windows 11 drawing a themed scroll bar as a hairline rail
until the pointer is over it — and nothing hovers during a capture — or the `PrintWindow` route not
reaching a stock `SCROLLBAR` through `WM_PRINTCLIENT`. The multiline `EDIT` above them draws its own
scroll bar in full, unhovered, through the same capture, which argues against both. Do not read these
two panels as a rendering defect until one of the two is proven.

### Lists

![The Lists page on all three backends](screenshots/backends/02-lists.png)

### Grid

![The Grid page on all three backends](screenshots/backends/03-grid.png)

### Layout

![The Layout page on all three backends](screenshots/backends/04-layout.png)

### Dock

![The Dock page on all three backends](screenshots/backends/05-dock.png)

### Pickers

![The Pickers page on all three backends](screenshots/backends/06-pickers.png)

### Ribbon

![The Ribbon page on all three backends](screenshots/backends/07-ribbon.png)

### Calendar

![The Calendar page on all three backends](screenshots/backends/08-calendar.png)

### Menus

![The Menus page on all three backends](screenshots/backends/09-menus.png)

No menu is open in any of the three, and none is missing: a menu is a borderless window of its own,
and what is photographed is the page that opens it.

### Tools

![The Tools page on all three backends](screenshots/backends/10-tools.png)

### Date/Time

![The Date and Time page on all three backends](screenshots/backends/11-datetime.png)

### Images

![The Images page on all three backends](screenshots/backends/12-images.png)

The six size modes are the one thing in the gallery that is arithmetic rather than judgement, and the
three columns agree row for row: the 150×70 source stands 70 rows tall against the top of its 150×100
box under `Normal`, the same 70 rows centred under `CenterImage`, `Zoom` and `FitToWidth`, the whole
box under `StretchImage`, and a 214-wide scale clipped to the box's width under `FitToHeight`.

### Widgets

![The Widgets page on all three backends](screenshots/backends/13-widgets.png)

### Editors

![The Editors page on all three backends](screenshots/backends/14-editors.png)

### Native

![The Native page on all three backends](screenshots/backends/15-native.png)

The promotion page reads down its three groups rather than across the three columns: the first is
realised onto the platform's own widget, the second is the owner-drawn twin carrying the same
properties, and the third is what no platform offers and the toolkit therefore paints. The group box
is the clearest tell, and the difference is between desktops rather than between the two renderings —
GTK and Win32 both break the frame around the caption, where AppKit sets the caption above a rounded
`NSBox`.

## Where the differences come from

**Chrome belongs to the platform.** The Win32 shot carries a title bar because the capture is of the
window; GTK and Cocoa capture the client area. None of that is the toolkit's doing, and none of it is
worth normalising — a window that looks foreign on its own desktop is the failure this project exists
to avoid.

**Fonts and metrics differ, so layout differs.** Each backend measures with the platform's own text
engine, so the same label is a different number of pixels wide on each. Controls that size to their
content therefore differ slightly in width between the columns above. This is deliberate: measuring
with anything other than the engine that will draw the text produces layout that is wrong everywhere
rather than consistent everywhere.

**Scroll bars, check marks and focus rings are the desktop's, not ours.** Owner-drawn controls query
`ITheme` for colours, metrics and fonts, so a check box drawn by the toolkit follows the same palette
as one drawn by the platform. The shapes are ours; the values are the desktop's.

**Native promotion changes what is drawn at all.** On GTK and Win32 nine controls realise onto real
platform widgets when nothing in their state needs the painter (PRD §12) — a `CheckBox` is a real
`GtkCheckButton` or `BUTTON`, until you give it an image no platform box draws beside its caption, at
which point it swaps to the owner-drawn twin and swaps back when you take it away. Cocoa now promotes
all nine too, on top of `Label`, `Button` and `TextBox`, which are always native there; everything
else is owner-drawn. Two of the nine keep something back on that backend, and the macOS section below
says which.

**A string too tall for the box it was given fails three different ways.** `DrawTextW` clips it,
Cairo and CoreText let it spill over whatever is underneath. A control that hands text a box smaller
than the font needs therefore looks merely cramped on one platform, mutilated on the second and
illegible on the third — which is what the `ZoomPanel`'s vertical ruler did until it stopped guessing
at a line height and started measuring one. The rule that follows is worth stating once here rather
than relearning per control: a box for text is measured, never assumed, because no backend will tell
you it did not fit.

## The runtime services

What the WinForms-shaped runtime API (`Application.DoEvents`/`Idle`, `Screen`, `SystemInformation`,
`Control.ModifierKeys`/`MouseButtons`, `Clipboard`, `SendKeys`, `Form.Activate`) asks of each backend:

| Service | Win32 | GTK 3 | macOS |
|---|---|---|---|
| `DoEvents` | `PeekMessageW` until empty | `gtk_main_iteration_do` while events are pending | the posted work, then `PumpEvents` |
| `Idle` | each time the queue empties | an idle-priority source, at most ten times a second | once each time the loop finds nothing waiting |
| Screens | `EnumDisplayMonitors` | GDK monitors and work areas | `NSScreen` frames, flipped to a top-left origin |
| Metrics | `GetSystemMetrics`, `SystemParametersInfoW` | double-click, drag and blink settings | the double-click interval |
| Desktop settings (#769) | `SM_*` and `SPI_GET*` of every `SystemInformation` member, `GetSystemMetricsForDpi`, `EnumDisplaySettingsW` orientation | `gtk-enable-animations` for the animation switches, `gtk-xft-antialias` for font smoothing, GIO's network monitor; the rest the Windows defaults | the animation switches from "Reduce motion"; the rest the Windows defaults |
| `PowerStatus` (#769) | `GetSystemPowerStatus` | the kernel's `/sys/class/power_supply` (mains `online`, battery `status`, `capacity`, `energy_now`/`power_now`); full lifetime unknown | `IOPSGetTimeRemainingEstimate`: power line and remaining time; charge unknown |
| Keys and buttons held | `GetKeyState` | the keymap's modifier state, the pointer's mask | `NSEvent` `modifierFlags`, `pressedMouseButtons` |
| Clipboard images | `CF_DIB` | `GdkPixbuf` | TIFF out, TIFF or PNG in |
| Clipboard formats | `CF_UNICODETEXT`, `CF_HDROP`, registered formats, one `OpenClipboard` (busy: retried) | `gtk_clipboard_set_with_data` with MIME targets, `x-special/gnome-copied-files`, stored by a clipboard manager | `NSPasteboard` types (UTIs), file URLs |
| Moving the pointer (`Cursor.Position`) | `SetCursorPos` | `gdk_device_warp` (Wayland compositors ignore it) | `CGWarpMouseCursorPosition` |
| Confining the pointer (`Cursor.Clip`) | `ClipCursor`, read back with `GetClipCursor` | not confined; the rectangle is kept and reads back | as GTK |
| `SendKeys` | `SendInput` | key events on the GDK queue of the active form's window | `CGEvent`s posted to the application's queue |
| Input languages | `GetKeyboardLayout`, `GetKeyboardLayoutList`, `SPI_GETDEFAULTINPUTLANG`; set with `ActivateKeyboardLayout` | the current culture; setting does nothing | as GTK |
| `Application.SetSuspendState` | `SetSuspendState` (`powrprof`) | logind's `Suspend`/`Hibernate` over the system bus, interactive (polkit may ask); `force` and `disableWakeEvent` are ignored | not supported: always `false` (sleep needs an Apple event to `loginwindow` and the Automation entitlement) |
| `ThreadException` | every window message | every signal, source, class and drag callback | every delegate, action, block and data-source callback |
| Message filters | every message the loops take from the queue | synthesized from GDK events | synthesized from `NSEvent`s |
| `WndProc` on forms and native controls | every window message | the synthesized input messages | the synthesized input messages |
| `CreateGraphics` | the window's device context (`GetDC`), drawn at once | measures; replayed over an owner-drawn control until it is invalidated | as GTK |

`dotnet run --project NativeForms.Demo -- --runtime-check <file>` uses these services from a running window and
writes one line per check. `CocoaRuntimeServicesTests` runs it on macOS in CI. What needs a person at a Mac is not
covered: real typing and pointing, horizontal scrolling, several screens.

### Drawing outside a paint

`Control.CreateGraphics` measures text on every backend with the paint surface's text engine, realized or not.
Win32 draws on the window's own device context at once, as Windows Forms does, and the next `WM_PAINT` erases it
(`IPlatformBackend.CreateWindowGraphics`). GTK 3 and Cocoa draw only inside a paint, so the backend hands out no
window surface. On an owner-drawn control the drawing is then recorded, and the control replays it over its own
painting, after `Paint`, on every repaint until it is next invalidated. A native control there (a `Form`, a `Button`)
has no paint to replay into, so its drawing is dropped and only its measuring works.

### Message filters

`Application.AddMessageFilter` sees a message before it is dispatched, and a filter that answers true
swallows it. Win32 offers the real `MSG` of every message `Run`, a modal dialog's loop and `DoEvents`
take from the queue, ahead of the toolkit's own mnemonic and help routing; a filter's changes to it are
not dispatched. GTK (a GDK event handler in front of `gtk_main_do_event`) and Cocoa (the loop, in front
of `sendEvent:`) have no window messages, so they synthesize the common input messages from their
events, packed as Windows packs them, and swallowing one drops the whole platform event:

| Message | `HWnd` | `wParam` | `lParam` | GTK 3 | Cocoa |
|---|---|---|---|---|---|
| `WM_KEYDOWN`, `WM_SYSKEYDOWN` with Alt | the focused control | the virtual key | 1, bit 29 with Alt, bit 30 on a repeat | key press | `keyDown` |
| `WM_CHAR`, `WM_SYSCHAR` with Alt | the focused control | the typed character (Control+letter its control code) | as the key | after the key, when it types one | after the key, when it types one character |
| `WM_KEYUP`, `WM_SYSKEYUP` with Alt | the focused control | the virtual key | `0xC0000001`, bit 29 with Alt | key release | `keyUp` |
| `WM_MOUSEMOVE` | the control under the pointer | `MK_*` buttons, Shift, Control | client x, y | motion | moved and dragged |
| `WM_L/R/M/XBUTTONDOWN`, `…UP` | as the move | as the move, after the event; `XBUTTON1`/`2` in the high word | client x, y | button press and release (buttons 1–3, 8, 9) | mouse down and up, `buttonNumber` 2–4 for the others |
| `WM_L/R/M/XBUTTONDBLCLK` | as the move | as the press | client x, y | `GDK_2BUTTON_PRESS`, after a first press | a press with `clickCount` 2 |
| `WM_MOUSEWHEEL`, `WM_MOUSEHWHEEL` | as the move | the delta (120 a notch) in the high word, `MK_*` in the low | screen x, y | scroll, discrete or smooth | `scrollWheel`, `scrollingDeltaY`/`X` |

Only these messages exist on GTK and Cocoa: no `WM_PAINT`, `WM_TIMER`, `WM_SETFOCUS` or posted messages.
`HWnd` is what `Control.Handle` answers for the control the message reaches (the `GtkWidget*` with the
keyboard focus, or that owns the event's window; the first responder or the hit-tested `NSView*`).
An owner-drawn control's `WndProc` gets the same packing for its own input on every backend, Win32 included
([custom-controls.md](custom-controls.md#api)). Nothing is synthesized for the filters while none is installed. A swallowed `WM_CHAR` swallows its key press too,
because one platform event carries both. During a Cocoa modal dialog only presses and keys going down
are offered. `GtkMessageFilterTests` puts real GDK events on the queue; the Cocoa column has not run on a
Mac yet.

### WndProc on forms and native controls

`WndProc(ref Message m)` and `DefWndProc(ref Message m)` are protected virtuals on every control. A form or a
native control (`TextBox`, `Button`, a promoted list, …) gets:

| | Win32 | GTK 3 | Cocoa |
|---|---|---|---|
| Messages | every message of the form's window procedure, or of the native control's subclass | the input messages above, for the control that holds the widget | the input messages above, for the control that holds the view |
| When | before the toolkit's handling of the message | after the message filters, before GTK dispatches the event | after the message filters, before AppKit sends the event |
| `base.WndProc(ref m)` | the toolkit's handling, then `DefWindowProc` or the stock control | the widget handles the event | the view handles the event |
| `DefWndProc(ref m)` | `DefWindowProc` or the stock control only, skipping the toolkit | as `base.WndProc` | as `base.WndProc` |
| Neither | the message goes no further; `m.Result` is the answer | the event is dropped | the event is dropped |

On Win32 the answer either call leaves in `m.Result`, or the one the override sets, is what the window
procedure returns. A message for a widget inside a control (the text view of a multiline box, the
client area of a form) goes to that control, with its handle in `HWnd`. On a text box the toolkit's own
key handling (the `KeyDown` seam, the context menu) runs ahead of `WndProc` on Win32. An owner-drawn
control keeps its canvas model ([custom-controls.md](custom-controls.md#api)). `WindowMessageTests`
(headless), `Win32WndProcTests` and `GtkMessageFilterTests` cover it; the Cocoa column has not run on a
Mac yet.

`NativeWindow` watches the same messages from outside: `AssignHandle(control.Handle)` puts it before the
control's `WndProc`, `base.WndProc(ref m)` passes a message on, and not calling it swallows the message.
Several can watch one control, the last one assigned first. It is released when the control's handle goes.
It creates no window of its own (no `CreateHandle`), and a handle that is not a toolkit control's gets
no messages (`NativeWindowTests`).

## Events the platform keeps

A native widget handles its own input and draws itself, so a few `Control` events cannot surface for
it. They are raised for every owner-drawn control on every backend; for a native widget (`Button`,
`Label`, `TextBox`, `RichTextBox`, `Form`, and a control promoted per §12):

| Event | GTK 3 | Win32 | Cocoa |
| --- | --- | --- | --- |
| `Paint` | not raised: the widget draws itself on `draw`, and there is no seam to draw over it | not raised: the control's `WM_PAINT` belongs to the common control | not raised: the view's `drawRect:` is AppKit's |
| `MouseDown` / `MouseUp` / `MouseClick` / `MouseWheel` / `MouseDoubleClick` | not raised: the widget consumes its presses | not raised | not raised |
| `MouseMove` / `MouseEnter` / `MouseLeave` / `MouseHover` | raised (pointer channel) | raised | raised |
| `DpiChangedBeforeParent` / `DpiChangedAfterParent` | raised on a scale-factor or `gtk-xft-dpi` change | raised on `WM_DPICHANGED` | never: AppKit works in points and the scale stays 1 |
| `SystemColorsChanged` | raised on a theme-name or dark-preference change | raised on `WM_THEMECHANGED`/`WM_SYSCOLORCHANGE`/`WM_SETTINGCHANGE` | raised on an appearance change |

Draw on an owner-drawn control (a `Panel`, or your own `OwnerDrawnControl`) when you need `Paint`.

Focus is reported by every peer, and that report is all focus-change validation (`Validating`,
`AutoValidate`, see [controls/control.md](controls/control.md#validation)) needs, so it is the same code
on every backend: Win32 takes it from `BN_`/`EN_`/`CBN_`/`LBN_SETFOCUS` and `…KILLFOCUS` and the canvas's
`WM_SETFOCUS`/`WM_KILLFOCUS`, GTK from "focus-in-event"/"focus-out-event", Cocoa from the window's
`makeFirstResponder:`. When validation keeps the focus, the form moves it back from inside the arriving
widget's notification — `SetFocus`, `gtk_widget_grab_focus` and a nested `makeFirstResponder:`, which
each platform accepts there (`GtkFocusValidationTests` runs it on real GTK). A Win32 `BUTTON` (push button,
check box, radio button) sends its two only with `BS_NOTIFY`, and then answers the second press of a fast
double click with `BN_DBLCLK` instead of a click; the peer hands that press on as an ordinary one, so each
release clicks. The form makes a focused button its default in the middle of the press that focuses it, so
`BM_SETSTYLE` changes the live window. A Win32 track bar
link label and scroll bar send no notification either, so theirs is read off `WM_SETFOCUS`/`WM_KILLFOCUS`. A GTK combo box lends the keyboard to its own open list and keeps the focus meanwhile. A macOS
button takes no focus when clicked, so its click validates the active control itself, as
`PerformClick` does.

A key that goes down on a focused platform widget takes one route on every backend (`Control.OfferWidgetKey`, #1061):
the form's or drop-down's dialog keys, the form's preview, `KeyDown`, and only then the widget. No dialog manager
runs on Win32, GTK would click a check box on Enter and move the focus in its own order, and AppKit's key-view loop
skips what the desktop's settings leave out, so none of the three can be left to answer Tab, Enter or Escape. Win32
offers `WM_KEYDOWN`/`WM_SYSKEYDOWN` from the child subclass and takes the character of a consumed key back out of the
queue, GTK offers "key-press-event" of the widget that takes the focus ahead of its class handler, and Cocoa looks at
the first responder before the event is dispatched. There the peer also ends an Enter the core left alone, which AppKit
would give to the button with Return as its key equivalent. The text boxes have a seam of their own that ends in the same
chain, and the browser keeps its keys.

The character and the release of the key follow the same way (`OfferWidgetCharacter`, `OfferWidgetKeyUp`, #1075). Win32
has a message for each. GTK and Cocoa have one event for the key and its character, so the peer raises `KeyPress` right
after `KeyDown`, with the character Windows would type (Enter `'\r'`, Backspace `'\b'`, Tab, Escape, Ctrl+letter). The
widget gets what the handlers left in `KeyChar`: on Win32 the changed `WM_CHAR`, on GTK and Cocoa the peer looks the
changed letter up in the list itself.

Before `KeyPress` the character goes to the mnemonics when the control takes none (`IsInputChar`, #1092), so it is the
core that decides about a plain letter, for native widgets and painted controls alike. A key the widget left alone comes up to the panel around it on GTK and Cocoa, which ignores it.

A focused button shows pressed while Space is down and clicks when it goes up, after the form's preview of the release and
before the button's own `KeyUp`, as in Windows Forms: the core asks the peer to (`ISpaceClickPeer`). On Win32 the `BUTTON`
gets the release at that point and clicks itself; when the form took the release, the peer ends the press without a click. GTK would click a quarter of a second after the press and
again while the key repeats, and AppKit leaves Space to the desktop's keyboard navigation setting, so there the peer does it.

A letter typed on a GTK list or closed combo box selects the next item starting with it, wrapping, as in Windows Forms. The
peer does it: GTK's own search is a window that takes the keyboard, so it is switched off (Ctrl+F included), and a closed
GTK combo box has none, no more than an AppKit pop-up button. An AppKit list keeps its own search, which also follows
several letters typed quickly.

A GTK tree view without a cursor selects its first row when it gets the focus. The list peer puts the cursor there itself
while nothing is selected, so a list with `SelectedIndex` -1 keeps it through Tab, `Focus()` and a click on another row, and
the first arrow key selects the first row (#1130).

F4 and Alt+Down open the list of a native combo box from the core, as GTK knows only Alt+Down and AppKit neither. While the
list is open its keys are the platform's, and no key events are raised for them on GTK and macOS, where the list is a window of
its own.

## The Win32 backend, specifically

It is complete, and one thing about it has to be said out loud that the other two never need to say.

**A stock control wears the desktop's font because the toolkit sends it one.** A `GtkWidget` and an
`NSTextField` are built already wearing the font the desktop is set to. A Win32 `EDIT`, `BUTTON` or
`STATIC` that is never sent `WM_SETFONT` does not fall back to it — it draws in GDI's `SYSTEM_FONT`,
the proportional raster face from Windows 3.1 — and the peer used to send one only when the
application had named a font, which almost no application does. So every native caption in the
gallery photographed in a bitmap face while the owner-drawn ones two pixels away were Segoe UI, and
the characters that face has no glyph for came out as the missing-glyph bar: "DataGridView — click
the Task header" photographed as "DataGridView I click the Task header", and every button whose
caption ended in `…` ended in a bar instead.

The two characters are the tell rather than the fault. `—` and `…` sit at 0x97 and 0x85 in cp1252, in
the block a raster font older than that code page leaves undefined, which is exactly why the `×` in
"150×70" standing between them was always right: it is at 0xD7, inside the range such a face does
define. Both were in Segoe UI all along and both were correct on GTK and on Cocoa, so it read for a
long time as a font-fallback failure somewhere in the text path — and the painter was never involved
at all. The peer now applies the theme's own font whenever the application named none, which is the
same font the painter resolves, so a caption and the string drawn beside it agree by construction.

**The placeholder needs ComCtl32 version 6, and so does half the rest of this backend.**
A greyed hint inside an `EDIT` is `EM_SETCUEBANNER`, and only ComCtl32 version 6 answers it — that
assembly re-registers the stock window classes for any thread bound to it, so the same `EDIT` is a
different implementation depending on the activation context active when it is created. By default
that is the process manifest's, and a process whose manifest has no Common-Controls dependency gets the
stock controls Windows 2000 shipped — flat buttons with a dotted focus rectangle, an etched group box,
bevelled scroll bars, dithered tracks, no cue banner, and no `SysLink` class for a `LinkLabel` to
promote onto. Every converted WinForms project looked like that (#602): it had relied on
`Application.EnableVisualStyles()`, which the importer drops.

So the backend binds version 6 itself, for any application, the way `EnableVisualStyles` does:
`CreateActCtx` over a manifest resource, then `ActivateActCtx` (`Win32CommonControls`). Two things
differ from Windows Forms. The manifest is resource 124 of the system's `shell32.dll`, which declares
exactly that dependency and has since XP; Windows Forms points at a resource in its own assembly, which
a single-file NativeAOT executable does not have as a module, and falls back to writing the manifest
into the temporary directory. And the context is activated once per thread, from the backend's
constructor and again (a no-op on the same thread) from `CreateWindow`, and never popped, rather than
around every `CreateWindowEx`: the class binding is made at creation, so one frame costs nothing per
widget. A process whose own manifest already binds version 6 — the gallery's `NativeForms.Demo/app.manifest`,
the designer's — gets the same assembly again. Where the resource cannot be used the thread keeps the
process default, which is the behaviour before. The importer also gives a converted executable without a
manifest one like the gallery's (Common-Controls 6.0, per-monitor v2 DPI awareness, the supported-OS
list), so the binding is declared at load as well.

**A multiline box shows no hint here, and is not given a drawn one.** `EM_SETCUEBANNER` is a
single-line message and a multiline `EDIT` ignores it, manifest or no manifest. GTK paints the hint
itself after the `GtkTextView`'s own draw, which is sound there because the toolkit owns that
surface's exposure; the same move on Win32 means painting into a window whose caret, selection
highlight and scroll position all belong to USER32, so the toolkit would be putting text where the
editor is about to put a caret and neither would know about the other. So the multiline placeholder
is stated as absent on this backend rather than approximated.

**The binding changes more than the hint, and the shots say what.** Every page moves: a promoted check
box, radio button and combo box arrive in the desktop's own drawing rather than in Windows 2000's, a
progress bar is a continuous run rather than a row of blocks, a track bar takes the accent-coloured
thumb, and the cue banner turns up in an editable `ComboBox`'s edit as well as in a `TextBox`. One
consequence is worth naming because it reads as a regression and is not: Windows 11 draws a themed
scroll bar as a hairline with no arrow buttons until the pointer is over it, so the gallery's
standalone `HScrollBar` and `VScrollBar` — which nothing is hovering while a capture is taken —
photograph as a thin line and a small thumb where they used to photograph as the whole classic
control. That is this desktop's scroll bar, which is the entire point.

**The painted twins draw from the same visual style** (#129). The style the desktop runs (XP's Luna,
7's Aero, 10/11's) draws every standard part of an owner-drawn control through uxtheme, opened at the
surface's own DPI. That covers the check box, radio, scroll-bar arrows/track/thumb, tree glyph, header
item, combo button, spin buttons and progress bar. A painted check box is therefore the stock one, down
to its size: Windows 11 ships the glyph at 13 px up to 120 dpi and at 20 px from 144 dpi. With styles off,
under the classic theme or with a ComCtl32 older than 6, the same parts come from
`DrawFrameControl`/`DrawEdge`, the faces Windows 2000 drew. The one exception is the classic stock check
box, which Windows draws as a fixed 13 px bitmap whatever the DPI. The painted twin scales with the
display, so at 150 % it is the larger of the two.

The parts follow the desktop's style only while the application does: with an `Application.Theme` other
than the backend's own, Core declines them before they reach uxtheme and paints them from that theme
(#425).

**Stock children see through to what is painted behind them.** A stock check box, radio button, label
or link label asks its parent for a background brush (`WM_CTLCOLOR*`). A painted surface answers by
painting itself into the child's DC, shifted and clipped to the child, and handing back a hollow
brush. The child then sits on the surface's gradient, tab body or picture rather than on a flat
`COLOR_3DFACE`. The clip is not decoration: under the classic theme those controls paint with their
parent's DC (`CS_PARENTDC`), and an unclipped surface painted over every sibling that had already
drawn. A child with a back colour of its own keeps it, and editors keep their field.

**Translucent fills are blended, because GDI will not.** A GDI solid brush has no alpha, so
`FillRect`, `Ellipse` and `RoundRect` would land a `Color.FromArgb(0x40, …)` tint as solid colour —
Cairo and Core Graphics blend it. `Win32Graphics` therefore routes a fill whose alpha is between 1 and
254 (`FillRectangle`, `FillEllipse`, `FillRoundedRectangle`) through a scratch copy of the destination:
the shape is drawn opaque onto the copy and the copy is `AlphaBlend`ed back with the colour's alpha as
a constant, so the pixels the shape covered come out as the blend and the rest blend with themselves.
The clip still applies; an alpha of 0 draws nothing; an opaque fill keeps the direct call. Strokes and
text still draw opaque on this backend.

**Curves and slants are anti-aliased through GDI+, because GDI cannot.** GDI gives every pixel full or
no coverage, so a 15 px circle or a 6 px corner comes out jagged where Cairo and Core Graphics blend
the edge. `Win32Graphics` draws ellipses, rounded rectangles, slanted lines, polygons, Bezier curves
and dashed strokes through the GDI+ flat API (`gdiplus.dll`, bound with `[LibraryImport]` like the
rest of the backend — no `System.Drawing`, nothing trim-unsafe) with `SmoothingModeAntiAlias` and
`PixelOffsetModeHalf`, so pixel (x, y) spans [x, x+1) as in Cairo. These shapes honour alpha, the
blend above is only needed for GDI's own fills. A GDI+ graphics object is created on the paint DC for
each shape and released right after it, so it always sees the current clip and viewport origin and
its pixels are flushed before the next GDI call draws over them. Rectangles, horizontal and vertical
lines and text stay on GDI, pixel-exact. GDI+ ships with every Windows since XP; should it fail to
start, the GDI drawing stays as the fallback, with hard edges, and the path primitives fall back to the
toolkit's own composition from lines and rectangles.

**A menu opened on a press survives that click's release.** A light-dismiss popup takes the mouse
capture when it shows, and losing the capture is one of the things that dismisses it. Every canvas
releases the capture on a button-up, so the release of the very press that opened a drop-down or a
context menu used to arrive at the popup, end its capture and close it — the menu stayed up only while
the button was held. A shown light-dismiss popup now keeps its capture across releases: a release
outside it (the opener's) is swallowed, as native menus do, and one inside still reaches the menu.

**A submenu opens on hover, and closing it leaves its parent open.** Only one window holds the
capture, so a cascade passes it along: the parent announces the handoff before the submenu shows
(`ExpectGrabHandoff`) and does not take the loss as a dismissal, and when the submenu closes the
parent takes the capture back (`Regrab`). Without that, the parent closed as the submenu opened, and
with the capture gone a submenu worked only while a button was held.

**A drop-down that hosts controls holds no capture.** The capture would keep every press from the hosted
windows, so `IPopupPeer.HostsControls` turns it off, and the message loop looks for a press outside the popup
instead, as Windows Forms does with a message filter. The popup is activated only when a control in it takes the
focus; the form keeps its active caption, raises no `Deactivate`, and gets the focus back when the popup hides.
GTK never gives a `GTK_WINDOW_POPUP` the keyboard, so the owner's window passes the keys on while a hosted widget
has the focus. On macOS the panel becomes the key window for that time.

**A painted surface does not paint over the native windows it hosts.** Its buffered paint is blitted
onto the window, and the children are not repainted with it, so the blit wiped them until something
else repainted them: the flicker. The surface now excludes its hosted children from the paint DC. It
does not exclude its helper windows (the accessibility shadow, a group box's stock frame): they paint
nothing and need the surface underneath them, so a blanket `WS_CLIPCHILDREN` would not do. A form
window does clip its children (`WS_CLIPCHILDREN`), so erasing it no longer wipes them either.

**What is drawn on top is what is clicked.** Every hosted child window clips its siblings
(`WS_CLIPSIBLINGS`), so an auto-hide fly-out over the docked panes, or the radios over a group frame,
are no longer overpainted by the window below them, which used to show one window while the clicks
went to another. Floating dock panes are owned by their form, so clicking the form no longer sends
them behind it.

**One window order for covering and reading.** The topmost sibling window covers the others, and UI Automation reads the
siblings from the top one down. With `ChildOrder = WindowsForms` both orders agree: the first of `Controls` is on top and is
read first (#1165). Without it the last one is on top, so the two contradict each other (#1174). Then only a child that
overlaps an earlier sibling goes above it, and all others keep the order they are read in; the container looks again when a
child comes, moves, hides or is shown. For a container with such an overlap its provider tells UI Automation the order of
`Controls` (`IRawElementProviderHwndOverride`, which gives each child window its place and leaves the rest to the window; a control that
has accessible parts of its own leaves them to Windows). A
client that walks the windows by itself still finds overlapping siblings from the top one down. Tab, arrow keys and
mnemonics go through the core and do not depend on it, nor does docking. GTK paints and reads one list from its first child
on, so there such a container holds its children in reverse to stack them, and its ATK object reports them in the order of
`Controls`: by index, in `children-changed` and in what a child says of its place. In every container a child added while it is shown is announced by the backend, because
`gtk_fixed_put` raises no `children-changed::add`, and the child at a point is the topmost one (GTK would ask from the lowest
up, #1205). macOS is alike: there the container's view answers
`accessibilityChildren` in that order.

**Text is measured at the scale it is painted at.** `MeasureText` used the screen DC's `LOGPIXELSY`, which is the system DPI. A per-monitor-aware window paints at its own monitor's DPI, so measurements and painting could disagree, and callers rescaled by hand. It now measures at the DPI `GetDpiScale()` reports, which is the `IPlatformBackend` contract.

**A measured width covers the ink.** `GetTextExtentPoint32` answers where the next character would start, and a last glyph whose ink reaches its advance or past it (`v`, `r`, any italic) painted a column further, ClearType's fringe included, so a box sized from the measurement cut it. `MeasureText` adds that overhang, read once per font and character by painting the glyph alone (ABC widths describe the outline, not what ClearType paints), so the width is at least the ink and at most a pixel past it or the advance (#427). GTK does the same from Pango's ink rectangle.

## The macOS backend, specifically

It is genuinely incomplete, and the table above says so rather than leaving you to discover it.

Working: AppKit loads, windows open, the view hierarchy builds with the toolkit's coordinates,
the event loop runs, owner-drawn painting and text render through CoreGraphics and CoreText, images
and text measurement work, the clipboard works both ways, a multiline `TextBox` is a real
`NSTextView` in an `NSScrollView`, a `NotifyIcon` is a real `NSStatusItem` in the menu bar, and the
gallery's sixteen pages all pass the walkthrough's state round-trip and layout audit.

Not verified end to end the way the Win32 backend's is: hover, which is routed into the toolkit and
cannot be watched arriving from inside the process — the paragraph on it below sets out what was ruled
out before saying so. Presses, keys and focus are — the probe posts them and reports what arrived,
which on the last run was five clicks toggling a control, seven keystrokes reaching a focused editor,
seven of those clicks moving the keyboard onto one, and two named keys arriving under the names the
key table gives them. Everything else this backend still declines is listed at the end of this
section, split into what the platform does not have and what has not been written.

An owner-drawn icon reaches the screen. It did not until now — every control that shows a picture it
draws itself, which is the toolbar buttons, the list and tree rows, the grid cells, the tab headers
and the `PictureBox`, put down a blank where the icon goes. What was missing was the conversion: the
backend kept an application's bitmap as the straight-alpha integers the core handed over, and
CoreGraphics draws a `CGImage` or nothing. It is built on the first draw and kept, because converting
costs a colour space, a bitmap context and a pass over every pixel, and doing that per frame per icon
is what a grid full of them would cost. Two details are worth stating rather than rediscovering. The
row stride is read back off the context instead of assumed: a bitmap context may pad its rows for
alignment, and tightly packed rows written into a padded buffer shear the picture diagonally. And the
flip is local — `CGContextDrawImage` lays an image out from the bottom of its rectangle upward, which
is right in CoreGraphics' coordinates and upside down in this one, so the painter mirrors the context
about the destination rectangle inside a saved state rather than flipping the context, which would
put every string on its head as well.

A disabled icon is grey here too. A control does not compute the dimming itself — it asks the bitmap
for its greyed sibling and draws that, which is how the look lives with the image rather than being
reinvented by every control that shows one — and this backend answered nothing, so the toolbar's off
button, the disabled icon label and the frozen picture box photographed in full colour on macOS while
the other two showed them grey. The sibling is built on the first disabled draw and kept, for the same
reason the `CGImage` is. It is computed from the straight-alpha pixels the core handed over rather
than from the `CGImage`, whose channels are already scaled by their own alpha — weighting those would
darken a half-transparent icon a second time. The channel weights are the ones the Cairo and GDI
backends use, so "disabled" is one grey across all three rather than each renderer's own.

A button carries its icon. That call did nothing here, which made this the one backend where an
image-bearing button showed only its caption — and the gallery's own "Click me" is one, so the
difference sat in every macOS shot of the first page. It is served rather than declined, because
neither of the other two demotes such a button either: GTK hands the icon to `gtk_button_set_image`
and places it with the button's own image position, and Win32 attaches it with `BM_SETIMAGE`.
`NSCellImagePosition` has exactly the four places GTK's has, so `TextImageRelation` maps across one for
one; overlay takes the left-hand place, which is what GTK does with it, because a caption printed over
an icon on one platform of three is a difference an application cannot design around. The nine-way
image alignment is carried and not rendered, which is what the seam already says of the other two — a
button places its image relative to its caption, and there is no second anchor to give it. The
`NSImage` is handed over and released, since the button retains it: an animated image arrives once per
frame, and the frame before goes away when the button lets go of it rather than piling up.

A button also fills the box it was given, which is the sort of defect a picture hides rather than
shows. AppKit builds an `NSButton` in `NSBezelStyleRounded`, whose height is fixed: hand it anything
taller and it draws its own height, centred, insetting the ends as well. The gallery's "Show a toast"
is laid out at 160×30 and photographed as a bezel of 148×20 floating inside those bounds, six pixels
in from each end and four down from the top, where the same button measures 160×30 on GTK and 158×28
on Win32. Nothing looks broken in the shot, because the caption stays centred in the frame the
toolkit gave and only the box under it moved — which is why this survived a page of side-by-side
captures and fell out of counting ink instead. What is taken now is `NSBezelStyleRegularSquare`,
renamed `NSBezelStyleFlexiblePush` in macOS 14 for exactly what it is: the same push button drawn to
whatever frame it has. Every button takes it rather than only the ones the fixed bezel cannot hold,
because the alternative is a control whose drawn size depends on how tall it was asked to be — the
same button two pixels shorter would jump to the other bezel and to a different inset. The same
button now measures 156×26 centred in its 160×30, against Win32's 158×28: what is left is the margin
AppKit keeps for the focus ring, which is the desktop's and not the toolkit's to spend. The probe
counts the bordered buttons carrying the bezel — 58 of 58 on the last run, the promoted check boxes
and radio buttons excluded because they are `NSButton` here too and carry no bezel at all — which is
the one part of this a capture cannot settle by itself.

The window holds the chrome the form asked for, with one refusal. Resize limits go to `setMinSize:`
and `setMaxSize:`, which constrain the frame rather than the content — the same measurement the
toolkit states its bounds in here, so the number a caller gives is the number the user drags against,
chrome included, exactly as on the other two platforms. A zero component lifts the limit: zero is
already AppKit's own minimum, and the maximum goes back to the enormous value it starts at rather than
to zero, which would pin the window shut. The minimize and maximize boxes grey their traffic lights
rather than removing them, because the lights are three and always in that order and a window missing
one reads as broken instead of as restricted; both flags are buffered, since a border-style change
rewrites the style mask and AppKit rebuilds the caption from it. `SetIcon` is not a gap here, it is a
property this desktop does not have: a window has no
icon on it — the caption shows a proxy icon only for a window standing for a file on disk,
and the only icon a running process can set is the application's own in the Dock, which is one per
process where the property is one per window, so a second form would silently replace the first
form's. There is nothing to implement and nothing being put off; an application that wants an icon on
macOS ships one in its bundle. The probe reads all of the rest back off the live window, and because
the gallery sets a minimum size of its own that line is a round trip rather than a statement of
wiring.

A native widget wears the font and the colours the application gave it. Those two calls did nothing
before, so a `Label` told to be red and bold on macOS was neither. Both are offered with
`respondsToSelector:` rather than sent, because they are `NSControl`'s and a peer whose handle is a
plain `NSView` would abort the process on an unrecognized selector instead of ignoring it. Three
details: bold and italic are traits here rather than part of a font's name, so the family is resolved
first and then converted through `NSFontManager` — asking for "Helvetica Bold" by name works for the
few families that ship one under that name and answers nothing for the rest; a background colour is
switched on as well as set, since AppKit's text widgets carry a colour they do not draw and a label is
built with `drawsBackground` off on purpose; and a button's title colour is not served at all, because
`NSButton` has no `setTextColor:` and the only way past that is an attributed title, which would then
own the font and the mnemonic too. This is implemented but not witnessed: the gallery sets no font or
colour on a native widget, so nothing in the probe's shots or its census would change if it regressed.

**A theme of the application on native widgets.** `IControlPeer.SetTheme` hands the theme (`Application.Theme`, or the
nearest `ThemeOverride`) to the widget. GTK's answer that they wear it: a GTK theme draws most faces as an image over the
background colour, and the parts inside a widget have rules of their own, so colours alone left light buttons, text views
and lists on a dark form (#1198). `GtkWidgetTheme` turns the theme's colours into one style sheet for the process, once per
set of colours, and a widget wears it by a style class; without a theme it has none and looks as the desktop says. No
setting of the desktop is touched, and GTK's own dialogs keep the desktop's look. The other backends answer no and get the
theme's colours through `SetColors`; macOS switches the light or dark appearance of the whole application instead.

On Win32 those colours reach labels, editors and lists, but a button of ComCtl32 version 6 draws its text in the visual
style's colour whatever `WM_CTLCOLOR*` says: dark captions on a dark form (#1208). While an application theme is set, the
toolkit's painter therefore draws the face of a native push button, check box, radio button and group box
(`OwnerDrawnControl.PaintWidgetFace`), and the window stays the stock one for input and screen readers. The first three ask
for it themselves (`NM_CUSTOMDRAW`); a group box does not, so its frame window is subclassed for the time of the theme.
With visual styles off the classic controls take the colours by themselves. The documented API has no dark look for the
arrow of a combo box or for scroll bars, so they keep the desktop's.

A rounded rectangle is round here too. It was square until now — the two calls forwarded to their
square siblings, which is why the toggle switch's pill, the toast, the info bar and the progress tiles
photographed with corners the other two backends do not draw. CoreGraphics has no rounded-rectangle
primitive below the path layer, so the path is built from four corner arcs:
`CGContextAddArcToPoint` is given the corner being cut and where the path goes next, and fits an arc
tangent to both, which describes the shape by the rectangle's own corners instead of by four centres
and eight angles worked out by hand. The radius is clamped to half the shorter side exactly as the
Cairo backend clamps it, so a pill asked for more radius than it can hold is a capsule on both rather
than whatever each renderer would invent.

A caption asked to be centred is centred. It was right-aligned, on every macOS run, from the one
enumeration on this platform whose values depend on the ABI rather than on the OS version: AppKit's
original `NSTextAlignment` is left, right, centre, and 10.12 renumbered it to UIKit's left, centre,
right everywhere `TARGET_ABI_USES_IOS_VALUES` holds — which is everything except 64-bit Intel. One
number for both exchanges right with centre on exactly one of the two architectures, and the wrong
one is the one nearly every Mac now is. The number is chosen by the process architecture now, the
same way the float-returning message send already chooses its entry point. Left was never affected,
which is why nothing but a screenshot was ever going to catch it: the gallery's centred label sat
hard against the right edge of its box for as long as this backend had a label at all.

The palette and the UI font are the desktop's. This backend served the shared fallback theme until
now — a Windows palette and Segoe UI at 9pt, on a desktop that has neither font nor palette. The size
is the part that did visible damage rather than the names: a point is a pixel here and 96 dpi's worth
of one on Windows, so every owner-drawn string photographed about a quarter smaller than the text
beside it in a real `NSTextField`, and a label that measures itself came out too narrow for its own
caption — measured with the theme's font, drawn by AppKit with the system's, and clipped by the
difference. The colours now come from `NSColor`'s semantic ones, the font from
`systemFontOfSize:0`, which is AppKit's way of being asked for the size it would use itself, and the
double-click interval from `NSEvent`. Four things about the reading are worth stating. Every send is
guarded by `respondsToSelector:`, because several of these colours arrived in 10.14 and an
unrecognized selector aborts the process rather than answering nil. Each colour is converted into
sRGB before its components are read, for the same reason the colour chooser converts — a semantic
colour resolves against the current appearance and has no red component until it is in a space that
has one. And every one of them leaves opaque, composited onto the window's own colour, which is what
the other two hand over and what an owner-drawn control assumes. Several of these are translucent:
`separatorColor` is a tenth of an opaque black. Filling with one of those directly comes out right
either way, because the alpha does the work at draw time — but arithmetic on one does not, and a
palette entry is arithmetic as often as it is a colour. A scrollbar's trough is the control background
half-way to the border, averaged channel by channel because no desktop publishes a trough colour of
its own; averaging against a colour whose channels are all zero gives near-black instead of a lighter
shade of the surface, and that is what every scrollbar this backend drew was painted in — `#ABABAB`
for the recess and `#9A9A9A` for the thumb against a window of `#ECECEC`, where GTK's are `#E1DEDB`
and `#CDC7C2` against `#F6F5F4`. The panels, the grid, the calendar and the code box each photographed
with a dark grey slab down one side. Composited first, the same two work out to `#E0E0E0` and
`#D4D4D4`, and dark mode follows without a second rule because the backdrop is read the same way. And
a control surface is `windowBackgroundColor`, not `controlColor`, which reads like the obvious answer
and is the wrong surface: it is the white a bezelled control fills itself with, and serving it made
every panel, page and button at rest the colour of a text field — the gallery photographed as one
sheet of white paper with an `ECECEC` tab strip laid across the top, a seam no macOS window has, and
the `ClockFace` dial, a filled ellipse in that colour over a field-coloured surface, went white on
white and left only its numbers and its hand in the shot. The other two backends already give the
window and a control surface the same value, `COLOR_BTNFACE` twice on Win32 and the theme background
twice on GTK, because a control at rest is chrome; fields stay `textBackgroundColor`, so the
distinction the seam carries — chrome against paper — is the one that survives. The
scrollbar metric stays the shared 16, which is what a legacy `NSScroller` reports anyway and what this
backend draws its own scrollbars at.

The change is served too, and the shape of the seam is the reason it was left until now. A desktop
switched into dark mode while the application is running does not send a notification here — it
changes a property, `NSApp`'s `effectiveAppearance` — so the observation is KVO, and KVO wants an
object carrying `observeValueForKeyPath:ofObject:change:context:`. That is the run-time class this
backend already builds for a button's target and a text view's delegate, for the same reason: there
is no managed instance Objective-C can message. The property is watched on the application rather
than on a window, because an appearance is one per process here and so is the theme built from it;
watching windows would raise one change three times for a form with three of them. The observation
arms itself on the first subscriber rather than in the constructor, since the backend is built before
there is an `NSApplication` to watch, and a failed attempt leaves nothing behind and is simply made
again by the next owner-drawn control that realizes. Nothing is ever taken back off: an observation
removed while the process is being torn down is a message to objects AppKit may already have let go
of, where one left in place costs a pointer and cannot misfire. The snapshot is dropped before the
event is raised, because a handler's first move is to repaint and a repaint reads the theme.

On macOS 10.14 and later, an explicit `Application.Theme` also sets `NSApp.appearance` to
Aqua or Dark Aqua according to the theme's window background. Clearing the theme, calling
`FollowSystemTheme` or leaving the application loop releases the override. Following the desktop
leaves the appearance unset so AppKit continues to report desktop changes through KVO.

Raising the event turned out to be only half of it, and the other half is the reason a first attempt
photographed identically in both appearances. A semantic `NSColor` is not a colour, it is a rule
evaluated against `NSAppearance`'s current one — which AppKit sets while a view is drawing and
nothing sets while a theme is being read. Outside a draw the rule resolves against the *default*
appearance rather than the application's, so the twelve colours came back in light mode however the
desktop was set: a Mac already in dark mode got the light palette at startup, and a live switch
raised the event, built a fresh theme and read the very same twelve values. The read now happens with
the application's own appearance made current, which is `setCurrentAppearance:` — deprecated rather
than gone, and offered with `respondsToSelector:` because its replacement,
`performAsCurrentDrawingAppearance:`, takes an Objective-C block. What was current before is put back,
since this is a thread-wide setting and a theme read has no business owning it.

This one is witnessed. The probe pushes the application into dark aqua after the last shot — after,
because an appearance is a property of the whole application and posing it earlier would photograph
half a gallery in the other mode — reads the palette on both sides of the switch, counts the changes
the toolkit was told about, and puts the appearance back. Two facts in one line, and both are needed:
the count says the observation fired, and the two colours say the snapshot behind it was actually
dropped rather than repainted from the palette the user just left.

Owner-drawn text is the colour and the weight it was asked for. Until now it was black and regular on
every page of every shot, from two independent causes that look like one. CoreText does not fill
glyphs with the context's fill colour: it uses the string's own foreground attribute, which defaults
to black, so setting the fill colour before `CTLineDraw` — which is what every other primitive here
does and what GDI and Cairo both honour — changed nothing. The syntax colouring in the gallery's code
box, the grid's coloured cells and every caption drawn in anything but the text colour arrived black.
The attributes now carry `kCTForegroundColorFromContextAttributeName`, which is the instruction to
honour the context after all. The other way round is a `CGColorRef` under
`kCTForegroundColorAttributeName`; it was not taken because it would make the attribute dictionary
vary by colour as well as by font, and would state the colour through a second colour space while
everything else on this backend states it in device RGB. And a trait is not part of a name here:
`CTFontCreateWithName` takes a family and a size, so bold and italic never reached the font at all and
a heading photographed at the weight of its body text. The face is copied with symbolic traits
instead, which asks the family for the face rather than hoping it ships one called "… Bold"; a family
that has none answers null and keeps the plain face, which is what the native-widget path does through
`NSFontManager` for the same reason.

A one-pixel frame is one pixel here, and it took a magnified crop to see that it was not. A stroke is
centred on its path, so a line of width one laid along an integer edge covers half of the pixel on
each side of it and arrives as two rows at half coverage. Half of a colour the desktop already draws
borders in at a tenth of black is nothing anybody sees, which is why the ribbon's group panels, the
grid's in-cell buttons, a `PictureBox`, a `TableLayoutPanel`'s cell rules and the outline round every
owner-drawn control read as absent rather than as faint: the border pixel measured `#E0E0E0` against
an `#ECECEC` page where GTK's measured `#CDC7C2` against `#F6F5F4`. The rectangle and the rounded
rectangle now take the same half-pixel offset the line already took, which is also where the Cairo
backend puts them — so a frame and the rules drawn beside it land on one grid instead of two. The
ellipse does not, because the Cairo backend does not either and a circle has no edge to align.

An auto-sized label shows its last word. It did not: `NSTextFieldCell` lays its title out inside a
rectangle two points narrower at each end than the frame it was given, and an auto-sized label is
given exactly its text's own width — measured with the font AppKit is about to draw it in, which is
what makes four missing points decisive rather than cosmetic. "AutoSize measures this label."
photographed as "AutoSize measures this" on every macOS run, the whole last word dropped at a word
boundary because the cell wraps what will not fit and there is only one line to wrap onto. The field's
frame is widened by the inset rather than the measurement being padded, so the number the toolkit
measured stays the number every owner-drawn control lays out with, and the caption starts where the
other two backends start it instead of two pixels further in. A bezelled field keeps its frame, since
there the inset is the border itself and moving it would draw the box somewhere the toolkit did not
put it.

Underline and strikeout are drawn rather than attributed. CoreText has an attribute for the first and
none at all for the second — strikethrough is AppKit's — so one of the two had to be a rule drawn by
hand and both are, which is what makes them share a thickness, a colour and a length. The metrics come
off the family, so the underline sits where that family's designer put it. It matches GDI, which gets
weight, slant and both lines out of one `HFONT`, and GTK, where Pango keeps weight and slant in the font
description and the two lines as attributes of the text: `GtkFontLines` holds one attribute list per
combination for painted text, labels, captions and single-line text boxes, and sets the same two
properties on the cells of the native lists and on a tag over the text of a multi-line box.

Fonts and their attribute dictionaries are cached for the process lifetime, one per face, because §4
forbids per-frame allocation on the paint path and a repaint asks for the font it asked for last time.
What is still built per call is the string, the attributed string and the line, all three of which
depend on the text. The cache never releases, which is also what lets the attribute dictionaries hold
their font without retaining it.

The colour and font choosers now answer, and the shape of the answer is worth reading before relying
on it. Both are shared modeless panels here — the platform keeps exactly one of each and shows it —
so neither has an OK, a Cancel, or any notion of being dismissed with a result. What makes them fit a
blocking call is a modal *session*: `beginModalSessionForWindow:` and `runModalSession:`, pumped until
the panel is no longer visible. `runModalForWindow:` is the obvious call and the wrong one, because it
ends when something calls `stopModal` and nothing on either panel ever does. A panel that refuses to
appear at all ends the wait immediately rather than blocking on a window nobody can see.

Cancellation is therefore inferred, not reported: each chooser answers what the user changed and nothing
if they changed nothing. The colour is compared with the one passed in, whatever its name: `Color.Black` is
the panel's black. The font is compared with what the panel held when it opened, since a font that is not
installed opens as the system font. The panel's own `panelConvertFont:` reads it; `NSFontManager`'s
`convertFont:` converts only inside `changeFont:`. Underline, strikethrough and text colour can be read inside
`changeAttributes:` only, so the panel gets a delegate of the toolkit's for the time of the dialog, which is asked
before a focused rich text box behind it; it also opens showing the effects and the colour the dialog was given. For any caller the two readings are the same outcome — a
dialog that hands back exactly what it was passed has changed nothing — but an application that
distinguishes "cancelled" from "confirmed the current value" will see the first where Windows would give it
the second. The colour comes back through sRGB rather than
raw: a colour picked from the crayon or spectrum pickers lives in whatever space that picker works in,
and asking such a colour for its red component raises rather than converting.

The macOS gallery probe opens each panel twice, once untouched and once with a change made through AppKit,
and closes it from a timer: `Cancel`, then `OK`. The font panel's underline, strikethrough and text colour are
changed through its own menu and colour well, and the answer and the count of `Apply` compared. A click by a
person is not exercised.

Hover is asked for in both places AppKit needs it asked. A window generates no mouse-moved events
until `setAcceptsMouseMovedEvents:` says so, and even then it sends `mouseMoved:` to whichever view
holds the keyboard rather than to the one under the pointer — so each canvas carries an
`NSTrackingArea` as well, in-visible-rect so it follows the view when the layout moves it and
active-always because a menu surface is never the key window. The same area is what delivers
`mouseEntered:`/`mouseExited:`, so a highlight goes out again. What the probe can show is the wiring:
it reads back off the running window whether moved events are accepted and how many views carry a
tracking area — 176 of the gallery's 487 views on the run this was last read, one per owner-drawn
canvas; the rest are AppKit's own controls, which track themselves. (Neither figure is a constant to
assert against: the total moves run to run with how much of the tab strip has realized by the time the
shutter arms, and the tracked count moves with the gallery as pages gain owner-drawn controls. What the
probe is for is the ratio staying plausible and the wiring being there at all.) What it does not show is delivery.
The probe posts a move of its own at an owner-drawn control with no children — which makes its canvas
the deepest view at its own centre, and therefore the one AppKit would hand the move to — and the
control's `MouseMove` has never fired, on any page, while a press at the same point reaches the same
canvas every time.

The check asks a sharper question about that than "did anything arrive", because several things could
account for it and only one of them is the platform's — and it has now eliminated all of the others.
It posts two moves rather than one, from outside the control to its middle, since what a tracking area
answers is a *crossing* and a lone move to a point AppKit already believes the pointer to be at is not
one. Every event it builds carries the machine's own clock instead of a timestamp of nought — routing
never cared, a press is delivered by window number and location, but anything AppKit works out by
comparing one event against the last one might, and the pointer's history is exactly that sort of
thing. When the move still reaches nothing it is posted once more with the canvas holding the
keyboard, because a window hands `mouseMoved:` to its first responder as well as to the areas that
asked for one. And the same line reports whether the application is active and whether the window is
the key one, since whether AppKit delivers a moved event to a window that is not key is not something
a header states and a runner has nothing competing for the focus.

The artifact answers all of it at once, and the answer is flat: *the application is active, the window
is the key one and accepts moved events, the canvas under the point holds the keyboard and carries a
tracking area — and neither route delivers anything.* So the earlier reading of this, that a tracking
area is driven by the window server's pointer rather than by an event handed to `sendEvent:`, was true
and not the whole of it: a synthesized mouse-moved event is not delivered on this route by any path
AppKit has, first responder included. Witnessing hover would therefore need a `CGEvent` at the HID
tap, which is exactly the route this probe gave up because macOS gates it behind an Accessibility
grant a hosted runner does not give. That is a limit of the runner rather than of the backend, and it
is where this one stops: hover stays stated as wired, the check stays in place because it costs three
posted events and would light up the moment any of that changed, and the closing line's move count
says plainly that it is nought.

A native widget hears the pointer as well, which it did not before. A canvas hears it because its
class carries the methods, and an `NSButton` is AppKit's class and can be given none — so its tracking
area is owned by a run-time object instead, which turns `mouseMoved:` and `mouseExited:` into the
peer's hover channel. That area goes on at the first subscriber rather than in the constructor: the
core subscribes to a peer's hover channel only for a control something is watching, which today means
a control with a tooltip, so a window of three hundred widgets grows a handful of tracking areas
instead of three hundred.

The tooltip is the platform's own, and arrives on the platform's own timing. An `NSView` carries a
`toolTip` and AppKit draws it when it judges the pointer has rested long enough; there is no message
that raises one now, which is what the toolkit's seam asks for. So the text is handed over once the
toolkit's own delay has elapsed and the desktop decides the moment after that — late on the hover that
asked for it, prompt on every hover after. Both other backends show it on the hover that triggered
them: GTK is asked to re-run its tooltip query at once, and the Win32 tool is registered with
`TTF_SUBCLASS` and activated. An empty text is `setToolTip:nil`, which is what the seam means by
hiding one. None of this could be reached until the paragraph above existed, because the core hands a
native widget's tip over from its hover timer and a native widget here delivered no hover at all.

Neither half is witnessed. A tip is drawn in a window of the platform's own that a capture of the
gallery's content view does not contain, and the pointer that would raise it is the one nothing posts.
What the probe reads back is the wiring: how many AppKit widgets report the pointer to
the toolkit, which in the gallery is one — the tipped button on the first page. Every other tipped
control there is owner-drawn, and an owner-drawn control is watched through its canvas instead.

The pointer changes shape, by whichever of AppKit's two routes the widget under it leaves open. There
is no message that sets a cursor on a view: a view declares the rectangles it wants a shape over
inside `resetCursorRects`, which AppKit calls when it decides they are stale — so the toolkit's wish is
parked in a map the callback reads, the same static-map-instead-of-a-closure shape every other
callback here uses, and the canvas class grows that one method beside its `drawRect:`. A widget AppKit
built has a class this backend cannot add a method to, so a native control takes the other route: a
tracking area asking for cursor updates, owned by a run-time class that answers `cursorUpdate:` by
setting the shape. That area goes on only when an application actually asks for a shape, because a
text field already puts an I-beam over itself and a rectangle laid over that unasked would take the
platform's own answer away.

Five of the toolkit's shapes have no published equivalent here and take the arrow rather than
something that merely looks close. The wait and app-starting pointers belong to the window server,
which raises one when a process stops answering, and no message asks for it; the help pointer and the
two diagonal resize arrows are not in `NSCursor`'s set at all, and a horizontal arrow over a corner
grip points the wrong way. The splitter shapes take the plain resize arrows, which is what the Win32
backend does with them for the same reason, and "move everything" takes the open hand, because that is
how this desktop says a thing can be picked up and there is no four-headed arrow to say it with. A
custom bitmap cursor is built from the same pixels the other two backends build theirs from, hotspot
passed straight through: AppKit reads it in the image's own coordinates from the top left, which is
the corner the toolkit counts from.

Nothing can witness a cursor — not for want of an Accessibility grant this time, but because a capture
is the window drawing itself while the pointer is the window server's, painted over the top of every
window on the desktop. So this is stated as wired, and the probe reads back the two things wiring
means: that the canvas class carries a `resetCursorRects` of its own rather than `NSView`'s, which the
runtime answers directly since it hands back the same method object when a subclass has overridden
nothing, and how many AppKit widgets carry the toolkit's cursor-update target. The gallery's toolbars
page puts a custom bitmap cursor on a group box, whose host view is one of ours, and on the label
inside it, which is an `NSTextField` — so each route has one to serve.

All nine of PRD §12's promotions are served. `CheckBox` and `RadioButton` become an `NSButton` in its
switch and radio types, `ProgressBar` an `NSProgressIndicator`, `GroupBox` an `NSBox` filling a plain
flipped view that holds the children on top of it — the frame and the caption come from the desktop,
and the children keep the bounds the application gave them rather than being shifted by the inset
AppKit reserves — `ListBox` an `NSTableView` in an `NSScrollView`, `LinkLabel` an `NSTextField`
carrying an attributed link, `ComboBox` an `NSPopUpButton`, `HScrollBar`/`VScrollBar` an `NSScroller`
and `TrackBar` an `NSSlider`. Grouping for radios stays in the core; AppKit's own rule is the same one
(buttons sharing a superview), so the two cannot reach different answers. So does the keyboard: the
event loop offers a focused radio button's keys to the core before AppKit sees them, as it does a text
box's, so the arrows walk the core's group and Tab the core's order (#574).

An `NSButton` in its switch and radio types is sensitive over its box and its title and nowhere else
in the frame it was given, which is this desktop's rule and not one worth standing in front of. Both
other platforms differ: a `BS_AUTOCHECKBOX` and a `GtkCheckButton` take a press anywhere in the
rectangle, and so does the owner-drawn twin, whose hit test is the client area. So a check box laid
out wider than its caption is the one place where the promoted control and the painted one answer the
same click differently — which is a real hole in "the public surface is identical either way", stated
here rather than closed by intercepting the cell's own hit test and making the widget stop behaving
like one. It is also what three of the probe's five posted clicks were falling into.

The last three each needed a decision the obvious reading gets wrong, and each keeps something back
rather than approximating it.

`NSPopUpButton`'s items are added as `NSMenuItem`s straight into its menu, not through
`addItemWithTitle:`. That call looks obvious and quietly loses data: it removes any existing item with
the same title first, so a list holding one string twice — two files called `index.html`, two people
called Chris — arrives one item short with every index after it wrong. What is *not* served the way
the seam describes is opening the list: AppKit tracks a menu in a nested event loop, so `performClick:`
does not return until the menu closes and there is no "show it and carry on". Setting `DroppedDown`
therefore blocks here where the same line returns at once on Windows. It is served that way rather
than ignored, because what the property asks for does happen.

`NSScroller` has no range model — a knob position between nothing and everything, and how much of the
track the knob covers, and that is all — so the peer keeps minimum, maximum, large change and small
change itself and projects them onto those two fractions. The reachable maximum stays
`maximum - largeChange + 1`, and the integer cannot drift, because it is recomputed from the fraction
against the same range that produced it. The scroller is asked for the legacy style: a modern overlay
scroller fades out when nothing is scrolling, which is right inside a scroll view and wrong for one an
application placed as a control. Orientation is fixed at construction, since `NSScroller` reads it off
the frame it is initialized with and never revisits it.

`NSSlider` is the one place a call is refused outright. There is no small or large change on this
platform: an arrow key moves a slider by a hundredth of its range, or from tick to tick when it has
tick marks, and neither is a number a caller sets. It could be faked by giving the slider as many tick
marks as the range has steps — and the slider would grow a row of notches nobody asked for, while the
control already models tick frequency separately. So `SetSteps` does nothing on this backend, and says
so here rather than leaving it to be discovered.

The list is the first promotion here that has to be fed rather than merely set. A table asks a data
source how many rows there are and what is in each, so this one needs a second runtime class — three
methods this time, two of them answering, one object for all lists since each call names its table — and the row strings are built once when the list is set
rather than minted inside the draw call that asks for them, which would put an allocation on the paint
path and leave its lifetime to be guessed at. Two things about it are worth stating rather than
discovering. A programmatic selection produces the same `tableViewSelectionDidChange:` a clicked one
does, unlike AppKit's target/action, so the peer suppresses its own echo; and activation is the double
click alone, because Return does not activate a row on this desktop — Finder spends it on renaming —
and inventing the gesture would be less native rather than more.

Where a promoted list is scrolled to, and which row is under a point, are the table's answers rather
than the toolkit's — a scroll view's visible rectangle is in the document's coordinates, and a control
hands its points over in its own. Both had never been called by anything: "it compiles" was all the
evidence there was. The walkthrough now asks every list on every backend, at the end of the run, and
reports the first visible row twice over — once as the scroll position, once as the row under the top
of the client area. They are the same number or the line says which two they were, which is enough to
catch a sign, an origin or a coordinate space gone wrong without inventing a rule about where an
application's list ought to be scrolled to.

The tray icon is an `NSStatusItem`, because the menu bar is where this desktop puts what Windows puts
in a notification area. The item is taken from the shared status bar when the component is built
rather than when it is first shown — the button behind it carries the icon, the tooltip and the
target, so there is nothing to buffer state into until it exists — and it starts hidden, so a
component built and never shown does not leave an icon in the user's menu bar. One press produces one
action, so a click and a double click are told apart by the click count on the event that caused it,
which is what the shell does on Windows too: both arrive, in that order. The icon is not marked as a
template image; a template is drawn as a monochrome stencil so it follows the menu bar, which is right
for a system icon and wrong for an application's own colours, and reducing them to a silhouette would
throw away what the caller chose without being asked. That icon is also the first thing this backend
turns pixels into a `CGImage` for, through a bitmap context rather than `CGImageCreate` — twelve
arguments, half of them on the stack, and Apple's AArch64 ABI packs stack arguments to their natural
size rather than a slot each, so a merely plausible signature reads the wrong bytes and answers
something that looks like an image. That conversion is now shared with the painter.

One more thing about it is ordering rather than messaging: the peer promotes the process to
`NSApplicationActivationPolicyRegular` before asking for the item. A process launched from a terminal
is `Prohibited` and owns no part of the menu bar, and the loop only promotes it when it *starts* — by
which time an application has already built its tray icon, which would have been handed over with
nowhere to be.

What the probe can say about this one is less than about the promotions, and the shape of the limit is
worth writing down because the first two attempts at it reported a false negative. The item's button
is not reachable from `[NSApp windows]` — a status item is hosted outside the application, so the
window list holds nothing for it — and reporting "missing" from that absence was a guess dressed as a
finding. The probe now asks the platform directly instead: it takes a second status item of its own,
checks whether that one comes with a button, and gives it straight back. On the runner it does, which
says status items work in that session and the toolkit's own is somewhere the window list does not
reach. What is still unwitnessed is the icon and the tooltip on the item's button, and a press on it:
an injected event carries the number of the window it is going to, and this one has no window in this
process to name.

The hyperlink has no control behind it on this desktop, only a convention: a selectable, non-editable
`NSTextField` whose string carries `NSLinkAttributeName`. That is what is served, and it buys the
platform's pointing-hand cursor, a link colour that follows the appearance and the accent without the
painter being taught either, and a field an accessibility client reads as text containing a link. Two
things about it are ours rather than the platform's. The class is a run-time subclass of `NSTextField`,
because a field lends its editing to the window's shared field editor and makes *itself* that editor's
delegate — `textView:clickedOnLink:atIndex:` therefore arrives at the field and not at anything the
field's own `setDelegate:` was handed, since that protocol does not carry the method. And AppKit has no
visited state at all, so the visited colour is computed here by the same rule the painter uses (the
link colour half of the way to the disabled text colour) applied to the platform's own colours, so the
promoted link and the painted one agree by arithmetic rather than by coincidence. Activation by Return
is the one thing lost: a non-editable field is not in the key loop, so the gesture the owner-drawn twin
serves does not reach the widget.

Colour emoji need nothing: `CTLineDraw` renders them in colour on the same path as every other
glyph, so the bell in the gallery's toggle-switch caption arrives without the second text engine the
Win32 backend has to reach for. That is worth stating because this page claimed otherwise for as long
as nobody looked at a macOS screenshot closely enough to notice.

Accessibility goes through `NSAccessibility`: a label, a help string and a role on the view. A real
AppKit control already answers for itself, so this mostly refines what the platform knows — except on
an owner-drawn canvas, which is one unlabelled rectangle of pixels to a screen reader and where it is
the only description there will ever be. A role macOS has no word for is left alone rather than
guessed at.

What a control is worth goes the same two ways (#1180). An `NSControl`'s cell is its element, with the
check state or the chosen item as value and a press to go with it, so the view is never made an element
itself: that would hide the cell and take both away. A canvas answers from the control's accessible
object: `accessibilityValue`, the range of a slider, `isAccessibilityEnabled`, and press, increment and
decrement where the control has them, which `isAccessibilitySelectorAllowed:` keeps from being offered
by a label.

A point on a control now names a place on the screen. It did not: the peers answered by adding the
widget's own frame origin to the client point, which is the point's place in its *parent*. For a
control sitting directly on the window that reads plausibly and is short by the caption's height; for
anything deeper it is wrong by every ancestor's origin, which in this gallery is a page inside a tab
control inside a form. Nothing crashed and nothing looked wrong, because the two things that ask are
both invisible in a capture — where a menu opens, and where an injected click is aimed. Both are now
asked of AppKit: the point is converted to the window's own space with `convertPoint:toView:nil`, to
the desktop with `convertPointToScreen:`, and flipped against the main display's height, which is the
same flip the loop makes in the other direction when it reads where a press landed. The client point
is measured from the far edge first on a view AppKit built, since those count from the bottom, where
every view this backend builds answers `isFlipped` and counts from the top as the toolkit does. A
widget that is not in a window yet keeps the old arithmetic rather than answering nothing: the core
maps points on controls it has realized and not yet shown.

Popups do light-dismiss. There is no pointer grab behind it — AppKit's own route to an event before
dispatch is a block, which the interop rules keep out of this assembly — so the application's event
loop makes the decision instead, offering every press to the deepest open surface first. A press
outside it is offered to the owner (which is how a menu cascade routes a click on a shallower level of
itself) and otherwise closes it, and either way it is swallowed rather than also landing on whatever
was underneath.

`RichTextBox` reads and writes real RTF, through AppKit's own parser and writer rather than the
toolkit's subset — a document arrives as attributes on the text storage instead of as the readable
text with its formatting thrown away. Bold, italic, underline, strikethrough, colour, size, alignment
and bullets all reach that storage. Two limits are worth stating rather than discovering: a style
applied with nothing selected does nothing (Windows Forms would hold it for the next characters
typed), and a selection spanning two typefaces takes the one it starts in, because walking the runs
means `enumerateAttribute:…usingBlock:` and a block is exactly the Objective-C object this backend's
interop rules keep out. Zoom goes through the enclosing scroll view's magnification, which is
absolute — the text view's own `scaleUnitSquareToSize:` multiplies whatever scale it already carries,
so an absolute factor served that way would drift with every call.

Link activation is wired, through the one shape AppKit offers: a delegate object answering
`textView:clickedOnLink:atIndex:`, built at run time the way the canvas's `drawRect:` is. It answers
yes, which is what stops AppKit opening the URL itself behind the application's back — the toolkit's
`LinkClicked` is the application's hook, so the platform must not act on the click as well. The link
arrives as an `NSURL` from AppKit's own detector and often as a plain string from a document, so both
are asked for and anything else is refused rather than read as characters. `DetectUrls` runs the
checker over the text that is already there as well as switching detection on for what is typed next,
because every document a program builds is set rather than typed and would otherwise carry no links to
click at all. The probe reports the delegate sitting on the text view; what it does not report is a
click reaching it, because a click that lands on a link is a click aimed at a run of characters and
the walkthrough aims at controls.

The class-at-construction rule no longer shows anywhere in the text box. AppKit picks between
`NSTextField`, `NSSecureTextField` and an `NSTextView` in an `NSScrollView` when the object is made, so
a box told to mask or to go multiline after realization gets the other object built and swapped into
its superview, carrying its text, frame, placeholder and flags across — the parent's child order is
kept and the core never learns that the widget it holds is a different one. The one combination with
no class behind it is a masked multiline box: AppKit's secure editing lives in the field rather than
in the text view, so the wish is kept and applied if the box ever goes back to a single line.

A maximum length is held twice over, because the two halves of that box have nothing in common here.
Neither object has a length of its own — there is no `EM_LIMITTEXT` on this platform and no
`gtk_entry_set_max_length` either — so the field is held to one by an `NSFormatter` subclass, which
its field editor consults before a keystroke is committed, and the text view by its delegate, which
AppKit asks whether an edit may go ahead and hands the range being replaced and the string replacing
it. Both refuse before the character exists rather than measuring afterwards and undoing, which would
be visible. Too-long text is truncated rather than refused outright, which is what a paste does on the
other two backends; a formatter says that by substituting the shortened string and answering no, where
no means "not as you proposed" rather than "nothing happens". `NSFormatter` is abstract, so the two
conversion methods come with it and both are the identity — a text field's object value is its string,
and a formatter that answered nothing for it would display an empty box.

That delegate is the one the link clicks arrive at as well, because a text view has one delegate and a
second one attached would silently unhook the first. It is therefore named for the text view rather
than for either job, and the probe counts it as what it is.

A button now reports its press and a text box its edit, which is where this backend was least honest:
both events existed, nothing ever raised them, and a screenshot of a gallery full of working-looking
widgets said nothing about it. The button is the easy half — an `NSControl` reports a press by sending
a selector to a target object, so it gets the `CocoaAction` target every promoted control shares. The
action carries its sender, and the one map from a view to its peer finds the button by it, so a button
cannot answer for another one and costs no target or delegate of its own (#1087). A key
equivalent sends the same action, which is what makes the default button's Return work without a
second path.

The edit is two messages for what is one fact, because a text box here is two objects. An `NSTextView`
tells its delegate `textDidChange:`; an `NSTextField` has no editor of its own — the window lends it a
shared one — and forwards the same thing to *its* delegate as `controlTextDidChange:`. Both land on
the one runtime delegate class this backend already had, which is what lets the peer attach the same
object to whichever half it currently is, including across the swap that turns one into the other.
The caret is walked back while the change is being reported: AppKit says so after the editor has moved
past what was inserted, and the seam promises where the edit *began* — the only reading that
identifies an edit, since the text alone is ambiguous whenever the typed character matches its
neighbours. That is the same compensation the Win32 peer makes for `EN_CHANGE`, and what a `GtkEntry`
reports natively.

A peer owns the one reference its view was made with. Whatever a container keeps alive by itself — the
table in a scroll view, a column, a tracking area, the frame of a group box, a window's content view — is
handed over as soon as the container has it. Disposing a peer first forgets the view, then takes its
target, delegate or data source off, removes it from its superview and releases it (#1138); a text box or a
label that swaps its view does the same with the old one. The release has to wait when the control is
disposed inside its own event: AppKit goes on using the view after the handler returned, and the handler
may have turned the loop with `DoEvents` or a dialog. So every callback that can run a handler counts
itself in `CocoaLifetime`, and what is released meanwhile goes when the count is back at zero, at the next
turn of the loop. Objects released behind a dialog that was opened from an event therefore live until that
event ends. This backend turns the loop itself, so it also puts an autorelease pool around each turn; code
that keeps an object AppKit handed out must retain it.

A key is the one of the three with nowhere to be attached. There is no class to override: a field is
edited by the window's shared field editor, an object AppKit owns, and a delegate is told about
*commands* — `insertNewline:`, `insertTab:` — rather than about keys. So the loop serves it. The
application's event pump already pulls every event before AppKit dispatches it, which is one step
earlier than any widget hears anything, so the key is offered to whichever box holds the keyboard
there and is simply not sent on if the toolkit consumed it — which is exactly what the seam means by a
handled key the native editor never sees. The box is found by the event's first responder: itself when
it is multiline, and otherwise the borrowed field editor, which carries the field it was lent to as
its delegate — the same fact the link label is built on. Keys that reach it are the set the canvas
translates, so a native editor and an owner-drawn one read a keystroke the same way.

That set is now every key rather than the arrows and the editing block, and the reason it was not
comes down to what a key code is on this platform. A Mac numbers its keys by where they are: 0x00 is
the key at the left of the home row, which is A on a US layout, Q on a French one and neither on
Dvorak — so a table from key codes to letters names the wrong letter for most of the world, and the
one this backend had listed no letters at all. Every letter and digit therefore arrived as
`Keys.None`, which is every accelerator, every mnemonic and every Ctrl-shortcut an owner-drawn control
defines: copy, paste, select-all and find all reached the toolkit as a key it had no name for. So the
named keys are read from the key code, which is layout-independent because those keys are, and
anything left over is read from `charactersIgnoringModifiers` — the layout's own answer to what the
key means — and mapped by the same arithmetic the GTK backend uses, since `Keys` is built on Win32's
virtual-key numbering and letters and digits carry their own ASCII there. The function keys are listed
one by one rather than as a range: they are contiguous on the other two platforms and here F1 is 0x7A,
F2 is 0x78 and F3 is 0x63, so a range over them would answer with whatever key sits at the arithmetic.
CI witnesses both halves of that now, and getting to the second one meant moving the probe rather than
the backend. A posted key reaching the focused editor was never in doubt — the character comes back
out of the peer — but the mapping was, because the probe drained the queue itself: its checks run from
a timer tick and the loop is not fetching events while one runs, so it made the platform's own
fetch-and-dispatch pair and every key it counted went to AppKit without passing the code that names
one. The loop is asked to take a turn instead. `CocoaBackend.PumpEvents` is that turn — the same
interception first, then `sendEvent:` — and it is public for the same reason the problem existed:
work posted into the loop runs inside it, so anything that needs what it just asked for to have
happened has to make the turn itself, and making it by hand means making the platform's half and
skipping the toolkit's.

What the probe then asks is what the toolkit *called* two keys, which no count of arriving characters
can say. Down and Home, at the first focused editor of the run. Not Tab and not Escape, which are the
two that come to mind and are both spoken for: the form's dialog-key chain takes a Tab for focus
navigation and an Escape for the cancel button before either reaches `Control.KeyDown`, so a check
watching there would see nothing and could not say whether the table or the chain was the reason.
Nothing consumes an arrow or Home, and both are named off the key code — which is the half of the
table a letter never exercises, since a letter comes from `charactersIgnoringModifiers` instead. Both
are marked handled, which is the rest of the seam's promise read back: a key the toolkit consumed is
one the native editor never sees, so nothing is typed and the caret does not move.

Focus is the window's business here, which is why it was the last of the four to arrive.
`Control.Focused` was false on macOS however the keyboard had actually moved: no peer raised the pair
of events the core adopts it from, and the two lines naming them existed only to keep the compiler
from calling them dead. AppKit reports a responder change to the responders themselves, through
`becomeFirstResponder` and `resignFirstResponder`, which are methods on the view's class — and most of
the views here are AppKit's own, which this backend cannot add a method to. What all of them share is
the window: a first responder only ever changes because something asked the window to change it,
whether that was a click, the key loop moving on, or the toolkit's own `Focus()`. So the window is
what is subclassed, and one override covers a canvas, an `NSTextField` and an `NSTableView` alike.
`NSWindow`'s own implementation is looked up once and called as a function pointer rather than sent
with `objc_msgSendSuper`, which would have to work out the receiver's superclass while the message is
in flight — and a class the runtime has swizzled underneath ours, which is what KVO builds silently,
would make that answer point back at ours and turn the call into recursion.

Three details are the difference between that working and merely looking as though it does. The
responder is read back off the window afterwards rather than taken from the argument, because the two
differ for exactly the widget that matters most: a field does not edit itself, it borrows the window's
shared field editor, so asking for the field to take the keyboard leaves an `NSTextView` holding it —
which is resolved back to the field through that editor's delegate, the same fact the key seam and the
link label are both built on. A widget the peer holds a scroll view around — a promoted list's
`NSTableView`, a multiline box's text view — is found by climbing the responder's superviews instead,
four deep and no further, because an unbounded walk climbs out of the control and finds the window's
content view, which answers for the whole form. And that walk is guarded rather than sent, because a
first responder is not always a view at all: a window answers for itself whenever nothing else holds
the keyboard, which is where every form starts and where AppKit parks the responder while it takes an
editor apart — and `NSWindow` has no `superview`, so asking it for one aborts the process rather than
answering nil.

The last of it is the nesting, which goes deeper than it looks and is why the report is made from the
outermost turn only. Moving the keyboard off a field runs the whole of AppKit's end-of-editing dance:
the text view resigns, which posts a notification, which has the field end its cell's editing, which
takes the field editor out of the view hierarchy, which asks the window to end editing for it, which
moves the responder again. One call from the toolkit therefore arrives four deep, each inner turn with
the responder somewhere between the two states a user would recognise. Waiting for the outermost turn
reports the one that settled, and — the part that matters more — keeps the toolkit's own handlers,
which repaint and may move focus again, out of the middle of a transition the platform has not
finished making. What is read there is the window's own account rather than the argument or the return
value: `makeFirstResponder:` answers NO when whatever holds the keyboard refuses to give it up and
installs something other than what it was asked for when the target edits through a borrowed editor, so
only the window is right in both cases and a refusal simply reads as no change.

`Focus()` was the other half, and it was wrong in a way nothing could show. It sent
`becomeFirstResponder` to the widget — the message AppKit sends a view to *tell* it the keyboard has
arrived, not the one that moves it. The window's responder did not change, keys carried on going where
they were going, and the only thing that moved was a return value nobody read. It goes to the window
now, which is also where the change is heard from, so a programmatic focus and a clicked one report
identically.

One difference from the other two backends is worth stating rather than discovering. A window losing
key status does not resign its first responder here, so a form whose application goes to the
background keeps its focused control, where Win32 sends that control `WM_KILLFOCUS`. That is this
desktop's model — the keyboard is still aimed at that view and goes back to it when the window is key
again — and following Win32 would mean raising a loss the platform has not had.

This one is witnessed. The probe's click on a text box is now asked what it did to the keyboard as
well as what it did to the text: the toolkit's own `GotFocus` is counted and `Control.Focused` read
back, and both are required, because the flag alone would also be satisfied by a box that was already
focused before the press. The keystroke that follows is gated on the answer rather than posted
regardless, which is what this backend alone used to do — the gate would otherwise have skipped every
keystroke on the one platform the injector was built for. A miss names the window's first responder
rather than only reporting a miss, since "the control does not report itself focused" reads the same
whether the press landed elsewhere, whether the widget declined the keyboard, or whether it took it
and the toolkit did not hear.

The probe reports all of this the way it reports the tracking areas and the cursor targets: read back
off the running window rather than claimed. The button figure is a pair, and has to be — a push
button, a check box and a radio button are all `NSButton` here, and the promoted two were wired long
before the plain one was, so only "every `NSButton` in the window has the toolkit's target" says
anything about the one that was missing. The two editor figures are counted apart because they are
two different objects with two different change messages, and either of them at zero is the
regression this line exists to catch. Delivery is no longer only wiring here: the closing line of the
same log counts the posted clicks that toggled a control and the posted keys that reached a focused
editor. All five of the check boxes the walkthrough aims at now toggle, and all seven keystrokes
arrive. Three of the five used to report nothing, and the three were exactly the three given more
width than their captions need: the press was aimed at the geometric centre of the control, which on
those three is empty space to the right of the caption, and the paragraph above says why an
`NSButton` treats that space as none of its own. Nothing about the coordinate was wrong — the probe
now also names the view AppKit hit-tests at the point, and on all three it was the button itself, so
a wrong screen point, a wrong window number and an overlapping sibling were ruled out rather than
argued away. The press is aimed at the box glyph instead, which is where a person clicks and the one
point all three backends accept.

`Form.ShowDialog` blocks. It did not: `RunModal` showed the window and returned, so a caller had
`DialogResult.Cancel` before the user had seen the dialog and the core disposed the peer tree
underneath them — a defect no capture could show, because the window it photographs is the one that
was never waited for. What serves it is the same modal *session* the colour and font panels are run
with, and for a sharper reason here. `runModalForWindow:` is the obvious call and wrong twice: it does
not come back until something calls `stopModal`, and a form closing does not stop a modal it knows
nothing about — and while it is inside, this application's loop is not, so the queue that carries
timer ticks and cross-thread work would stop being drained for as long as the dialog was open. The
session is the shape that lets the pumping stay in the toolkit's own loop, and that loop drains the
queue on every turn, which is what a dialog with a timer in it needs.

Timer ticks have a queue of their own beside the posted work, because `WM_TIMER` differs from a posted message in two
ways an application relies on: one tick of a timer waits at most, and input goes first. All ticks a busy loop missed used
to run at once, ahead of the keys already waiting, so a handler that moved the focus sent an earlier Enter to the next
button as well (#1094). A turn now runs one tick of every timer that is due, and only once no key and no mouse button
waits; in a modal session the session has dispatched those by then. Pointer moves and scrolling do not hold a tick back.

Three things end it, and the order they are asked in is the design. A window closed by the core sets a
flag; a window closed by its own red button sets nothing, because there is no window delegate on this
backend, so `isVisible` is asked as well — a dialog dismissed by the user would otherwise hang the
application. Quitting ends it too, so a session cannot outlive what owns it. There is no timer bound
on top of that: a dialog that waits a long time is a dialog working, and a modal that cancelled itself
after some invented interval would be a far stranger bug than the one being fixed.

Two things come with it. A window is no longer released when it is closed — a window built this way
frees itself on `close`, which is right for one AppKit owns and wrong for one a peer holds a pointer
to, since the core closes a modal form and *then* disposes its peer tree — and `Close` runs once, for
the same reason. And the owner is not disabled, which is not a gap: Windows greys the owner out, where
AppKit withholds events from every other window through the session itself, without any of them being
told.

What the session does not do is let the loop see the events. `runModalSession:` fetches and dispatches
them itself, restricted to the modal window, so the two interceptions the loop makes — a popup's light
dismiss and the text box's key seam — did not run inside a dialog, and a menu opened from one was
never offered the press that should close it: the press went straight to whatever sat behind the menu,
and the menu stayed up.

It is offered now, and the shape of the offer is the point. The two named ways around this were
re-implementing modality by hand and making every popup a child window of the dialog, and both replace
the platform's own rule with one of ours. What the modal pump does instead is *look* at the head of the
queue without taking it — `nextEventMatchingMask:` with `dequeue:NO` — hand it to the same
interception the main loop uses, and take it out only if the toolkit consumed it. Everything the
toolkit does not want is left exactly where the session expects to find it, in the order it was in, so
modality stays AppKit's; and there is still one method deciding what the toolkit stands ahead of,
which is what keeps the dialog and the main loop from drifting apart.

What makes looking at the head of the queue enough is the mask. The first attempt asked for any event
and stopped at the first one the toolkit did not want, on the reasoning that the session would
dispatch it and the one behind would become the head — and the probe caught it: the first thing in
front of a press is the pointer moving to where it is about to press, so the peek stopped on the move
every time and the press behind it went to the session unseen. Asking only for the four types the
toolkit can consume — a left, right or other mouse press, and a key going down — skips everything
else without disturbing it, which is exactly what an `NSButton`'s own tracking loop does while it
waits for a release.

A popup inside a dialog needed one more thing, and the platform had it. A session withholds events
from every window but the modal one, so a press *outside* the popup reached the toolkit — the pump
sees the whole queue — and a press *inside* it did not, because the session declined to dispatch it
and the toolkit had no reason to swallow it. Light dismiss worked; picking an item out of a menu
opened inside a dialog did not, which made a dialog carrying a combo box or a context menu something
an application could put up and nobody could use.

The route taken is not the reparenting this page used to name as the untried one. Making every popup a
child window of the dialog would have the toolkit rearranging window hierarchies to work around a rule
of the platform's, and would have to be undone when the dialog closes. A panel is the platform's own
exception to that rule: `NSPanel` answers `worksWhenModal`, and a panel that answers YES receives
keyboard and mouse events while something else is modal. It is how the font and colour panels keep
working during a modal session, and it is set rather than worked around — so a toolkit popup is an
`NSPanel` here, and nothing about modality has been reimplemented.

One thing comes with the class and has to be turned back off. An `NSPanel` hides itself when the
application is deactivated where an `NSWindow` does not, and a menu that vanished because another
application took the focus would be a behaviour neither of the other two backends has — both keep
their popups up — so `hidesOnDeactivate` is set to NO.

This one is witnessed. The probe puts a real form up modally at the end of its run, with a `Timer` set
to close it, and reports how long `ShowDialog` took and what it answered. That is two claims in one
line, and the second is the interesting one: the tick comes home through the queue the loop drains, so
a modal that pumped only AppKit's own session would never see it and the dialog would never come
down — which is the failure an application would hit the first time anything ticked while a dialog was
open. It runs on macOS alone, because a check whose failure mode is a wait belongs in the job that is
bounded at three minutes and advisory rather than in the gating Windows one, which has no step timeout
at all.

The popup inside it is witnessed the same way, and it takes a visit per gesture to arrange. The
dialog's timer opens a context menu on the first tick, posts a press on its first row on the second,
reads whether the item's `Click` fired on the third and opens the menu again, posts a press at a corner
of the dialog on the fourth and reads the menu's own `IsOpen` on the fifth — a tick each, because every
press has to be delivered by the modal pump and the modal pump is not turning while a tick is inside
it. The log says which of the five it got to, so a run that never opened the menu cannot be read as one
that dismissed it.

Two details make the aim answerable rather than approximate. The press goes at the middle of the first
row, which the drop-down's own layout defines — a one-pixel border above it and the theme's row height
for the row — so a miss cannot be a press that landed on the border. And the injector now aims at
whichever window is under the point rather than at the run's target window: a posted `NSEvent` names
the window it is going to and AppKit routes it there without consulting the geometry, so a press aimed
at a menu but addressed to the dialog behind it is delivered to the dialog. That was invisible for as
long as nothing overlapped — every gallery page has one window under every point — and it is the whole
question the moment a popup is open. The window is found by hit-testing each of the application's
content views, which needs no struct-returning message send, and ties are broken by `orderedIndex`, so
the menu standing over the dialog takes the press.

A label carries a picture and underlines its mnemonic, which are the last two calls on this backend
that did nothing. Neither is a new idea: the other two do not draw an icon beside a caption either, so
what "a label with an image" means on all three is a label with an image and *no* text, at which point
GTK swaps its `GtkLabel` for a `GtkImage` and Win32 builds an `SS_BITMAP` static. This one swaps its
field for an `NSImageView`, on the same condition and with the same consequence: a captioned label
keeps its caption and does not render the picture. The bitmap is drawn at the size it was handed over
rather than scaled to the label's bounds, because that is what the other two do and a scaled icon
would be the same picture at a different size on one platform of three.

The mnemonic is why this one was put off, and the reason was real. An `NSTextField` has no notion of
one, so the only route is an attributed value — and an attributed value is what the cell draws with,
in full: a property it carries no attribute for is a property that silently stops working the moment a
caption has an ampersand in it. So the font, the text colour and the alignment are read off the widget
and written back into the string, and setting either of the first two rebuilds it. The parsing is
Windows Forms' own and matches what the other two translate to their platforms: `&x` underlines `x`,
`&&` is one literal ampersand, only the first mark counts, and a trailing ampersand marks nothing.

One visible difference is worth stating rather than discovering in a side-by-side. GTK and Win32 both
hide the underline until the Alt key is held, which is their desktops' convention; this desktop has no
such convention and no message that reports the modifier, so the line is simply drawn. The gallery's
Basics page now carries all of it — a label with a mnemonic, one with `UseMnemonic` off showing the
ampersand literally, and one that is nothing but a picture — which is what makes a regression here
something a screenshot would show.

Injected input no longer goes through the window server, and that is why there is any at all. The
probe used to post a `CGEvent` at the HID tap, which is the truer gesture and unusable here: macOS
gates synthetic input behind the Accessibility permission, a hosted runner grants none, and a post
from an untrusted process is accepted and silently dropped. `AXIsProcessTrusted` answered yes on that
runner as well, so the probe could not even tell a skip from a failure — every run reported no clicks
and no keystrokes with no way to say which. What needs no grant is the application's own queue:
`+[NSEvent keyEventWithType:…]` and `+[NSEvent mouseEventWithType:…]` build the event,
`[NSApp postEvent:atStart:]` puts it in, and it comes back out of
`nextEventMatchingMask:untilDate:inMode:dequeue:` — the same call the toolkit's loop pulls with. What
that gives up is the window server and the process boundary. What it keeps is what the check was ever
about: the event is dispatched with `sendEvent:`, so the window hit-tests it, the view under the point
receives it, the first responder takes the key, and the toolkit hears about it or does not.

Two things about building one are worth writing down rather than rediscovering. The key constructor
takes ten arguments, and on Apple's AArch64 ABI the receiver, the selector and six of them fill the
integer registers while the point and the timestamp go in the floating ones — so the key code, a
`short` and the last argument, lands on the stack packed to its own size rather than in a slot of its
own. A signature that merely looks right reads the wrong bytes and answers something plausible, which
is why the probe builds one event and reads its key code and characters back before anything trusts
the path, and prints what it read. The mouse constructor's pressure is a `float` and not a `double`,
which is the same hazard in miniature. The character is handed over twice, as a key code and as a
string, because AppKit's text input re-derives the letter from the key code and the layout on some
routes and reads the string on others — and a key code that disagreed with its string would insert
whichever the field happened to consult.

The queue is also drained by the probe rather than by the loop, and it has to be: the checks run from
a timer tick, a tick is work the loop posted to itself, and the loop is not fetching events for as
long as one is running. So the injector makes the same fetch-and-dispatch pair the loop makes. The
shutter's own settling is kept separate from that and stays a plain run-loop spin, because
dispatching input while a view is being asked to draw itself is how a capture ends up photographing a
window mid-gesture.

### What this backend still refuses, and why

Nothing on it does nothing without appearing here. The list is in two halves, because "this platform
has no such thing" and "this is not written yet" are different answers and reading them as one is how
a page like this becomes reassuring instead of useful.

**Not applicable on this platform.** A window has no icon (above), no font — the desktop draws the
caption in its own, which is the whole point of a window looking like every other one — and no
disabled state: Windows greys a window out while a dialog is up, where AppKit withholds events from
the application's other windows through a modal session without telling any of them. A canvas has no
caption, font, colours or disabled look either: it is a rectangle a control paints, from the core's
state and the platform's theme, so a view told any of those would draw nothing with them or draw them
twice. A popup is a borderless window whose entire content is one canvas, and inherits that same list.
An `NSSlider` has no small or large change, and an `NSTextField` no title colour; both are set out
where they arise, as is the pair of `RichTextBox` limits that come down to Objective-C blocks.

**Written down rather than written.** Nothing, and it is worth saying so out loud rather than quietly deleting
the heading: everything this backend does not do is now
either something the platform does not have, listed above and argued for, or a limit set out where it
arises — an `NSSlider`'s step sizes, a drop-down that opens modally, a multiline box with no
placeholder. One entry on that list is neither: hover is written and works, and what cannot be done is
witnessing it from inside the process, which is the runner's limit rather than the backend's and is
argued where it arises. What is left is a backend that is honest rather than one that is finished.

That last one is the Win32 paragraph's argument in another accent, and it belongs on this page rather
than in a screenshot nobody reads closely. `NSTextField` carries a `placeholderString` and
`NSTextView` carries nothing of the sort, so a box that has gone multiline has no hint to show: the
gallery's "Multiline placeholder (empty)" is blank on macOS and blank on Windows, and reads
"Owner-drawn multiline placeholder…" only on GTK. Painting one after the text view's own draw is what
GTK does, and is sound there because the toolkit owns that surface's exposure; here the caret, the
selection and the scroll position all belong to AppKit's layout manager, so the toolkit would be
putting text where the editor is about to put a caret and neither would know about the other.

## Common dialog options

Every option of the Windows Forms common dialogs exists on every backend (#462). Where a platform's
dialog has the option, it is that dialog's own; where it has not, the toolkit does the work after the
dialog answers, and where the option is a Windows shell feature with nothing to stand for elsewhere it
is kept on Win32 and changes nothing on the other two. **core** below means the check runs in
`FileDialog` itself (a `MessageBox` prompt or warning); all three backends run it inside their dialog
through `FileDialogOptions.Validate`, so a refusal — or a `FileOk` handler's `Cancel` — keeps the
dialog open rather than reopening it.

Win32 shows the shell's `IFileDialog` while `AutoUpgradeEnabled` is set, and the classic
`GetOpenFileNameW` family when it is off, when `ShowHelp` or `ShowReadOnly` asks for what only the
classic dialog has (as Windows Forms decides), or on a thread without an apartment (no
`[STAThread]`). The folder browser is `IFileOpenDialog` with `FOS_PICKFOLDERS`, and
`SHBrowseForFolderW` with `AutoUpgradeEnabled` off.

| File and folder dialogs | Win32 | GTK 3 | Cocoa |
| --- | --- | --- | --- |
| `CheckFileExists`, `CheckPathExists` | `FOS_`/`OFN_FILEMUSTEXIST`, `PATHMUSTEXIST` | core | open panel answers existing items only; core for save |
| `OverwritePrompt` | `FOS_`/`OFN_OVERWRITEPROMPT` | core | `NSSavePanel` always asks; off cannot silence it |
| `CreatePrompt`, `CheckWriteAccess` | `FOS_`/`OFN_CREATEPROMPT`, `NOTESTFILECREATE` | core | core |
| `AddExtension`, `DefaultExt`, `SupportMultiDottedExtensions` | `SetDefaultExtension`/`lpstrDefExt` follow the chosen type; core without a `DefaultExt` | core | core |
| `ValidateNames` | `FOS_`/`OFN_NOVALIDATE` when off | core | core |
| `DereferenceLinks` | `FOS_`/`OFN_NODEREFERENCELINKS` when off | core (symbolic links) | `setResolvesAliases:`; core for save |
| `RestoreDirectory` | core | core | core |
| `SelectReadOnly` | `FOS_`/`OFN_NOREADONLYRETURN` when off | core | core |
| `ShowReadOnly`, `ReadOnlyChecked` | classic dialog's read-only box | extra widget check box | accessory view check box |
| `ShowPreview` | `FOS_FORCEPREVIEWPANEON` | preview pane for images (GdkPixbuf) | Quick Look column preview, always on |
| `ShowHiddenFiles` | `FOS_`/`OFN_FORCESHOWHIDDEN` | `set_show_hidden` | `setShowsHiddenFiles:` |
| `ShowHelp`, `HelpRequest` | classic dialog's Help button (`CDN_HELP`) | Help response button | no Help button: no-op |
| `FileOk` | `IFileDialogEvents::OnFileOk` / `CDN_FILEOK` keep it open | `gtk_dialog_run` again | the panel runs again |
| `AddToRecent` | `FOS_`/`OFN_DONTADDTORECENT` when off | `GtkRecentManager` | `noteNewRecentDocumentURL:` |
| `ShowPinnedPlaces` | `FOS_HIDEPINNEDPLACES` / `OFN_EX_NOPLACESBAR` when off | no-op | no-op |
| `OkRequiresInteraction` | `FOS_OKBUTTONNEEDSINTERACTION` | no-op | no-op |
| `ClientGuid` (file and folder dialogs) | `IFileDialog::SetClientGuid`; classic dialog: no-op | no-op | no-op |
| `CustomPlaces` | `IFileDialog::AddPlace` (path or known folder); classic dialog: no-op | shortcut folders (paths, and the user folders of the common known folders) | no-op: the panels' sidebar has no API |
| `ColorDialog.CustomColors` | `ChooseColorW`'s custom colour slots, written back | no-op: the chooser keeps its own custom colours | no-op: `NSColorPanel` keeps its own |
| `AutoUpgradeEnabled` | shell vs. classic dialog | no-op | no-op |
| `ExpandedMode` | `FOS_DEFAULTNOMINIMODE` | no-op (always expanded) | no-op |
| Folder `Multiselect` → `SelectedPaths` | `FOS_ALLOWMULTISELECT` (classic browser picks one) | `set_select_multiple` | `setAllowsMultipleSelection:` |
| Folder `InitialDirectory`, `RootFolder` | `SetFolder`; classic: `BFFM_SETSELECTIONW`, `pidlRoot` | start folder; root added to the sidebar | `setDirectoryURL:` |
| Folder `ShowNewFolderButton` | classic: `BIF_NONEWFOLDERBUTTON`; the shell dialog always offers it | `set_create_folders` | `setCanCreateDirectories:` |
| Folder `UseDescriptionForTitle` | title | title | panel message |

| Colour and font dialogs | Win32 | GTK 3 | Cocoa |
| --- | --- | --- | --- |
| `ColorDialog.FullOpen`, `AllowFullOpen` | `CC_FULLOPEN`, `CC_PREVENTFULLOPEN` | `show-editor`; not allowed, the editor is closed again whenever it opens | `FullOpen` opens the RGB sliders; `AllowFullOpen` off: no-op |
| `ColorDialog.AnyColor`, `SolidColorOnly` | `CC_ANYCOLOR`, `CC_SOLIDCOLOR` | no-op (true colour) | no-op (true colour) |
| `ShowHelp`, `HelpRequest` | `CC_`/`CF_SHOWHELP` and the hook | Help response button | no Help button: no-op |
| `FontDialog.ShowEffects`, `ShowColor`, `Color` | `CF_EFFECTS`, `rgbColors` | Underline/Strikeout check boxes and a colour button below the chooser | the panel's effects, read through `convertAttributes:` |
| `FontDialog.ShowApply`, `Apply` | `CF_APPLY` and the hook (`WM_CHOOSEFONT_GETLOGFONT`) | Apply response button | the panel applies live: `Apply` fires on every change |
| `FontDialog.MinSize`, `MaxSize` | `CF_LIMITSIZE` | core clamps the answer | core clamps the answer |
| `FontDialog.FixedPitchOnly` | `CF_FIXEDPITCHONLY` | chooser filter: monospaced families | a proportional choice is refused and the panel reopens |
| `FontDialog.FontMustExist` | `CF_FORCEFONTEXIST` | inherent (installed fonts only) | inherent |
| `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `ScriptsOnly` | `CF_NOSCRIPTSEL`, `CF_NOSIMULATIONS`, `CF_NOVECTORFONTS`, `CF_NOVERTFONTS`, `CF_SCRIPTSONLY` | no-op (GDI font-list concepts) | no-op |

### Dialog owners

| Shown with an owner | Win32 | GTK 3 | Cocoa |
| --- | --- | --- | --- |
| Message box | `MessageBoxW`'s owner | transient parent | `NSAlert` sheet |
| File and folder dialogs | `IFileDialog::Show`, `hwndOwner` | transient parent | `NSOpenPanel`/`NSSavePanel` sheet |
| Colour and font dialogs | `CHOOSECOLORW`/`CHOOSEFONTW.hwndOwner` | transient parent | child window of the owner: the shared panels cannot be sheets |
| Print and page setup dialogs | `PRINTDLG(EX)W`/`PAGESETUPDLGW.hwndOwner` | transient parent | `NSPrintPanel`/`NSPageLayout` sheet |
| Without an owner | no owner; the print dialogs take the active window, as `PrintDlgEx` needs one | no parent | application-modal |

A Cocoa sheet answers through a completion block or a delegate, so the call waits in a modal session on the owner's
window. Timers and posted work run meanwhile, as they do while a form is shown modally. A dialog shown from
inside a sheet attaches to that sheet, since AppKit would hold a second sheet of the same window back until the first is
gone. An owner that is not on screen (hidden, minimized or closed) counts as none.

## Window chrome and window notices

A `Form` asks for more of its window than a size and a title. Which of these each platform can give is
the table below. "No-op" means the property keeps its value and the window ignores it, because the
platform has nothing to set.

| Member                                 | **Win32**                                                     | **GTK 3**                                               | **Cocoa**                                              |
| -------------------------------------- | ------------------------------------------------------------- | ------------------------------------------------------- | ------------------------------------------------------ |
| `ControlBox`                           | drops `WS_SYSMENU` and the caption buttons                    | `gtk_window_set_deletable`; the WM keeps min/max        | removes the closable and miniaturizable style bits     |
| `HelpButton`, `HelpButtonClicked`      | `WS_EX_CONTEXTHELP`, `SC_CONTEXTHELP`, `WM_HELP`              | no-op: no caption help button                           | no-op                                                  |
| `Icon`, `ShowIcon`                     | `WM_SETICON`; `ShowIcon` off hides the caption icon           | window icon; `ShowIcon` no-op (no caption icon)         | no-op: an `NSWindow` has no icon                       |
| `ShowInTaskbar`                        | hidden owner window takes the button away                     | skip-taskbar hint                                       | excluded from the Window menu                          |
| `SizeGripStyle`                        | `SBS_SIZEGRIP` scroll bar in the corner                       | no-op: GTK 3 removed resize grips                       | no-op                                                  |
| `TransparencyKey`                      | layered window with `LWA_COLORKEY`                            | no-op: no colour key; input shapes need a mask          | no-op                                                  |
| `FormScreenCaptureMode`                | `HideContent`: `WDA_MONITOR`; `HideWindow`: `WDA_EXCLUDEFROMCAPTURE`, `WDA_MONITOR` before Windows 10 2004 | no-op | `sharingType`; `HideContent` hides the whole window |
| `MaximizedBounds`                      | `WM_GETMINMAXINFO`                                            | no-op: the WM places a maximized window                 | no-op                                                  |
| `FormBorderColor`, `FormCaption*Color` | `DWMWA_BORDER_COLOR`, `_CAPTION_COLOR`, `_TEXT_COLOR`          | no-op: the WM draws the frame                           | no-op                                                  |
| `FormCornerPreference`                 | `DWMWA_WINDOW_CORNER_PREFERENCE` (Windows 11)                 | no-op                                                   | no-op                                                  |
| `Activated`, `Deactivate`              | `WM_ACTIVATE`                                                 | `notify::is-active`                                     | `windowDidBecomeKey:` / `windowDidResignKey:`          |
| `Shown`                                | after the synchronous first paint                             | after the first `draw`                                  | right after the window is ordered front                |
| `DpiChanged`                           | `WM_DPICHANGED`, cancellable, with the suggested rectangle    | `notify::scale-factor`, whole multiples of 96, no rectangle | `windowDidChangeBackingProperties:`, no rectangle    |
| `InputLanguageChanging` / `Changed`    | `WM_INPUTLANGCHANGEREQUEST` (cancellable) / `WM_INPUTLANGCHANGE` | not raised: GTK reports no layout switch to a window | not raised                                             |

Three of these depend on a platform version or a session type. The DWM colour and corner attributes
need Windows 11. Earlier versions refuse the call, and the window keeps its theme. `ShowInTaskbar` on
GTK is a hint: an X11 window manager honours it, but a Wayland compositor decides for itself and most
ignore it. On Wayland the toolkit also cannot read a window's position, so nothing on this list can
place a window either. An owned form never gets its own taskbar button on any platform. WinForms gives
an owned form one when `ShowInTaskbar` is true, but forcing one on here would also give floating panes
and dialogs buttons. The Cocoa column compiles and is tested headlessly; it has not been run on a Mac
yet (#162).

## The end of the session

`FormClosing`/`FormClosed` with `CloseReason.WindowsShutDown` (#1009), and who asks for an ordinary close:

| | Win32 | GTK 3 | Cocoa |
| --- | --- | --- | --- |
| The forms are asked | `WM_QUERYENDSESSION`, once however many windows the application has | the session manager's `QueryEndSession` over D-Bus | `applicationShouldTerminate:` while the quit Apple event's `kAEQuitReason` is a log-out, restart or shut-down |
| `Cancel` | answers `FALSE`: Windows shows the application as blocking the shut-down | `EndSessionResponse(FALSE)`: the desktop lists the application as blocking | `NSTerminateCancel`: macOS calls the log-out off |
| The forms close | `WM_ENDSESSION` | `EndSession` or `Stop` | `applicationWillTerminate:` |
| `Application.Run` | returns, unless Windows ends the process first | returns | does not return: AppKit ends the process after `ApplicationExit` |
| `TaskManagerClosing` | a `WM_CLOSE` that follows neither `SC_CLOSE` nor `Close()`, as Windows Forms reads it | never: a `delete-event` does not say who asked | never |

GTK registers with GNOME's session manager (`org.gnome.SessionManager`, which Cinnamon and MATE provide too) or
Xfce's while the loop runs, the protocol `GtkApplication` speaks. Two more announce it where those are not reached (#1026):

| | X session protocol (XSMP), KDE Plasma | desktop portal, Flatpak and Snap |
| --- | --- | --- |
| Used when | there is no manager on D-Bus and `SESSION_MANAGER` is set | `/.flatpak-info`, `$SNAP` or `GTK_USE_PORTAL=1`; without the portal, the managers on D-Bus |
| The forms are asked | `SaveYourself` for a shut-down, once the manager grants the interaction | `StateChanged` with `query-end`, on a monitor of `org.freedesktop.portal.Inhibit` |
| `Cancel` | `InteractDone` with the cancel flag: the log-out is called off | `Inhibit` for the log-out, then `QueryEndResponse`; released when the session goes on |
| The forms take long | the manager waits | the portal waits about a second: after half a second the log-out is inhibited until the forms agree |
| The forms close | `Die` | `StateChanged` with `ending` |

XSMP goes through `libSM` and `libICE`, which are loaded only when `SESSION_MANAGER` is set. The application asks not to
be restarted with the next session. An application without a window hears nothing on Win32, because Windows asks windows. An
ordinary Quit on macOS (⌘Q, the Dock) terminates at once, without `FormClosing`.

`SessionEndTests` cover the core. `Win32SessionEndTests` send the messages to a real window on Windows,
`GtkSessionEndTests` run a stand-in session manager and a stand-in portal on a private bus, `GtkXsmpSessionEndTests` a
manager made of `libSM`'s own manager side, and the macOS probe sends itself the log-out's
Apple event. No test ends a real session.

## Printing

A `PrintDocument` runs in the core, which records each page's drawing; the backend only plays the
recordings onto the printer and shows the dialogs (#353). A page unit is a hundredth of an inch on all
three.

| | Win32 | GTK 3 | Cocoa |
| --- | --- | --- | --- |
| Printers | `EnumPrintersW`, `GetDefaultPrinterW` | `gtk_enumerate_printers` | `NSPrinter printerNames` |
| Job | `CreateDCW`, `StartDocW`/`StartPage`/`EndPage`/`EndDoc` through `Win32Graphics`; `ResetDCW` for a page with its own layout; `AbortDoc` when cancelled | `GtkPrintOperation` over the collected pages through `GtkGraphics`, run when the document ends | the pages drawn into a PDF through `CocoaGraphics`, printed with PDFKit's `NSPrintOperation` |
| Print to file | the spooler's `FILE:` port or `PrintFileName` | PDF export to `PrintFileName` | the PDF copied to `PrintFileName` |
| Print dialog | `PrintDlgExW` (`UseEXDialog`) or `PrintDlgW`; like page setup on an STA thread of its own when the UI thread is MTA | `GtkPrintUnixDialog` | `NSPrintPanel` |
| Page ranges, selection, current page | `PD_*` flags; the classic dialog has no current page | the dialog's ranges, selection and current page | page range and selection; no current page |
| Copies, collate | `DEVMODEW` | `GtkPrintSettings` | print info |
| `Duplex` | `DEVMODEW` | `GtkPrintSettings` (long edge is GTK's horizontal) | the printer's own setting |
| `ShowNetwork` | `PD_NONETWORKBUTTON` when off | no-op | no-op |
| `ShowHelp` | Help button; its press is not routed back | no-op | no-op |
| Printer capabilities, trays, resolutions | `DeviceCapabilitiesW` (papers, bins, resolutions, duplex, copies, landscape angle, colour), `TECHNOLOGY` for a plotter; the chosen tray and resolution in the job's `DEVMODEW` | the toolkit's defaults | the toolkit's defaults |
| Page setup dialog | `PageSetupDlgW` with margins and `MinMargins`, in millimetres with `EnableMetric` in a metric region | `GtkPageSetupUnixDialog`: paper, orientation, printer; no margins | `NSPageLayout`: paper, orientation, printer; no margins |

## Dragging files out to the operating system

`DoDragDrop` with a `string[]` of existing, fully qualified paths is a file list. It is dragged in
process while the pointer stays over the window — in-app targets get the whole `DragEnter`/`DragOver`/
`DragLeave`/`DragDrop` sequence with the original array — and is handed to the platform the moment the
pointer leaves the window with the button held. `DoDragDrop(data, effects, completed)` hears the final
effect once: an in-app target's, the platform target's, or `None`.

Handing over at the window edge is a measured compromise, not a preference. A native drag from the
first pixel was tried on Win32 first: OLE does not deliver a drag this thread started to
`DragAcceptFiles` windows, so every in-app target went dead. Win32 windows now register an OLE drop
target instead (see [Virtual files](#virtual-files)), so a drag taken out of the window and back in
reaches it like any other drag — the data object is recognized as the drag in flight and the original
payload delivered (macOS does the same through the dragging source) — but neither return trip is
verified by hand. GTK has no such recognition: a drag coming back arrives as whatever the window's
`text/uri-list` drop target reads, for virtual files the paths of their temporary copies.

|             | **GTK 3**                                                    | **Win32**                                                          | **Cocoa**                                         |
| ----------- | ------------------------------------------------------------ | ------------------------------------------------------------------ | ------------------------------------------------- |
| Native drag | `gtk_drag_begin_with_coordinates`, `text/uri-list`           | `SHDoDragDrop` over the shell item array's own data object         | `beginDraggingSessionWithItems:` of `NSURL` items |
| Modal       | no — `drag-end` reports the action                           | yes — the effect is known when the call returns                    | no — `draggingSession:endedAtPoint:operation:`    |
| Needs       | a button held in the event being dispatched                  | an STA UI thread (`[STAThread]` on `Main`) and a held button       | a mouse press or drag as `[NSApp currentEvent]`   |
| Without it  | stays in process                                             | stays in process (an MTA thread answers `RPC_E_CHANGED_MODE`)      | stays in process                                  |
| Verified    | Xvfb + xdotool onto a PyGObject target: escaped URIs, `COPY` | by hand: into an Explorer folder, byte-identical, completion `Copy` | **not verified** — written without a Mac          |

The Win32 requirement deserves its own warning because the demo trips it: a program written with
top-level statements has no `Main` to put `[STAThread]` on, so its UI thread is MTA and file drags stay
in process. Windows Forms makes the same demand; an application that wants the shell drag writes an
explicit `[STAThread] static void Main`.

Drops *in* depend on it too. Without an STA the window cannot register its OLE `IDropTarget`, so it
falls back to `DragAcceptFiles`/`WM_DROPFILES`: files dragged from Explorer still arrive, but only as
`DragDrop` at the moment of the drop — no `DragEnter`/`DragOver`, no virtual files — and drags from
other OLE sources are not accepted at all. The backend says so once per UI thread through
`System.Diagnostics.Trace` when OLE refuses to start.

## Virtual files

A `VirtualFile` is a file whose content is produced on demand — an archive entry extracted as it is
read, a mail attachment, a download — described by a `/`-separated relative path (validated: never
rooted, no drive, no empty, `.` or `..` segment), an optional length and write time, and a
`Func<Stream>`. `VirtualFile.Directory(path)` carries folders, so a drag can move a tree.

**Dragging out.** `DoDragDrop(VirtualFile[] files, effects, completed)` is dragged in process like any
payload — in-app targets get the same array — and handed to the platform when the pointer leaves the
window. Nothing is extracted before a drop target asks, and nothing is staged on another volume: the
content goes straight to the target's storage.

|                  | **GTK 3**                                                                                     | **Win32**                                                                                  | **Cocoa**                                                                         |
| ---------------- | --------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------- |
| Protocol         | XDS (`XdndDirectSave0`) for a single file, `text/uri-list` for everything else                | `CFSTR_FILEDESCRIPTORW` + `CFSTR_FILECONTENTS` (`IStream`, or `HGLOBAL` if only that)      | one `NSFilePromiseProvider` per top-level entry                                   |
| Who writes       | the source, into the folder the target names                                                  | the target: Explorer reads each stream into the file it creates                            | the source, into the URL the target names                                         |
| Partial files    | written as `.<name>.<random>.partial` in the destination, renamed once complete                | Explorer's policy, not ours                                                                | written as `.<name>.<random>.partial` in the destination, renamed once complete    |
| Existing names   | never replaced: `name (2).ext`                                                                | Explorer asks                                                                              | never replaced: `name (2).ext`                                                    |
| Content read on  | the UI thread, while the target waits for the XDS answer                                      | the UI thread, inside `SHDoDragDrop`'s modal loop                                          | the main queue, when AppKit asks                                                  |
| Verified         | Xvfb + openbox, XTest input onto a PyGObject/Xlib XDS target written from the spec             | COM vtable tests + Explorer's own folder `IDropTarget` consuming the data object           | promise delegate driven through `objc_msgSend` on the macOS runner; no Finder drop |

XDS carries exactly one file, so a drag of several entries or of a folder offers GTK targets only
`text/uri-list`: the entries are written into a private temporary folder the first time a target asks
for the URIs (the folder is removed when the process exits). A destination on another host is answered
`F`, a failed write `E`, and either completes the drag with `None`. GTK's selection timeout (30 s
without progress) bounds how long a target waits; a slower stream still completes on disk.

A backend peer that can only drag paths (`IFileDragSourcePeer` without `IVirtualFileDragSourcePeer`)
gets the core's fallback: the files are written into a unique temporary folder when the pointer leaves
the window and dragged as a `string[]`.

**Dropping in.** Files without a path — Outlook attachments, browser downloads, archive managers —
arrive as a `VirtualFile[]` in `DragEventArgs.Data`; real files still arrive as a `string[]`, also when
the source offers both (Explorer does). Their content is pulled from the source, and the source only
answers while the drop is delivered, so read it inside the `DragDrop` handler, on the UI thread;
afterwards `OpenRead` throws `InvalidOperationException`. That is the safer choice over copying every
file into memory up front: nothing is pulled for a drop the target refuses, and an application that
needs the content later copies it where it wants while the handler runs.

| **GTK 3**                                                             | **Win32**                                                                                                                                                                             | **Cocoa**                                                                                                                                         |
| --------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| `text/uri-list` only; GTK sources (Thunderbird, Evolution, file-roller) hand over file URIs, so no XDS target is implemented | an OLE `IDropTarget` (`RegisterDragDrop`, STA UI thread; `WM_DROPFILES` when OLE is unavailable) with the whole hover: `DragEnter`/`DragOver`/`DragLeave`/`DragDrop` reach managed targets continuously. `CF_HDROP` first, else file descriptors with `FileContents` per index as `IStream` or `HGLOBAL`; `IStorage` (Outlook `.msg` mails) throws `NotSupportedException` | `NSFilePromiseReceiver` into a temporary folder — the drop waits up to a minute for the source — then a `VirtualFile[]` over the received files, removed after the handler |

Win32 drop-in was verified by feeding the drop target real shell data objects without a drag: one for
files on disk (a `string[]`), and one for entries inside a ZIP file as Explorer's compressed-folder view
exposes them (file descriptors only — a `VirtualFile[]` whose content was read byte-identical in the
handler). A drop from Outlook itself was not tried.

## Drop descriptions

A drop target describes the drop it would make through `DragEventArgs.DropImageType`, `Message` and
`MessageReplacementToken` (`"Copy to %1"` with `"Documents"`), as Windows Forms does. The core keeps the
description for the rest of the target's hover on every backend — the next `DragOver` and the
`DragDrop` start with it, leaving the target clears it, and a handler setting `Invalid` keeps the
previous one — and `KeyState` reports the buttons and keys held. Only the shell draws descriptions:

| | **GTK 3** | **Win32** | **Cocoa** |
| --- | --- | --- | --- |
| Drag from another application | kept for the handlers only: GTK has no drop description, the source's drag icon stays as it is | written onto the OLE data object as `CFSTR_DROPDESCRIPTION` (with `InShellDragLoop` and `IsShowingText`) and the shell's drag image shown over the window through `IDropTargetHelper`, as Windows Forms does — only once a target set a description; leaving or dropping takes it off. Messages longer than 259 characters are cut | kept for the handlers only: AppKit has no drop description; the badge follows the effect |
| `KeyState` | the modifier keys at the drop (`gdk_keymap_get_modifier_state`), GTK delivering the final drop only | OLE's `grfKeyState` on every enter, move and drop | the modifier keys at the drop, AppKit delivering the final drop only |
| In-process drag | kept for the handlers only: an in-process drag shows no drag image (a `TreeView` paints its own) | the same | the same |

Win32 was tested through the drop target's vtable with a data object that stores what `SetData` is given; the
shell's drawing of the description over a real Explorer drag was not watched yet.

## Drag images

A drag source gives an image to follow the pointer through `DoDragDrop(data, effects, image, cursorOffset,
useDefaultDragImage)`, and every `GiveFeedback` carries it in `DragImage`, `CursorOffset` and `UseDefaultDragImage`
for a handler to change. It shows once the drag leaves the window and is handed to the operating system:

| | **GTK 3** | **Win32** | **Cocoa** |
| --- | --- | --- | --- |
| Handed-over drag | `gtk_drag_set_icon_pixbuf` with the pointer at the cursor offset; a change made in `GiveFeedback` (GDK's `action-changed`) replaces it | `IDragSourceHelper2::InitializeFromBitmap` on the shell data object before `SHDoDragDrop`, with `DSH_ALLOWDROPDESCRIPTIONTEXT` so a target's drop description still shows, and `UsingDefaultDragImage` as given; a change during the shell's drag is not followed | the first dragging item shows the image, the pointer at the cursor offset; not run on a Mac yet |
| `UseDefaultDragImage` | ignored | the shell's default 96 × 96 frame | ignored |
| In-process drag | no drag image, the drag cursors only | the same | the same |

## How the screenshots are produced

`--shoot` walks the tab strip through the tab control's own `SelectedIndex` rather than by
synthesizing clicks, which is what lets it run on every backend: the autopilot's input injection is
`gdk_test_simulate_*` and stops at the Linux border. Each page is captured in-process — `gtk_widget_draw`
into a Cairo surface, GDI into a DIB section, `cacheDisplayInRect:` into an `NSBitmapImageRep` — because
a CI runner has no desktop session to point a screenshot tool at, and because asking the widgets to
paint gives the toolkit's own output rather than whatever was stacked on a desktop.

Each backend finds the window its own way, and on macOS the obvious way is wrong: `mainWindow` and
`keyWindow` are both nil while the application is inactive, which on a runner it is for the first
several seconds — nothing competes for the focus, so nothing hurries the window server along. The
shot count wandered between none and fifteen of sixteen until the capture started picking the window
out of `[NSApp windows]`, which does not depend on activation.

The macOS probe closes with a census of the classes the finished window is actually built from, read
back off the live view tree. Promotion is the one claim here a screenshot cannot settle — a promoted
control and the owner-drawn twin it replaces are meant to look alike, since the twin is drawn from the
same theme — so the class name is where the difference shows, and the census is taken after the last
page because a tab page realizes its children only once it has been shown.

On Windows `NATIVEFORMS_SHOOT_ROUTE=full|blt|client` pins one capture route instead of scoring all
three. `full` is `PrintWindow` with `PW_RENDERFULLCONTENT`, which is the only route that shows stock
controls and the window frame as the desktop composes them. On a locked session the compositor stops
refreshing, so `full` can return regions that are stale or blank. The scored default picks `client`
there, which asks every window to paint itself. `--classic` turns visual styles off for the demo's
controls before the first window (`SetThemeAppProperties` without `STAP_ALLOW_CONTROLS`). The stock
widgets then draw their classic faces, and the painted twins follow them through
`IGraphics.DrawThemePart`. CI shoots the gallery both ways. `--page N` opens the gallery on its Nth
page for a real screen grab. The gallery scales itself to the display (`AutoScaleMode.Dpi`), so a
shot taken at 150 % is 1.5× the size of a runner's.

Regenerate the comparison strips with the three artifacts side by side; the CI jobs
`screenshots (windows)` and `macos probe` upload theirs on every push.

Putting them next to each other is worth the trouble on its own: the macOS window laying its children
out bottom-up — menu bar at the foot, tab strip off the top edge — was invisible in the macOS shot
alone, obvious the moment it stood beside the other two, and could not have been caught by any test
in the suite.
