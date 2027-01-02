# MaskedTextBox

> A [`TextBox`](textbox.md) whose content is forced through an input mask — phone numbers, dates, license keys. The mask engine lives entirely in the core, so it behaves identically over every backend's plain native text widget.

![MaskedTextBox in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.MaskedTextBox` · strategy: **native** (core mask engine over the `TextBox` widget) · peer: `ITextBoxPeer`

## Usage

```csharp
var phone = new MaskedTextBox { Mask = "(000) 000-0000", Bounds = new(20, 20, 160, 24) };
form.Controls.Add(phone);

phone.Text = "1234567890";                    // maps into the slots: "(123) 456-7890"
var complete = phone.MaskCompleted;           // true — every required slot is filled
var raw = phone.GetTextWithoutPromptOrLiterals(); // "1234567890"

var date = new MaskedTextBox("00/00/0000") { ValidatingType = typeof(DateTime) };
date.TypeValidationCompleted += (_, e) => {
    if (!e.IsValidInput)
        e.Cancel = true;                      // keep the focus until the date parses
};
```

## The mask language

The familiar Windows Forms subset:

| Character | Meaning |
|---|---|
| `0` | Required digit |
| `9` | Optional digit |
| `L` | Required letter |
| `?` | Optional letter |
| `A` | Required letter or digit |
| `a` | Optional letter or digit |
| `#` | Optional digit, `+`, `-` or space |
| `&` | Any character, required |
| `C` | Any character, optional |
| `.` `,` `:` `/` `$` | The `Culture`'s decimal, thousands, time and date separators and currency symbol |
| `>` `<` `\|` | Upper-case, lower-case, or leave the case of what follows |
| `\` | Escapes the next character into a literal |
| anything else | A literal, rendered as-is and never edited |

Unfilled slots render as `PromptChar`.

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AllowPromptAsInput` | `bool` | `true` | Whether typing the prompt character is accepted (it leaves the slot empty). |
| `AsciiOnly` | `bool` | `false` | Whether only ASCII letters and digits fill the letter and alphanumeric slots. |
| `BeepOnError` | `bool` | `false` | Whether a rejected character rings the platform's error sound. |
| `FormatProvider` | `IFormatProvider?` | `null` | What `ValidatingType` parses the content with; `null` parses with `Culture`. The placeholders keep following `Culture`. |
| `Culture` | `CultureInfo` | current culture | Supplies the separators and currency symbol of the placeholders; changing it lays the content out again. |
| `CutCopyMaskFormat` | `MaskFormat` | `IncludeLiterals` | What Ctrl+C / Ctrl+X and `Copy()` / `Cut()` put on the clipboard. |
| `HidePromptOnLeave` | `bool` | `false` | Whether the prompts disappear while the box does not have focus. |
| `InsertKeyMode` | `InsertKeyMode` | `Default` | `Insert`, `Overwrite`, or `Default`: insert, with the Insert key toggling overwrite. |
| `IsOverwriteMode` | `bool` (get) | `false` | Whether typing replaces characters rather than shifting them right. |
| `Mask` | `string` | `""` | The input mask. Setting it re-maps the current content into the new mask; content that no longer fits is discarded (all-prompts rendering). An empty mask turns the box back into a plain `TextBox`. |
| `MaskCompleted` | `bool` (get) | `true` | Whether every required slot is filled. Always `true` without a mask. |
| `MaskFull` | `bool` (get) | `true` | Whether every slot, required or optional, is filled. |
| `PromptChar` | `char` | `'_'` | The character rendered in unfilled slots. Changing it re-renders the content; slots holding the old prompt adopt the new one. |
| `RejectInputOnFirstFailure` | `bool` | `false` | Whether a paste is refused as a whole when one character does not fit; otherwise the characters that fit are kept. |
| `ResetOnPrompt` | `bool` | `true` | Whether typing the prompt character clears a filled slot. |
| `ResetOnSpace` | `bool` | `true` | Whether typing a space clears a filled slot. |
| `SkipLiterals` | `bool` | `true` | Whether typing a literal's character just moves past it. |
| `Text` | `string` | `""` | The content in `TextMaskFormat`; assigning maps the value into the slots. |
| `TextMaskFormat` | `MaskFormat` | `IncludeLiterals` | Whether `Text` includes the prompts, the literals, both or neither. |
| `MaskedTextProvider` | `MaskedTextProvider?` | `null` | Read-only: a copy of the box's mask, culture, prompt and password characters, options and input as the .NET `System.ComponentModel.MaskedTextProvider`; changing the copy leaves the box alone. `null` without a mask. |
| `ValidatingType` | `Type?` | `null` | The type the content is parsed as when the box is validated. The common types (`DateTime`, `DateOnly`, `TimeOnly`, `TimeSpan`, `DateTimeOffset`, `Guid`, `decimal`, the integers and floating-point types, `char`, `string`) are known by name; any other `IParsable<T>` is set with `SetValidatingType<T>()`, and an unknown one throws. |

### Events

| Name | Description |
|---|---|
| `MaskedTextChanged` | Raised after a candidate value was successfully applied through the mask and changed the text. Fires alongside the inherited `TextChanged` while a mask is active. |
| `MaskInputRejected` | Raised when a candidate value fails to map into the mask and is reverted; `MaskInputRejectedEventArgs` carries the failing `Position` and a `MaskedTextResultHint` in `RejectionHint`. |
| `MaskChanged` | `Mask` changed. |
| `IsOverwriteModeChanged` | `IsOverwriteMode` flipped (the Insert key, or `InsertKeyMode`). |
| `TypeValidationCompleted` | The content was parsed as `ValidatingType`, before `Validating`; `TypeValidationEventArgs` carries `IsValidInput`, `ReturnValue` and `Message`, and `Cancel = true` cancels `Validating`: the focus stays in the box and the form stays open, as `AutoValidate` says. |

### Methods

| Method | Description |
|---|---|
| `GetTextWithoutPromptOrLiterals()` | Returns only the characters the user actually entered — mask literals and prompt characters stripped. Without a mask this is simply `Text`. |
| `SetValidatingType<T>()` | Validates as any `IParsable<T>` type, parsed without reflection. |
| `ValidateText()` | Parses the content as `ValidatingType` now and returns the value, or `null`. |

Inherits the members of [`TextBox`](textbox.md) (selection API, `ReadOnly`, `CharacterCasing`, …) and the common members of [`Control`](control.md). `CharacterCasing` is applied before the mask, so `Mask = "LL"` with `Upper` casing accepts `"ab"` and renders `"AB"`.

## Notes

- **Default size.** A new masked text box is 100×23, the Windows Forms `DefaultSize` (a text box's).
- **A user edit is replayed slot by slot.** The peer reports the text after the edit; the engine works out which characters were removed and which typed (from the caret before the edit) and applies them as WinForms does: in insert mode a typed character shifts the later ones right and a delete shifts them left; in overwrite mode it replaces the slot. An edit that does not fit is reverted to the last valid rendering, the same corrective push `TextBox.CharacterCasing` uses, and raises no `TextChanged`.
- **A programmatic `Text` is mapped as a whole**: literal positions consume a matching character when one is next (so `"(123) 456-7890"` and `"1234567890"` both fill the phone mask), and a value that does not fit is rejected whatever `RejectInputOnFirstFailure` says.
- A prompt character stored in a slot reads back as an empty slot.
- **Clipboard and undo.** `Copy()`/`Cut()` use `CutCopyMaskFormat` like the keys, and `Paste()`/`Paste(string)` replay the text through the mask as a typed run would (a lenient paste keeps what fits unless `RejectInputOnFirstFailure`). As in WinForms the box keeps no undo: `CanUndo` is always `false` and `Undo()`/`ClearUndo()` do nothing.
- `TypeValidationCompleted` runs with the box's validation, so moving to a control whose `CausesValidation` is off (a Cancel button) raises nothing. Text that leaves a required place of the mask empty is not valid, whether or not it parses.
- `MaskedTextBoxTests` and `MaskedTextBoxOptionsTests` pin the behavior headlessly.

## Differences from System.Windows.Forms.MaskedTextBox

- **`ValidatingType` knows a fixed set of types by name**; any other type goes through `SetValidatingType<T>()`, since parsing an arbitrary `Type` would need reflection.
- There is no `MaskedTextProvider` and no `FormatProvider`; `Culture` supplies the formatting.
