# TextBox

> A text input box backed by the platform's native editor — a Win32 `EDIT`, a `GtkEntry`/`GtkTextView` — so caret, selection, clipboard and IME behave exactly like every other text field on the user's desktop.

![TextBox in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.TextBox` · strategy: **native** · peer: `ITextBoxPeer`

## Usage

```csharp
var box = new TextBox
{
    PlaceholderText = "Name",
    MaxLength = 40,
    Bounds = new(20, 20, 200, 24),
};
box.TextChanged += (_, _) => Console.WriteLine(box.Text);
form.Controls.Add(box);

box.SelectionStart = 0;
box.SelectionLength = 4;      // select the first four characters
box.SelectedText = "Jane";    // replace them, caret lands after the insertion
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AcceptsReturn` | `bool` | `false` | Whether a multiline box keeps Enter (a newline) instead of activating the form's `AcceptButton`. Wired through the peer key seam. |
| `AcceptsTab` | `bool` | `false` | Whether the box keeps an unmodified Tab (a tab character) instead of moving focus. Wired through the peer key seam. |
| `AutoCompleteCustomSource` | `AutoCompleteStringCollection` | empty | The strings `AutoCompleteSource.CustomSource` completes from. Created on first use; assigning shares the given collection, whose `CollectionChanged` reports each change as in WinForms. |
| `AutoCompleteMode` | `AutoCompleteMode` | `None` | `Suggest` opens a list of matches under the box, `Append` fills in the rest of the first match (selected, so typing on replaces it), `SuggestAppend` does both. Single-line boxes only. |
| `AutoCompleteSource` | `AutoCompleteSource` | `None` | Where matches come from: `CustomSource`, `FileSystem` (files and folders of a typed rooted path) or `FileSystemDirectories`. `ListItems` belongs to the combo box and completes nothing here. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` drops the native editor's own frame — for a composite that draws its own field shell (the toolkit's `SearchBox`, `TokenBox`, up-downs and `PropertyGrid` do); `FixedSingle` and `Fixed3D` both show the platform's field frame. Live after realization. |
| `CharacterCasing` | `CharacterCasing` | `Normal` | Forces `Upper`/`Lower` casing. Changing it re-cases the current `Text`; while active, programmatic writes and user input are normalized alike. |
| `HideSelection` | `bool` | `true` | Whether the selection disappears while the box does not have focus. |
| `Lines` | `string[]` | `[]` | The text split at line breaks, WinForms-style: an empty box has no lines and a trailing break gives a trailing empty line. Assigning joins the lines with `\n`. |
| `MaxLength` | `int` | `0` | Maximum characters the user can type; 0 means unlimited. Negative values coerce to 0. |
| `Modified` | `bool` | `false` | Whether the user changed the text since it was last assigned. User edits set it, a programmatic `Text` clears it, `SelectedText`/`AppendText` leave it alone. |
| `Multiline` | `bool` | `false` | Multiline editor instead of a single-line entry. May recreate the native widget (see Notes). |
| `PasswordChar` | `char` | `'\0'` | Masks the displayed text with this character; `'\0'` turns masking off. |
| `PlaceholderText` | `string` | `""` | Greyed hint shown while the box is empty. Single-line only on most platforms. |
| `ReadOnly` | `bool` | `false` | Text can be selected and copied but not edited. |
| `ScrollBars` | `ScrollBars` | `None` | The bars a multiline box shows: `None`, `Horizontal`, `Vertical` or `Both`. A horizontal bar only shows while `WordWrap` is off. |
| `PreferredHeight` | `int` | — | The height one line of the font and the frame need: the line height plus 7 pixels unless `BorderStyle` is `None`, as in WinForms. Before realization the line height is estimated from the font size. |
| `SelectedText` | `string` | `""` | The selected run of `Text`; assigning replaces the selection and places the caret after the inserted text. |
| `SelectionLength` | `int` | `0` | Number of selected characters. Buffered/live like `SelectionStart`. |
| `SelectionStart` | `int` | `0` | Index of the first selected character (the caret position when nothing is selected). Buffered before realization, read live from the widget afterwards. |
| `ShortcutsEnabled` | `bool` | `true` | Whether the editing shortcuts (Ctrl+Z/Y/C/X/V/A, Ctrl+Back/Delete, Shift+Delete/Insert, Ctrl+Insert) and the native context menu work. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Left, centred or right text. Only the column counts: any `Top…`/`Bottom…` value reads back as its `Middle…` sibling. Win32 rebuilds the `EDIT` with `ES_CENTER`/`ES_RIGHT` (creation-time styles); GTK uses `gtk_entry_set_alignment` or the text view's justification; Cocoa sends `setAlignment:` to the field or text view. |
| `TextLength` | `int` | `0` | The number of characters in `Text`. |
| `UseSystemPasswordChar` | `bool` | `false` | Masks with the platform's standard glyph (`●`), overriding `PasswordChar`. |
| `WordWrap` | `bool` | `true` | Whether a multiline box wraps long lines at the box's width. |

### Events

| Name | Raised when |
|---|---|
| `AcceptsTabChanged`, `BorderStyleChanged`, `HideSelectionChanged`, `MultilineChanged`, `ReadOnlyChanged`, `TextAlignChanged` | The property of that name changed. |
| `ModifiedChanged` | `Modified` flipped. |

### Methods

| Name | Description |
|---|---|
| `AppendText(string text)` | Appends to the content and parks the caret at the end — the classic log-window helper. |
| `CanUndo` (property) | Whether `Undo` has an edit to take back. |
| `Clear()` | Empties the box, raising `TextChanged` when it held text. |
| `ClearUndo()` | Forgets the edit `Undo` would take back; assigning `Text` does the same. |
| `Copy()` | Puts the selection on the clipboard; nothing in a password box or without a selection. |
| `Cut()` | Copies the selection and removes it as an undoable edit; a `ReadOnly` box only copies. |
| `DeselectAll()` | Collapses the selection to a caret at its start. |
| `GetCharFromPosition(Point pt)` | The character nearest a point, or `'\0'` where there is none. |
| `GetCharIndexFromPosition(Point pt)` | The index of the character nearest a point (pixels from the box's top-left; a point past a character's middle counts as the next one), at most the last character; 0 before realization. |
| `GetFirstCharIndexFromLine(int lineNumber)` | The index the line starts at, or -1 past the last line; a negative line throws `ArgumentOutOfRangeException`. |
| `GetFirstCharIndexOfCurrentLine()` | The index the caret's line starts at. |
| `GetLineFromCharIndex(int index)` | The line, from 0, a character is on. |
| `GetPositionFromCharIndex(int index)` | The top-left of a character's cell in pixels; `Point.Empty` outside the text and before realization. |
| `Paste()` | Replaces the selection with the clipboard text, cased by `CharacterCasing`, cut to the room `MaxLength` leaves and, single-line, to the first line. Nothing in a `ReadOnly` box. |
| `Paste(string text)` | The same edit with the given text; the program's own write, so it works in a `ReadOnly` box too. |
| `ScrollToCaret()` | Scrolls a multiline box so the caret is in view. |
| `Select(int start, int length)` | Selects the given run (negative values clamp to zero); buffered until realization like the `Selection*` setters. |
| `SelectAll()` | Selects the whole content. |
| `Undo()` | Takes back the last edit — a typed run, a paste, a cut; a second call redoes it. One level, like the Win32 edit control. |

### Events

| Name | Description |
|---|---|
| `AcceptsTabChanged` / `BorderStyleChanged` / `MultilineChanged` / `ReadOnlyChanged` | Raised after the property changed to a different value. |

The inherited `Text` property is overridden: assigned text is normalized by `CharacterCasing` and pushed to the widget; user edits flow back from the peer and raise `TextChanged` exactly once — the peer's echo of a programmatic write never raises a second event.

Inherits the common members of [`Control`](control.md).

## Notes

- **Default size.** A new text box is 100×23, the Windows Forms `DefaultSize` (WinForms derives the height from the font: 23 in Segoe UI 9 pt, 20 in the .NET Framework's Microsoft Sans Serif 8.25 pt).
- Every setting is buffered until realization and flushed into the peer when the native widget is created; writes afterwards forward immediately. `TextBoxTests` pin the whole surface headlessly against the test backend's text-box peer.
- **Multiline recreates the widget.** Win32 `ES_MULTILINE` is a creation-time style, so flipping `Multiline` on a live control destroys and recreates the HWND (same control id, so `WM_COMMAND` routing survives); GTK swaps between a `GtkEntry` and a `GtkTextView` in a `GtkScrolledWindow`. Peers buffer their state and re-flush it into the fresh widget, so the swap is invisible — text and selection survive.
- **Platform limits, documented honestly.** Multiline placeholders are owner-drawn: neither Win32's cue banner (`EM_SETCUEBANNER`, single-line `EDIT` only) nor `GtkTextView` offers a native one, so each backend paints it after the widget's own draw while the box is empty — GTK off the view's `draw` signal, Win32 out of the `EDIT` subclass on `WM_PAINT`, into the control's own formatting rectangle so the hint sits where the first typed character will. It stays visible while the box has focus on both, which a cue banner would not. `MaxLength` and password masking are also entry-only on GTK (`GtkTextView` has no native limit or masking).
- `CharacterCasing` is normalized in the core — on assignment and on user input alike (a corrective push rewrites the widget when it disagrees) — so it behaves identically on every backend; no `ES_UPPERCASE`/`ES_LOWERCASE` style bits.
- [`MaskedTextBox`](maskedtextbox.md) and [`RichTextBox`](richtextbox.md) build on this control; [`SearchBox`](searchbox.md), [`ComboBox`](combobox.md) (editable style) and the spinners host one as their editor.
- **Key preview.** A native text box previews its keys through the form's dialog-key chain over the `ITextBoxPeer.KeyDown` seam: Enter reaches the `AcceptButton`, Escape the `CancelButton`, Tab/Shift+Tab navigate, and menu shortcuts fire — unless `AcceptsReturn`/`AcceptsTab` keep the key for a multiline editor.
- **Typed characters.** A key typed into the box raises `KeyDown`, then `KeyPress`, then `KeyUp`, as in WinForms. `KeyPress` fires once per character the box would insert: an input method's committed text once per character, and the control characters Windows types — Enter `'\r'`, Backspace `'\b'`, Escape, Ctrl+letter (`'\x01'`…, so a filter that handles every non-digit also stops Ctrl+V, as in WinForms). A handler that sets `Handled` keeps the character out (`if (!char.IsDigit(e.KeyChar)) e.Handled = true;`) and leaves a selection it was typed over in place; one that assigns `KeyChar` has its character inserted instead (`e.KeyChar = char.ToUpper(e.KeyChar);`). A paste, a drop and the program's own writes raise no `KeyPress`, and neither does a key the box took for itself (Enter on the `AcceptButton`, Tab navigation, a turned-off shortcut). `MaskedTextBox` and `RichTextBox` inherit this; the editable `ComboBox` and the up-downs raise the three events as themselves for their hosted editor. Win32 handles `WM_CHAR` inside the control's `base.WndProc` (an input method's result reaches it as `WM_IME_CHAR` → `WM_CHAR`) and takes the queued `WM_CHAR` of a consumed key back out; GTK filters the editor's `insert-text`, telling a paste (`paste-clipboard`, the middle button) and a drop apart from typing, and offers the control characters from the key press; Cocoa overrides `insertText:replacementRange:` on the box's text view and on the field editor its window lends a single-line box, and offers the control characters from the event loop.
  - Limits: on GTK and Cocoa a control character can be kept out but not replaced; a Cocoa password box (`NSSecureTextField` keeps AppKit's secure field editor) raises no `KeyPress`.
- **Auto-complete is the toolkit's own**, the same on every backend: an owner-drawn list in a popup under the box, painted in the platform's theme. Down/Up move through it and put the suggestion into the box, Enter takes it, Escape closes it and restores what was typed, a click commits. Append never completes after a deletion, so Backspace can always take a character away.
- **Per-backend notes.** `WordWrap` and `ScrollBars` are creation styles on Win32 (`ES_AUTOHSCROLL`, `WS_HSCROLL`/`WS_VSCROLL`) and rebuild the `EDIT`; GTK sets the text view's wrap mode and the scrolled window's policy (a hidden bar is `GTK_POLICY_EXTERNAL`, so the caret still scrolls into view); Cocoa switches the text container between tracking the view's width and growing sideways. `HideSelection` is `ES_NOHIDESEL` on Win32; GTK parks the selection while unfocused and puts it back on focus-in; Cocoa keeps drawing an unfocused selection in its inactive colour and has no switch to hide it. `ShortcutsEnabled` is enforced by the core on every backend, and Win32 and GTK also keep the native context menu shut.
- **Clipboard and undo.** `Copy`/`Cut`/`Paste` go through the backend clipboard, and a paste or cut is a user edit: it sets `Modified` and raises `TextChanged` once. The widget makes the edit itself where it can — Win32 `EM_REPLACESEL`, so the `EDIT`'s own undo buffer (`EM_UNDO`, `EM_CANUNDO`, `EM_EMPTYUNDOBUFFER`) records it and answers `Undo`/`CanUndo`/`ClearUndo` and Ctrl+Z. GTK 3 and Cocoa keep no usable undo buffer, so the core keeps one level itself, in the box's lazy extras: a run of typing is one step, a second `Undo` redoes, assigning `Text` forgets it, and Ctrl+Z reaches it. `ScrollToCaret` is `EM_SCROLLCARET`, `gtk_text_view_scroll_mark_onscreen` and `scrollRangeToVisible:`.

- **Lines and positions per backend.** Where the platform wraps lines, they are counted as displayed: Win32 asks the `EDIT` (`EM_LINEFROMCHAR`, `EM_LINEINDEX`, `EM_POSFROMCHAR`, `EM_CHARFROMPOS`, the rich edit's 32-bit forms), and its positions are client coordinates inside the frame, as in WinForms; GTK counts the display lines of the multiline `GtkTextView` and locates characters by its cells, and in a single-line `GtkEntry` by its Pango layout, from the widget's top-left. Cocoa and the headless backend count the line breaks of `Text`, and the core measures positions with the backend's text measure (one pixel in from the top-left, line by line, not wrapped). Before realization lines are counted from `Text` and positions are empty, where WinForms would create the window.

## Differences from System.Windows.Forms.TextBox

- **`BorderStyle.FixedSingle` looks like `Fixed3D`** — the native editor has one frame style per platform, so only `None` vs. framed is distinguished.
- **`TextAlign` is a `ContentAlignment`**, not a `HorizontalAlignment` — the toolkit has one alignment enum; `HorizontalAlignment.Left`/`Center`/`Right` are `MiddleLeft`/`MiddleCenter`/`MiddleRight`, which is how the WinForms importer maps them.
- **`MaxLength` defaults to `0` = unlimited** — WinForms defaults to 32767. Same property name, different default and sentinel. The WinForms importer writes WinForms' default out where a form leaves it unset (#546).
- **Undo is one level on every backend**, as the Win32 `EDIT` keeps it; on GTK 3 and Cocoa the core's buffer stands in for the missing native one.
- **`AutoCompleteSource` has no shell sources**: `HistoryList`, `RecentlyUsedList` and `AllUrl` are Windows shell lists with no cross-platform counterpart; the importer maps them to `None`, and `AllSystemSources` to `FileSystem`.
- **No `ImeMode` on the box**: the platform's input method serves every text widget as the user switched it. The `ImeMode` enum exists with the WinForms values, so imported code that carries a mode compiles; the importer drops `ImeMode` assignments.
- **A multiline box shows no scroll bar by default**, as in WinForms; set `ScrollBars` for one.
- `Select`/`SelectAll`/`Clear`/`AppendText` and the `Selection*` trio match WinForms; `AcceptsReturn`/`AcceptsTab` steer Enter/Tab through the peer key seam (see above).
