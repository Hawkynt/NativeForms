# NumericUpDown

> A spinner for a `decimal` value: a hosted native [`TextBox`](textbox.md) shows the number formatted to `DecimalPlaces`, the themed spinner buttons and Up/Down keys step by `Increment`, and assignments clamp into [`Minimum`, `Maximum`].

![NumericUpDown in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.NumericUpDown` · strategy: **owner-drawn** (spinner shell over a hosted native `TextBox`) · peer: `ICanvasPeer` + `ITextBoxPeer`

## Usage

```csharp
var spinner = new NumericUpDown
{
    Minimum = 0,
    Maximum = 10,
    Increment = 0.25m,
    DecimalPlaces = 2,
    Bounds = new(20, 20, 120, 24),
};
spinner.ValueChanged += (_, _) => Console.WriteLine(spinner.Value);
form.Controls.Add(spinner);

spinner.UpButton();   // 0.00 -> 0.25
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `Accelerations` | `NumericUpDownAccelerationCollection` | empty | The acceleration table, created on first use and kept sorted by `Seconds`. While a spinner button or arrow key is held, each `NumericUpDownAcceleration(seconds, increment)` takes over once the spin has lasted its `Seconds` since the previous entry did, and steps by its own `Increment` until the spin ends or reaches either end of the range. |
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` drops the editor's native frame and the outline around the button column; `FixedSingle` and `Fixed3D` both show the platform's field frame. |
| `AutoSize` | `bool` | `false` | On, the field is `PreferredHeight` plus its vertical `Padding` high (the Windows Forms up-down rule), following the font; the width stays free. `AutoSizeChanged` reports a change. Shared with `DomainUpDown` through `UpDownBase` |
| `PreferredHeight` | `int` (get) | — | One line of the field's text plus the 8 px field frame, measured through the backend; the current height before realization |
| `DecimalPlaces` | `int` | `0` | Decimal digits the editor displays (0–28); out-of-range values throw. |
| `Hexadecimal` | `bool` | `false` | Shows the value in base 16 (upper case, no prefix, fractions dropped) and reads typed text that way: `1A` commits 26. As in Windows Forms, typed text is a 32-bit pattern (`FFFFFFFF` is -1) and may start with `0x`. |
| `InterceptArrowKeys` | `bool` | `true` | Whether Up and Down step the value. Off, they reach the editor; the buttons still step. |
| `Increment` | `decimal` | `1` | The step a spinner button or Up/Down key changes the value by. Negative values throw `ArgumentOutOfRangeException`. |
| `Maximum` | `decimal` | `100` | Highest accepted value. Lowering it below `Minimum` drags the minimum along. |
| `Minimum` | `decimal` | `0` | Lowest accepted value. Raising it above `Maximum` drags the maximum along; the current value re-clamps. |
| `ReadOnly` | `bool` | `false` | The native editor refuses typing; the buttons and arrow keys still step, as in Windows Forms. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Left, centred or right text in the native editor (only the column counts); the importer maps WinForms' `HorizontalAlignment` onto it. |
| `ThousandsSeparator` | `bool` | `false` | Whether the editor displays group separators (`"N"` instead of `"F"` formatting); typed input parses with separators either way. |
| `UpDownAlign` | `LeftRightAlignment` | `Right` | Which edge the button column sits at; the editor takes the rest of the field. |
| `Value` | `decimal` | `0` | The current value, clamped into the range. Reading it commits a pending typed edit first, so callers always see what the user entered. |

### Events

| Name | Description |
|---|---|
| `ValueChanged` | Raised when `Value` changes — by stepping, typing or assignment. Assigning the current value again does not re-raise. `TextChanged` follows it, as in WinForms: a handler still reads the old `Text`. |

### Methods

| Method | Description |
|---|---|
| `UpButton()` / `DownButton()` | Steps the value one `Increment` up/down, committing a pending typed edit first. |
| `BeginInit()` / `EndInit()` | Brackets a setup in which `Value`, `Minimum` and `Maximum` take any order without clamping each other; `EndInit` clamps the value into the range. |
| `Select(start, length)` | Selects part of the editor's text. |

**For a derived spinner** (shared with `DomainUpDown` through `UpDownBase`), as in Windows Forms: `OnTextBoxKeyDown`, `OnTextBoxKeyPress` (handle a character to keep it out), `OnTextBoxLostFocus` (commits a pending edit), `OnTextBoxTextChanged`, `OnTextBoxResize` and `OnChanged` are overridable hooks on the hosted editor; `UserEdit` (settable) marks a pending edit, `ChangingText` a write by code; `ParseEditText()` reads the text into `Value` and ends the edit.

The inherited `Text` property is the hosted editor's content; assigning it counts as a pending user edit. Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Default size.** A new numeric up-down is 120×23, the Windows Forms `DefaultSize` (WinForms derives the height from the font: 23 in Segoe UI 9 pt).
- Built on the shared `UpDownBase` engine (also behind [`DomainUpDown`](domainupdown.md)): the native editor fills the field so caret, selection, clipboard and IME stay platform-native, and the owner-drawn surface paints the themed up/down button column (`ScrollBarSize + 1` px wide) at the right edge through the shared `Drawing.SpinnerRenderer`, which [`TimePicker`](timepicker.md) reuses so every spinner in the toolkit is pixel-identical.
- **Autorepeat.** Clicking a spinner button steps once; holding it repeats through a backend timer — 500 ms initial delay, then every 50 ms. Release, or the pointer leaving the control, stops it. `NumericUpDownTests` drive the timer headlessly.
- **Commit points, honestly.** A native text widget cannot preview keys yet, so a typed edit has no Enter-key moment to commit at. Instead a pending edit is committed — parsed and clamped, or reverted when unparsable — before any step (buttons, keys, autorepeat, exactly like the classic control validates before stepping), when the surface loses focus, and whenever `Value` is read while an edit is pending (mirroring the classic getter-side validation). Out-of-range input clamps and the editor is rewritten to the clamped value; garbage reverts to the current value.
- **Acceleration timing.** A button spin starts on the press and ends on the release. The hosted editor reports no key release, so a keyboard spin also ends when the arrow key has not repeated for 600 ms (longer than any keyboard repeat delay); a key release on the spinner surface itself ends it at once.
- **Per backend.** `ReadOnly`, `TextAlign` and the field frame are the native editor's own (Win32 `EDIT` styles, `GtkEntry`, `NSTextField`), so each platform shows them its way; the button column is owner-drawn on every backend through the theme's spin parts.
- **Enter and arrows from inside the editor.** Through the `ITextBoxPeer.KeyDown` seam the spinner gets first refusal on its keys even while the caret lives in the native editor: Enter commits the pending edit (parse-and-clamp, or revert), and Up/Down step the value — the key is consumed before the editor acts on it.

## Differences from System.Windows.Forms.NumericUpDown

- **Clamping happens at the commit points** (before a step, on focus loss, on a `Value` read) rather than per keystroke, and there is **no `MaxLength`** or input-length limiting — type freely, the commit clamps or reverts.
- `Increment` keeps its value during an accelerated spin; WinForms' getter returns the acceleration's increment while one runs.
- `TextAlign` is a `ContentAlignment` (only its column counts), like `TextBox.TextAlign`, not a `HorizontalAlignment`.
- `AutoSize` is not part of the spinner yet (it comes with the control-wide sizing work).
