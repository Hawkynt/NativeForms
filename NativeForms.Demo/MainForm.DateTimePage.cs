using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Date &amp; Time page: a <see cref="MonthCalendar"/> driving all three per-day delegates
  /// (holiday shading, blocked weekends, hover tooltips) with bolded holidays and week numbers, the
  /// <see cref="DateTimePicker"/> formats including one whose drop-down shades holidays and a spinner
  /// one, and the <see cref="TimePicker"/> precisions.
  /// </summary>
  private TabPage BuildDateTimePage() {
    var page = new TabPage("Date/Time") { ImageIndex = _IconPurple };

    // A shared holiday set and a weekend blackout, reused by the calendar and a picker.
    var holidays = new HashSet<(int Month, int Day)> { (7, 4), (7, 25), (12, 25) };
    static bool IsWeekend(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    // --- Column 1: MonthCalendar with all three delegates ------------------------------------
    var calendar = new MonthCalendar {
      Bounds = new(16, 36, 232, 190),
      ShowWeekNumbers = true,
      AnnuallyBoldedDates = [.. holidays.Select(h => new DateTime(2000, h.Month, h.Day))],
    };
    calendar.DayBackgroundProvider = d => holidays.Contains((d.Month, d.Day)) ? Color.FromArgb(255, 255, 220, 220) : null;
    calendar.DateSelectable = d => !IsWeekend(d);
    calendar.DayTooltipProvider = d => holidays.Contains((d.Month, d.Day)) ? "Public holiday" : IsWeekend(d) ? "Weekend — not selectable" : null;
    calendar.DateSelected += (_, e) => this.SetStatus($"Calendar: {e.Start:yyyy-MM-dd} picked.");

    // --- Column 2: DateTimePicker formats ----------------------------------------------------
    var dtShort = new DateTimePicker { Bounds = new(340, 36, 200, 26), Format = DateTimePickerFormat.Short };
    dtShort.ValueChanged += (_, _) => this.SetStatus($"DateTimePicker: {dtShort.Value:d}.");
    var dtLong = new DateTimePicker { Bounds = new(340, 92, 240, 26), Format = DateTimePickerFormat.Long };
    var dtTime = new DateTimePicker { Bounds = new(340, 148, 140, 26), Format = DateTimePickerFormat.Time };

    var dtHoliday = new DateTimePicker { Bounds = new(340, 232, 200, 26), Format = DateTimePickerFormat.Short };
    dtHoliday.DayBackgroundProvider = d => holidays.Contains((d.Month, d.Day)) ? Color.FromArgb(255, 255, 220, 220) : null;
    dtHoliday.DateSelectable = d => !IsWeekend(d);
    dtHoliday.DayTooltipProvider = d => holidays.Contains((d.Month, d.Day)) ? "Public holiday" : null;

    var dtSpin = new DateTimePicker { Bounds = new(340, 312, 200, 26), Format = DateTimePickerFormat.Short, ShowUpDown = true };

    // --- Column 3: TimePicker precisions -----------------------------------------------------
    var tFull = new TimePicker { Bounds = new(664, 36, 160, 26), Value = new(9, 30, 15) };
    var tNoSec = new TimePicker { Bounds = new(664, 92, 160, 26), Value = new(9, 30, 0), ShowSeconds = false };
    var tHours = new TimePicker { Bounds = new(664, 148, 120, 26), Value = new(8, 0, 0), ShowMinutes = false };
    var t12 = new TimePicker { Bounds = new(664, 204, 160, 26), Value = new(14, 15, 0), Use24HourClock = false, ShowSeconds = false };

    // A standalone ClockFace — the analog hands the TimePicker drop-down is built from.
    var clock = new ClockFace { Bounds = new(16, 258, 180, 180), Value = new(10, 8, 30), ShowSeconds = true };
    clock.ValueChanged += (_, _) => this.SetStatus($"ClockFace: {clock.Value:hh\\:mm\\:ss}.");

    page.Controls.AddRange(
        Caption("MonthCalendar (holidays bold · no weekends · weeks)", 16, 12, 320),
        calendar,
        Caption("ClockFace (standalone analog hands)", 16, 234, 270),
        clock,
        Caption("DateTimePicker (Short / Long / Time)", 340, 12, 300),
        dtShort, dtLong, dtTime,
        Caption("DateTimePicker (holiday-shaded)", 340, 208, 300),
        dtHoliday,
        Caption("DateTimePicker (ShowUpDown)", 340, 288, 300),
        dtSpin,
        Caption("TimePicker (full / no-sec / hours / 12h)", 664, 12, 300),
        tFull, tNoSec, tHours, t12);

    this.Publish("datetime.calendar", calendar);
    this.Publish("datetime.short", dtShort);
    this.Publish("datetime.hoursOnly", tHours);
    return page;
  }
}
