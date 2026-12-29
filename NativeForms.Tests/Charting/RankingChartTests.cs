using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The orders, ranks and tables of the ranking charts.</summary>
[TestFixture]
internal sealed class RankingChartTests {
  private static Chart Named(ChartType type, params (string Name, double Value)[] points) {
    var chart = new Chart { ChartType = type, ShowLegend = false };
    var series = chart.Series.Add("S");
    foreach (var (name, value) in points)
      series.Points.AddXY(name, value);
    return chart;
  }

  [Test]
  public void Ordered_bars_put_the_largest_on_top_and_keep_the_points() {
    var chart = Named(ChartType.OrderedBar, ("a", 2), ("b", 9), ("c", 5));
    Paint(chart);
    int Y(int point) => Middle(Box(chart, 0, point)).Y;
    Assert.Multiple(() => {
      Assert.That(Y(1), Is.LessThan(Y(2)));
      Assert.That(Y(2), Is.LessThan(Y(0)));
      Assert.That(chart.XAxis.Layout.Labels.Take(3), Is.EqualTo(new[] { "b", "c", "a" }));
      Assert.That(chart.Series[0].Points[0].AxisLabel, Is.EqualTo("a"));
    });
  }

  [Test]
  public void A_slope_joins_first_and_last_value_with_names_that_do_not_overlap() {
    var chart = Plain(ChartType.Slope, [10, 99, 20], [10.1, 30], [10.2, 20.1]);
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 1).IsEmpty, Is.True, "only the ends count");
      Assert.That(Box(chart, 0, 0).X, Is.LessThan(Box(chart, 0, 2).X));
      Assert.That(g.DrewText("S1 10") && g.DrewText("20 S1") && g.DrewText("30 S2"), Is.True);
    });
  }

  [Test]
  public void Crowded_names_move_apart_and_stay_inside() {
    int[] places = [50, 52, 51, 98];
    ShapeRenderer.Spread(places, 10, 0, 100);
    var ordered = places.Order().ToArray();
    Assert.Multiple(() => {
      Assert.That(ordered.Zip(ordered.Skip(1), static (a, b) => b - a), Is.All.GreaterThanOrEqualTo(10));
      Assert.That(ordered[^1], Is.LessThanOrEqualTo(95));
      Assert.That(places[0] < places[2] && places[2] < places[1], Is.True, "in their order");
    });
  }

  [Test]
  public void A_bump_chart_ranks_the_highest_value_first_and_ties_by_series() {
    var chart = Plain(ChartType.Bump, [5, 1, 3], [4, 9, 3]);
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Y, Is.LessThan(Box(chart, 1, 0).Y));
      Assert.That(Box(chart, 0, 1).Y, Is.GreaterThan(Box(chart, 1, 1).Y));
      Assert.That(Box(chart, 0, 2).Y, Is.LessThan(Box(chart, 1, 2).Y));
      Assert.That(Box(chart, 0, 0).Y, Is.EqualTo(Box(chart, 1, 1).Y), "a rank has one height");
    });
  }

  [Test]
  public void Each_parallel_axis_has_its_own_scale() {
    var chart = Plain(ChartType.ParallelCoordinates, [1, 5000], [2, 1000], [1.5, 3000]);
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 0)).Y, Is.EqualTo(plot.Bottom));
      Assert.That(Middle(Box(chart, 0, 1)).Y, Is.EqualTo(plot.Top));
      Assert.That(Middle(Box(chart, 2, 0)).Y, Is.EqualTo(Middle(Box(chart, 2, 1)).Y).Within(1));
    });
  }

  [Test]
  public void Radial_bars_sweep_three_quarters_for_the_end_of_the_scale() {
    var chart = Named(ChartType.RadialBar, ("a", 100), ("b", 50));
    var g = Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    var center = Middle(plot);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Left, Is.EqualTo(plot.Left).Within(1));
      Assert.That(chart.HitTest(center.X - 4, plot.Top + 6).ElementType, Is.Not.EqualTo(ChartHitTestElement.DataPoint), "the names' quarter is free");
      Assert.That(Box(chart, 0, 1).Left, Is.GreaterThanOrEqualTo(center.X - plot.Width / 2), "half the scale is 135°");
      Assert.That(g.DrewText("a") && g.DrewText("b"), Is.True);
    });
  }

  [Test]
  public void A_table_has_a_column_per_series_in_its_own_format() {
    var chart = Plain(ChartType.TableChart, [1, 2], [0.25, 0.5]);
    chart.Series[1].LabelFormat = "P0";
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 1, 0).X, Is.GreaterThanOrEqualTo(Box(chart, 0, 0).Right));
      Assert.That(Box(chart, 0, 1).Y, Is.GreaterThanOrEqualTo(Box(chart, 0, 0).Bottom));
      Assert.That(g.DrewText(0.25.ToString("P0")) && g.DrewText("S1"), Is.True);
    });
  }

  [Test]
  public void A_table_counts_the_rows_that_do_not_fit() {
    var chart = Plain(ChartType.TableChart, Enumerable.Range(0, 200).Select(static i => (double)i).ToArray());
    var g = Paint(chart);
    Assert.That(g.Operations.Any(static o => o.Contains("… +")), Is.True);
    Assert.That(g.StayedInBounds, Is.True);
  }

  [Test]
  public void Every_table_column_is_shaded_on_its_own_scale() {
    var chart = Plain(ChartType.TableHeatmap, [1, 2], [1000, 2000]);
    var fills = Paint(chart).Operations.Where(static o => o.StartsWith("fillrect", StringComparison.OrdinalIgnoreCase) || o.StartsWith("fill ", StringComparison.OrdinalIgnoreCase)).Select(static o => o.Split('#')[1][..8]).ToArray();
    Assert.That(fills.GroupBy(static c => c).Count(static g => g.Count() == 2), Is.EqualTo(2), string.Join(" ", fills));
  }
}
