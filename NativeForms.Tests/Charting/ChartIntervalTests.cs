using System.Drawing;
using System.Globalization;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Steps of an axis in calendar units, tick marks, the second category axis and dates, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartIntervalTests {
  private static Chart Values(params double[] values) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = ChartType.Column };
    var series = new ChartSeries("Sales");
    foreach (var value in values)
      series.Points.AddY(value);
    chart.Series.Add(series);
    return chart;
  }

  private static Chart Dates(DateTime start, int count, Func<DateTime, int, DateTime> next) {
    var chart = Values();
    chart.ChartType = ChartType.Line;
    for (var i = 0; i < count; ++i)
      chart.Series[0].Points.AddXY(next(start, i), i);
    return chart;
  }

  private static RecordingGraphics Paint(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
  }

  private static string[] Labels(ChartAxis axis) => axis.Layout.Labels[..axis.Layout.Count];

  private static DateTime[] Ticks(ChartAxis axis) => [.. axis.Layout.Values[..axis.Layout.Count].Select(DateTime.FromOADate)];

  [Test]
  public void When_dates_are_added_Then_the_axis_steps_through_the_calendar() {
    var chart = Dates(new(2025, 1, 17), 9, static (d, i) => d.AddMonths(i));
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(chart.Series[0].XValueType, Is.EqualTo(ChartValueType.DateTime));
      Assert.That(Ticks(chart.XAxis), Is.EqualTo(Enumerable.Range(0, 10).Select(static i => new DateTime(2025, 1, 1).AddMonths(i))));
      Assert.That(Labels(chart.XAxis)[1], Is.EqualTo(new DateTime(2025, 2, 1).ToString("d")));
    });
  }

  [TestCase(40, ChartIntervalType.Minutes, 5)]
  [TestCase(60 * 20, ChartIntervalType.Hours, 4)]
  [TestCase(60 * 24 * 7, ChartIntervalType.Days, 1)]
  [TestCase(60 * 24 * 50, ChartIntervalType.Weeks, 1)]
  [TestCase(60 * 24 * 600, ChartIntervalType.Months, 3)]
  [TestCase(60 * 24 * 365 * 12, ChartIntervalType.Years, 2)]
  public void Given_a_range_of_dates_Then_the_unit_suits_it(int minutes, ChartIntervalType unit, double size)
    => Assert.That(ChartIntervals.Automatic(45000, 45000 + minutes / 1440d), Is.EqualTo((size, unit)));

  [Test]
  public void When_a_year_has_a_leap_day_Then_months_still_start_on_the_first() {
    var chart = Dates(new(2024, 1, 31), 60, static (d, i) => d.AddDays(i));
    chart.XAxis.Interval = 1;
    chart.XAxis.IntervalType = ChartIntervalType.Months;
    Paint(chart);
    Assert.That(Ticks(chart.XAxis), Is.EqualTo(new DateTime[] { new(2024, 1, 1), new(2024, 2, 1), new(2024, 3, 1), new(2024, 4, 1) }));
  }

  [Test]
  public void When_a_unit_has_no_size_Then_one_is_chosen_that_leaves_few_steps() {
    var chart = Dates(new(2025, 1, 1), 400, static (d, i) => d.AddDays(i));
    chart.XAxis.IntervalType = ChartIntervalType.Weeks;
    Paint(chart);
    Assert.That(chart.XAxis.Layout.Count, Is.InRange(5, 14));
    Assert.That(Ticks(chart.XAxis), Has.All.Property(nameof(DateTime.DayOfWeek)).EqualTo(DayOfWeek.Sunday));
  }

  [Test]
  public void Given_a_strip_line_in_calendar_units_Then_it_marks_every_weekend() {
    var chart = Dates(new(2025, 1, 1), 15, static (d, i) => d.AddDays(i));
    chart.XAxis.StripLines.Add(new() {
      Interval = 1, IntervalType = ChartIntervalType.Weeks,
      IntervalOffset = -24, IntervalOffsetType = ChartIntervalType.Hours,
      StripWidth = 2, StripWidthType = ChartIntervalType.Days,
      BackColor = Color.Gold,
    });
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    var bands = g.Operations.Where(static o => o.StartsWith("fill #FFFFD700")).Select(static o => o.Split(' ')[2].Split(',')).Select(static p => (int.Parse(p[0]), int.Parse(p[2])));
    Assert.That(bands, Is.EqualTo(new[] { Band(4), Band(11) }), string.Join('\n', g.Operations.Where(static o => o.Contains("FFD700"))));

    (int, int) Band(int day) {
      var from = context.XToPixel(new DateTime(2025, 1, day).ToOADate());
      return (from, context.XToPixel(new DateTime(2025, 1, day + 2).ToOADate()) - from);
    }
  }

  [Test]
  public void Given_a_strip_line_a_month_wide_Then_each_band_has_the_length_of_its_month() {
    var chart = Dates(new(2025, 1, 1), 7, static (d, i) => d.AddMonths(i));
    chart.XAxis.StripLines.Add(new() { Interval = 2, IntervalType = ChartIntervalType.Months, StripWidth = 1, StripWidthType = ChartIntervalType.Months, BackColor = Color.Gold });
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    for (var month = 1; month < 7; month += 2) {
      int from = At(month), to = At(month + 1);
      Assert.That(g.Operations, Has.Some.Match($"^fill #FFFFD700 {from},\\d+,{to - from},"), $"month {month}");
    }

    int At(int month) => context.XToPixel(new DateTime(2025, month, 1).ToOADate());
  }

  [Test]
  public void When_X_values_are_said_to_be_dates_Then_numbers_read_as_dates() {
    var chart = Values();
    chart.ChartType = ChartType.Line;
    chart.Series[0].XValueType = ChartValueType.Date;
    for (var i = 0; i < 5; ++i)
      chart.Series[0].Points.AddXY(new DateTime(2025, 3, 1 + i).ToOADate(), i);
    Paint(chart);
    Assert.That(Labels(chart.XAxis)[0], Is.EqualTo(new DateTime(2025, 3, 1).ToString("d")));
  }

  [Test]
  public void When_values_are_dates_Then_the_value_axis_shows_dates() {
    var chart = Values(new DateTime(2025, 1, 5).ToOADate(), new DateTime(2025, 1, 9).ToOADate());
    chart.Series[0].YValueType = ChartValueType.DateTime;
    Paint(chart);
    Assert.That(Labels(chart.YAxis)[0], Is.EqualTo(new DateTime(2025, 1, 5).ToString("d")), "from the first date, not from 0");
  }

  [Test]
  public void When_the_labels_have_an_interval_of_their_own_Then_the_grid_keeps_that_of_the_axis() {
    var chart = Values(1, 9);
    chart.YAxis.Interval = 1;
    chart.YAxis.LabelStyle.Interval = 5;
    var graphics = Paint(chart);
    var plot = chart.ChartAreas.Count == 0 ? chart.XAxis.Layout.Bounds : default;
    Assert.Multiple(() => {
      Assert.That(Labels(chart.YAxis), Is.EqualTo(new[] { "0", "5", "10" }));
      Assert.That(Across(graphics, 700).Length, Is.GreaterThanOrEqualTo(11), $"{plot}");
    });
  }

  [Test]
  public void When_labels_are_moved_Then_they_start_there() {
    var chart = Values(1, 9);
    chart.YAxis.LabelStyle.Interval = 4;
    chart.YAxis.LabelStyle.IntervalOffset = 1;
    Paint(chart);
    Assert.That(Labels(chart.YAxis), Is.EqualTo(new[] { "1", "5", "9" }));
  }

  [Test]
  public void When_a_category_axis_has_an_interval_Then_only_every_so_many_slots_have_a_label() {
    var chart = Values(1, 2, 3, 4, 5, 6);
    chart.XAxis.Interval = 2;
    Paint(chart);
    Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "1", "3", "5" }));
  }

  [Test]
  public void When_end_labels_are_off_Then_the_first_and_the_last_are_missing() {
    var chart = Values(1, 9);
    chart.YAxis.Interval = 2;
    chart.YAxis.LabelStyle.IsEndLabelVisible = false;
    Paint(chart);
    Assert.That(Labels(chart.YAxis), Is.EqualTo(new[] { "2", "4", "6", "8" }));
  }

  // As in DataVisualization: a first label beside the start of the axis is no end label, and then neither is the last.
  [TestCase(0.5, 5.5, "1,2,3,4,5")]
  [TestCase(0.5, 5, "1,2,3,4,5")]
  [TestCase(1, 5, "2,3,4")]
  public void When_end_labels_are_off_and_no_label_stands_at_the_start_Then_all_are_there(double minimum, double maximum, string expected) {
    var chart = Values(1, 9);
    (chart.YAxis.Minimum, chart.YAxis.Maximum, chart.YAxis.Interval) = (minimum, maximum, 1);
    chart.YAxis.LabelStyle.IsEndLabelVisible = false;
    Paint(chart);
    Assert.That(string.Join(',', Labels(chart.YAxis)), Is.EqualTo(expected));
  }

  /// <summary>The x ranges of the level lines at least <paramref name="length"/> long.</summary>
  private static string[] Across(RecordingGraphics graphics, int length) => [.. graphics.Operations.Where(o => {
    if (!o.StartsWith("line ", StringComparison.Ordinal))
      return false;
    var ends = o.Split(' ')[2].Split('-').Select(static p => p.Split(',').Select(static v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToArray();
    return ends[0][1] == ends[1][1] && ends[1][0] - ends[0][0] >= length;
  })];

  [Test]
  public void Given_an_axis_nobody_gave_marks_Then_it_holds_none_and_draws_the_plain_ones() {
    var chart = Values(1, 9);
    var before = Paint(chart).Operations.ToArray();
    Assert.That(chart.YAxis.MajorMark, Is.Null);
    _ = chart.YAxis.MajorTickMark;
    Assert.That(Paint(chart).Operations, Is.EqualTo(before), "asking for them changes nothing");
  }

  [TestCase(ChartTickMarkStyle.OutsideArea, -9, 0)]
  [TestCase(ChartTickMarkStyle.InsideArea, 0, 9)]
  [TestCase(ChartTickMarkStyle.AcrossAxis, -5, 4)]
  public void When_marks_have_a_style_and_a_size_Then_they_lie_there(ChartTickMarkStyle style, int from, int to) {
    var chart = Values(1, 9);
    var mark = chart.YAxis.MajorTickMark;
    mark.Size = 1; // of 900 pixels
    mark.TickMarkStyle = style;
    mark.LineColor = Color.FromArgb(255, 1, 2, 3);
    var lines = Paint(chart).Operations.Where(static o => o.StartsWith("line #FF010203", StringComparison.Ordinal)).ToArray();
    var axis = chart.YAxis.Layout;
    var left = axis.Bounds.Right;
    Assert.That(lines, Has.Length.EqualTo(axis.Count));
    var ends = lines[0].Split(' ')[2].Split('-').Select(static p => int.Parse(p.Split(',')[0], CultureInfo.InvariantCulture)).ToArray();
    Assert.That((ends[0] - left, ends[1] - left), Is.EqualTo((from, to)));
  }

  [Test]
  public void When_marks_are_off_Then_none_is_drawn_and_the_labels_come_closer() {
    var chart = Values(1, 9);
    Paint(chart);
    var with = chart.YAxis.Layout.LabelBounds[0].X;
    chart.YAxis.MajorTickMark.Enabled = false;
    Paint(chart);
    Assert.That(chart.YAxis.Layout.LabelBounds[0].Right, Is.EqualTo(chart.YAxis.Layout.Bounds.Right - 4));
    Assert.That(with, Is.EqualTo(chart.YAxis.Layout.LabelBounds[0].X), "the plot moves instead");
  }

  [Test]
  public void When_minor_marks_are_on_Then_four_stand_between_two_major_ones() {
    var chart = Values(1, 9);
    chart.YAxis.Interval = 5;
    chart.YAxis.MinorTickMark.Enabled = true;
    chart.YAxis.MinorTickMark.LineColor = Color.FromArgb(255, 1, 2, 3);
    Assert.That(Paint(chart).Operations.Count(static o => o.StartsWith("line #FF010203", StringComparison.Ordinal)), Is.EqualTo(11));
  }

  [Test]
  public void When_the_second_category_axis_is_on_Then_it_shows_the_categories_above() {
    var chart = Values(1, 2, 3);
    var area = chart.ChartAreas.Add("Default");
    Assert.That(area.SecondX, Is.Null);
    area.X2Axis.Title = "Above";
    Paint(chart);
    Assert.That(area.X2Axis.Layout.Shown, Is.False, "automatic is off");

    area.X2Axis.Enabled = ChartAxisEnabled.True;
    var graphics = Paint(chart);
    var layout = area.X2Axis.Layout;
    Assert.Multiple(() => {
      Assert.That(Labels(area.X2Axis), Is.EqualTo(new[] { "1", "2", "3" }));
      Assert.That(layout.Pixels[..3], Is.EqualTo(area.XAxis.Layout.Pixels[..3]));
      Assert.That(layout.LabelBounds[0].Bottom, Is.LessThanOrEqualTo(area.Context.PlotArea.Top));
      Assert.That(graphics.TextDraws.Select(static t => t.Text), Has.Some.EqualTo("Above"));
      Assert.That(chart.HitTest(layout.LabelBounds[1].X + 1, layout.LabelBounds[1].Y + 1).Axis, Is.SameAs(area.X2Axis));
    });
  }

  [Test]
  public void When_the_second_value_axis_is_on_without_series_Then_it_shows_the_range_of_the_first() {
    var chart = Values(1, 9);
    chart.Y2Axis.Enabled = ChartAxisEnabled.True;
    Paint(chart);
    Assert.That(Labels(chart.Y2Axis), Is.EqualTo(Labels(chart.YAxis)));
  }

  [Test]
  public void When_an_axis_is_turned_off_Then_no_series_brings_it_back() {
    var chart = Values(1, 9);
    chart.Series[0].YAxisType = ChartAxisType.Secondary;
    Paint(chart);
    Assert.That(chart.Y2Axis.Layout.Shown);
    chart.Y2Axis.Enabled = ChartAxisEnabled.False;
    Paint(chart);
    Assert.That(chart.Y2Axis.Layout.Shown, Is.False);
  }

  [TestCase(ChartIntervalType.Years, 1d)]
  [TestCase(ChartIntervalType.Milliseconds, 1e-300)]
  [TestCase(ChartIntervalType.Number, 1e-300)]
  [TestCase(ChartIntervalType.Months, 1e300)]
  public void Given_a_range_or_a_size_beyond_any_calendar_Then_the_walk_ends(ChartIntervalType type, double size) {
    foreach (var (min, max) in new[] { (-1e18, 1e18), (0d, 2958465d), (-657434d, 0d), (45000d, 45000d) }) {
      var layout = new AxisLayout { Min = min, Max = max, Interval = 1 };
      var steps = 0;
      for (var walk = new TickWalk(layout, size, type, 0, type); walk.MoveNext();)
        ++steps;
      Assert.That(steps, Is.LessThanOrEqualTo(ChartIntervals.Limit + 1), $"{min} {max}");
    }
  }
}
