# DateTimePicker

> A date field in the ComboBox shape: a closed, owner-drawn field showing `Value` in an invariant format with a drop arrow, opening a light-dismiss popup that hosts the same month page as `MonthCalendar`.

![DateTimePicker in the NativeForms demo](../screenshots/21-datetime.png)

`Hawkynt.NativeForms.DateTimePicker` · strategy: **owner-drawn** (field + popup share the `CalendarCore` engine) · peer: `ICanvasPeer` + `IPopupPeer`

## Usage

```csharp
var picker = new DateTimePicker { Bounds = new(20, 20, 180, 24), Format = DateTimePickerFormat.Short };
picker.ValueChanged += (_, _) => Console.WriteLine(picker.Value);
form.Controls.Add(picker);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `CalendarFont` | `Font` | the field's `Font` | The font of the drop-down calendar. Until set, the calendar paints in the theme's font. |
| `CalendarForeColor` | `Color` | `Empty` | The drop-down's day numbers; `Empty` keeps the theme's text colour. |
| `CalendarMonthBackground` | `Color` | `Empty` | The drop-down's page background; `Empty` keeps the theme's field background. |
| `CalendarTitleBackColor` | `Color` | `Empty` | The drop-down's title-row background; `Empty` keeps the page background. |
| `CalendarTitleForeColor` | `Color` | `Empty` | The drop-down's title text and arrows; `Empty` keeps the theme's text colour. |
| `CalendarTrailingForeColor` | `Color` | `Empty` | The drop-down's leading and trailing days; `Empty` keeps the theme's disabled text. |
| `Checked` | `bool` | `true` | Whether the value applies. While `ShowCheckBox` is on and this is off, the text greys and every value-changing gesture is suppressed. |
| `CustomFormat` | `string` | `""` | The invariant pattern used while `Format` is `Custom`; empty renders an empty field. |
| `DateSelectable` | `Func<DateTime, bool>?` | `null` | A predicate blocking individual days in the drop-down from being picked, on top of `MinDate`/`MaxDate`. |
| `DayBackgroundProvider` | `Func<DateTime, Color?>?` | `null` | Per-day background shading (holidays) for the drop-down calendar. |
| `DayTooltipProvider` | `Func<DateTime, string?>?` | `null` | Per-day tooltip text passed to the drop-down calendar. |
| `DropDownAlign` | `LeftRightAlignment` | `Left` | Which edge of the field the drop-down calendar lines up with. |
| `DroppedDown` | `bool` (read-only) | `false` | Whether the calendar popup is currently open. |
| `Format` | `DateTimePickerFormat` | `Long` | How the closed field renders `Value` — always in the invariant culture: `Long` = `dddd, dd MMMM yyyy`, `Short` = `MM/dd/yyyy`, `Time` = `HH:mm:ss`, `Custom` = `CustomFormat`. |
| `MaxDate` | `DateTime` | `9998-12-31` | The latest pickable date; assignments and steps clamp to it. Throws `ArgumentOutOfRangeException` when set earlier than `MinDate`. |
| `MinDate` | `DateTime` | `1753-01-01` | The earliest pickable date; assignments and steps clamp to it. Throws `ArgumentOutOfRangeException` when set later than `MaxDate`. |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, the field, its drop-down button and the drop-down calendar are mirrored, and `DropDownAlign` names the side as seen from the right. See [right-to-left layout](control.md#right-to-left). |
| `ShowCheckBox` | `bool` | `false` | Whether the field carries a check box in front of the text. |
| `ShowUpDown` | `bool` | `false` | Whether a spinner replaces the drop arrow: its buttons and Up/Down step the day, and the calendar never opens. Turning it on closes an open calendar. |
| `Value` | `DateTime` | `DateTime.Now` | The picked date and time, clamped into [`MinDate`, `MaxDate`] on assignment. |

### Methods

| Name | Description |
|---|---|
| `CloseDropDown()` | Closes the popup without committing. A no-op while closed. |
| `OpenDropDown()` | Opens the calendar popup below the field, its page centered on `Value`. A no-op while already open or before realization. |

`MinimumDateTime` and `MaximumDateTime` (static, with the fields `MinDateTime` and `MaxDateTime`) are the limits, 1 January 1753 and 31 December 9998; `PreferredHeight` is one line of the field's text plus its frame. The protected `DefaultMonthBackColor`, `DefaultTitleBackColor`, `DefaultTitleForeColor` and `DefaultTrailingForeColor` name WinForms' system colours; the calendar paints in the theme's colours until its own are set.

### Events

| Name | Description |
|---|---|
| `CloseUp` | Raised when the calendar popup closes — commit, cancel and light-dismiss alike. |
| `DropDown` | Raised when the calendar popup opens. |
| `FormatChanged` | Raised when `Format` changes. |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |
| `ValueChanged` | Raised when `Value` changes, by user gesture or assignment (after clamping). `TextChanged` follows where the field shows another text; with [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` only once shown, and not for a value a new range takes along. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Default size.** A new date-time picker is 200×23, the Windows Forms `DefaultSize` (WinForms derives the height from the font: 23 in Segoe UI 9 pt).
- **Invariant culture, deliberately**: every format pattern renders with `CultureInfo.InvariantCulture`, so the field paints identically on every machine; the formatted text is cached between value changes to keep painting allocation-free.
- **Popup calendar**: the drop-down hosts the same `CalendarCore` month page as [`MonthCalendar`](monthcalendar.md), so both surfaces stay pixel- and behavior-identical. Clicking the popup's title drills out to the months of the year, the years of the decade and the decades of the century — and back in — so a distant year is reachable without paging month by month (see [monthcalendar.md](monthcalendar.md)); every open starts on the day page again. Clicking a day commits it into `Value` **preserving the time of day** and raises `ValueChanged` once; Escape, F4 or a click elsewhere (light dismissal) cancels without committing. Losing focus also closes the popup.
- **Keyboard**: closed, Up/Down step the day by ±1 (refusing steps that would leave [`MinDate`, `MaxDate`]) and Alt+Down or F4 opens the calendar; open, the calendar owns navigation (arrows, PageUp/PageDown, Home/End, Ctrl+Up/Ctrl+Down to drill the title out and back in) and Enter commits. The classic control steps whichever date part is focused — per-part focus is not implemented yet.
- **ShowCheckBox**: the box paints via the shared `GlyphRenderer`; clicking its zone toggles `Checked` instead of opening the popup. Unchecked, the text paints in `DisabledText` and stepping and popup commits are suppressed (the popup still closes).
- **ShowUpDown**: the button column is the shared `SpinnerRenderer` of `NumericUpDown` and `TimePicker`. The buttons step the day, like Up/Down, within [`MinDate`, `MaxDate`] and not while the box is unchecked; F4, Alt+Down and `OpenDropDown()` do nothing.
- **Calendar colours and font** live in a lazily created appearance object that the drop-down's `CalendarCore` shares, so an open calendar picks up a changed colour on its next repaint and a themed picker pays one null reference.
- **`Text`** is the date as the field shows it; assigning reads a date in the culture of `Strings.DateTimeFormat` into `Value`, an empty text the current date and time.
- **Clamps interact**: raising `MinDate` above `Value` drags the value up (raising `ValueChanged`); the same for `MaxDate` downward.
- `DateTimePickerWinFormsMembersTests` pin the spinner mode, `DropDownAlign`, the calendar colours and font and `FormatChanged`.
- `DateTimePickerTests` pin the defaults, all four formats, the popup position and size, commit-preserves-time, dismissal/Escape, keyboard navigation, day stepping at the clamps, the check-box greying/suppression and the mutual clamping.
- Partially done per [docs/PRD.md](../PRD.md) §7.5: per-part focus and time editing are pending.

## Differences from System.Windows.Forms.DateTimePicker

- **Formatting is invariant-culture, always** — WinForms renders in the user's locale; here every pattern uses `CultureInfo.InvariantCulture` so the field is identical on every machine. The popup calendar likewise starts its weeks on Monday by default (see [monthcalendar.md](monthcalendar.md)).
- **`ShowUpDown` steps the day** — WinForms steps the focused date part; per-part focus is pending, so the spinner moves the day. For a spin-button *time* field, use [`TimePicker`](timepicker.md), which edits the part under its caret.
- **Calendar colours default to the theme**: the `Calendar…` colours read `Color.Empty` until set, where WinForms reports the system colours it paints with.
- `DropDown`/`CloseUp`, `ShowCheckBox`/`Checked` and the min/max clamping match WinForms; per-part focus (stepping the focused date part) is pending.
