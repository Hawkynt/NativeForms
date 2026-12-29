# Application

> The static entry point: register the backends the build ships, hand `Run` the main form, and it resolves a backend, realizes the control tree, and pumps the native message loop until the window closes.

![Application in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Application` · static class · selects an `IPlatformBackend` via `BackendRegistry`

## Usage

From `NativeForms.Demo/Program.cs`:

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;

BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());
BackendRegistry.Register(new CocoaBackend());

var form = new Form { Text = "Hello", Bounds = new(0, 0, 320, 160) };
Application.Run(form);
```

Tests bypass the registry and pass a backend directly — `Application.Run(form, new HeadlessBackend())` returns immediately because the headless `Run` does not block.

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `PreferNativeWidgets` | `bool` | `true` | Whether controls with a faithful platform counterpart realize onto a **real native widget** rather than the owner-drawn surface, when their properties stay inside what that widget supports. Set it to `false` before `Run` for pixel-identical rendering on every platform. |

A backend that does not implement a given widget declines regardless, so this is a preference and never a
guarantee — the owner-drawn path is always the fallback. Any control can override it through
[`Control.UseNativeWidget`](control.md).

The controls that take part are [`CheckBox`](checkbox.md), [`RadioButton`](radiobutton.md),
[`ProgressBar`](progressbar.md), [`TrackBar`](trackbar.md), [`HScrollBar`/`VScrollBar`](scrollbar.md),
[`GroupBox`](groupbox.md), [`ComboBox`](combobox.md), [`ListBox`](listbox.md) and
[`LinkLabel`](linklabel.md); each page states the gate that keeps it native. Rationale and the remaining
candidates are in
[PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Events of changes made in code

| Name | Type | Default | Description |
|---|---|---|---|
| `ControlBehavior` | `ControlBehavior` | `NativeForms` | Whether the controls follow the toolkit's own choices or, with `WindowsForms`, the peculiarities of Windows Forms where code changes a selection or a value. Set it before the first control is made. |
| `SetDefaultControlBehavior(ControlBehavior)` | | | What `ControlBehavior` is while the application sets none. For libraries: a converted project calls it from a module initializer (`WindowsFormsBehavior.cs`), which runs before the first control of its assembly is made, also without a `Main`. |

| Change made in code | `NativeForms` | `WindowsForms` |
|---|---|---|
| Before the control is shown | told at once | `TabControl`: not told; `ListView`, `TreeView`: told when shown; `DateTimePicker`: no `TextChanged` |
| Selected `TabPage` removed | the neighbour, `SelectedIndexChanged` | the first page, all five selection events |
| Selected item removed | `ListBox`: the neighbour in `One` mode; `ComboBox`: none, told | none; a `ComboBox` does not tell, a `ListBox` once shown |
| Selected item replaced by another | told | told once shown |
| Selected `TreeNode` removed | none | in a shown tree the next node |
| `TreeNode` collapsed over the selection | the selection moves with select events | without |
| `SelectedItem` set to an unknown object | none | stays |
| `ComboBox.Text` set | selects the exact item in the `DropDownList` style | selects in either style, ignoring case |
| `ListBox.SelectionMode` set | clears the selection, told | keeps what the mode allows, not told |
| Range moved past the value | told | `TrackBar`: not told; `DateTimePicker`: no `TextChanged` |
| `CheckBox.Checked = true` while indeterminate | checked | stays indeterminate |

The switch is one for the whole application, not one per form or container: a control is created, filled and selected before it
is added to a parent, so what it inherited would come too late. An application that hosts a converted library therefore gets the
behaviour of Windows Forms everywhere; `Application.ControlBehavior = ControlBehavior.NativeForms;` in its `Main` takes it back.
Data bindings follow a change that raises no event in either behaviour.

## Application theme

| Name | Type | Default | Description |
|---|---|---|---|
| `Theme` | `ITheme?` | `null` | The application's own theme; `null` paints with the backend's native one. Owner-drawn controls read it in place of `IPlatformBackend.Theme`. |
| `ThemeChanged` | `event EventHandler?` | | Raised after every assignment to `Theme`. |

```csharp
Application.Theme = new MyDarkTheme();   // every realized owner-drawn control repaints with it
Application.Theme = Application.Theme;   // re-announce: the instance now serves new values
Application.Theme = null;                // back to the desktop's theme
```

Assigning travels the same path a desktop theme change does: realized owner-drawn controls adopt the
theme and repaint. While a theme is set, a desktop theme change still repaints but keeps the
application's theme. The backends stay sealed: an application supplies a theme, it does not subclass a
backend.

While a theme other than the backend's own is set, owner-drawn controls stop handing their standard
parts (check boxes, scroll bars, header cells, combo and spin buttons, tree glyphs, progress bars, tab
close buttons) to the platform's visual style and paint them from the theme, so a part and its caption
never mix the desktop's colours with the application's. Assigning `Application.SystemTheme` keeps the
platform parts. `ThemeParts.AreEnabled` tells which applies.

### Theme resources

A theme can ship as data: a `*.nftheme` file names a base and states only what differs. It is read
without reflection, so it is safe under trimming and NativeAOT.

```json
{
  "format": "nftheme",
  "version": 1,
  "name": "Harbour",
  "basedOn": "dark",
  "colors": { "accent": "#0A84FF", "selectionBackground": "#0A84FF" },
  "fonts": { "default": { "family": "Segoe UI", "size": 9.5, "style": "regular" } },
  "metrics": { "rowHeight": 24, "buttonCornerRadius": 4 }
}
```

```csharp
using var stream = File.OpenRead("harbour.nftheme");
Application.Theme = ThemeResource.Load(stream);          // ITheme, ready to assign

var light = ThemeResource.Read(File.OpenRead("light.nftheme"));
var dark = ThemeResource.Read(File.OpenRead("dark.nftheme"));
Application.FollowSystemTheme(light, dark);             // switches with the desktop, no restart

ThemeResource.FromTheme(myTheme, ThemeBase.Light).Save(File.Create("mine.nftheme"));
```

| Member | Description |
|---|---|
| `ThemeResource.Load(Stream, ITheme? system = null)` | Reads a resource and builds its `ITheme`. `system` is the desktop theme a `"basedOn": "system"` resource starts from (default: the running backend's). |
| `ThemeResource.Read(Stream)` / `Parse(string)` | Reads a resource without building it. Throws `FormatException` naming the problem. |
| `ThemeResource.CreateTheme(ITheme? system = null)` | Builds the theme: the base's entries, overridden by the stated ones. |
| `ThemeResource.FromTheme(ITheme, ThemeBase, ITheme? system = null)` | Describes a theme as the differences from a base. |
| `Save(Stream)` / `ToJson()` | Writes the resource; only stated entries are written. |
| `BasedOn` | `System` (the desktop's theme), `Light` (`DefaultTheme`), `Dark` (`DarkTheme`) or `HighContrast` (`HighContrastTheme`). |
| `Name`, `DefaultFont`, one nullable property per `ITheme` colour and metric | The stated entries; `null` keeps the base's. |
| `Application.FollowSystemTheme(light, dark)` | Follows the desktop: the dark resource while the desktop theme's window background is dark, the light one otherwise, switched on every desktop theme change. A high-contrast desktop always wins (`Theme` becomes `null`). Overloads take `ThemeResource`s or `ITheme`s. |
| `Application.StopFollowingSystemTheme()` / `IsFollowingSystemTheme` | Stops or reports following. Assigning `Theme` also stops it. |
| `Application.SetColorMode(SystemColorMode)` / `ColorMode` | WinForms' color mode over the same following: `System` sets `Theme` to `null` (the desktop's own look, light or dark); `Classic` keeps the desktop's look while it is light and paints with `DefaultTheme` while it is dark; `Dark` keeps it while it is dark and paints with `DarkTheme` while it is light. A high-contrast desktop always wins. `ColorMode` is `Classic` until set. Unlike WinForms, `Classic` on a light desktop and `System` keep the platform's own colours rather than the classic Windows ones |
| `Application.SystemColorMode` / `IsDarkModeEnabled` | Whether the desktop runs dark (`Dark` or `Classic`, from `SystemTheme`'s window background), and whether the application paints dark: `ColorMode` is `Dark`, or `System` on a dark desktop, and the desktop is not high contrast |
| `Application.SetDefaultFont(Font)` | The font every control without one of its own or a parent's starts with, in place of the theme's; `Control.DefaultFont` answers it and native widgets take it. Throws `InvalidOperationException` once a form is open, as in WinForms. Owner-drawn chrome (captions, tips, help pop-ups) keeps the theme's font |
| `Application.SystemTheme` / `SystemThemeChanged` | The desktop's own theme (the running backend's; `DefaultTheme` outside `Run`), never the application's, and the event raised when the desktop changes it. Use them to show something in the desktop's look, or to tell whether the desktop runs high contrast, while the application themes itself. |
| `Control.ThemeOverride` | A theme for one control and everything inside it, in place of `Application.Theme` and the desktop's. Owner-drawn controls paint with it, native widgets take its colours, and unset `ForeColor`/`BackColor` resolve against it. Children inherit it, and the nearest one wins. Setting it repaints the subtree. A designer uses it to preview a form in light or dark inside chrome of another theme. |

Rules: colour keys are the `ITheme` property names in camel case (`windowBackground`, `controlBackground`,
`controlText`, `disabledText`, `fieldBackground`, `accent`, `selectionBackground`, `selectionText`,
`border`, `gridLine`, `headerBackground`, `headerText`), written `#RRGGBB`. Every colour must be opaque
because controls paint these entries as solid fills. Metrics are `rowHeight`, `scrollBarSize`,
`buttonCornerRadius`, `checkBoxSize` and `doubleClickTime`. Comments and trailing commas are accepted.
Unknown keys, a missing `version`, a newer `version` or a non-positive metric are refused, so a typo
never silently falls back to the base.

Native widgets follow it too. While `Theme` is set, a native widget whose `BackColor`/`ForeColor` is
unset on it and on every parent takes the theme's colours: editors and lists (`TextBox`, `RichTextBox`,
`MaskedTextBox`, a native `ListBox` or `ComboBox`) get `FieldBackground` and `ControlText`; labels,
buttons, the other promoted widgets and the form window get `ControlBackground` and `ControlText`. An
explicit or inherited colour still wins, half by half. With `Theme` left `null` nothing is pushed, so
the widgets keep the system's colours exactly. Setting or clearing `Theme` at run time re-applies the
colours to every open form.

## Rendering mode

| Name | Type | Default | Description |
|---|---|---|---|
| `RenderingMode` | `RenderingMode` | `Full` | `Full`, or `Lite` for thin clients, embedded boards and remote desktops. Assigning it turns `AutoRenderingMode` off. |
| `AutoRenderingMode` | `bool` | `false` | Let the toolkit choose: `Lite` while one of the `LiteModeTriggers` holds, re-checked when the loop starts and when the desktop announces a settings change. |
| `LiteModeTriggers` | `LiteModeTriggers` | `RemoteSession \| ReducedMotion` | What makes automatic mode choose `Lite`. |
| `RenderingModeChanged` | `event EventHandler?` | | Raised after the mode changes. |

```csharp
Application.AutoRenderingMode = true;               // Lite over RDP/SSH or with reduced motion
Application.RenderingMode = RenderingMode.Lite;     // or force it
```

What `Lite` changes:

- **No animations.** Animated images hold their first frame (the shared animation clock stops), tooltips
  appear without fading, and controls that slide or fade jump to the end, as under reduced motion.
- **No decorative anti-aliasing.** Shapes are drawn with hard edges: Win32 skips its GDI+ smoothing path,
  GTK sets Cairo's antialias to none, Cocoa turns `CGContextSetShouldAntialias` off. Text keeps the
  platform's font smoothing, which is legibility, not decoration.
- **Flat fills, no shadows.** Every owner-drawn control paints through a wrapper that turns
  `IGraphics.FillGradient` into one fill in the blend of its two colours and skips `DrawShadow`. That
  includes the `OnPaint` of an application's own controls.
- **Smaller caches.** An `ImageList` keeps at most 8 tinted template images instead of `TintCacheCapacity`.
- **Buffering.** GTK 3 and AppKit already double-buffer every draw, and the toolkit adds no buffer of its
  own there. Win32 keeps its single off-screen buffer, because GDI has none and painting straight to the
  window would flicker.

A change repaints every owner-drawn control at once. Remote sessions are detected through
`IPlatformBackend.IsRemoteSession`: `GetSystemMetrics(SM_REMOTESESSION)` on Win32; on GTK an SSH session
(`SSH_CONNECTION`/`SSH_CLIENT`) or a network `DISPLAY` (`host:0`) on X11; not on macOS.

## The desktop: screens, clipboard and keys

The static services WinForms code-behind reaches for, served by the running backend:

| Type | Members | Platforms |
|---|---|---|
| `Screen` | `AllScreens` (primary first), `PrimaryScreen`, `FromControl`, `FromHandle`, `FromPoint`, `FromRectangle`, `GetBounds`, `GetWorkingArea`; each with `Bounds`, `WorkingArea`, `Primary`, `DeviceName`, `BitsPerPixel` | `EnumDisplayMonitors`, GDK monitors and their work areas, `NSScreen` frames flipped to a top-left origin. A backend without monitors answers one screen of its screen size |
| `SystemInformation` | The WinForms metrics: `DoubleClickTime`, `DoubleClickSize`, `DragSize`, `CaptionHeight`, scroll-bar and border sizes, `MonitorCount`, `PrimaryMonitorSize`, `WorkingArea`, `VirtualScreen`, `MenuFont` (the theme font), `MouseButtons`, `ComputerName`, `UserName`, `UserDomainName` and more | Win32 asks `GetSystemMetrics` and `SystemParametersInfoW`; GTK its double-click, drag and blink settings; macOS the double-click interval. The rest are the Windows values at 96 DPI |
| `SystemInformation` settings | The rest of WinForms' members (#769): the `Is…Enabled` switches, `MenuAccessKeysUnderlined`, `CaretWidth`, focus, resize-border and thumb thicknesses, caption, menu and minimized-window sizes, `PopupMenuAlignment`, `Arrange…`, `BootMode`, `ScreenOrientation`, `Network`, `UserInteractive`, the `Get…ForDpi` methods (`GetMenuFontForDpi` is `MenuFont`, whose size is in points) and `PowerStatus`; `OSFeature` and `FeatureSupport` answer `LayeredWindows` and `Themes` (by object or by name, without reflection) and `IsPresent(SystemParameter)` | Win32 reads every one natively; GTK the animation, font smoothing, network and Linux power values; macOS the animation and power line values. The rest are the Windows 10 values at 96 DPI, a `ForDpi` value scaled from the display's (see [backends](../backends.md#the-runtime-services)) |
| `Clipboard` | `SetText`/`GetText`/`ContainsText` (also per `TextDataFormat`), `SetImage`/`GetImage`/`ContainsImage`, `SetFileDropList`/`GetFileDropList`/`ContainsFileDropList` (fully qualified paths), `SetAudio`/`GetAudioStream`/`ContainsAudio`, `SetData`/`GetData`/`ContainsData`, `SetDataAsJson<T>`, `TryGetData<T>`, `SetDataObject` (with `copy`, `retryTimes` and `retryDelay`: retried while another application holds the clipboard, then `ExternalException`), `GetDataObject`, `Clear`. Every part of a data object goes out at once; other applications see the text, the image, the files and every format whose data is a string (UTF-8), bytes or a stream. Any other object stays in this process, which reads back the very object it placed for as long as the clipboard still holds that content (a private owner format tells). Formats another application placed read back as strings (rich text, HTML, CSV, OEM text) or as a `MemoryStream` | Win32: one `OpenClipboard` with `CF_UNICODETEXT`, `CF_DIB`, `CF_HDROP` and registered formats; GTK: `gtk_clipboard_set_with_data` with MIME targets (`text/rtf`, `text/html`, `text/csv`, `audio/x-wav`, else the name) and `x-special/gnome-copied-files`; macOS: `NSPasteboard` with UTIs and file URLs, not yet run on a Mac. HTML goes out as given: Win32 expects the `CF_HTML` header, GTK and macOS plain HTML. A backend that cannot carry an image makes `SetImage` throw `NotSupportedException`; one that places only text puts out the text or the image of a data object |
| `DataObject`, `DataFormats` | The data of the clipboard and of a drag, as Windows Forms' `DataStore` keeps it: names ignore case, and data stored with `autoConvert` (the default) also answers to its other names — text to `Text`, `UnicodeText` and `System.String`, files to `FileDrop` and the shell's file names, an image to `Bitmap`; `GetData`/`GetDataPresent`/`GetFormats` with `autoConvert`, by `Type` and by format; `SetData(object)` under the type's full name; `TryGetData<T>` (also as `DataObjectExtensions` on any `IDataObject`, and as the `ITypedDataObject` interface `DataObject` implements); text per `TextDataFormat` (`Text`, `UnicodeText`, `Rtf`, `Html`, `CommaSeparatedValue`); `SetFileDropList`/`GetFileDropList` (the `string[]` a drop carries); `SetAudio`/`GetAudioStream` (`WaveAudio`). Objects stay objects: `SetDataAsJson<T>` keeps the object and does not serialize it, which for an arbitrary `T` needs reflection NativeAOT forbids. `DataFormats` has every Windows Forms name; `GetFormat` numbers the standard formats as Win32 does (`CF_TEXT` = 1 … `CF_LOCALE` = 16) | Format numbers of other names: Win32's `RegisterClipboardFormat` and `GetClipboardFormatName`; GTK and macOS do not number formats, so the toolkit counts from `0xC000` itself |
| `SendKeys` | `Send`, `SendWait`, `Flush`, with the WinForms syntax (`+` `^` `%`, groups, `{ENTER}`, `{F5 3}`, `~`) | Real keystrokes: `SendInput` on Win32, key events on the GDK queue on GTK, `CGEvent`s posted to the application on Cocoa, so filters, `WndProc` and the platform's key bindings see them. Without a form, or for a key the platform has no code for, they go to the focused control: the dialog-key chain, the control's key handling, and characters into a text box |

## API

`Application`:

| Method | Description |
|---|---|
| `Exit()` | Requests the running message loop to exit (forwards to the backend's `Quit`) |
| `OnThreadException(Exception)` | Reports an exception that escaped a UI-thread handler: raises `ThreadException`, or shows the `ThreadExceptionDialog` |
| `Run(Form mainForm)` | Resolves a backend via `BackendRegistry.Resolve()`, realizes and shows `mainForm` (applying its `StartPosition` against the backend's screen size), and blocks in the message loop until it closes |
| `Run(Form mainForm, IPlatformBackend backend)` | Same, on an explicit backend — the seam tests use for the headless backend |
| `DoEvents()` | Handles the events waiting in the native queue and the work posted from other threads, then returns. A no-op outside `Run` |

| Member | Description |
|---|---|
| `StartupPath` / `ExecutablePath` | The application's folder (no trailing separator) and the path of the process's executable |
| `ProductName` / `ProductVersion` / `CompanyName` | Read from the executable's version resource, else from the entry assembly beside it; `ProductName` falls back to the executable's name, `ProductVersion` to `1.0.0.0`. Settable |
| `MessageLoop` | Whether `Run` is active on the calling thread |
| `RenderWithVisualStyles` | Always `true`: owner-drawn controls paint in the platform theme, the rest are platform widgets |
| `OpenForms` | The forms currently shown, in the order they opened; indexable by `Name` |
| `ThreadException` | `System.Threading.ThreadExceptionEventHandler`. While it has a handler, an exception thrown by an event handler, a `Timer` tick, a `BeginInvoke` callback or a posted continuation goes to it instead of ending the loop. Every native callback routes through it: Win32's window messages, GTK's signals, sources and class callbacks, Cocoa's delegates, actions and blocks |
| `ApplicationExit` | Raised once when `Run` returns |
| `AddMessageFilter(IMessageFilter)` / `RemoveMessageFilter` | Adds or removes a filter whose `PreFilterMessage(ref Message)` sees messages before they are dispatched; the first that answers true swallows the message and ends the chain. Win32 offers every queued message; GTK and Cocoa offer the input messages they synthesize ([backends.md](../backends.md#message-filters)) |
| `Idle` | Raised when the loop has run out of work. Win32 raises it each time the queue empties; GTK from an idle-priority source re-armed at most ten times a second; macOS once each time the loop finds nothing waiting. A backend without an idle hook gets a 100 ms `Timer` instead |
| `UseWaitCursor` | In the `Hawkynt.NativeForms.WinForms` package: sets `UseWaitCursor` on every open form |
| `SetUnhandledExceptionMode(UnhandledExceptionMode[, bool threadScope])` | Whether UI-thread exceptions are caught: `Automatic` (unless a debugger is attached and nobody subscribed), `ThrowException`, `CatchException`; a thread mode other than `Automatic` overrides the application mode |
| `ThreadException` (event) | Receives every exception that escaped a UI-thread handler; the loop goes on. One handler: subscribing replaces the previous one, as in Windows Forms |
| `CommonAppDataPath` / `LocalUserAppDataPath` / `UserAppDataPath` | `CompanyName/ProductName/ProductVersion` under the shared, the local and the roaming application-data folder, created when missing |
| `CommonAppDataRegistry` / `UserAppDataRegistry` | In the `Hawkynt.NativeForms.WinForms` package: `Software\CompanyName\ProductName\ProductVersion` under `HKEY_LOCAL_MACHINE` or `HKEY_CURRENT_USER`, created when missing. Windows only; elsewhere they throw `PlatformNotSupportedException` |
| `VisualStyleState` | In the `Hawkynt.NativeForms.WinForms` package: where visual styles apply, `ClientAndNonClientAreasEnabled` until set. `VisualStyleRenderer.IsSupported` is `true` while the client area is enabled, as in WinForms; the backends draw their widgets and frames in the platform style either way |
| `CurrentCulture` / `CurrentInputLanguage` | The thread's culture and `InputLanguage.CurrentInputLanguage`, both settable |
| `Restart()` | `Exit` as usual; unless a form refuses to close, starts the executable again with the same arguments |
| `EnterThreadModal` / `LeaveThreadModal` | Raised when the outermost modal loop begins and ends (`ShowDialog`, a message box, a common dialog), with the thread as sender |
| `RegisterMessageLoop(MessageLoopCallback)` / `UnregisterMessageLoop()` | A callback `MessageLoop` asks outside `Run`, for a host that pumps messages itself |
| `RaiseIdle(EventArgs)` / `FilterMessage(ref Message)` | Raise `Idle`, or run a message through the message filters, from code |
| `AllowQuit` / `UseVisualStyles` / `HighDpiMode` | Always `true`, `true` and `PerMonitorV2`: every backend scales each window for its display |
| `SafeTopLevelCaptionFormat` | Kept as set (default `{1} - {0} - {2}`); .NET runs no partially trusted code, so no caption uses it |
| `SetSuspendState(PowerState, bool force, bool disableWakeEvent)` | Asks the platform to sleep or hibernate; whether it took the request. Win32 and GTK (logind); not on macOS ([backends.md](../backends.md#the-runtime-services)) |

`BackendRegistry` (`Hawkynt.NativeForms.Backends`):

| Member | Description |
|---|---|
| `Clear()` | Removes every backend. Intended for tests |
| `Register(IPlatformBackend)` | Adds a backend. Idempotent per concrete type — registering the same type twice keeps the first |
| `Registered` | All registered backends, in registration order |
| `Resolve()` | The first registered backend whose `IsSupported` is true; throws `PlatformNotSupportedException` when nothing is registered or nothing matches the OS |

## Notes

**Run blocks.** `Run` realizes the form (buffered properties flush into native widgets — see [control.md](control.md)) and then enters the platform loop on the calling thread; it returns when the main window closes or `Exit()` is called. Call it on the thread that built the controls.

**The current backend.** While `Run` is active, its backend is the process-wide *current* backend (an internal seam, cleared when `Run` returns). Components that need a backend after startup resolve it there instead of taking one in their constructor: `Timer` arms its native source against it, and `Form.ShowDialog()` uses it for the modal loop — which is why `ShowDialog` throws `InvalidOperationException` outside a running `Run`. The backend also supplies the primary screen size that `Form.StartPosition` centering is computed against.

**Modal interplay.** `Form.ShowDialog` runs a *nested* native loop inside the one `Run` pumps; the outer loop keeps running underneath and `Run` does not return while a dialog is up. See [form.md](form.md).

**Exit/Quit semantics.** `Application.Exit()` asks every open form through `FormClosing` (`CloseReason.ApplicationExitCall`) and, when none cancels, closes them all (`FormClosed`) and ends the loop. It works from `Load`: `Run` then returns without starting a loop. It works from another thread: the forms are asked and closed on the loop's thread while the caller waits, so do not call it from a thread the UI thread is waiting for. Before any `Run` (or after it returned), `Exit()` is a harmless no-op. Closing the main window ends the loop on its own.

**Threading.** The thread that calls `Run` becomes the UI thread: its id anchors `Control.InvokeRequired`, and a `NativeFormsSynchronizationContext` is installed on it for the duration of the loop — `Post` queues onto the loop, `Send` runs inline on the loop thread or blocks from any other, so `await` continuations inside event handlers resume on the UI thread. WinForms' `WindowsFormsSynchronizationContext` imports as this type: `NativeFormsSynchronizationContext.AutoInstall = false` (per thread) keeps `Run` from installing it, `Uninstall()` puts the thread's earlier context back and turns `AutoInstall` off, and `new NativeFormsSynchronizationContext()` marshals onto the running loop. From worker threads, marshal through `Control.Invoke(Action)` (blocking, exception-propagating) or `Control.BeginInvoke(Action)` (fire-and-forget) — see [control.md](control.md). `Run` also arms any `Timer` started before the loop existed.

**One binary, many platforms — or trim to one.** Registration is explicit construction, never reflection, so the trimmer sees exactly which backends ship. Register all three and only the backend whose `IsSupported` matches the running OS is ever realized (the Cocoa backend is under construction; what it does not do yet is listed in [Backends compared](../backends.md)). Register only `Win32Backend` and a Windows build carries no GTK or Cocoa code at all. Resolution order is registration order: put the preferred backend first.

**Unhandled exceptions.** Every place the loop calls application code catches what escapes it, as Windows Forms' window procedure does: a form's `Load` and `Shown`, the Win32 window, subclass and timer procedures and the dispatcher's posted actions, the GTK signal and source handlers, the Cocoa callbacks and the actions its loop drains. The exception goes to `Application.ThreadException`; without a subscriber the `ThreadExceptionDialog` shows it with Details, Continue and Quit (Quit ends the process). Either way the loop goes on — a form whose `Load` threw (no database, a missing file) still appears, as it does in Windows Forms. Under `UnhandledExceptionMode.ThrowException` nothing is reported. An exception must still never unwind through the platform's own frames, so every native callback hands it to one boundary. The boundary keeps it and ends the loop it was thrown in: the innermost modal dialog is cancelled, or the main loop quits. Then `ShowDialog`, `DoEvents` or `Run` rethrows it with the stack it was thrown with, so it reaches the code that started the loop. A dialog whose `FormClosing` cancels keeps running until it closes.

```csharp
Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
Application.ThreadException += (_, e) => log.Error(e.Exception);
Application.Run(new MainForm());
```

## Differences from System.Windows.Forms.Application

- `Run` always takes a `Form` — there is no form-less `Application.Run()` overload and no `ApplicationContext`.
- No `ThreadExit` event and no `ApplicationContext`. There is no `EnableVisualStyles`, `SetCompatibleTextRenderingDefault` or `SetHighDpiMode`: the platform's styles and DPI handling always apply, and the importer drops those calls from `Program.cs`.
- Message filters see every queued message only on Win32. GTK and Cocoa synthesize the key, character, pointer and wheel messages from their own events; a filter's changes to a message are not dispatched, and there is no `IMessageModifyAndFilter`.
- No `DoEvents()` (the loop is never pumped manually), no `Idle` event, no `OpenForms` collection, no `ApplicationExit`/`ThreadExit` events, no `EnableVisualStyles`/`SetHighDpiMode` bootstrap calls.
- `SetUnhandledExceptionMode` may be called at any time; Windows Forms throws once a window exists. The exception dialog's details leave out the loaded assemblies (listing them needs reflection), and its caption is the active form's text or the application's name rather than "Microsoft .NET".
- Cocoa-specific differences and remaining gaps are listed in [Backends compared](../backends.md) and tracked in [../PRD.md](../PRD.md) §10 (M9).
