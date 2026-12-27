using System;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A calendar that books the day under the pointer and a picker kept to the control's full range.
  public static class CalendarPicks {
    public static DateTime? DayAt(MonthCalendar calendar, Point point) {
      MonthCalendar.HitTestInfo info = calendar.HitTest(point);
      return info.HitArea == MonthCalendar.HitArea.Date ? info.Time : (DateTime?)null;
    }

    public static string Shown(MonthCalendar calendar) {
      SelectionRange range = calendar.GetDisplayRange(true);
      return range.Start.ToShortDateString() + " - " + range.End.ToShortDateString() + (calendar.TodayDateSet ? "" : " (today)");
    }

    public static void Lay(MonthCalendar calendar) {
      calendar.SetCalendarDimensions(2, 1);
      calendar.FirstDayOfWeek = Day.Default;
      calendar.Size = new Size(calendar.SingleMonthSize.Width * 2, calendar.SingleMonthSize.Height);
    }

    public static void Widen(DateTimePicker picker) {
      picker.MinDate = DateTimePicker.MinimumDateTime;
      picker.MaxDate = DateTimePicker.MaximumDateTime;
      picker.Height = picker.PreferredHeight;
    }
  }
}
