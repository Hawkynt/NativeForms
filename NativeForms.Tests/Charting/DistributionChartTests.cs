using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The statistics and geometry of the distribution charts, from histograms to population pyramids.</summary>
[TestFixture]
internal sealed class DistributionChartTests {
  [Test]
  public void Bins_are_equally_wide_and_count_every_value_once() {
    var bins = ChartStatistics.Histogram([0, 1, 1.5, 2, 5, 9.9, 10, double.NaN], 5);
    Assert.Multiple(() => {
      Assert.That(bins.Select(static b => b.XValue), Is.EqualTo(new double[] { 0, 2, 4, 6, 8 }));
      Assert.That(bins.Select(static b => b.Y), Is.EqualTo(new double[] { 3, 1, 1, 0, 2 }), "a bound counts upwards, the highest for the last bin");
      Assert.That(bins[^1].YValues[1], Is.EqualTo(10));
      Assert.That(ChartStatistics.Histogram([4, 4, 4]).Single().Y, Is.EqualTo(3));
      Assert.That(ChartStatistics.Histogram([]), Is.Empty);
    });
  }

  [Test]
  public void A_summary_has_the_order_of_Windows_Forms_charts() {
    // Quartiles interpolated as spreadsheets do: 1..9 has 3, 5 and 7; 30 lies past 7 + 1.5 × 4.
    Assert.That(ChartStatistics.BoxPlot([1, 2, 3, 4, 5, 6, 7, 8, 9]), Is.EqualTo(new double[] { 1, 9, 3, 7, 5, 5 }));
    var withOutlier = ChartStatistics.BoxPlot([1, 2, 3, 4, 5, 6, 7, 8, 30]);
    Assert.That((withOutlier[0], withOutlier[1], withOutlier[6]), Is.EqualTo((1d, 8d, 30d)));
    Assert.That(withOutlier, Has.Length.EqualTo(7));
  }

  [Test]
  public void A_density_encloses_an_area_of_one_and_peaks_where_the_values_are() {
    var curve = ChartStatistics.Density([5, 5.1, 4.9, 5, 5.2, 4.8, 9], 400);
    var step = curve[1].XValue - curve[0].XValue;
    Assert.That(curve.Sum(p => p.Y * step), Is.EqualTo(1).Within(0.01));
    Assert.That(curve.MaxBy(static p => p.Y)!.XValue, Is.EqualTo(5).Within(0.2));
  }

  [Test]
  public void Histogram_bars_touch_and_span_their_range() {
    var chart = new Chart { ChartType = ChartType.Histogram, ShowLegend = false };
    chart.Series.Add("H").Points.AddRange(ChartStatistics.Histogram([0, 1, 2, 3, 4, 5, 6, 7, 8, 10], 5));
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That((Box(chart, 0, 1).Left, Box(chart, 0, 1).Right), Is.EqualTo((context.XToPixel(2), context.XToPixel(4))));
      Assert.That(Box(chart, 0, 2).Left, Is.EqualTo(Box(chart, 0, 1).Right));
      Assert.That(context.XMax, Is.GreaterThanOrEqualTo(10), "the last bin is inside the axis");
    });
  }

  [Test]
  public void A_box_spans_the_quartiles_and_outliers_answer_for_their_point() {
    var chart = new Chart { ChartType = ChartType.BoxPlot, ShowLegend = false };
    chart.Series.Add("B").Points.Add(new SampledPoint("a", [1, 2, 3, 4, 5, 6, 7, 8, 30]));
    chart.Series[0].Points.AddXY("b", 10, 20, 12, 18, 15, 14);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    var middle = context.XToPixel(0);
    Assert.Multiple(() => {
      Assert.That((Box(chart, 0, 1).Top, Box(chart, 0, 1).Bottom), Is.EqualTo((context.YToPixel(18), context.YToPixel(12))));
      Assert.That(chart.HitTest(middle, context.YToPixel(30)).PointIndex, Is.EqualTo(0));
      Assert.That(chart.HitTest(middle, context.YToPixel(20)).ElementType, Is.Not.EqualTo(ChartHitTestElement.DataPoint));
      Assert.That(chart.ToolTipText(chart.Series[0], 1), Does.Contain("10 | 12 | 14 | 18 | 20"));
    });
  }

  [Test]
  public void A_violin_is_widest_where_the_values_are_densest() {
    var chart = new Chart { ChartType = ChartType.Violin, ShowLegend = false };
    chart.Series.Add("V").Points.Add(new SampledPoint("a", [0, 1, 1.9, 2, 2, 2, 2.1, 2.1, 5, 9, 10]));
    chart.Series[0].Points.AddXY("b", 0, 10, 1, 6, 4, 2);
    Paint(chart);
    foreach (var point in new[] { 0, 1 })
      Assert.That(Width(2), Is.GreaterThan(Width(8) * 2), $"point {point}");

    int Width(double value) {
      var context = chart.DefaultArea.Context;
      return Enumerable.Range(0, 480).Count(x => chart.HitTest(x, context.YToPixel(value)) is { ElementType: ChartHitTestElement.DataPoint });
    }
  }

  [Test]
  public void Ridges_have_a_row_per_series_named_on_the_axis_and_one_scale() {
    var chart = Plain(ChartType.Ridgeline, [0, 2, 0], [0, 1, 0]);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    var first = Box(chart, 0, 1).Height;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 1).Bottom, Is.EqualTo(context.YToPixel(0)));
      Assert.That(Box(chart, 1, 1).Bottom, Is.EqualTo(context.YToPixel(1)), "the first on top");
      Assert.That(Box(chart, 1, 1).Height, Is.EqualTo(first / 2).Within(1));
      Assert.That(g.DrewText("S1") && g.DrewText("S2"), Is.True);
    });
  }

  [Test]
  public void Beeswarm_dots_do_not_cover_each_other_and_keep_their_value() {
    var chart = Plain(ChartType.Beeswarm, Enumerable.Repeat(5d, 12).Concat([1, 9]).ToArray());
    Paint(chart);
    var context = chart.DefaultArea.Context;
    var dots = Enumerable.Range(0, 12).Select(i => Middle(Box(chart, 0, i))).ToArray();
    Assert.Multiple(() => {
      Assert.That(dots.Select(static d => d.X).Distinct().Count(), Is.EqualTo(12));
      Assert.That(dots.Select(static d => d.Y).Distinct(), Is.EqualTo(new[] { context.YToPixel(5) }));
      Assert.That(Middle(Box(chart, 0, 12)).X, Is.EqualTo(context.XToPixel(0)), "alone in the middle");
    });
  }

  [Test]
  public void A_strip_keeps_to_its_line_and_a_jitter_scatters_the_same_way_every_time() {
    var strip = Plain(ChartType.StripPlot, [1, 2, 3], [2, 3, 4]);
    Paint(strip);
    Assert.That(Enumerable.Range(0, 3).Select(i => Middle(Box(strip, 1, i)).X).Distinct(), Is.EqualTo(new[] { strip.DefaultArea.Context.XToPixel(1) }));

    var a = Plain(ChartType.JitterPlot, [1, 2, 3]);
    var b = Plain(ChartType.JitterPlot, [1, 2, 3]);
    Assert.That(Paint(a).Operations, Is.EqualTo(Paint(b).Operations));
    Assert.That(Enumerable.Range(0, 3).Select(i => Box(a, 0, i).X).Distinct().Count(), Is.EqualTo(3));
  }

  [Test]
  public void A_horizon_folds_high_values_over_low_ones() {
    var chart = Plain(ChartType.Horizon, [0, 9, 0, -9]);
    chart.Series[0].Options.Bands = 3;
    var g = Paint(chart);
    var fills = g.Operations.Count(o => o.StartsWith("fillpolygon", StringComparison.OrdinalIgnoreCase));
    Assert.That(fills, Is.EqualTo(6), "three bands up, three down");
    chart.Series[0].Points[3].Y = 0;
    chart.EnsureLayout(null);
    Assert.That(Shapes(chart).Count, Is.EqualTo(3 + 4), "empty bands add nothing");
  }

  [Test]
  public void A_cumulative_line_ends_at_the_whole_whatever_the_order_of_the_points() {
    var chart = new Chart { ChartType = ChartType.Cumulative, ShowLegend = false };
    var series = chart.Series.Add("C");
    foreach (var x in new[] { 3d, 1, 2, 4 })
      series.Points.AddXY(x, 1d);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 1)).Y, Is.EqualTo(context.YToPixel(25)));
      Assert.That(Middle(Box(chart, 0, 3)).Y, Is.EqualTo(context.PlotArea.Top));
    });
  }

  [Test]
  public void A_population_pyramid_stands_back_to_back_on_one_scale() {
    var chart = Plain(ChartType.PopulationPyramid, [10, 20], [20, 40]);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 1).Right, Is.EqualTo(context.YToPixel(0)));
      Assert.That(Box(chart, 1, 1).Left, Is.EqualTo(context.YToPixel(0)));
      Assert.That(Box(chart, 1, 0).Width, Is.EqualTo(Box(chart, 0, 1).Width).Within(1));
      Assert.That(chart.YAxis.Layout.Labels.Take(chart.YAxis.Layout.Count), Has.None.Contains("-"));
    });
  }

  [Test]
  public void Heat_cells_stand_in_columns_and_the_highest_has_the_full_colour() {
    var chart = Plain(ChartType.OneDimensionalHeatmap, [1, 2, 3], [3, 9, 6]);
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 1).X, Is.EqualTo(Box(chart, 1, 1).X));
      Assert.That(Box(chart, 1, 0).Y, Is.GreaterThanOrEqualTo(Box(chart, 0, 0).Bottom));
      Assert.That(g.Operations.Count(o => o.Contains(Hex(chart.Series[0].EffectiveColor))), Is.EqualTo(2), "the cell and the end of the key");
      Assert.That(g.DrewText("1") && g.DrewText("9"), Is.True);
    });
  }
}
