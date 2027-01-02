using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Sums and the price charts without time.</summary>
[TestFixture]
internal sealed class FinancialChartTests {
  private static Chart Prices(ChartType type, params double[] prices) {
    var chart = Plain(type, prices);
    chart.YAxis.IsStartedFromZero = false;
    return chart;
  }

  private static (double From, double To, int Point)[] Moves(Chart chart) {
    Paint(chart);
    return [.. Enumerable.Range(0, chart.DefaultArea.Context.CategoryCount).Select(i => PriceMoves.At(Shapes(chart), i))];
  }

  [Test]
  public void A_waterfall_goes_on_where_it_stopped_and_totals_stand_on_zero() {
    var chart = Plain(ChartType.Waterfall, [10, -4]);
    chart.Series[0].Points.Add(new ChartTotal("Sum"));
    chart.Series[0].Points.AddY(2);
    chart.Series[0].IsValueShownAsLabel = true;
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Bottom, Is.EqualTo(context.YToPixel(0)));
      Assert.That((Box(chart, 0, 1).Top, Box(chart, 0, 1).Bottom), Is.EqualTo((context.YToPixel(10), context.YToPixel(6))));
      Assert.That((Box(chart, 0, 2).Top, Box(chart, 0, 2).Bottom), Is.EqualTo((context.YToPixel(6), context.YToPixel(0))));
      Assert.That(Box(chart, 0, 3).Bottom, Is.EqualTo(context.YToPixel(6)));
      Assert.That(g.DrewText("+10") && g.DrewText("-4") && g.DrewText("6"), Is.True);
      Assert.That(chart.ToolTipText(chart.Series[0], 2), Is.EqualTo("S1\nSum: 6"));
    });
  }

  [Test]
  public void Kagi_turns_only_after_the_reversal() {
    // 10 % of 110 is 11: 100 is a dip, 95 a turn.
    var chart = Prices(ChartType.Kagi, 100, 110, 100, 112, 95, 90, 120);
    chart.Series[0].Options.ReversalAmount = 10;
    Assert.That(Moves(chart), Is.EqualTo(new[] { (100d, 112d, 0), (112d, 90d, 4), (90d, 120d, 6) }));
  }

  [Test]
  public void Kagi_turns_thick_where_it_breaks_its_last_high() {
    var chart = Prices(ChartType.Kagi, 100, 80, 95, 70, 120);
    chart.Series[0].Options.ReversalAmount = 5;
    var lines = Paint(chart).Operations.Where(static o => o.StartsWith("polyline", StringComparison.OrdinalIgnoreCase)).ToArray();
    var context = chart.DefaultArea.Context;
    int x = context.XToPixel(3), high = context.YToPixel(95);
    Assert.Multiple(() => {
      Assert.That(lines, Has.Some.Contains($"{x},{context.YToPixel(70)} {x},{high} t1"));
      Assert.That(lines, Has.Some.Contains($"{x},{high} {x},{context.YToPixel(120)} t3"));
    });
  }

  [Test]
  public void Renko_adds_a_brick_per_box_and_needs_two_to_turn() {
    var chart = Prices(ChartType.Renko, 100, 121, 112, 101, 99);
    chart.Series[0].Options.BoxSize = 10;
    Assert.That(Moves(chart), Is.EqualTo(new[] { (100d, 110d, 1), (110d, 120d, 1), (110d, 100d, 4) }));
  }

  [Test]
  public void Point_and_figure_fills_whole_boxes_and_starts_a_column_one_box_back() {
    var chart = Prices(ChartType.PointFigure, 10, 15.7, 13.1, 12, 8.5, 11.4);
    chart.Series[0].Options.BoxSize = 1;
    Assert.That(Moves(chart), Is.EqualTo(new[] { (10d, 15d, 0), (14d, 9d, 3) }), "11 is only two boxes back from 9");
  }

  [Test]
  public void A_tiny_box_makes_no_endless_chart_and_candles_count_by_their_close() {
    var chart = Prices(ChartType.Renko, 1, 1e6, 1);
    chart.Series[0].Options.BoxSize = 1e-9;
    Assert.That(() => Paint(chart), Throws.Nothing);

    chart = new Chart { ChartType = ChartType.Renko };
    chart.Series.Add("C").Options.BoxSize = 1;
    chart.Series[0].Points.AddY(20, 1, 5, 10);
    chart.Series[0].Points.AddY(30, 1, 5, 12);
    Assert.That(Moves(chart), Is.EqualTo(new[] { (10d, 11d, 1), (11d, 12d, 1) }));
  }
}
