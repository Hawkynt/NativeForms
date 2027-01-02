# CulturePicker

> A drop-down for choosing a language. Each row shows the flag, the English name, the native name and
> the code, with an RTL badge on right-to-left languages and a globe on a language without a region.
> Typing filters across all three names. `MultiSelect` adds check boxes for "add languages" dialogs.

`Hawkynt.NativeForms.CulturePicker` · strategy: **owner-drawn** · peer: `ICanvasPeer` + `IPopupPeer` (the list)

## Usage

```csharp
using Hawkynt.NativeForms.Flags; // optional package Hawkynt.NativeForms.Flags

var language = new CulturePicker {
  Bounds = new(12, 12, 320, 28),
  Flags = FlagImages.CreateImageList(),
  Cultures = c => !c.IsNeutral,            // specific cultures only
};
language.SelectCulture("de-DE");
language.SelectedCultureChanged += (_, _) => ApplyLanguage(language.SelectedCulture!.Name);

var add = new CulturePicker { Bounds = new(12, 48, 320, 28), MultiSelect = true };
add.CheckedCulturesChanged += (_, _) => Debug.WriteLine(string.Join(", ", add.CheckedCultures));
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `AvailableCultures` | `IReadOnlyList<CultureEntry>?` | `null` | The cultures to offer, such as the languages an application ships; `null` lists every culture the runtime knows. |
| `CultureTypes` | `CultureTypes` | neutral + specific | Which runtime cultures are listed while `AvailableCultures` is not set. |
| `Cultures` | `Func<CultureEntry, bool>?` | `null` | A filter over the offered cultures. |
| `Flags` | `ImageList?` | `null` | Flags keyed by lower-case region code; without it every row shows the globe. |
| `SelectedCulture` | `CultureEntry?` | `null` | The chosen culture (single-select). `SelectCulture(name)` selects by code. |
| `SelectedCultureChanged` | event | | Raised after `SelectedCulture` changes. |
| `MultiSelect` | `bool` | `false` | Rows carry check boxes; the list stays open while choosing. |
| `CheckedCultures` | `IReadOnlyList<CultureEntry>` | empty | The checked cultures, in the order they were checked. `SetChecked`/`IsChecked` edit and query it. |
| `CheckedCulturesChanged` | event | | Raised after `CheckedCultures` changes. |
| `SearchText` | `string` | empty | The search typed while the list is open; cleared when it closes. |
| `FilteredCultures` | `IReadOnlyList<CultureEntry>` | | What the list shows: offered, passing `Cultures`, matching `SearchText`. |
| `PlaceholderText` / `SearchPlaceholderText` | `string` | "Select a language" / "Type to search" | Shown while nothing is chosen / nothing is typed. |
| `MaxDropDownRows` | `int` | 12 | Rows shown before the list scrolls. |
| `DroppedDown`, `ShowDropDown()`, `CloseDropDown()` | | | The list's state. |

### CultureEntry

Plain data per culture: `Name` (code), `EnglishName`, `NativeName`, `IsRightToLeft`, `IsNeutral`,
`Region` (the lower-case flag key, `de` for `de-DE`, `rs` for `sr-Latn-RS`) and `Culture` (the runtime
`CultureInfo`, or `null` where the runtime cannot create it). `CultureEntry.GetCultures()` returns the
runtime list sorted by English name; `FromCulture` wraps a `CultureInfo`; the constructor builds an entry
from explicit values. `Matches(search)` is the case-insensitive search over the three names.

## Keyboard

| Key | Closed | Open |
|---|---|---|
| Down, Alt+Down, F4, Enter | opens | Down moves; F4 closes; Enter chooses |
| typing | opens and starts the search | extends the search |
| Backspace | — | shortens the search |
| Up, Page Up/Down, Home, End | — | move the highlight |
| Space | opens (single-select) | toggles (multi-select) |
| Escape | — | closes without choosing |

## Notes

- **Flags are images.** Windows fonts draw emoji regional-indicator flags as letter pairs, so the picker
  never uses them. The optional `Hawkynt.NativeForms.Flags` package ships 271 flags from
  [flag-icons](https://github.com/lipis/flag-icons) (MIT), rendered once to square 16, 24 and 32 px PNGs;
  `FlagImages.CreateImageList()` attaches the larger ones as 150 % and 200 % variants.
- **Invariant globalization.** Under `InvariantGlobalization=true` (the default of this repository's own
  projects) the runtime has no culture data and cannot create `de-DE`. The picker then lists code-only
  entries for the common cultures (`EnglishName` and `NativeName` are the code, flags and RTL badges
  still show) instead of throwing. An application that wants the names turns invariant mode off.
- Owner-drawn through `IGraphics`/`ITheme`, so it looks the same on Win32, GTK 3 and Cocoa and follows the
  theme and the DPI scale.
