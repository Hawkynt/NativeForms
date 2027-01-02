# Dialogs

> The native common dialogs — `MessageBox`, `OpenFileDialog`/`SaveFileDialog`, `FolderBrowserDialog`, `ColorDialog`, `FontDialog` — plus the `DialogResult` verdict and modal `Form.ShowDialog`. Each dialog object is a thin option holder; `ShowDialog` hands the options to the running backend, which presents the platform's own dialog application-modal and blocks until it closes.

![Dialogs in the NativeForms demo](../screenshots/12-messagebox.png)

`Hawkynt.NativeForms.MessageBox` (static) · `CommonDialog` subclasses · strategy: **native** (`MessageBoxW`/`IFileDialog` with the `GetOpenFileNameW` family and `SHBrowseForFolderW` as the classic fallback/`ChooseColorW`/`ChooseFontW` on Win32; `GtkMessageDialog`/`GtkFileChooserDialog`/GTK choosers on Linux; `NSAlert`/`NSOpenPanel`/`NSSavePanel`/`NSColorPanel`/`NSFontPanel` on macOS)

## Usage

```csharp
if (MessageBox.Show("Save changes?", "Editor", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question) == DialogResult.Yes)
{
    var save = new SaveFileDialog { Filter = "Text files|*.txt|All files|*.*", FileName = "notes.txt" };
    if (save.ShowDialog() == DialogResult.OK)
        File.WriteAllText(save.FileName, text);
}
```

All of this must run on the UI thread from inside `Application.Run` — without a running backend every `Show`/`ShowDialog` throws `InvalidOperationException`.

## DialogResult

The verdict a dialog returns. The numeric values match both `System.Windows.Forms.DialogResult` and the Win32 `MessageBox` return ids (`IDOK` … `IDNO`), so the Win32 backend maps by cast: `None` 0, `OK` 1, `Cancel` 2, `Abort` 3, `Retry` 4, `Ignore` 5, `Yes` 6, `No` 7, `TryAgain` 10, `Continue` 11.

## MessageBox

`MessageBox.Show(text[, caption[, buttons[, icon]]])` — and the owner overloads `Show(owner, text[, caption[, buttons[, icon]]])`, which parent the box to the owner's window (any `IWin32Window`: a control stands for its top-level form) — shows the platform's native message box and returns the pressed button as a `DialogResult`. `MessageBoxButtons` (`OK`, `OKCancel`, `AbortRetryIgnore`, `YesNoCancel`, `YesNo`, `RetryCancel`, `CancelTryContinue`) and `MessageBoxIcon` (`None`, `Error`, `Question`, `Warning`, `Information`, and the Win32 aliases `Hand` and `Stop` for `Error`, `Exclamation` for `Warning`, `Asterisk` for `Information`) match the WinForms enums and the Win32 `MB_*` flags numerically. Null text or caption is treated as empty. Closing a GTK message dialog through the window manager instead of a button maps to the mildest available verdict: OK-only reports `OK` (as Win32 does), `YesNo` reports `No`, `AbortRetryIgnore` reports `Ignore`, the rest `Cancel`. `MessageBoxTests` pin the forwarding of every button set and the scripted result round-trip.

The owner-drawn box (custom button labels or a custom icon image) lays out at the display's scale: its paddings, icon, button height and text column are 96-dpi design units multiplied by `GetDpiScale()`, so nothing is cut off at 150 %. Its message is shown as written; an `&` in it is text, not a mnemonic, while button captions keep theirs.

**Help button.** The overloads that end in `helpFilePath` (with a `keyword`, a `HelpNavigator`, or a navigator and its parameter), with or without an owner, add a Help button after the others; pressing it opens the help target through `Help.ShowHelp` and leaves the box open. The overload that ends in `displayHelpButton` raises `HelpRequested` on the active form instead, as the `WM_HELP` of WinForms' box does. A box with a Help button is the toolkit's owner-drawn one on every backend, because the Win32 box reports Help only to its owner window (`MB_HELP`) and the GTK and Cocoa boxes have no Help button that keeps them open; `ButtonCaptions` localises its caption when asked for `DialogResult.None`. `CancelTryContinue` is native everywhere: `MB_CANCELTRYCONTINUE` on Win32, three response buttons on GTK and `NSAlert` (`MessageBoxWinFormsTests`).

The standard overloads can show the toolkit's themed, owner-drawn box instead: `MessageBox.UseOwnerDrawn` (`bool?`) forces it on or off. Left `null`, the default, it is used under a dark theme (the platform box would show light) and not in high contrast. `MessageBox.ButtonCaptions` (`Func<DialogResult, string>?`) localises the owner-drawn box's standard buttons; `&` marks a mnemonic, and a null or empty answer keeps the English caption. The default and cancel buttons and the returned `DialogResult` match the platform box (`MessageBoxThemedTests`).

For a heading, command links, a verification box, an expander, a progress bar or several pages, use the [task dialog](taskdialog.md).

## ThreadExceptionDialog

`new ThreadExceptionDialog(exception).ShowDialog()` is the dialog `Application.OnThreadException` shows for an exception nobody handled through `Application.ThreadException` (see [application.md](application.md)). It is a `Form` laid out as Windows Forms lays out its own, in the same 96-dpi units scaled by `GetDpiScale()`: the error glyph, "Unhandled exception has occurred in your application. …" with the exception's message, and `&Details`, `&Continue`, `&Quit`. Details unfolds the exception text below the buttons and grows the dialog by its height. Continue answers `DialogResult.Cancel`, Quit `DialogResult.Abort` (after which `OnThreadException` ends the process); Continue is also the accept and cancel button. A `WarningException` shows only its message with Continue, plus Help (`DialogResult.Yes`, which opens its `HelpUrl`) when it has one. `ApplicationThreadExceptionTests` pin the texts, buttons and verdicts.

## CommonDialog

The printing dialogs, `PrintDialog` and `PageSetupDialog`, are common dialogs too; they are described with `PrintDocument` in [printing.md](printing.md).

Every dialog is a `Component` (so a designer file creates it in the component tray and a container disposes it) and carries `Tag` (`object?`, never read by the toolkit) and the `HelpRequest` event, raised when the user presses the Help button a dialog's `ShowHelp` asks for. Which platform can show that button is listed in [docs/backends.md](../backends.md#common-dialog-options).

## File dialogs

`OpenFileDialog` and `SaveFileDialog` share the `FileDialog` base. Names and defaults are those of Windows Forms:

| Name | Type | Default | Description |
|---|---|---|---|
| `FileName` | `string` | `""` | The selected absolute path after OK; pre-fills the dialog's name box before. Cancel leaves it untouched. |
| `Filter` | `string` | `""` | The type filter in WinForms syntax (below). Empty shows every file. |
| `FilterIndex` | `int` | `1` | The 1-based index of the initially selected filter entry, as in WinForms. |
| `InitialDirectory` | `string` | `""` | The directory the dialog starts in; empty picks the platform default. |
| `Title` | `string` | `""` | The title-bar caption; empty picks the platform default. |
| `DefaultExt` | `string` | `""` | The extension (a leading dot is dropped) a name typed without one gets. |
| `AddExtension` | `bool` | `true` | Add `DefaultExt`, else the current filter entry's first real extension, to a name without one. |
| `SupportMultiDottedExtensions` | `bool` | `false` | A pattern's extension is everything after its first dot (`*.tar.gz` adds `tar.gz`). |
| `CheckFileExists` | `bool` | `false` (`true` on `OpenFileDialog`) | Refuse a name that does not exist, with a warning. |
| `CheckPathExists` | `bool` | `true` | Refuse a name whose folder does not exist. |
| `ValidateNames` | `bool` | `true` | Refuse names with characters a path cannot hold; off skips every check but `FileOk`, as in Windows Forms. |
| `DereferenceLinks` | `bool` | `true` | A chosen shortcut or symbolic link answers with its target. |
| `RestoreDirectory` | `bool` | `false` | Put the process's current directory back after the dialog closes. |
| `ShowHiddenFiles` | `bool` | `false` | List hidden and system files. |
| `ShowHelp` | `bool` | `false` | Show a Help button that raises `HelpRequest`. |
| `AddToRecent` | `bool` | `true` | Add the chosen file to the platform's recent documents. |
| `ShowPinnedPlaces` | `bool` | `true` | Show the pinned places of the navigation pane. |
| `OkRequiresInteraction` | `bool` | `false` | OK stays disabled until the user has interacted with the view. |
| `AutoUpgradeEnabled` | `bool` | `true` | Use the platform's current dialog rather than its legacy one. |

`FileOk` (`CancelEventHandler`) is raised once every check passed, before the dialog returns, with `FileName` (and `FileNames`) already carrying the choice; `Cancel = true` refuses it and the dialog stays open — or opens again where the user was, on a platform that cannot keep it open.

`OpenFileDialog` adds `Multiselect` (`bool`, default `false`) and read-only `FileNames` (`string[]`, all selected paths after OK — one element unless `Multiselect`; `FileName` is always the first), `ShowReadOnly` (an "open as read-only" box, default `false`), `ReadOnlyChecked` (its start state and, after OK, the user's answer), `SelectReadOnly` (`true`; off refuses read-only files) and `ShowPreview` (`false`). `SaveFileDialog` adds `OverwritePrompt` (`true`), `CreatePrompt` (`false`), `CheckWriteAccess` (`true`; a new file is probed and not left behind) and `ExpandedMode` (`true`).

**Where the checks run.** The backend reports which checks its dialog performs itself (`IPlatformBackend.HandledFileDialogFlags`); the core runs the rest on what the dialog answered, in Windows Forms' order — name validity, links, extension, folder, existence, then the save dialog's prompts and write probe, then `FileOk`. The prompts and warnings are `MessageBox`es whose texts are `Strings.FileDialog…`. A backend that can refuse a confirmed choice without closing (all three do) runs that check through `FileDialogOptions.Validate` inside its dialog; anywhere else a refusal reopens the dialog on the same name and folder. A prompt the platform asked about a name the core then extended is asked again for the extended name.

**Filter syntax**: display texts and glob patterns alternate around `'|'` — `"Text files|*.txt|All files|*.*"`; several patterns per entry separate with `';'` (`"*.txt;*.log"`). The setter validates eagerly: an odd number of segments throws `ArgumentException` at assignment, not at show time.

## FolderBrowserDialog

`SelectedPath` (default `""`) seeds the initial location and carries the chosen directory after `DialogResult.OK`; with `Multiselect` (`false`), `SelectedPaths` holds every chosen directory (`SelectedPath` is the first). `Title` as above. `Description` (default `""`) says what to pick; the platform folder pickers have no separate description line, so it becomes the title while `Title` is empty, or always with `UseDescriptionForTitle` (`false`). `InitialDirectory` (`""`) is the start while `SelectedPath` is empty, then `RootFolder` (`Environment.SpecialFolder`, `Desktop` — which leaves the start to the platform); on the classic Win32 browser `RootFolder` roots the tree. `ShowNewFolderButton` (`true`), `ShowHiddenFiles` (`false`), `AddToRecent` (`true`), `ShowPinnedPlaces` (`true`), `OkRequiresInteraction` (`false`) and `AutoUpgradeEnabled` (`true`) work as on the file dialogs. Cancel keeps the previous path.

## ColorDialog / FontDialog

`ColorDialog.Color` (default `Color.Black`) and `FontDialog.Font` (default the theme's `DefaultFont`) seed the initial selection and carry the choice after `DialogResult.OK`; Cancel keeps the previous value.

`ColorDialog` options: `AllowFullOpen` (`true`), `FullOpen` (`false`), `AnyColor` (`false`), `SolidColorOnly` (`false`), `ShowHelp` (`false`).

`FontDialog` options: `ShowEffects` (`true`; underline and strikeout, carried in the font's style), `ShowColor` (`false`; the text colour in `FontDialog.Color`, default black, needs `ShowEffects`), `ShowApply` (`false`; an Apply button raising `Apply` with `Font` and `Color` already updated), `ShowHelp` (`false`), `MinSize`/`MaxSize` (`0` = no limit; the answer is clamped to them on every platform, and raising one past the other moves the other along), `FixedPitchOnly`, `FontMustExist`, `ScriptsOnly` (all `false`), `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts` (all `true`). Without `ShowEffects` the font keeps the underline and strikeout it had. The GTK font chooser round-trips through Pango.

Derived dialogs: `FontDialog.OnApply` raises `Apply`, and the options of `ColorDialog` are virtual; the dialog opens with the overridden ones.

## Modal forms: Form.ShowDialog

Any [`Form`](form.md) runs modally via `ShowDialog(IWin32Window? owner = null)`: the form realizes, shows application-modal (disabling/parenting to the owner's window when given) and blocks in a nested native loop until it closes. The WinForms contract holds:

- Setting `Form.DialogResult` to anything but `None` while modal closes the dialog with that result; closing without one yields `Cancel`.
- A click on a `Button` with a non-`None` `Button.DialogResult` walks up to its owning form — however deep in the container tree — sets the result and closes; outside a modal loop it only sets `Form.DialogResult`.
- Assigning `Form.CancelButton` defaults that button's `DialogResult` to `Cancel` when it still has none; Enter/Escape click `AcceptButton`/`CancelButton` through the form's dialog-key chain, whichever control has the focus (see [form.md](form.md)).
- The form unrealizes on close (`FormClosed` fires, the peer is disposed) and can be shown again; calling `ShowDialog` while already modal throws `InvalidOperationException`.

`ModalTests` pin all of the above; `DialogTests` pin the option forwarding, filter parsing/validation, OK/Cancel round-trips of every common dialog and the no-backend exception; `DialogOptionsTests` pin every option's defaults and forwarding and the core's checks — prompts, warnings, extension rules, `FileOk`, the stay-open and reopen paths — through the headless dialog fakes.

## Notes

- Common dialogs are not controls: nothing realizes, there is no peer to keep — construct, set options, `ShowDialog()`, read the properties back after `OK`.
- `ShowDialog(owner)` takes any `IWin32Window`, as `Form.ShowDialog` and `MessageBox.Show(owner, …)` do: a control stands for its top-level form, another window for the open form with its `Handle`. Every common dialog opens over the owner's window, which takes no input meanwhile: owned by it on Win32, transient for it on GTK, a sheet on it on macOS. The macOS colour and font panels have no answer a sheet could end with and float above the owner as child windows instead ([docs/backends.md](../backends.md#dialog-owners)).
- `PrintDialog` and `PageSetupDialog` need no `[STAThread]` on Windows, unlike Windows Forms' (#1026): on an MTA thread, which a program with top-level statements has, the dialog runs on an STA thread of its own while the UI thread goes on handling messages.
- Per [docs/PRD.md](../PRD.md) §7.8: `MessageBox`, `ColorDialog`, `FontDialog`, the folder browser and the option sets are done; the file dialogs pend `FilterIndex` write-back (the extension rule therefore follows the entry the dialog opened on).

## Differences from System.Windows.Forms

- **`MessageBoxDefaultButton` and `MessageBoxOptions`** (the overloads that take them, with or without an owner) are honoured fully on Win32 (`MB_DEFBUTTON*`, `MB_RIGHT`, `MB_RTLREADING`, the desktop flags). GTK focuses the default button and lays a `RtlReading` box out right to left; macOS keeps its own default button. The themed box focuses the default button.
- **Every option exists; not every platform has every one.** The presentation hints that are Windows shell features (pinned places, the interaction requirement, the legacy dialog, the compact save dialog) work on Win32 and change nothing elsewhere; [docs/backends.md](../backends.md#common-dialog-options) lists each option per backend. A refused `FileOk` keeps the dialog open on all three platforms.
- **The members code uses beyond the options** (#769): every dialog's `Reset()` puts its options back to their defaults (a file dialog forgets its files, client GUID and custom places). `FileDialog.FileNames` is on the base, as in WinForms; `OpenFileDialog.SafeFileName`/`SafeFileNames` give the names without folders, `OpenFile()` opens the chosen file to read (open) or creates it to read and write (save). `ClientGuid` (file and folder dialogs), `CustomPlaces` (`FileDialogCustomPlace`: a path or a known folder GUID; `FileDialogCustomPlacesCollection.Add(path | guid)`) and `ColorDialog.CustomColors` (16 `0x00BBGGRR` slots, a copy on read) reach the backends as the table in [docs/backends.md](../backends.md#common-dialog-options) lists. A dialog of a project's own derives from `CommonDialog` and overrides `Reset()` and `RunDialog(nint hwndOwner)`, which `ShowDialog` calls with the owner window's native handle (0 without one). The Win32 hook procedures (`HookProc`, `OwnerWndProc`), the structure members `Instance` and `Options` and the `Component.Events` keys `EventFileOk`/`EventApply` are out of scope (`CommonDialogMembersTests`, `WinFormsCommonDialogTests`).
- On GTK, closing a message box via the window manager maps to the mildest verdict of its button set (see above) — Win32 disables the close box in the same situations instead.
