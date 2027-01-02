using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #457: bolded dates, several month pages, paging by <see cref="MonthCalendar.ScrollChange"/>, the
/// today row, the today circle, week numbers and the title and trailing colours.
/// </summary>
[TestFixture]
internal sealed class MonthCalendarWinFormsMembersTests {
  // Every page is 140x176 under the default theme (RowHeight 22): title row 0-21, header row 22-43,
  // then a 6x7 grid of 20x22 cells from y=44. The pages show July 2026 onward, Monday first.

  private static MonthCalendar CreateCalendar(out HeadlessCanvasPeer canvas, int columns = 1, int rows = 1, bool today = false) {
    var calendar = new MonthCalendar { TodayDate = new(2026, 7, 19), ShowToday = today, CalendarDimensions = new(columns, rows) };
    calendar.Bounds = new(10, 10, 140 * columns, (176 * rows) + (today ? 22 : 0));
    calendar.SetSelectionRange(new(2026, 7, 15), new(2026, 7, 15));
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(calendar);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return calendar;
  }

  private static void Click(HeadlessCanvasPeer canvas, int x, int y) {
    canvas.RaiseMouseDown(x, y, MouseButtons.Left, KeyModifiers.None);
    canvas.RaiseMouseUp(x, y, MouseButtons.Left, KeyModifiers.None);
  }

  private static Drawing.Font Bold(Drawing.Font font) => font.WithStyle(font.Style | Drawing.FontStyle.Bold);

  [Test]
  public void Defaults_match_Windows_Forms() {
    var calendar = new MonthCalendar();

    Assert.Multiple(() => {
      Assert.That(calendar.CalendarDimensions, Is.EqualTo(new Size(1, 1)));
      Assert.That(calendar.ScrollChange, Is.Zero);
      Assert.That(calendar.ShowToday, Is.True);
      Assert.That(calendar.ShowTodayCircle, Is.True);
      Assert.That(calendar.ShowWeekNumbers, Is.False);
      Assert.That(calendar.TitleBackColor, Is.EqualTo(Color.Empty));
      Assert.That(calendar.TitleForeColor, Is.EqualTo(Color.Empty));
      Assert.That(calendar.TrailingForeColor, Is.EqualTo(Color.Empty));
      Assert.That(calendar.BoldedDates, Is.Empty);
      Assert.That(calendar.AnnuallyBoldedDates, Is.Empty);
      Assert.That(calendar.MonthlyBoldedDates, Is.Empty);
      Assert.That(calendar.Size, Is.EqualTo(new Size(196, 186)), "one month page and the today row");
    });
  }

  [Test]
  public void Given_BoldedDates_Then_that_day_paints_bold() {
    var calendar = CreateCalendar(out var canvas);
    calendar.BoldedDates = [new(2027, 1, 15)];
    calendar.SetSelectionRange(new(2027, 1, 4), new(2027, 1, 4));

    var g = canvas.RaisePaint();

    var font = calendar.Theme.DefaultFont;
    Assert.Multiple(() => {
      Assert.That(g.DrewText("January 2027"), Is.True);
      Assert.That(g.DrewTextWithFont("15", Bold(font)), Is.True, "January 15 is bold");
      Assert.That(g.DrewTextWithFont("16", font), Is.True, "January 16 is not");
      Assert.That(g.DrewTextWithFont("16", Bold(font)), Is.False);
      Assert.That(calendar.IsBoldedDate(new(2027, 1, 15, 13, 0, 0)), Is.True, "the time of day does not count");
      Assert.That(calendar.IsBoldedDate(new(2028, 1, 15)), Is.False);
    });
  }

  [Test]
  public void Annually_and_monthly_bolded_dates_repeat() {
    var calendar = new MonthCalendar {
      AnnuallyBoldedDates = [new(2000, 12, 24)],
      MonthlyBoldedDates = [new(2000, 1, 1)],
    };

    Assert.Multiple(() => {
      Assert.That(calendar.IsBoldedDate(new(2026, 12, 24)), Is.True);
      Assert.That(calendar.IsBoldedDate(new(2026, 11, 24)), Is.False);
      Assert.That(calendar.IsBoldedDate(new(2026, 7, 1)), Is.True);
      Assert.That(calendar.IsBoldedDate(new(2026, 7, 2)), Is.False);
    });
  }

  [Test]
  public void Add_and_remove_change_the_lists_and_UpdateBoldedDates_repaints() {
    var calendar = CreateCalendar(out var canvas);
    calendar.AddBoldedDate(new(2026, 7, 3));
    calendar.AddBoldedDate(new(2026, 7, 4));
    calendar.AddAnnuallyBoldedDate(new(2000, 7, 5));
    calendar.AddMonthlyBoldedDate(new(2000, 1, 6));
    calendar.RemoveBoldedDate(new(2026, 7, 3, 8, 0, 0));
    var invalidated = canvas.InvalidateCount;

    calendar.UpdateBoldedDates();

    Assert.Multiple(() => {
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(invalidated));
      Assert.That(calendar.BoldedDates, Is.EqualTo(new DateTime[] { new(2026, 7, 4) }));
      Assert.That(calendar.AnnuallyBoldedDates, Is.EqualTo(new DateTime[] { new(2000, 7, 5) }));
      Assert.That(calendar.MonthlyBoldedDates, Is.EqualTo(new DateTime[] { new(2000, 1, 6) }));
    });

    calendar.BoldedDates[0] = new(2026, 7, 9);
    Assert.That(calendar.BoldedDates, Is.EqualTo(new DateTime[] { new(2026, 7, 4) }), "the getter returns a copy");

    calendar.RemoveAnnuallyBoldedDate(new(2026, 7, 5));
    calendar.RemoveMonthlyBoldedDate(new(2026, 3, 6));
    calendar.AddBoldedDate(new(2026, 7, 8));
    calendar.RemoveAllBoldedDates();
    calendar.AddAnnuallyBoldedDate(new(2026, 7, 8));
    calendar.RemoveAllAnnuallyBoldedDates();
    calendar.AddMonthlyBoldedDate(new(2026, 7, 8));
    calendar.RemoveAllMonthlyBoldedDates();
    Assert.Multiple(() => {
      Assert.That(calendar.BoldedDates, Is.Empty);
      Assert.That(calendar.AnnuallyBoldedDates, Is.Empty);
      Assert.That(calendar.MonthlyBoldedDates, Is.Empty);
    });
  }

  [Test]
  public void Given_CalendarDimensions_two_by_one_Then_two_months_show_side_by_side() {
    _ = CreateCalendar(out var canvas, columns: 2);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("text \"July 2026\"").And.EndsWith("@0,0"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"August 2026\"").And.EndsWith("@140,0"));
      Assert.That(g.Operations, Does.Contain("text \"Mo\" #FF303030 MiddleCenter @140,22"), "the second page has its own header");
      Assert.That(g.Operations, Does.Contain("text \"29\" #FF9A9A9A MiddleCenter @0,44"), "the first page shows the leading June 29");
      Assert.That(g.Operations, Does.Not.Contain("text \"27\" #FF9A9A9A MiddleCenter @140,44"), "the second page leaves July 27 to the first");
      Assert.That(g.Operations, Does.Contain("text \"1\" #FF1A1A1A MiddleCenter @240,44"), "August 1, a Saturday");
      Assert.That(g.Operations, Does.Not.Contain("text \"1\" #FF9A9A9A MiddleCenter @100,132"), "the first page leaves August 1 to the second");
    });
  }

  [Test]
  public void A_click_on_the_second_page_selects_its_day_without_scrolling() {
    var calendar = CreateCalendar(out var canvas, columns: 2);

    Click(canvas, 245, 50); // August 1
    Click(canvas, 150, 50); // a hidden July 27 on the August page: nothing

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(calendar.SelectionStart, Is.EqualTo(new DateTime(2026, 8, 1)));
      Assert.That(g.DrewText("July 2026"), Is.True, "the pages stay where they are");
    });
  }

  [Test]
  public void The_arrows_page_by_the_shown_months_or_by_ScrollChange() {
    var calendar = CreateCalendar(out var canvas, columns: 2);

    Click(canvas, 275, 10); // the next arrow sits on the last page of the top row
    Assert.That(canvas.RaisePaint().DrewText("September 2026"), Is.True, "0 pages by both shown months");

    calendar.ScrollChange = 1;
    Click(canvas, 5, 10);
    Assert.That(canvas.RaisePaint().DrewText("August 2026"), Is.True);

    Click(canvas, 135, 10); // the first page's right edge is its title, not an arrow: it drills out
    Assert.That(canvas.RaisePaint().DrewText("September 2026"), Is.False);
  }

  [Test]
  public void Selecting_a_day_off_the_pages_scrolls_them_just_far_enough() {
    var calendar = CreateCalendar(out var canvas, columns: 3);

    calendar.SetSelectionRange(new(2026, 10, 2), new(2026, 10, 2));

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("text \"August 2026\"").And.EndsWith("@0,0"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"October 2026\"").And.EndsWith("@280,0"));
    });
  }

  [Test]
  public void CalendarDimensions_holds_at_most_twelve_months_and_rejects_zero() {
    var calendar = new MonthCalendar { CalendarDimensions = new(13, 2) };
    Assert.That(calendar.CalendarDimensions, Is.EqualTo(new Size(12, 1)));

    calendar.CalendarDimensions = new(5, 3);
    Assert.That(calendar.CalendarDimensions, Is.EqualTo(new Size(5, 2)));

    Assert.Throws<ArgumentOutOfRangeException>(() => calendar.CalendarDimensions = new(0, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => calendar.ScrollChange = -1);
  }

  [Test]
  public void A_calendar_at_its_automatic_size_grows_with_its_pages() {
    var automatic = new MonthCalendar { CalendarDimensions = new(2, 1) };
    var sized = new MonthCalendar { Size = new(300, 300) };
    sized.CalendarDimensions = new(2, 1);

    Assert.Multiple(() => {
      Assert.That(automatic.Size, Is.EqualTo(new Size(392, 186)));
      Assert.That(sized.Size, Is.EqualTo(new Size(300, 300)), "an explicit size stays");
    });

    automatic.ShowWeekNumbers = true;
    automatic.ShowToday = false;
    Assert.That(automatic.Size, Is.EqualTo(new Size(448, 164)));
  }

  [Test]
  public void The_today_row_shows_today_and_a_click_on_it_selects_today() {
    var calendar = CreateCalendar(out var canvas, today: true);
    var selections = 0;
    calendar.DateSelected += (_, _) => ++selections;
    calendar.SetSelectionRange(new(2026, 3, 2), new(2026, 3, 2));

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("Today: 07/19/2026"), Is.True);
      Assert.That(g.Operations, Does.Contain("rect #FF0078D4 4,180,22,14"), "the today marker");
    });

    Click(canvas, 60, 185);

    Assert.Multiple(() => {
      Assert.That(calendar.SelectionStart, Is.EqualTo(new DateTime(2026, 7, 19)));
      Assert.That(selections, Is.EqualTo(1));
      Assert.That(canvas.RaisePaint().DrewText("July 2026"), Is.True);
    });
  }

  [Test]
  public void ShowTodayCircle_off_drops_the_circle_and_the_marker() {
    var calendar = CreateCalendar(out var canvas, today: true);
    calendar.ShowTodayCircle = false;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.StartsWith("ellipse"));
      Assert.That(g.Operations, Has.None.StartsWith("rect #FF0078D4 4,180"));
      Assert.That(g.DrewText("Today: 07/19/2026"), Is.True);
    });
  }

  [Test]
  public void Week_numbers_lead_every_row() {
    var calendar = CreateCalendar(out var canvas);
    calendar.Bounds = new(10, 10, 160, 176);
    calendar.ShowWeekNumbers = true;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("text \"27\" #FF303030 MiddleCenter @0,44"), "June 29 - July 5 is ISO week 27");
      Assert.That(g.Operations, Does.Contain("text \"32\" #FF303030 MiddleCenter @0,154"), "August 3 - 9 is week 32");
      Assert.That(g.Operations, Does.Contain("text \"Mo\" #FF303030 MiddleCenter @20,22"), "the header moves right by one column");
    });

    Click(canvas, 105, 70); // July 10, one column further right
    Assert.That(calendar.SelectionStart, Is.EqualTo(new DateTime(2026, 7, 10)));
  }

  [Test]
  public void Week_numbers_of_a_Sunday_first_calendar_count_the_week_of_January_first_as_one() {
    var calendar = CreateCalendar(out var canvas);
    calendar.Bounds = new(10, 10, 160, 176);
    calendar.ShowWeekNumbers = true;
    calendar.FirstDayOfWeek = DayOfWeek.Sunday;
    calendar.SetSelectionRange(new(2027, 1, 4), new(2027, 1, 4));

    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Does.Contain("text \"1\" #FF303030 MiddleCenter @0,44"), "December 27 2026 - January 2 2027");
  }

  [Test]
  public void Title_and_trailing_colours_paint() {
    var calendar = CreateCalendar(out var canvas);
    calendar.TitleBackColor = Color.Navy;
    calendar.TitleForeColor = Color.White;
    calendar.TrailingForeColor = Color.Gray;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("fill #FF000080 0,0,140,22"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"July 2026\" #FFFFFFFF"));
      Assert.That(g.Operations, Does.Contain("text \"29\" #FF808080 MiddleCenter @0,44"), "leading June 29");
      Assert.That(calendar.TitleBackColor, Is.EqualTo(Color.Navy));
    });
  }

  [Test]
  public void A_set_BackColor_fills_the_calendar_body() {
    var calendar = CreateCalendar(out var canvas);
    calendar.BackColor = Color.LightYellow;

    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Does.Contain("fill #FFFFFFE0 0,0,140,176"));
  }

  [Test]
  public void A_set_ForeColor_draws_the_current_month_days_and_leaves_the_trailing_days_alone() {
    var calendar = CreateCalendar(out var canvas, today: true);
    calendar.ForeColor = Color.Blue;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("text \"1\" #FF0000FF MiddleCenter @40,44"), "July 1");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"29\"").And.EndsWith("@0,44").And.None.EqualTo("text \"29\" #FF0000FF MiddleCenter @0,44"), "leading June 29 keeps the trailing colour");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"Today: 07/19/2026\" #FF0000FF"));
    });
  }

  [Test]
  public void The_specific_calendar_colours_win_over_ForeColor() {
    var calendar = CreateCalendar(out var canvas);
    calendar.ForeColor = Color.Blue;
    calendar.TrailingForeColor = Color.Gray;
    calendar.TitleForeColor = Color.White;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("text \"29\" #FF808080 MiddleCenter @0,44"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"July 2026\" #FFFFFFFF"));
    });
  }

  [Test]
  public void An_unset_BackColor_keeps_the_theme_field_background() {
    var calendar = new MonthCalendar();

    Assert.That(calendar.BackColor, Is.EqualTo(calendar.Theme.FieldBackground));
  }

  [Test]
  public void SelectionRange_reads_a_snapshot_and_selects_on_assignment() {
    var calendar = new MonthCalendar { MaxSelectionCount = 10 };
    var changes = 0;
    calendar.DateChanged += (_, _) => ++changes;

    calendar.SelectionRange = new(new DateTime(2026, 3, 9, 15, 0, 0), new DateTime(2026, 3, 2));
    var range = calendar.SelectionRange;
    range.End = new(2026, 3, 20);

    Assert.Multiple(() => {
      Assert.That((calendar.SelectionStart, calendar.SelectionEnd), Is.EqualTo((new DateTime(2026, 3, 2), new DateTime(2026, 3, 9))), "the ends are ordered and the time dropped");
      Assert.That(calendar.SelectionRange, Is.EqualTo(new SelectionRange(new(2026, 3, 2), new(2026, 3, 9))), "the snapshot changed, not the calendar");
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(new SelectionRange(range), Is.EqualTo(range));
    });
    Assert.Throws<ArgumentNullException>(() => calendar.SelectionRange = null!);
  }

  [Test]
  public void Paging_never_leaves_the_supported_range() {
    var calendar = CreateCalendar(out var canvas, columns: 3);
    calendar.ScrollChange = 20000;
    calendar.SetSelectionRange(new(9998, 12, 1), new(9998, 12, 1));

    Click(canvas, 415, 10);

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("text \"October 9998\"").And.EndsWith("@0,0"));
      Assert.That(g.DrewText("December 9998"), Is.True);
    });
  }
}
