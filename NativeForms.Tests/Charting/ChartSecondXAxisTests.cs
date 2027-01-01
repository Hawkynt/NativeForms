using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Series along the second category axis, which then has a scale of its own (#1098).</summary>
[TestFixture]
internal sealed class ChartSecondXAxisTests {
  private static ChartSeries Line(string name, ChartAxisType axis, params (double X, double Y)[] points) {
    var series = new ChartSeries(name) { ChartType = ChartType.Line, XAxisType = axis };
    foreach (var (x, y) in points)
      series.Points.AddXY(x, y);
    return series;
  }

  private static Chart Of(params ChartSeries[] series) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false };
    chart.ChartAreas.Add("Default");
    foreach (var one in series)
      chart.Series.Add(one);
    return chart;
  }

  private static Chart Two() => Of(
    Line("Low", ChartAxisType.Primary, (0, 1), (10, 2)),
    Line("High", ChartAxisType.Secondary, (1000, 1), (2000, 2)));

  private static string[] Labels(ChartAxis axis) => axis.Layout.Labels[..axis.Layout.Count];

  [Test]
  public void Given_a_series_on_each_axis_Then_each_axis_has_the_range_of_its_own() {
    var chart = Two();
    ChartTypeTests.Paint(chart);
    var area = chart.ChartAreas[0];
    var plot = area.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That((area.XAxis.Layout.Min, area.XAxis.Layout.Max), Is.EqualTo((0d, 10d)));
      Assert.That((area.X2Axis.Layout.Min, area.X2Axis.Layout.Max), Is.EqualTo((1000d, 2000d)));
      Assert.That(area.X2Axis.Layout.Shown);
      Assert.That(area.X2Axis.Layout.LabelBounds[0].Bottom, Is.LessThanOrEqualTo(plot.Top));
      Assert.That(area.XAxis.ValueToPixelPosition(5), Is.EqualTo(area.X2Axis.ValueToPixelPosition(1500)).Within(1));
      Assert.That(area.X2Axis.PixelPositionToValue(plot.X + plot.Width / 2), Is.EqualTo(1500).Within(5));
      Assert.That(area.XAxis.PixelPositionToValue(plot.X + plot.Width / 2), Is.EqualTo(5).Within(0.05));
    });
  }

  [Test]
  public void Given_a_series_on_each_axis_Then_both_run_across_the_whole_plot() {
    var chart = Two();
    ChartTypeTests.Paint(chart);
    var plot = chart.ChartAreas[0].Context.PlotArea;
    foreach (var x in new[] { plot.Left, plot.Right }) {
      var hits = Enumerable.Range(plot.Top - 2, plot.Height + 4).Select(y => chart.HitTest(x, y).Series?.Name).Where(static n => n is not null).Distinct();
      Assert.That(hits, Is.Not.Empty, $"at {x}");
    }

    var area = chart.ChartAreas[0];
    var high = area.X2Axis.ValueToPixelPosition(2000);
    var y = area.YAxis.ValueToPixelPosition(2);
    Assert.That(chart.HitTest((int)high, (int)y).Series, Is.Not.Null);
  }

  [Test]
  public void Given_every_series_on_the_second_axis_Then_the_first_one_is_hidden_until_enabled() {
    var chart = Of(Line("High", ChartAxisType.Secondary, (1000, 1), (2000, 2)));
    var area = chart.ChartAreas[0];
    ChartTypeTests.Paint(chart);
    Assert.That((area.XAxis.Layout.Shown, area.X2Axis.Layout.Shown), Is.EqualTo((false, true)));

    area.XAxis.Enabled = ChartAxisEnabled.True;
    ChartTypeTests.Paint(chart);
    Assert.That(area.XAxis.Layout.Shown);
  }

  [Test]
  public void Given_columns_on_both_axes_Then_each_axis_has_its_own_categories() {
    var first = new ChartSeries("First") { ChartType = ChartType.Column };
    first.Points.AddXY("a", 1);
    first.Points.AddXY("b", 2);
    var second = new ChartSeries("Second") { ChartType = ChartType.Column, XAxisType = ChartAxisType.Secondary };
    foreach (var name in new[] { "x", "y", "z" })
      second.Points.AddXY(name, 3);
    var chart = Of(first, second);
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Labels(chart.ChartAreas[0].XAxis), Is.EqualTo(new[] { "a", "b" }));
      Assert.That(Labels(chart.ChartAreas[0].X2Axis), Is.EqualTo(new[] { "x", "y", "z" }));
    });
  }

  [Test]
  public void Given_bars_and_a_line_on_the_second_axis_Then_only_the_bars_are_categories() {
    var bars = new ChartSeries("Bars") { ChartType = ChartType.Column };
    bars.Points.AddXY("a", 1);
    bars.Points.AddXY("b", 2);
    var chart = Of(bars, Line("Line", ChartAxisType.Secondary, (0, 1), (100, 2)));
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Labels(chart.ChartAreas[0].XAxis), Is.EqualTo(new[] { "a", "b" }));
      Assert.That((chart.ChartAreas[0].X2Axis.Layout.Min, chart.ChartAreas[0].X2Axis.Layout.Max), Is.EqualTo((0d, 100d)));
    });
  }

  [Test]
  public void Given_dates_on_the_second_axis_Then_only_that_one_shows_dates() {
    var dates = new ChartSeries("Dates") { ChartType = ChartType.Line, XAxisType = ChartAxisType.Secondary };
    for (var i = 0; i < 6; ++i)
      dates.Points.AddXY(new DateTime(2025, 1, 1).AddMonths(i), i);
    var chart = Of(Line("Low", ChartAxisType.Primary, (0, 1), (10, 2)), dates);
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That(chart.ChartAreas[0].X2Axis.Layout.Values[1], Is.InRange(new DateTime(2025, 1, 1).ToOADate(), new DateTime(2025, 2, 1).ToOADate()));
      Assert.That(Labels(chart.ChartAreas[0].X2Axis)[1], Does.EndWith("2025"));
      Assert.That(Labels(chart.ChartAreas[0].XAxis), Does.Contain("10"));
    });
  }

  [Test]
  public void When_the_second_axis_is_zoomed_Then_the_first_keeps_its_range() {
    var chart = Two();
    var area = chart.ChartAreas[0];
    ChartTypeTests.Paint(chart);
    var top = area.Context.PlotArea.Top;
    area.X2Axis.ScaleView.Zoom(1200, 1400);
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That((area.X2Axis.Layout.Min, area.X2Axis.Layout.Max), Is.EqualTo((1200d, 1400d)));
      Assert.That((area.XAxis.Layout.Min, area.XAxis.Layout.Max), Is.EqualTo((0d, 10d)));
      Assert.That(area.Context.PlotArea.Top, Is.GreaterThan(top), "its scroll bar has room");
    });
  }

  [Test]
  public void Given_a_strip_on_the_second_axis_Then_it_lies_at_that_axis_values() {
    var chart = Two();
    var area = chart.ChartAreas[0];
    var tint = Color.FromArgb(255, 1, 2, 3);
    area.X2Axis.StripLines.Add(new() { IntervalOffset = 1500, StripWidth = 500, BackColor = tint });
    ChartTypeTests.Paint(chart);
    var plot = area.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(chart.HitTest(plot.X + plot.Width * 3 / 4, plot.Bottom - 3).Object, Is.InstanceOf<ChartStripLine>());
      Assert.That(chart.HitTest(plot.X + plot.Width / 4, plot.Bottom - 3).Object, Is.Not.InstanceOf<ChartStripLine>());
    });
  }

  [Test]
  public void When_the_last_series_leaves_the_second_axis_Then_there_is_one_scale_again() {
    var chart = Two();
    var area = chart.ChartAreas[0];
    ChartTypeTests.Paint(chart);
    chart.Series[1].XAxisType = ChartAxisType.Primary;
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That((area.XAxis.Layout.Min, area.XAxis.Layout.Max), Is.EqualTo((0d, 2000d)));
      Assert.That(area.X2Axis.Layout.Shown, Is.False);
      Assert.That(area.Context.SplitsX, Is.False);
    });
  }
}
