# DomainUpDown

> A spinner over a list of strings: a hosted native [`TextBox`](textbox.md) shows the selected item, the themed spinner buttons and Up/Down keys walk through `Items` — wrapping around the ends when `Wrap` is on — and typing an item's text selects it at the next commit point.

![DomainUpDown in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.DomainUpDown` · strategy: **owner-drawn** (spinner shell over a hosted native `TextBox`) · peer: `ICanvasPeer` + `ITextBoxPeer`

## Usage

```csharp
var spinner = new DomainUpDown { Bounds = new(20, 20, 120, 24), Items = { "Alpha", "Beta", "Gamma" } };
spinner.SelectedItemChanged += (_, _) => Console.WriteLine(spinner.SelectedItem);
form.Controls.Add(spinner);

spinner.SelectedItem = "Beta";
spinner.DownButton();   // walks forward to "Gamma"
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `BorderStyle` | `BorderStyle` | `Fixed3D` | `None` drops the editor's native frame and the outline around the button column. |
| `InterceptArrowKeys` | `bool` | `true` | Whether Up and Down step the selection. Off, they reach the editor; the buttons still step. |
| `AutoSize` / `PreferredHeight` | `bool` / `int` | `false` | As on [`NumericUpDown`](numericupdown.md), from `UpDownBase` |
| `Items` | `ObservableList<string>` | empty | The items the spinner walks through. Mutations keep the selection on the same item (shifted by inserts/removes before it, cleared when it vanishes). |
| `ReadOnly` | `bool` | `false` | The native editor refuses typing; a letter or digit key then selects the next item (after the selected one, wrapping) starting with that character, in any case, as in Windows Forms. |
| `SelectedIndex` | `int` | `-1` | Selected item index, `-1` for none. Setting it mirrors the item into the editor. Out-of-range values coerce to `-1`. |
| `SelectedItem` | `string?` | `null` | The selected item; setting selects by `IndexOf`. |
| `Sorted` | `bool` | `false` | Keeps `Items` in culture order, moving each added or replaced string to its place; the selection follows its item. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Left, centred or right text in the native editor (only the column counts). |
| `UpDownAlign` | `LeftRightAlignment` | `Right` | Which edge the button column sits at. |
| `Wrap` | `bool` | `false` | Whether stepping past either end wraps around to the other. |

### Events

| Name | Description |
|---|---|
| `SelectedItemChanged` | Raised when the selection changes — by stepping, typing or assignment. |

### Methods

| Method | Description |
|---|---|
| `OnSelectedItemChanged(EventArgs e)` (protected virtual) / `OnSelectedItemChanged(object source, EventArgs e)` (protected) | The first raises `SelectedItemChanged` whenever the selection moves; the second is WinForms' non-virtual shape, which calls it. |
| `DownButton()` | Steps to the *next* item. From no selection, either direction lands on the first item. Without `Wrap` the ends clamp. |
| `UpButton()` | Steps to the *previous* item (classic WinForms semantics: up walks backward through the list), committing a pending typed edit first. |

The inherited `Text` property is the hosted editor's content; assigning it counts as a pending user edit. Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Default size.** A new domain up-down is 120×23, the Windows Forms `DefaultSize` (WinForms derives the height from the font: 23 in Segoe UI 9 pt).
- Built on the shared `UpDownBase` engine (also behind [`NumericUpDown`](numericupdown.md)): hosted native editor, themed spinner column, click-and-hold autorepeat (500 ms initial delay, then every 50 ms), Up/Down key stepping.
- **Commit points, honestly.** A pending edit is committed before any step and when the surface loses focus: the text is matched case-insensitively against `Items` — a hit selects that item and normalizes the editor to the item's casing, a miss reverts the editor to the current item. `DomainUpDownTests` pin both paths headlessly.
- **Enter and arrows from inside the editor.** The `ITextBoxPeer.KeyDown` seam forwards the hosted editor's keys to the spinner: Enter commits the pending edit and Up/Down step the selection, consumed before the native editor sees them.

## Differences from System.Windows.Forms.DomainUpDown

- **`Items` is an `ObservableList<string>`**, not WinForms' untyped object collection: entries are strings, and mutating the list repaints. `Sorted` reorders that list in place, so the order you read back is the sorted one.
- **An out-of-range `SelectedIndex` coerces to `-1`** (no selection) instead of throwing `ArgumentOutOfRangeException`. This matches every other selection control in the toolkit.
- Same engine-level deltas as [`NumericUpDown`](numericupdown.md): commit-point semantics rather than per-keystroke validation, and `TextAlign` as a `ContentAlignment`.
- A read-only spinner matches the typed key's letter or digit (A–Z, 0–9 on the main row and the keypad), not the layout's character, because the hosted editor reports keys rather than characters.
