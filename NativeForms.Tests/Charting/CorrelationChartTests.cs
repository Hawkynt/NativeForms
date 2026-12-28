using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The grids and scatters of the correlation charts.</summary>
[TestFixture]
internal sealed class CorrelationChartTests {
  [Test]
  public void Cells_stand_at_their_row_and_column_with_their_names() {
    var chart = new Chart { ChartType = ChartType.Heatmap, ShowLegend = false };
    var series = chart.Series.Add("H");
    series.Points.Add(new ChartCell(1, 2, 5) { RowLabel = "low", AxisLabel = "right" });
    series.Points.Add(new ChartCell(0, 0, 1) { RowLabel = "top" });
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).X, Is.GreaterThan(Box(chart, 0, 1).Right));
      Assert.That(Box(chart, 0, 0).Y, Is.GreaterThanOrEqualTo(Box(chart, 0, 1).Bottom));
      foreach (var name in new[] { "low", "right", "top", "1", "2" })
        Assert.That(g.DrewText(name), Is.True, name);
      Assert.That(chart.ToolTipText(series, 0), Is.EqualTo("H\nright: low: 5"));
    });
  }

  [Test]
  public void A_stray_cell_reserves_no_memory() {
    var chart = new Chart { ChartType = ChartType.Heatmap };
    chart.Series.Add("H").Points.Add(new ChartCell(int.MaxValue, int.MaxValue, 5));
    chart.Series[0].Points.Add(new ChartCell(0, 0, 5));
    Assert.That(() => Paint(chart), Throws.Nothing);
    Assert.That(Box(chart, 0, 1).IsEmpty, Is.False);
  }

  [Test]
  public void Rows_of_series_share_one_scale_and_signs_take_two_colours() {
    var chart = Plain(ChartType.Heatmap, [1, 2], [3, 4]);
    var g = Paint(chart);
    Assert.That(g.Operations.Any(o => o.Contains(Hex(chart.Series[0].EffectiveColor))), Is.True, "the highest in full colour");

    chart = Plain(ChartType.Heatmap, [-4, 0], [2, 4]);
    chart.Series[0].Options.LowColor = Color.FromArgb(200, 10, 20);
    g = Paint(chart);
    Assert.That(g.Operations.Count(o => o.Contains(Hex(Color.FromArgb(200, 10, 20)))), Is.EqualTo(2), "the lowest cell and the key's end");
  }

  [Test]
  public void A_matrix_writes_its_values() {
    var g = Paint(Plain(ChartType.MatrixChart, [11, 22], [33, 44]));
    foreach (var value in new[] { "11", "22", "33", "44" })
      Assert.That(g.DrewText(value), Is.True, value);
  }

  [Test]
  public void Correlation_is_Pearsons() {
    var chart = Plain(ChartType.Correlogram, [1, 2, 3, 4], [2, 4, 6, 8], [4, 3, 2, 1], [1, 3, 2, 4], [5, 5, 5, 5]);
    double Of(int a, int b) => CorrelogramRenderer.Correlation(chart.Series[a], chart.Series[b]);
    Assert.Multiple(() => {
      Assert.That(Of(0, 1), Is.EqualTo(1).Within(1e-12));
      Assert.That(Of(0, 2), Is.EqualTo(-1).Within(1e-12));
      Assert.That(Of(0, 3), Is.EqualTo(0.8).Within(1e-12));
      Assert.That(Of(0, 4), Is.NaN, "a constant goes with nothing");
      Assert.That(Paint(chart).DrewText(0.8.ToString("0.00")), Is.True);
    });
  }

  [Test]
  public void A_scatter_matrix_draws_every_pair_but_not_itself() {
    var chart = Plain(ChartType.ScatterMatrix, [1, 2], [3, 4], [5, 7]);
    var g = Paint(chart);
    Assert.That(g.Operations.Count(o => o.StartsWith("fillellipse", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(3 * 2 * 2));
    Assert.That(g.DrewText("S1") && g.DrewText("S3"), Is.True);
  }

  [Test]
  public void A_point_falls_into_the_hexagon_with_the_nearest_centre() {
    var width = 12 * Math.Sqrt(3);
    var random = new Random(1);
    for (var n = 0; n < 500; ++n) {
      double x = random.NextDouble() * 300, y = random.NextDouble() * 200;
      var found = HexbinRenderer.Nearest(x, y, width, 18);
      var nearest = (from row in Enumerable.Range(-1, 15) from column in Enumerable.Range(-1, 20)
        orderby Math.Pow((column + (row % 2 == 0 ? 0 : 0.5)) * width - x, 2) + Math.Pow(row * 18 - y, 2)
        select (column, row)).First();
      Assert.That(found, Is.EqualTo(nearest));
    }
  }

  [Test]
  public void Contour_lines_stand_where_the_height_is() {
    // A slope from 0 to 10 over three columns: with two levels, one line in the middle from top to bottom.
    var chart = new Chart { ChartType = ChartType.Contour, ShowLegend = false };
    var series = chart.Series.Add("C");
    series.Options.Levels = 2;
    for (var row = 0; row < 2; ++row)
      for (var column = 0; column < 3; ++column)
        series.Points.Add(new ChartCell(row, column, column * 5));
    var g = Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    var line = g.Operations.Single(static o => o.StartsWith("polyline", StringComparison.OrdinalIgnoreCase));
    Assert.That(line, Does.Contain($"{plot.X + plot.Width / 2},"), line);
  }

  [Test]
  public void A_connected_scatter_keeps_the_order_of_its_points() {
    var chart = new Chart { ChartType = ChartType.ConnectedScatter, ShowLegend = false };
    var series = chart.Series.Add("P");
    foreach (var (x, y) in new[] { (5d, 1d), (1, 4), (3, 9) })
      series.Points.AddXY(x, y);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.That(Middle(Box(chart, 0, 0)), Is.EqualTo(context.ToPixel(5, 1)));
    Assert.That(Shapes(chart).Count, Is.EqualTo(1 + 2 + 3), "a line, two arrows, three markers");
  }

  [Test]
  public void Quadrants_meet_where_they_are_told_and_carry_their_names() {
    var chart = new Chart { ChartType = ChartType.QuadrantChart, ShowLegend = false };
    var series = chart.Series.Add("Q");
    series.Points.AddXY(1, 1);
    series.Points.AddXY(9, 9);
    var g = Paint(chart);
    Assert.That(g.DrewText("I") && g.DrewText("IV"), Is.True);

    series.Options.QuadrantNames = ["a", "b", "c", "d"];
    series.Options.CenterX = 2;
    g = Paint(chart);
    var x = chart.DefaultArea.Context.XToPixel(2);
    Assert.That(g.DrewText("a") && g.DrewText("d") && !g.DrewText("IV"), Is.True);
    Assert.That(g.Operations.Any(o => o.Contains($"{x},{chart.DefaultArea.Context.PlotArea.Top}")), Is.True);
  }

  [Test]
  public void Categorical_dots_stand_over_their_category() {
    var chart = Plain(ChartType.CategoricalScatter, [1, 2, 3], [3, 1, 2]);
    Paint(chart);
    Assert.That(Middle(Box(chart, 0, 1)).X, Is.EqualTo(Middle(Box(chart, 1, 1)).X));
    Assert.That(Middle(Box(chart, 1, 1)).X, Is.EqualTo(chart.DefaultArea.Context.XToPixel(1)));
  }
}
