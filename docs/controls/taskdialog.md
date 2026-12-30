# TaskDialog

> The task dialog: a message box with a heading, an icon, standard and custom buttons or command links, radio buttons, a verification box, an expander, a footnote and a progress bar. Everything on it can change while it shows, and it can move from page to page. The API is Windows Forms' `TaskDialog`, so code written for it converts by namespace alone.

![The task dialog in the NativeForms demo](../screenshots/33-taskdialog.png)

`Hawkynt.NativeForms.TaskDialog` (static `ShowDialog`) · `TaskDialogPage` · strategy: **native** on Win32 (`TaskDialogIndirect` from ComCtl32 version 6), **composed** from the toolkit's own controls in the platform's theme on GTK and macOS, and on Win32 under a dark theme

## Usage

```csharp
var save = new TaskDialogButton("&Save");
var dontSave = new TaskDialogButton("Do&n't save");
var page = new TaskDialogPage {
    Caption = "Editor",
    Heading = "Do you want to save changes to Untitled?",
    Icon = TaskDialogIcon.Warning,
    Buttons = { save, dontSave, TaskDialogButton.Cancel },
    Verification = "Do not ask again",
};

var result = TaskDialog.ShowDialog(this, page);
if (result == save)
    Save();
else if (result == TaskDialogButton.Cancel)
    return;
```

`ShowDialog(page[, startupLocation])` centres the dialog on the screen, `ShowDialog(owner, page[, startupLocation])` owns it by the owner's form (any `IWin32Window`) and centres it there. Both block until the dialog closes and return the button that closed it: the page's own instance, or for a standard result the page lacks (Cancel from the close box, the OK a page without buttons shows) a hidden placeholder that compares equal to `TaskDialogButton.Cancel` or `TaskDialogButton.OK`. Standard buttons compare by result, so `result == TaskDialogButton.Yes` works with any `Yes`. Run it on the UI thread from inside `Application.Run`.

## TaskDialogPage

| Name | Type | Default | Description |
|---|---|---|---|
| `Caption` | `string?` | `null` | The window title; empty shows the program's name, as Windows does. Changes while shown. |
| `Heading` | `string?` | `null` | The main instruction, larger above the text. Changes while shown. |
| `Text` | `string?` | `null` | The content text. Changes while shown. |
| `Icon` | `TaskDialogIcon?` | `null` | `Information`, `Warning`, `Error`, `Shield`, the shield bars (`ShieldBlueBar`, `ShieldGrayBar`, `ShieldWarningYellowBar`, `ShieldErrorRedBar`, `ShieldSuccessGreenBar`, which put the heading on a coloured band), or `new TaskDialogIcon(image)`. Changes while shown. |
| `Buttons` | `TaskDialogButtonCollection` | empty | Standard buttons, custom buttons and command links; a page cannot mix custom buttons with command links. Without any the dialog shows an OK. |
| `DefaultButton` | `TaskDialogButton?` | `null` | The button Enter presses; `null` for the first. |
| `RadioButtons` | `TaskDialogRadioButtonCollection` | empty | At most one checked. |
| `Verification` | `TaskDialogVerificationCheckBox?` | `null` | The check box at the bottom ("Do not show again"); a string converts to one. |
| `Expander` | `TaskDialogExpander?` | `null` | Text behind a "See details" toggle, after the text or after the footnote (`Position`). |
| `Footnote` | `TaskDialogFootnote?` | `null` | The line at the very bottom, with its own icon; a string converts to one. |
| `ProgressBar` | `TaskDialogProgressBar?` | `null` | `State` (`Normal`, `Paused`, `Error`, `Marquee`, `MarqueePaused`), `Minimum`, `Maximum`, `Value`, `MarqueeSpeed`. Changes while shown. |
| `AllowCancel` | `bool` | `false` | Escape, Alt+F4 and the close box close the dialog with Cancel. A Cancel button allows it too. |
| `AllowMinimize` | `bool` | `false` | The window can be minimized. |
| `SizeToContent` | `bool` | `false` | The width follows the content instead of the standard width. |
| `RightToLeftLayout` | `bool` | `false` | Lays the dialog out right to left. |
| `EnableLinks` | `bool` | `false` | `<a href="…">…</a>` in the texts are links that raise `LinkClicked`. |
| `BoundDialog` | `TaskDialog?` | — | The dialog showing the page, while it does. |

Events: `Created` (the page shows), `Destroyed` (it goes: the dialog closed or navigated away), `HelpRequest` (F1 or the Help button), `LinkClicked`. `Navigate(page)` replaces the shown page by another; the old page raises `Destroyed`, the new one `Created`. A button whose `Click` navigates does not close the dialog.

Properties that shape the page (`AllowCancel`, the collections, `Visible` of a button, which controls the page has) cannot change while it shows and throw `InvalidOperationException`; texts, icons, `Enabled`, `ShowShieldIcon`, the checked radio button, the verification box and the progress bar can.

## Buttons

`TaskDialogButton.OK`, `Cancel`, `Abort`, `Retry`, `Ignore`, `Yes`, `No`, `Close`, `Help`, `TryAgain`, `Continue` each return a new standard button. `new TaskDialogButton(text, enabled, allowCloseDialog)` is a custom one, `new TaskDialogCommandLinkButton(text, descriptionText, …)` a command link with a note under its caption. `Click` comes before the dialog closes; `AllowCloseDialog = false` keeps it open. `Help` never closes, it raises `HelpRequest`. `PerformClick()` presses a button of the shown page. `TaskDialog.Close()` ends the dialog with Cancel without raising any `Click`.

## Where it differs by platform

The Win32 dialog is Windows' own, laid out, worded and localised by Windows. Elsewhere the dialog is composed of the toolkit's controls: the icon left of a column with the heading, the text, the progress bar, the radio buttons and the command links; below it the expander's toggle and the push buttons, then the verification box and the footnote under a rule. The expander's captions default to `Strings.TaskDialogShowDetails` and `Strings.TaskDialogHideDetails`, the standard buttons' to `MessageBox.ButtonCaptions`. `TaskDialog.UseOwnerDrawn` (`bool?`) forces the composed dialog on or off on Win32; left `null` it is used under a dark theme, as for `MessageBox`.

## Notes

- The composed dialog has no elevation shield on push buttons (a command link shows one), and its progress bar shows `Paused` and `Error` as `Normal`.
- Links in the composed dialog are reached with the mouse; Tab does not stop on them.
- `TaskDialogIcon` takes an `IImage`; on Win32 an image the toolkit holds the pixels of (a decoded or `AnimatedImage`) becomes the dialog's icon, any other is left out.
- Tests: `TaskDialogTests` (the rules, through a peer that answers as Win32 does), `TaskDialogFormTests` (the composed dialog), `Win32TaskDialogTests` (struct layout, and a real dialog on Windows), `WinFormsTaskDialogImportTests` (conversion).

## Differences from System.Windows.Forms

- `ShowDialog` takes a `Form` owner; the `IWin32Window` and window handle overloads and `ShowDialogAsync` are not offered.
- `TaskDialogIcon` is built from an `IImage` rather than a `System.Drawing.Icon` or `Bitmap`; its `Handle` is not exposed.
- The composed dialog ignores `TaskDialogButton.ShowShieldIcon` on push buttons and the progress bar's `Paused`/`Error` colours.
