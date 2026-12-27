using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #771: the rest of WinForms' month calendar and date picker — <c>MonthCalendar.HitTest</c> with <c>HitArea</c> and
/// <c>HitTestInfo</c>, <c>GetDisplayRange</c>, <c>SetCalendarDimensions</c>, <c>SingleMonthSize</c>, <c>TodayDateSet</c>,
/// and <c>DateTimePicker</c>'s limits, default colours and <c>PreferredHeight</c>.
/// </summary>
[TestFixture]
internal sealed class MonthCalendarHitTestTests {
  // As in MonthCalendarTests: 140x176, RowHeight 22, no today row; title 0-21, weekday captions 22-43, then 20x22 day
  // cells from y=44 showing July 2026 Monday-first, so the top-left cell is Monday, June 29.
  private static MonthCalendar CreateCalendar(bool weekNumbers = false, bool today = false) {
    var calendar = new MonthCalendar { Bounds = new(10, 10, 140, 176), TodayDate = new(2026, 7, 19), ShowToday = today, ShowWeekNumbers = weekNumbers };
    calendar.SetSelectionRange(new(2026, 7, 15), new(2026, 7, 15));
    var form = new Form();
    form.Controls.Add(calendar);
    Application.Run(form, new HeadlessBackend());
    return calendar;
  }

  [Test]
  public void Given_PointsOnTheParts_When_HitTested_Then_EachNamesItsArea() {
    var calendar = CreateCalendar();

    Assert.Multiple(() => {
      Assert.That(calendar.HitTest(-1, 5).HitArea, Is.EqualTo(MonthCalendar.HitArea.Nowhere));
      Assert.That(calendar.HitTest(5, 5).HitArea, Is.EqualTo(MonthCalendar.HitArea.PrevMonthButton));
      Assert.That(calendar.HitTest(135, 5).HitArea, Is.EqualTo(MonthCalendar.HitArea.NextMonthButton));
      Assert.That(calendar.HitTest(70, 5).HitArea, Is.EqualTo(MonthCalendar.HitArea.TitleBackground));
      Assert.That(calendar.HitTest(70, 30).HitArea, Is.EqualTo(MonthCalendar.HitArea.DayOfWeek));
    });
  }

  [Test]
  public void Given_DayCells_When_HitTested_Then_TheyNameTheDayAndItsMonth() {
    var calendar = CreateCalendar();

    var june = calendar.HitTest(new Point(5, 50));
    var july = calendar.HitTest(new Point(65, 50));
    var august = calendar.HitTest(new Point(135, 170));

    Assert.Multiple(() => {
      Assert.That((june.HitArea, june.Time), Is.EqualTo((MonthCalendar.HitArea.PrevMonthDate, new DateTime(2026, 6, 29))));
      Assert.That((july.HitArea, july.Time), Is.EqualTo((MonthCalendar.HitArea.Date, new DateTime(2026, 7, 2))));
      Assert.That((august.HitArea, august.Time), Is.EqualTo((MonthCalendar.HitArea.NextMonthDate, new DateTime(2026, 8, 9))));
      Assert.That(july.Point, Is.EqualTo(new Point(65, 50)));
    });
  }

  [Test]
  public void Given_WeekNumbers_When_TheirColumnIsHitTested_Then_TheTimeIsTheRowsFirstDay() {
    var calendar = CreateCalendar(weekNumbers: true);

    var week = calendar.HitTest(3, 50 + 22);

    Assert.That((week.HitArea, week.Time), Is.EqualTo((MonthCalendar.HitArea.WeekNumbers, new DateTime(2026, 7, 6))));
  }

  [Test]
  public void Given_TheTodayRow_When_HitTested_Then_ItIsTheTodayLinkWithToday() {
    var calendar = CreateCalendar(today: true);

    var today = calendar.HitTest(70, 170);

    Assert.That((today.HitArea, today.Time), Is.EqualTo((MonthCalendar.HitArea.TodayLink, new DateTime(2026, 7, 19))));
  }

  [Test]
  public void Given_TheShownMonths_Then_GetDisplayRangeGivesThemWithOrWithoutTheNeighbouringDays() {
    var calendar = CreateCalendar();

    var visible = calendar.GetDisplayRange(true);
    var all = calendar.GetDisplayRange(false);

    Assert.Multiple(() => {
      Assert.That((visible.Start, visible.End), Is.EqualTo((new DateTime(2026, 7, 1), new DateTime(2026, 7, 31))));
      Assert.That((all.Start, all.End), Is.EqualTo((new DateTime(2026, 6, 29), new DateTime(2026, 8, 9))));
    });
  }

  [Test]
  public void Given_SetCalendarDimensions_Then_TheGridAndTheRangeFollow() {
    var calendar = CreateCalendar();

    calendar.SetCalendarDimensions(3, 1);

    Assert.Multiple(() => {
      Assert.That(calendar.CalendarDimensions, Is.EqualTo(new Size(3, 1)));
      Assert.That(calendar.GetDisplayRange(true).End, Is.EqualTo(new DateTime(2026, 9, 30)));
      Assert.That(() => calendar.SetCalendarDimensions(0, 1), Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_SingleMonthSize_Then_ItIsOnePageAtTheAutomaticSize() {
    var calendar = new MonthCalendar();
    var single = calendar.SingleMonthSize;

    Assert.That(single, Is.EqualTo(calendar.Size), "a new calendar is one month with the today row");

    calendar.ShowWeekNumbers = true;
    Assert.That(calendar.SingleMonthSize.Width, Is.EqualTo(single.Width / 7 * 8));
  }

  [Test]
  public void Given_TodayDate_When_CodeSetsIt_Then_TodayDateSetTurnsOn() {
    var calendar = new MonthCalendar();
    Assert.That(calendar.TodayDateSet, Is.False);

    calendar.TodayDate = new(2027, 1, 2);

    Assert.That(calendar.TodayDateSet, Is.True);
  }

  private sealed class Picker : DateTimePicker {
    public static Color[] Defaults => [DefaultMonthBackColor, DefaultTitleBackColor, DefaultTitleForeColor, DefaultTrailingForeColor];
  }

  [Test]
  public void Given_TheDatePicker_Then_ItsLimitsAreWinForms() {
    Assert.Multiple(() => {
      Assert.That(DateTimePicker.MinimumDateTime, Is.EqualTo(new DateTime(1753, 1, 1)));
      Assert.That(DateTimePicker.MaximumDateTime, Is.EqualTo(new DateTime(9998, 12, 31)));
      Assert.That(DateTimePicker.MinDateTime, Is.EqualTo(DateTimePicker.MinimumDateTime));
      Assert.That(DateTimePicker.MaxDateTime, Is.EqualTo(DateTimePicker.MaximumDateTime));
      Assert.That(new DateTimePicker().MinDate, Is.EqualTo(DateTimePicker.MinimumDateTime), "the picker's own range starts at the limit");
      Assert.That(Picker.Defaults, Is.EqualTo(new[] { Color.FromKnownColor(KnownColor.Window), Color.FromKnownColor(KnownColor.ActiveCaption), Color.FromKnownColor(KnownColor.ActiveCaptionText), Color.FromKnownColor(KnownColor.GrayText) }));
    });
  }

  [Test]
  public void Given_ARealizedPicker_Then_PreferredHeightIsOneLineAndTheFrame() {
    var picker = new DateTimePicker();
    Assert.That(picker.PreferredHeight, Is.EqualTo(picker.Height), "nothing to measure with before realization");

    var form = new Form();
    form.Controls.Add(picker);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);

    Assert.That(picker.PreferredHeight, Is.EqualTo(backend.MeasureText("Ag", picker.Font).Height + 8));
  }
}
