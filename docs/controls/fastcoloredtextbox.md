# FastColoredTextBox

> The code editor of Pavel Torgashov's FastColoredTextBox, ported in a package of its own so that an application written for it keeps its code. New applications use [CodeTextBox](codetextbox.md), which is part of the core package.

`FastColoredTextBoxNS.FastColoredTextBox` · package: `Hawkynt.NativeForms.FastColoredTextBox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
using FastColoredTextBoxNS;

var editor = new FastColoredTextBox { Dock = DockStyle.Fill, Language = Language.CSharp, ShowFoldingLines = true };
editor.TextChanged += (_, e) => e.ChangedRange.SetStyle(todoStyle, @"\bTODO\b");
```

## Which editor

| | `CodeTextBox` | `FastColoredTextBox` |
|---|---|---|
| Package | `Hawkynt.NativeForms` | `Hawkynt.NativeForms.FastColoredTextBox` |
| For | new code | code that uses the `FCTB` package |
| Text model | document with spans, carets, folds | `Range`, `Place`, 16 `Style`s per text, `TextSource` |
| Language features | highlighters, completion, diagnostics, code actions, signature help, minimap | `SyntaxHighlighter`, `AutocompleteMenu`, hints, macros, `DocumentMap` |

The two share no code and no types.

## What differs from the original

- Event arguments, colours, fonts, pens and brushes are the types the [WinForms import](../designer.md) writes: the toolkit's and those of `Hawkynt.NativeForms.WinForms`.
- `Print` uses the toolkit's print, page setup and preview dialogs. `PrintDialogSettings.Header` and `Footer` keep their codes (`&w`, `&d`, `&D`, `&t`, `&T`, `&p`, `&P`, `&&`, `&b`).
- The caret is drawn by the control and blinks at the system's rate.
- `ImmGetContext` and `ImmAssociateContext` are missing: the platform's input method needs neither.

## Tests

`EditorTextTests` and `EditorViewTests`.
