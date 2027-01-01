using System.Drawing;
using System.Globalization;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Events, tasks and seasons on their dates.</summary>
[TestFixture]
internal sealed class TemporalChartTests {
  private static Chart Of(ChartType type, params ChartPoint[] points) {
    var chart = new Chart { ChartType = type, ShowLegend = false };
    chart.Series.Add("T").Points.AddRange(points);
    return chart;
  }

  [Test]
  public void Task_bars_span_their_days_and_fill_with_progress() {
    var chart = Of(ChartType.Gantt,
      new GanttTask("a", "First", new(2025, 1, 1), new(2025, 1, 11)) { Progress = 50 },
      new GanttTask("b", "Second", new(2025, 1, 11), new(2025, 1, 21), "a"),
      new GanttTask("c", "Done", new(2025, 1, 21), new(2025, 1, 21), "b"));
    var g = Paint(chart);
    Rectangle first = Box(chart, 0, 0), second = Box(chart, 0, 1), last = Box(chart, 0, 2);
    Assert.Multiple(() => {
      Assert.That(first.Width * 2, Is.EqualTo(second.Width).Within(2), "the topmost box is the half that is done");
      Assert.That(first.X + first.Width * 2, Is.EqualTo(second.X).Within(2));
      Assert.That(Middle(last).X, Is.EqualTo(second.Right).Within(1));
      Assert.That(second.Y, Is.GreaterThan(first.Bottom));
      Assert.That(g.DrewText("First") && g.DrewText("Done"), Is.True);
      Assert.That(chart.ToolTipText(chart.Series[0], 0), Is.EqualTo("T\nFirst: " + new DateTime(2025, 1, 1).ToString("d") + " – " + new DateTime(2025, 1, 11).ToString("d") + ", " + 0.5.ToString("P0")));
    });
  }

  [Test]
  public void Arrows_lead_from_what_comes_first_and_a_loop_does_no_harm() {
    var without = Of(ChartType.Gantt, new GanttTask("a", "A", new(2025, 1, 1), new(2025, 1, 5)), new GanttTask("b", "B", new(2025, 1, 5), new(2025, 1, 9)));
    var with = Of(ChartType.Gantt, new GanttTask("a", "A", new(2025, 1, 1), new(2025, 1, 5), "b", "a", "gone"), new GanttTask("b", "B", new(2025, 1, 5), new(2025, 1, 9), "a"));
    Paint(without);
    Paint(with);
    Assert.That(Shapes(with).Count, Is.EqualTo(Shapes(without).Count + 4), "a line and a head each");
  }

  [Test]
  public void Colours_of_the_whole_plan_replace_those_of_the_tasks() {
    var chart = Of(ChartType.Gantt, new GanttTask("a", "A", new(2025, 1, 1), new(2025, 1, 5)) { Progress = 50 }, new GanttTask("b", "B", new(2025, 1, 5), new(2025, 1, 9), "a"));
    var with = Paint(chart).Operations.Count;
    var options = chart.Series[0].Options;
    (options.CompletedColor, options.RemainingColor, options.ShowDependencies) = (Color.Teal, Color.Silver, false);
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("fill " + Hex(Color.Teal)).And.Some.StartsWith("fill " + Hex(Color.Silver)));
      Assert.That(g.Operations, Has.Count.LessThan(with), "no arrow");
    });
  }

  [Test]
  public void Events_on_one_side_all_stand_above_the_line_with_as_many_cards() {
    var chart = Of(ChartType.Timeline, [.. Enumerable.Range(0, 7).Select(static i => new TimelineEvent(new DateTime(2025, 1, 1).AddDays(i * 3), $"Event {i}"))]);
    static Rectangle[] Cards(Hawkynt.NativeForms.Tests.Fakes.RecordingGraphics g) => [.. g.Operations.Where(static o => o.StartsWith("fillround ", StringComparison.OrdinalIgnoreCase)).Select(static o => {
      var n = o.Split(' ')[2].Split(',').Select(int.Parse).ToArray();
      return new Rectangle(n[0], n[1], n[2], n[3]);
    })];
    var both = Cards(Paint(chart));
    chart.Series[0].Options.AlternateSides = false;
    chart.Series[0].Options.LineColor = Color.Teal;
    var g = Paint(chart);
    var cards = Cards(g);
    var dot = Middle(Box(chart, 0, 0)).Y;
    Assert.Multiple(() => {
      Assert.That(cards, Has.Length.EqualTo(both.Length));
      Assert.That(cards.Select(static c => c.Bottom), Is.All.LessThan(dot));
      Assert.That(cards.Select(static c => c.Top), Is.All.GreaterThanOrEqualTo(chart.DefaultArea.Context.Bounds.Top));
      Assert.That(g.Operations, Has.Some.Contains(Hex(Color.Teal)));
    });
  }

  [Test]
  public void Today_is_marked_only_inside_the_plan() {
    static int Lines(DateTime start, bool show) {
      var chart = Of(ChartType.Gantt, new GanttTask("a", "A", start, start.AddDays(10)));
      chart.Series[0].Options.ShowToday = show;
      return Paint(chart).Operations.Count(o => o.Contains("Dash", StringComparison.OrdinalIgnoreCase));
    }

    Assert.Multiple(() => {
      Assert.That(Lines(DateTime.Today.AddDays(-5), true), Is.EqualTo(1));
      Assert.That(Lines(DateTime.Today.AddDays(-5), false), Is.Zero);
      Assert.That(Lines(new(2001, 1, 1), true), Is.Zero);
    });
  }

  [Test]
  public void Events_sit_on_their_date_and_their_cards_do_not_overlap() {
    var chart = Of(ChartType.Timeline, [.. Enumerable.Range(0, 7).Select(static i => new TimelineEvent(new DateTime(2025, 1, 1).AddDays(i * 3), $"Event {i}", "text"))]);
    var g = Paint(chart);
    var dots = Enumerable.Range(0, 7).Select(i => Middle(Box(chart, 0, i)).X).ToArray();
    var cards = g.Operations.Where(static o => o.StartsWith("fillround ", StringComparison.OrdinalIgnoreCase)).Select(static o => {
      var n = o.Split(' ')[2].Split(',').Select(int.Parse).ToArray();
      return new Rectangle(n[0], n[1], n[2], n[3]);
    }).ToArray();
    Assert.Multiple(() => {
      Assert.That(dots.Zip(dots.Skip(1), static (a, b) => b - a).Distinct().Count(), Is.LessThanOrEqualTo(2), "evenly, give or take a pixel");
      Assert.That(cards, Has.Length.GreaterThanOrEqualTo(4), string.Join("; ", g.Operations.Take(30)));
      for (var a = 0; a < cards.Length; ++a)
        for (var b = 0; b < a; ++b)
          Assert.That(cards[a].IntersectsWith(cards[b]), Is.False, $"{cards[a]} {cards[b]}");
    });
  }

  [Test]
  public void Calendar_weeks_begin_with_the_day_of_the_culture() {
    // 6 January 2025 is a Monday.
    using var weeks = new CultureScope(DayOfWeek.Monday);
    var chart = Of(ChartType.CalendarHeatmap, new ChartPoint(new DateTime(2025, 1, 5).ToOADate(), 1), new ChartPoint(new DateTime(2025, 1, 6).ToOADate(), 2), new ChartPoint(new DateTime(2025, 1, 7).ToOADate(), 3));
    Paint(chart);
    Rectangle sunday = Box(chart, 0, 0), monday = Box(chart, 0, 1), tuesday = Box(chart, 0, 2);
    Assert.Multiple(() => {
      Assert.That(monday.X, Is.GreaterThan(sunday.X), "a new week");
      Assert.That(monday.Y, Is.LessThan(sunday.Y));
      Assert.That((tuesday.X, tuesday.Y > monday.Y), Is.EqualTo((monday.X, true)));
      Assert.That(chart.ToolTipText(chart.Series[0], 1), Does.Contain(new DateTime(2025, 1, 6).ToString("d") + ": 2"));
    });

    using (new CultureScope(DayOfWeek.Sunday)) {
      chart = Of(ChartType.CalendarHeatmap, new ChartPoint(new DateTime(2025, 1, 5).ToOADate(), 1), new ChartPoint(new DateTime(2025, 1, 6).ToOADate(), 2));
      Paint(chart);
      Assert.That(Box(chart, 0, 0).X, Is.EqualTo(Box(chart, 0, 1).X), "Sunday first");
    }
  }

  private readonly ref struct CultureScope {
    private readonly CultureInfo _before = CultureInfo.CurrentCulture;

    public CultureScope(DayOfWeek first) {
      var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
      culture.DateTimeFormat.FirstDayOfWeek = first;
      CultureInfo.CurrentCulture = culture;
    }

    public void Dispose() => CultureInfo.CurrentCulture = _before;
  }

  [Test]
  public void More_than_a_year_stands_year_under_year() {
    var chart = Of(ChartType.CalendarHeatmap, new ChartPoint(new DateTime(2023, 3, 1).ToOADate(), 1), new ChartPoint(new DateTime(2025, 3, 1).ToOADate(), 2));
    var g = Paint(chart);
    Assert.That(Box(chart, 0, 1).Y, Is.GreaterThan(Box(chart, 0, 0).Y + 100));
    Assert.That(g.DrewText("2023") && g.DrewText("2024") && g.DrewText("2025"), Is.True);
  }

  [Test]
  public void Seasons_lie_over_each_other_with_a_line_through_their_means() {
    var chart = Of(ChartType.Seasonal, [.. Enumerable.Range(0, 24).Select(static m => new ChartPoint(new DateTime(2023, 1, 1).AddMonths(m).ToOADate(), m < 12 ? 10 : 20))]);
    chart.XAxis.ScaleType = ChartScaleType.DateTime;
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 3)).X, Is.EqualTo(Middle(Box(chart, 0, 15)).X), "both Aprils");
      Assert.That(context.CategoryCount, Is.EqualTo(12));
      var mean = context.YToPixel(15);
      Assert.That(g.Operations.Any(o => o.StartsWith("polyline", StringComparison.OrdinalIgnoreCase) && o.Contains($",{mean} ")), Is.True);
    });

    chart.Series[0].Options.Period = SeasonalPeriod.Quarterly;
    chart.EnsureLayout(null);
    Assert.That(context.CategoryCount, Is.EqualTo(4));
  }

  [Test]
  public void A_season_without_values_breaks_the_line() {
    var chart = Of(ChartType.Seasonal, new ChartPoint(1, 1), new ChartPoint(2, 2), new ChartPoint(5, 3), new ChartPoint(6, 4));
    Assert.That(Paint(chart).Operations.Count(static o => o.StartsWith("polyline", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(2));
  }

  [Test]
  public void The_same_month_of_every_turn_points_the_same_way() {
    var chart = Plain(ChartType.Spiral, Enumerable.Range(0, 12).Select(static i => (double)i).ToArray());
    Paint(chart);
    var top = Enumerable.Range(0, 3).Select(turn => Box(chart, 0, turn * 4)).ToArray();
    Assert.Multiple(() => {
      Assert.That(top[1].Top, Is.LessThan(top[0].Top));
      Assert.That(top[2].Top, Is.LessThan(top[1].Top));
      Assert.That(top[1].Right, Is.GreaterThan(top[0].Right));
    });
  }
}
