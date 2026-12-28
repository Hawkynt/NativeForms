using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The geometry of the trend charts: stream graph, sparkline, range area, bump area and barcode.</summary>
[TestFixture]
internal sealed class TrendChartTests {
  [Test]
  public void A_stream_is_centred_and_each_band_is_as_wide_as_its_value() {
    var chart = Plain(ChartType.StreamGraph, [10, 10], [30, 10]);
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    var top = Box(chart, 0, 0);
    var below = Box(chart, 1, 0);
    Assert.Multiple(() => {
      Assert.That((top.Top + below.Bottom) / 2, Is.EqualTo(plot.Top + plot.Height / 2).Within(1));
      Assert.That(below.Top, Is.EqualTo(top.Bottom).Within(1));
      Assert.That(below.Height, Is.EqualTo(top.Height * 3).Within(3));
      Assert.That(chart.YAxis.Layout.Shown, Is.False);
    });
  }

  [Test]
  public void Sparklines_have_a_row_and_a_scale_each_and_end_in_a_dot() {
    var chart = Plain(ChartType.Sparkline, [0, 5, 10], [0, 500, 1000]);
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 2).Bottom, Is.LessThan(Box(chart, 1, 2).Top));
      Assert.That(Box(chart, 1, 2).Y - Box(chart, 0, 2).Y, Is.EqualTo(chart.DefaultArea.Context.Bounds.Height / 2).Within(1), "the same line at its own scale");
      Assert.That(g.Operations.Count(o => o.StartsWith("fillellipse", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(2));
      Assert.That(g.DrewText("0"), Is.False, "no axes");
    });
  }

  [Test]
  public void A_range_area_covers_low_to_high_and_breaks_at_a_gap() {
    var chart = new Chart { ChartType = ChartType.RangeArea, ShowLegend = false };
    var series = chart.Series.Add("R");
    series.Points.AddY(50, 60, 55);
    series.Points.AddY(52, 66, 58);
    series.Points.Add(new ChartPoint(0, 0) { IsEmpty = true });
    series.Points.AddY(51, 61, 54);
    series.Points.AddY(53, 63, 57);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(context.YMin, Is.GreaterThan(30), "not from zero");
      Assert.That((Box(chart, 0, 1).Top, Box(chart, 0, 1).Bottom), Is.EqualTo((context.YToPixel(66), context.YToPixel(52))));
      Assert.That(g.Operations.Count(o => o.StartsWith("fillpolygon", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(2), "a band on each side of the gap");
    });
  }

  [Test]
  public void Rank_one_is_on_top_of_a_bump_area_and_a_second_value_sets_the_width() {
    var chart = Plain(ChartType.BumpArea, [1, 2], [2, 1]);
    Paint(chart);
    Assert.That(Box(chart, 0, 0).Top, Is.LessThan(Box(chart, 1, 0).Top));
    Assert.That(chart.YAxis.Layout.Labels.Take(chart.YAxis.Layout.Count), Is.EqualTo(new[] { "1", "2" }));

    var weighted = new Chart { ChartType = ChartType.BumpArea };
    weighted.Series.Add("A").Points.AddY(1, 100);
    weighted.Series.Add("B").Points.AddY(2, 50);
    Paint(weighted);
    Assert.That(Box(weighted, 1, 0).Height, Is.EqualTo(Box(weighted, 0, 0).Height / 2).Within(2));
  }

  [Test]
  public void A_barcode_stripe_stands_at_its_x_in_a_shade_of_its_value() {
    var chart = new Chart { ChartType = ChartType.Barcode, ShowLegend = false };
    var series = chart.Series.Add("B");
    series.Points.AddXY(10, 0d);
    series.Points.AddXY(20, 5d);
    series.Points.AddXY(40, 10d);
    var g = Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 1)).X, Is.EqualTo(context.XToPixel(20)).Within(1));
      Assert.That(Box(chart, 0, 1).Height, Is.EqualTo(context.PlotArea.Height));
      Assert.That(g.Operations, Has.Some.Contains(Hex(series.EffectiveColor)), "the highest in the full colour");
    });
  }
}
