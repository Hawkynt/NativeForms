# CodeTextBox

> An owner-drawn multi-line code surface: a line-number gutter, a current-line highlight, tab/auto-indent handling, a pluggable delegate tokenizer that colours keyword/string/comment/number spans, and an optional completion drop-down. The editor an IDE is built on — [`RichTextBox`](richtextbox.md) only covers flat RTF.

![CodeTextBox in the NativeForms demo](../screenshots/29-editors.png)

`Hawkynt.NativeForms.CodeTextBox` · strategy: **owner-drawn + completion popup** · peer: `ICanvasPeer`

## Usage

```csharp
var editor = new CodeTextBox { Bounds = new(0, 0, 580, 380), TabWidth = 4 };
editor.Tokenizer = line => Tokenize(line);                       // -> IReadOnlyList<CodeToken>
// or, for constructs spanning lines (state 1 = inside /* ... */):
editor.StatefulTokenizer = (line, state) => TokenizeSql(line, state);   // -> (tokens, endState)
editor.CompletionProvider = prefix => Keywords.Where(k => k.StartsWith(prefix)).ToArray();
// or rich items with a kind glyph, a detail, documentation and insert text:
editor.RichCompletionProvider = prefix => [
  new CodeCompletionItem("WriteLine", CodeCompletionKind.Method) {
    Detail = "void WriteLine(string)",
    Documentation = "Writes the string followed by a line terminator.",
    InsertText = "WriteLine()",
  },
  "plain",                                                       // a string is a Text item
];
editor.Text = File.ReadAllText(path);
form.Controls.Add(editor);

// Place an own popup (parameter info, rich completion) under the caret:
var caret = editor.CaretBounds;
var screen = editor.PointToScreen(new Point(caret.Left, caret.Bottom));
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `CanRedo` | `bool` | `false` | Whether an undone edit can be redone. |
| `CanUndo` | `bool` | `false` | Whether there is an edit to undo. |
| `CaretBounds` | `Rectangle` | — | The caret as a 1-px-wide, line-high rectangle in client coordinates; its bottom is where a popup goes. |
| `CaretColumn` | `int` | `0` | The caret's zero-based column. |
| `CaretLine` | `int` | `0` | The caret's zero-based line. |
| `CompletionProvider` | `Func<string, IReadOnlyList<string>>?` | `null` | Produces candidates for the identifier prefix before the caret. Invoked on Ctrl+Space and as an identifier is typed; return an empty list to close the list. |
| `HighlightCurrentLine` | `bool` | `true` | Whether the caret's line is tinted. |
| `RichCompletionProvider` | `Func<string, IReadOnlyList<CodeCompletionItem>>?` | `null` | Produces rich completion items for the identifier prefix; wins over `CompletionProvider`. `null` entries are skipped, a `null` list closes the drop-down. |
| `Lines` | `IReadOnlyList<string>` | one empty line | The document lines. |
| `SelectedText` | `string` | empty | The selected text, lines joined with `\n`. Assigning replaces the selection (or inserts at the caret), leaves the caret after it and raises `TextChanged`. |
| `SelectionLength` | `int` | `0` | Selected characters, a line break counting as one. Setting keeps `SelectionStart`. |
| `SelectionStart` | `int` | `0` | Offset of the selection's lower end (the caret when nothing is selected). Setting keeps `SelectionLength`. |
| `ShowLineNumbers` | `bool` | `true` | Whether the gutter is drawn. |
| `StatefulTokenizer` | `Func<string, int, (IReadOnlyList<CodeToken> Tokens, int EndState)>?` | `null` | A tokenizer carrying state across lines (multi-line comments/strings): gets a line and the state entering it (`0` on line one), returns its spans and the state entering the next line. States are cached per line and recomputed from an edited line down. Wins over `Tokenizer`. |
| `TabWidth` | `int` | `4` | Tab stop width in spaces; Tab inserts this many. Clamped to 1–16. |
| `Text` | `string` | empty | The whole document. Getting joins lines with `\n`; setting splits on newlines and resets the caret. |
| `Tokenizer` | `Func<string, IReadOnlyList<CodeToken>>?` | `null` | Splits one line into coloured spans. Called per visible line per paint — keep it cheap. |

### Methods

| Name | Description |
|---|---|
| `ClearUndo()` | Forgets the undo and redo history. |
| `Copy()` | Copies the selection to the clipboard; no-op without a selection. |
| `Cut()` | Moves the selection to the clipboard; no-op without a selection. |
| `GetFirstCharIndexFromLine(int)` | Offset of a line's first character, or `-1` for a line that does not exist. |
| `GetLineFromCharIndex(int)` | The line holding an offset, clamped to the document. |
| `GetPositionFromCharIndex(int)` | Client-coordinate top-left of an offset's character cell, after the gutter and the scroll (negative Y above the view). |
| `Paste()` | Replaces the selection with the clipboard text (line breaks normalized); no-op when the clipboard holds no text. |
| `Redo()` | Re-applies the last undone edit, caret after it; no-op when there is nothing to redo. |
| `ScrollToCaret()` | Scrolls the caret's line into view. |
| `Select(int start, int length)` | Selects a run of characters, both arguments clamped to the document; the caret moves to its end. Does not scroll. |
| `SelectAll()` | Selects the whole document. |
| `ShowCompletion()` | Opens or refilters the completion list for the identifier before the caret. |
| `Undo()` | Reverts the last edit and restores the selection it replaced; no-op when there is nothing to undo. |

### `CodeToken`

A span within a single line: `Start`, `Length` and either a `CodeTokenKind` of `Comment`, `Keyword`, `Number`, `Plain`, `String` or `Type`, each mapped to a colour, or — via `new CodeToken(start, length, color)` — an explicit `Color` for any further token class (operators, parameters, functions, …). `Color.Empty` draws the span as plain text.

### `CodeCompletionItem`

One completion entry. `new CodeCompletionItem(text)` or `new CodeCompletionItem(text, kind)`; a `string` converts implicitly to a `Text` item.

| Name | Type | Description |
|---|---|---|
| `Text` | `string` | The label shown, and what is inserted without `InsertText`. Required. |
| `Kind` | `CodeCompletionKind` | Selects the glyph: `Text`, `Keyword`, `Snippet`, `Variable`, `Field`, `Property`, `Method`, `Function`, `Constructor`, `Event`, `Class`, `Struct`, `Interface`, `Enum`, `EnumMember`, `Constant`, `Namespace`. |
| `Detail` | `string?` | A short annotation (signature, type) drawn right-aligned in the row in the disabled-text colour. |
| `Documentation` | `string?` | Help text shown in a strip under the list while the item is selected; word-wrapped, line breaks kept. |
| `InsertText` | `string?` | Committed instead of `Text`; may span lines. |
| `Image` | `IImage?` | Drawn instead of the kind's glyph, scaled to the glyph cell. |

## Notes

- **Offsets** (`SelectionStart`, `Select`, `GetFirstCharIndexFromLine`) index into `Text`, so a line break counts as one character.
- **Undo history**: every edit (typing, Enter, Backspace/Delete, cut, paste, `SelectedText`, an accepted completion) is one step; consecutive typed characters merge into one until the caret moves. Setting `Text` clears the history. The history is unbounded.
- Editing keys: arrows/Home/End/PageUp/PageDown (with Shift to extend the selection), Ctrl+A, Ctrl+C/Ctrl+Insert (copy), Ctrl+X/Shift+Delete (cut), Ctrl+V/Shift+Insert (paste), Ctrl+Z (undo), Ctrl+Y/Ctrl+Shift+Z (redo), Enter (splits and copies the leading indent), Tab (inserts spaces), Backspace and Delete (merging lines at the boundaries).
- **Tab and Enter are claimed via `IsInputKey`**, so the form's dialog-key chain does not steal Tab for focus navigation or Enter for the accept button.
- **Driving an own popup** (rich completion, parameter info) while the editor keeps focus: handle `KeyDown` and set `Handled` for the keys the popup takes (Up/Down/Enter/Tab); claim Escape — which the form would send to its `CancelButton` — with `PreviewKeyDown` and `IsInputKey = true`, then handle it in `KeyDown` too.
- The caret, selection and coloured spans are positioned by **measured** substring widths, not a monospace estimate, so they stay aligned under a proportional font.
- The completion list is a grabbing popup whose keys are routed back into the editor; Enter or Tab accepts, Escape closes, and typing keeps filtering. It shows at most 8 rows.
- **Rich items**: every kind has a built-in glyph drawn through `IGraphics` (no image resources): data members in the theme accent, callables purple, types and literals in the token palette, words in the text colours; on the selected row the glyph takes the selection text colour. A list made only of `Text` items without images has no glyph column, so a plain `CompletionProvider` looks as before.
- **Popup width** is measured from the widest row (glyph cell + text + 16 px gap + detail + padding), clamped to 120–480 px (240 px minimum when an item has documentation), all in 96-dpi pixels scaled to the DPI. A text or detail that does not fit is ellipsized; the text keeps priority over the detail. Refiltering resizes the open popup in place.
- **Documentation** is a strip at the bottom of the same popup, not a second popup: it is as tall as the longest wrapped documentation among the shown items (at most 4 lines, the cut marked with `…`), so moving the selection never resizes or moves anything. Measurement and wrapping happen when the list is built; a repaint neither measures nor allocates.

## Differences from WinForms

No equivalent; `RichTextBox` is the nearest and offers no gutter, tokenizer or completion.

## Not yet implemented

See [docs/PRD.md](../PRD.md) §7.10: find & replace, bracket matching, code folding, and word wrap.
