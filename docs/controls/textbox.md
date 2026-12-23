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
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` drops the native editor's own frame — for a composite that draws its own field shell (the toolkit's `SearchBox`, `TokenBox`, up-downs and `PropertyGrid` do); `FixedSingle` and `Fixed3D` both show the platform's field frame. Live after realization. |
| `CharacterCasing` | `CharacterCasing` | `Normal` | Forces `Upper`/`Lower` casing. Changing it re-cases the current `Text`; while active, programmatic writes and user input are normalized alike. |
| `MaxLength` | `int` | `0` | Maximum characters the user can type; 0 means unlimited. Negative values coerce to 0. |
| `Multiline` | `bool` | `false` | Multiline editor with vertical scrolling instead of a single-line entry. May recreate the native widget (see Notes). |
| `PasswordChar` | `char` | `'\0'` | Masks the displayed text with this character; `'\0'` turns masking off. |
| `PlaceholderText` | `string` | `""` | Greyed hint shown while the box is empty. Single-line only on most platforms. |
| `ReadOnly` | `bool` | `false` | Text can be selected and copied but not edited. |
| `SelectedText` | `string` | `""` | The selected run of `Text`; assigning replaces the selection and places the caret after the inserted text. |
| `SelectionLength` | `int` | `0` | Number of selected characters. Buffered/live like `SelectionStart`. |
| `SelectionStart` | `int` | `0` | Index of the first selected character (the caret position when nothing is selected). Buffered before realization, read live from the widget afterwards. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Left, centred or right text. Only the column counts: any `Top…`/`Bottom…` value reads back as its `Middle…` sibling. Win32 rebuilds the `EDIT` with `ES_CENTER`/`ES_RIGHT` (creation-time styles); GTK uses `gtk_entry_set_alignment` or the text view's justification; Cocoa sends `setAlignment:` to the field or text view. |
| `UseSystemPasswordChar` | `bool` | `false` | Masks with the platform's standard glyph (`●`), overriding `PasswordChar`. |

### Methods

| Name | Description |
|---|---|
| `AppendText(string text)` | Appends to the content and parks the caret at the end — the classic log-window helper. |
| `Clear()` | Empties the box, raising `TextChanged` when it held text. |
| `Select(int start, int length)` | Selects the given run (negative values clamp to zero); buffered until realization like the `Selection*` setters. |
| `SelectAll()` | Selects the whole content. |

### Events

| Name | Description |
|---|---|
| `AcceptsTabChanged` / `BorderStyleChanged` / `MultilineChanged` / `ReadOnlyChanged` | Raised after the property changed to a different value. |

The inherited `Text` property is overridden: assigned text is normalized by `CharacterCasing` and pushed to the widget; user edits flow back from the peer and raise `TextChanged` exactly once — the peer's echo of a programmatic write never raises a second event.

Inherits the common members of [`Control`](control.md).

## Notes

- Every setting is buffered until realization and flushed into the peer when the native widget is created; writes afterwards forward immediately. `TextBoxTests` pin the whole surface headlessly against the test backend's text-box peer.
- **Multiline recreates the widget.** Win32 `ES_MULTILINE` is a creation-time style, so flipping `Multiline` on a live control destroys and recreates the HWND (same control id, so `WM_COMMAND` routing survives); GTK swaps between a `GtkEntry` and a `GtkTextView` in a `GtkScrolledWindow`. Peers buffer their state and re-flush it into the fresh widget, so the swap is invisible — text and selection survive.
- **Platform limits, documented honestly.** Multiline placeholders are owner-drawn: neither Win32's cue banner (`EM_SETCUEBANNER`, single-line `EDIT` only) nor `GtkTextView` offers a native one, so each backend paints it after the widget's own draw while the box is empty — GTK off the view's `draw` signal, Win32 out of the `EDIT` subclass on `WM_PAINT`, into the control's own formatting rectangle so the hint sits where the first typed character will. It stays visible while the box has focus on both, which a cue banner would not. `MaxLength` and password masking are also entry-only on GTK (`GtkTextView` has no native limit or masking).
- `CharacterCasing` is normalized in the core — on assignment and on user input alike (a corrective push rewrites the widget when it disagrees) — so it behaves identically on every backend; no `ES_UPPERCASE`/`ES_LOWERCASE` style bits.
- [`MaskedTextBox`](maskedtextbox.md) and [`RichTextBox`](richtextbox.md) build on this control; [`SearchBox`](searchbox.md), [`ComboBox`](combobox.md) (editable style) and the spinners host one as their editor.
- **Key preview.** A native text box previews its keys through the form's dialog-key chain over the `ITextBoxPeer.KeyDown` seam: Enter reaches the `AcceptButton`, Escape the `CancelButton`, Tab/Shift+Tab navigate, and menu shortcuts fire — unless `AcceptsReturn`/`AcceptsTab` keep the key for a multiline editor.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.3): word-wrap control and an undo API.

## Differences from System.Windows.Forms.TextBox

- **`BorderStyle.FixedSingle` looks like `Fixed3D`** — the native editor has one frame style per platform, so only `None` vs. framed is distinguished.
- **`TextAlign` is a `ContentAlignment`**, not a `HorizontalAlignment` — the toolkit has one alignment enum; `HorizontalAlignment.Left`/`Center`/`Right` are `MiddleLeft`/`MiddleCenter`/`MiddleRight`, which is how the WinForms importer maps them.
- **`MaxLength` defaults to `0` = unlimited** — WinForms defaults to 32767. Same property name, different default and sentinel.
- **No `Modified` flag, no undo** (`Undo`/`CanUndo`/`ClearUndo`), **no `ScrollBars`** (a multiline box always scrolls vertically), **no `Lines` array** and no `WordWrap` toggle.
- `Select`/`SelectAll`/`Clear`/`AppendText` and the `Selection*` trio match WinForms; `AcceptsReturn`/`AcceptsTab` steer Enter/Tab through the peer key seam (see above).
