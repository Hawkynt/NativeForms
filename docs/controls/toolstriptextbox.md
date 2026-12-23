# ToolStripTextBox

> A tool strip item hosting the toolkit's native `TextBox` — the search or filter field of a toolbar,
> the counterpart of WinForms `ToolStripTextBox`.

![ToolStripTextBox in the NativeForms demo](../screenshots/20-toolbars.png)

`Hawkynt.NativeForms.ToolStripTextBox` · strategy: hosted [`TextBox`](textbox.md) (native: Win32
`EDIT`, `GtkEntry`, `NSTextField`) · base: `ToolStripControlHost` ([toolstrip.md](toolstrip.md))

## Usage

```csharp
var search = new ToolStripTextBox { PlaceholderText = "Search", HostWidth = 160 };
search.TextChanged += (_, _) => view.Filter = search.Text;
search.KeyDown += (_, e) => {
  if (e.KeyCode == Keys.Enter)
    view.FindNext();
};
strip.Items.Add(search);
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `AcceptsReturn` / `AcceptsTab` | `bool` | `false` | Whether the box keeps Enter (multiline) or Tab. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` drops the editor's frame. |
| `CharacterCasing` | `CharacterCasing` | `Normal` | Forces upper or lower case. |
| `HostWidth` | `int` | `100` | The slot the bar reserves, inner padding included (WinForms' default width). It does not change with the text. |
| `MaxLength` | `int` | `0` | Maximum characters the user can type; 0 means unlimited. |
| `Multiline` | `bool` | `false` | Multiline editor instead of a single-line entry. |
| `PlaceholderText` | `string` | `""` | Greyed hint while the box is empty. |
| `ReadOnly` | `bool` | `false` | Selectable and copyable, not editable. |
| `SelectionStart`, `SelectionLength`, `SelectedText` | | | The selection, as on `TextBox`. |
| `Text` | `string` | `""` | The box's content. |
| `TextBox` | `TextBox` (get) | | The hosted box; every other member forwards to it. |
| `TextBoxTextAlign` | `ContentAlignment` | `MiddleLeft` | Left, centred or right text ([`TextBox.TextAlign`](textbox.md)). |
| `Select(start, length)`, `SelectAll()`, `Clear()`, `AppendText(text)` | methods | | As on `TextBox`. |

The `ToolStripControlHost` members apply too: `Control`, `Focus()`, and the forwarded `TextChanged`
(once per user edit), `KeyDown`, `KeyUp`, `KeyPress`, `Enter`, `Leave`, `GotFocus` and `LostFocus`
events, plus the item model (`Enabled`, `Visible`, `ToolTipText`, `Tag`).

## Notes

- **Native editor.** The box is the platform's own text field on every backend, so caret,
  selection, clipboard and IME behave as everywhere else on the desktop; keys pass through the
  form's dialog-key chain first (Enter reaches the `AcceptButton` unless a `KeyDown` handler claims
  it).
- **Width.** The slot is `HostWidth` wide whatever is typed; the box scrolls its text horizontally.
- **Overflow.** When the bar is too narrow, the item moves into the overflow menu like any other
  item: the box is hidden and the item is listed as a row showing its text (the item caption mirrors
  it, with `&` shown as typed). With room again, the box comes back in its slot with its text.
- Testable headlessly: `ToolStripHostedItemTests` pin typing, the fixed width, the forwarding to the
  native editor and the overflow round trip.

## Differences from System.Windows.Forms.ToolStripTextBox

- **`TextBoxTextAlign` is a `ContentAlignment`**, not a `HorizontalAlignment`; the importer maps
  `Left`/`Center`/`Right` to `MiddleLeft`/`MiddleCenter`/`MiddleRight`.
- The overflow menu lists the item as a row with its text rather than hosting the box in the
  drop-down; picking the row raises the item's `Click`.
- **No `Lines`.** The importer translates WinForms' `Lines` into `Text`: an assignment joins the lines
  with `Environment.NewLine`, a read splits `Text` at its line breaks.
- No `Modified`, `HideSelection`, `ShortcutsEnabled`, `WordWrap`, auto-completion or the
  `…Changed` notifications for the individual settings (`ReadOnlyChanged`,
  `TextBoxTextAlignChanged`, …).
- `Text` hides the item caption (`ToolStripItem.Text`), as in WinForms; read through a
  `ToolStripItem` reference it returns the mirrored caption.
