using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The geometry of the comparison charts: diverging bars, lollipops, dots, dumbbells, bullets, radar, roses, ranges and small multiples.</summary>
[TestFixture]
internal sealed class ComparisonChartTests {
  [Test]
  public void Diverging_bars_grow_from_the_centre_and_share_one_scale() {
    var chart = Plain(ChartType.DivergingStackedBar, [-20, -10], [30, 40], [10, 10]);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    var centre = context.PlotArea.Left + context.PlotArea.Width / 2;
    Assert.Multiple(() => {
      Assert.That(context.YMin, Is.EqualTo(-context.YMax), "symmetric");
      Assert.That(Box(chart, 0, 0).Right, Is.EqualTo(centre).Within(1), "negative left of the centre");
      Assert.That(Box(chart, 1, 0).Left, Is.EqualTo(centre).Within(1));
      Assert.That(Box(chart, 2, 0).Left, Is.EqualTo(Box(chart, 1, 0).Right).Within(1), "stacked outwards");
      Assert.That(Box(chart, 1, 0).Width, Is.EqualTo(Box(chart, 0, 0).Width * 1.5).Within(2));
      Assert.That(Box(chart, 0, 0).Top, Is.LessThan(Box(chart, 0, 1).Top), "the first category on top");
      Assert.That(chart.YAxis.Layout.Labels.Take(chart.YAxis.Layout.Count), Has.None.Contains("-"));
    });
  }

  [Test]
  public void A_lollipop_is_a_stem_from_zero_and_a_dot_at_the_value() {
    var chart = Plain(ChartType.Lollipop, [10, -5]);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    var color = Hex(chart.Series[0].EffectiveColor);
    var dot = Middle(Box(chart, 0, 0));
    Assert.Multiple(() => {
      Assert.That(dot.Y, Is.EqualTo(context.YToPixel(10)));
      Assert.That(Middle(Box(chart, 0, 1)).Y, Is.EqualTo(context.YToPixel(-5)));
      Assert.That(g.Operations, Has.Some.StartsWith($"polyline {color} {dot.X},{context.YToPixel(0)} {dot.X},{dot.Y}"));
    });
  }

  [Test]
  public void Dots_of_a_dot_plot_follow_the_value_to_the_right_one_row_per_category() {
    var chart = Plain(ChartType.DotPlot, [1, 2, 4], [2, 3, 5]);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 1)).X, Is.EqualTo(context.YToPixel(2)));
      Assert.That(Box(chart, 0, 0).Y, Is.LessThan(Box(chart, 0, 1).Y), "the first category on top");
      Assert.That(Box(chart, 0, 0).Y, Is.LessThan(Box(chart, 1, 0).Y), "series below each other in a row");
    });
  }

  [Test]
  public void A_dumbbell_joins_the_lowest_and_highest_of_any_number_of_series() {
    var chart = Plain(ChartType.Dumbbell, [2], [6], [4]);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    var y = Middle(Box(chart, 0, 0)).Y;
    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.Contains($" {context.YToPixel(2)},{y} {context.YToPixel(6)},{y}"));
      Assert.That(Middle(Box(chart, 2, 0)), Is.EqualTo(new Point(context.YToPixel(4), y)));
    });
  }

  [Test]
  public void A_bullet_shows_value_target_and_only_the_ranges_it_was_given() {
    var chart = new Chart { ChartType = ChartType.Bullet, ShowLegend = false };
    chart.Series.Add("A").Points.AddXY("Sales", 70, 80, 50, 90, 100);
    chart.Series[0].Points.AddXY("Bare", 40);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    var bars = g.Operations.Count(o => o.StartsWith($"fill {Hex(chart.Series[0].EffectiveColor)}", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(context.YMax, Is.EqualTo(100), "ranges and target count for the axis");
      Assert.That(bars, Is.EqualTo(2));
      Assert.That(Box(chart, 0, 0).X, Is.EqualTo(context.YToPixel(80)), "the target line is on top");
      Assert.That(Box(chart, 0, 1).Right, Is.EqualTo(context.YToPixel(40)), "no target, no ranges");
    });
  }

  [Test]
  public void A_radar_point_sits_on_its_spoke_at_its_value() {
    var chart = Plain(ChartType.Radar, [10, 5, 10, 0]);
    chart.XAxis.Categories = ["N", "E", "S", "W"];
    var g = Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    var centre = Middle(plot);
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 0)), Is.EqualTo(new Point(centre.X, plot.Top)));
      Assert.That(Middle(Box(chart, 0, 1)).X, Is.EqualTo(centre.X + plot.Width / 4).Within(1));
      Assert.That(Middle(Box(chart, 0, 2)).Y, Is.EqualTo(plot.Bottom));
      Assert.That(Middle(Box(chart, 0, 3)), Is.EqualTo(centre));
      Assert.That(g.DrewText("W"), Is.True);
    });
  }

  [Test]
  public void A_polar_area_grows_by_radius_and_a_rose_by_area() {
    var polar = Plain(ChartType.PolarArea, [100, 25, 100, 25]);
    var rose = Plain(ChartType.Nightingale, [100, 25, 100, 25]);
    Paint(polar);
    Paint(rose);
    Assert.Multiple(() => {
      Assert.That(Box(polar, 0, 1).Width, Is.EqualTo(Box(polar, 0, 0).Width / 4).Within(1));
      Assert.That(Box(rose, 0, 1).Width, Is.EqualTo(Box(rose, 0, 0).Width / 2).Within(1));
      Assert.That(polar.HitTest(Middle(Box(polar, 0, 2)))?.PointIndex, Is.EqualTo(2));
    });
  }

  [Test]
  public void A_range_runs_from_low_to_high_and_the_axis_does_not_start_at_zero() {
    var chart = new Chart { ChartType = ChartType.RangePlot, ShowLegend = false };
    chart.Series.Add("T").Points.AddY(52, 60);
    chart.Series[0].Points.AddY(54, 58, 57);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(context.YMin, Is.GreaterThan(40));
      Assert.That((Box(chart, 0, 0).Top, Box(chart, 0, 0).Bottom), Is.EqualTo((context.YToPixel(60), context.YToPixel(52))));
      Assert.That(Middle(Box(chart, 0, 1)).Y, Is.EqualTo(context.YToPixel(57)), "the middle dot is on top");
    });
  }

  [Test]
  public void Small_multiples_share_one_scale_and_name_their_panels() {
    var chart = Plain(ChartType.SmallMultiples, [0, 10], [0, 5], [0, 10], [0, 10]);
    var g = Paint(chart);
    var rise = Box(chart, 0, 0).Y - Box(chart, 0, 1).Y;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 1, 0).Y - Box(chart, 1, 1).Y, Is.EqualTo(rise / 2).Within(1), "half the value, half the height");
      Assert.That(g.DrewText("S1") && g.DrewText("S4"), Is.True);
      Assert.That(Box(chart, 0, 0).X, Is.Not.EqualTo(Box(chart, 1, 0).X));
    });
  }
}
