# MonthCalendar

> An owner-drawn calendar of one or more month pages: a title row with paging arrows, a day-of-week header, an optional week-number column and a 6×7 day grid with leading/trailing days greyed, bolded dates in bold, today circled in the accent color and a "Today:" row underneath, with single- or range-selection by mouse and keyboard. Clicking a title drills out to months, years and decades, so a distant year is three clicks away.

![MonthCalendar in the NativeForms demo](../screenshots/21-datetime.png)

`Hawkynt.NativeForms.MonthCalendar` · strategy: **owner-drawn** (shares the `CalendarCore` engine with `DateTimePicker`'s popup) · peer: `ICanvasPeer`

## Usage

```csharp
var calendar = new MonthCalendar { Bounds = new(20, 20, 140, 176) };
calendar.DateSelected += (_, e) => Console.WriteLine($"{e.Start:d} .. {e.End:d}");
form.Controls.Add(calendar);

calendar.SetSelectionRange(new(2026, 7, 10), new(2026, 7, 12));
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AnnuallyBoldedDates` | `DateTime[]` | empty | Days painted bold every year (month and day count). Reading returns a copy; setting repaints. |
| `BoldedDates` | `DateTime[]` | empty | Days painted bold. Reading returns a copy; setting repaints. |
| `CalendarDimensions` | `Size` | `1, 1` | Month pages as columns × rows, at most 12 months: a wider grid is cut to 12 columns, then the rows to what fits. Throws `ArgumentOutOfRangeException` below 1. A calendar at its automatic size grows to fit. |
| `DateSelectable` | `Func<DateTime, bool>?` | `null` | A predicate that blocks individual days from being picked (weekends, booked days) on top of `MinDate`/`MaxDate`; a rejected day paints disabled. |
| `DayBackgroundProvider` | `Func<DateTime, Color?>?` | `null` | Per-day background shading (holidays, deadlines) for in-month days; the selection still paints over it. |
| `DayTooltipProvider` | `Func<DateTime, string?>?` | `null` | Per-day tooltip text, shown on hover. |
| `FirstDayOfWeek` | `DayOfWeek` | `Monday` | The day of week shown in the leftmost column. |
| `MaxDate` | `DateTime` | `9998-12-31` | The latest selectable day; later cells paint disabled and reject clicks. Throws `ArgumentOutOfRangeException` when set earlier than `MinDate`. |
| `MaxSelectionCount` | `int` | `7` | The largest number of days a selection may span. Coerced to at least 1; shrinking it trims the current range. |
| `MinDate` | `DateTime` | `1753-01-01` | The earliest selectable day; earlier cells paint disabled and reject clicks. Throws `ArgumentOutOfRangeException` when set later than `MaxDate`. |
| `MonthlyBoldedDates` | `DateTime[]` | empty | Days painted bold every month (the day counts). |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, the weekdays run from the right and the month arrows swap sides. See [right-to-left layout](control.md#right-to-left). |
| `ScrollChange` | `int` | `0` | Months the arrows and the wheel page by; 0 pages by the months shown. 0–20000. |
| `SelectionEnd` | `DateTime` | today | The last selected day. Setting it keeps the start when still valid, collapsing or capping the range onto the new end otherwise. |
| `SelectionRange` | `SelectionRange` | today–today | The selected range as one value: reading returns a snapshot, setting selects it like `SetSelectionRange`. |
| `SelectionStart` | `DateTime` | today | The first selected day. Setting it keeps the end when still valid, collapsing or capping the range onto the new start otherwise; the displayed month follows. |
| `ShowToday` | `bool` | `true` | Whether the "Today: 07/19/2026" row shows under the pages (`Strings.CalendarToday`); clicking it selects today. |
| `ShowTodayCircle` | `bool` | `true` | Whether today wears the accent circle in the grid and the marker in the today row. |
| `ShowWeekNumbers` | `bool` | `false` | Whether a week-number column leads every page: ISO 8601 weeks for a Monday-first calendar, otherwise the week holding January 1 is week 1. |
| `TitleBackColor` | `Color` | `Empty` | The background of the title rows; `Empty` keeps the page background. |
| `TitleForeColor` | `Color` | `Empty` | The title text and paging arrows; `Empty` keeps the theme's text colour. |
| `TodayDate` | `DateTime` | today | The day wearing the accent circle. Settable, like its WinForms namesake, so long-running views and tests stay deterministic. |
| `TodayDateSet` | `bool` (get) | `false` | Whether code set `TodayDate`. |
| `SingleMonthSize` | `Size` (get) | — | One month page at the automatic size: seven day columns (eight with week numbers), title, weekday captions, six weeks and the today row while it shows. |
| `TrailingForeColor` | `Color` | `Empty` | The leading and trailing days of the neighbouring months; `Empty` keeps the theme's disabled text. |

### Methods

| Name | Description |
|---|---|
| `AddBoldedDate`, `AddAnnuallyBoldedDate`, `AddMonthlyBoldedDate(DateTime)` | Add a bolded day. As in Windows Forms the change shows after `UpdateBoldedDates()` (or the next repaint), so a batch repaints once. |
| `RemoveBoldedDate`, `RemoveAnnuallyBoldedDate`, `RemoveMonthlyBoldedDate(DateTime)` | Remove the first matching bolded day (same date; same month and day; same day). |
| `RemoveAllBoldedDates()`, `RemoveAllAnnuallyBoldedDates()`, `RemoveAllMonthlyBoldedDates()` | Empty a list. |
| `UpdateBoldedDates()` | Repaints, so the additions and removals since show. |
| `IsBoldedDate(DateTime)` | Whether a day paints bold through any of the three lists. |
| `SetSelectionRange(DateTime start, DateTime end)` | Selects the range in one call, swapping reversed ends and capping the span at `MaxSelectionCount` days. |
| `SetCalendarDimensions(int x, int y)` | Sets `CalendarDimensions` to `x` columns by `y` rows. |
| `GetDisplayRange(bool visible)` | The days shown: the first to the last day of the month pages, or with `visible` off also the neighbouring months' days the first and last pages show. |
| `HitTest(Point)`, `HitTest(int x, int y)` | A `MonthCalendar.HitTestInfo` with the `Point`, its `HitArea` (`Nowhere`, `TitleBackground`, the paging buttons, `Date`, `PrevMonthDate`/`NextMonthDate`, `DayOfWeek`, `WeekNumbers`, `TodayLink`, `CalendarBackground`) and the day there (`Time`). The title is one drill-out button, so it reports `TitleBackground`, never `TitleMonth` or `TitleYear`. |

### Events

| Name | Description |
|---|---|
| `DateChanged` | Raised whenever the selected range changes, by gesture or assignment; carries `DateRangeEventArgs` (`Start`, `End`). |
| `DateSelected` | Raised when the user commits a selection: the click gesture ends (mouse up) or Enter/Space lands. |
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Title drill-down**: the title is a button. Clicking it zooms one level out — day page → the twelve months of the year → the ten years of the decade → the ten decades of the century — and clicking a cell zooms back in one level, so switching to a year a decade away takes three clicks instead of 120 pagings. A drilled-out page drops the day-of-week header and lays twelve cells out 4×3 under the title; the decade and century pages pad with one neighbouring period at each end, greyed. The title arrows and the wheel then page by the shown unit (year, decade, century), the cell holding the selection is highlighted and the one holding today wears the accent circle, and `Min`/`MaxDate` grey and bounce any cell whose whole period lies outside the window. From the keyboard, Ctrl+Up drills out and Ctrl+Down drills back in; on a drilled-out page Left/Right step one cell, Up/Down one row of four, Home/End jump to the first and last cell of the period, PageUp/PageDown page the whole period, and Enter/Space drills into the focused cell. Only the day page selects — the drilled-out levels navigate. [`DateTimePicker`](datetimepicker.md)'s drop-down shares the engine, so it drills identically; it reopens on the day page every time.
- **Several months**: `CalendarDimensions` splits the area above the today row into equal pages, each a full month with its own title and header. The previous arrow sits on the first page, the next arrow on the last page of the top row; the arrows and the wheel page by `ScrollChange` months (all shown months while it is 0). Only the first page shows the leading days and only the last page the trailing ones, so no day appears twice. Selecting or focusing a day off the pages scrolls them just far enough. A drilled-out level covers all pages with one period grid. A new calendar is one page plus the today row (196 × 186); while it keeps the size its layout implies, `CalendarDimensions`, `ShowWeekNumbers` and `ShowToday` resize it, as the Windows Forms control sizes itself — an explicitly sized calendar keeps its size.
- **Bolded dates**: a day paints bold when it is in `BoldedDates`, has the month and day of an `AnnuallyBoldedDates` entry, or the day of a `MonthlyBoldedDates` entry. The lists are allocated on the first bolded day.
- **Grid**: the top-left cell is the `FirstDayOfWeek` on or before the first of the displayed month (`CalendarCore.FirstGridDate`); the page is always 6 rows × 7 columns, with leading/trailing-month days in `DisabledText`. Title ("July 2026") and two-letter day names are invariant-culture strings, cached and materialized once so painting stays allocation-free.
- **Selection**: a click selects one day; Shift+click or dragging grows a range from the anchor, capped at `MaxSelectionCount` days. `DateChanged` fires per range change while the drag is in flight; `DateSelected` fires once when the gesture commits.
- **Min/Max**: out-of-range cells paint disabled and bounce clicks (no events); keyboard focus clamps to the window, and paging that would leave it entirely is refused.
- **Keyboard**: arrows move a focus day (±1 day, ±7 days) without touching the selection, following it across month boundaries; PageUp/PageDown page months, with Ctrl whole years; Home/End jump to the month edges; Enter/Space select the focus day. The mouse wheel and the title arrows page months too (wheel down = forward).
- Painted with the platform `ITheme` (`FieldBackground` page, `SelectionBackground`/`SelectionText` highlight, `Accent` today-circle and focus outline, `HeaderText` day names and week numbers, `Border` frame). `BackColor` fills the body and `ForeColor` draws the days and the today row (unset, they resolve to the theme's `FieldBackground` and text colour); `TitleBackColor`, `TitleForeColor` and `TrailingForeColor` override their part and win over `ForeColor`/`BackColor`; they live in a lazily created appearance object, so a themed calendar pays one null reference. The focus outline shows only while the control has focus.
- Month captions on the drilled-out year page come from `Strings.AbbreviatedMonthNames` (invariant `Jan`–`Dec` by default, settable for localization, like `Strings.AbbreviatedDayNames`). The year and decade captions are built once per shown period and cached, so a drilled-out page repaints allocation-free too; a calendar the user never drills out of never allocates them at all.
- `MonthCalendarTests` pin the defaults, the grid-start math, invariant title/header painting, disabled greying, single/Shift/drag selection with the cap, min/max rejection, the full keyboard set, wheel/arrow paging, selection-follows-month, and the whole drill-down: both directions, the per-level paging unit, the Ctrl+arrow and Enter keyboard paths, the min/max greying and bouncing, and the today/selection marks.
- `MonthCalendarWinFormsMembersTests` pin bolded dates (all three lists and the methods), two pages side by side, page-aware hit-testing, arrows and `ScrollChange`, scrolling a selection into view, the 12-month cap, the automatic size, the today row and circle, week numbers (ISO and Sunday-first), the colours and their precedence over `ForeColor`/`BackColor`.
- Done per [docs/PRD.md](../PRD.md) §7.5.

## Differences from System.Windows.Forms.MonthCalendar

- **Invariant culture, Monday first** — WinForms localizes month/day names and takes the first day of week from the user's locale; here the title and day names render invariantly and `FirstDayOfWeek` defaults to `Monday` (settable per control).
- **Selection**: the range is the `SelectionStart`/`SelectionEnd` pair plus `SetSelectionRange(start, end)`; `SelectionRange` reads it as a `SelectionRange` snapshot (`Start`, `End`, equal by value) and assigns it like `SetSelectionRange`. There is no `SetDate`: the importer translates it into `SetSelectionRange(date, date)`. Multi-day ranges, `MaxSelectionCount` and `TodayDate` behave as in WinForms. The title drill-down matches the classic control's month/year/decade zoom.
- **Colours default to the theme**: `TitleBackColor`, `TitleForeColor` and `TrailingForeColor` read `Color.Empty` until set, where WinForms reports the system colours it paints with.
- **Today row**: "Today: MM/dd/yyyy" in the invariant culture, like the rest of the calendar.
