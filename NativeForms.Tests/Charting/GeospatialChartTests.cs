using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Regions, tiles, places and links on maps.</summary>
[TestFixture]
internal sealed class GeospatialChartTests {
  private static Chart Map(ChartType type, params ChartPoint[] points) {
    var chart = new Chart { ChartType = type, ShowLegend = false };
    chart.Series.Add("M").Points.AddRange(points);
    return chart;
  }

  [Test]
  public void Regions_lie_where_their_outline_says_north_up() {
    var chart = Map(ChartType.Choropleth, new MapRegion("north", 1, new RectangleF(0, 50, 50, 50)), new MapRegion("south", 9, new RectangleF(50, 0, 50, 50)));
    var g = Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Location, Is.EqualTo(plot.Location));
      Assert.That((Box(chart, 0, 1).Right, Box(chart, 0, 1).Bottom), Is.EqualTo((plot.Right, plot.Bottom)));
      Assert.That(g.Operations.Any(o => o.Contains(Hex(chart.Series[0].EffectiveColor))), Is.True);
      Assert.That(chart.ToolTipText(chart.Series[0], 1), Is.EqualTo("M\nsouth: 9"));
    });
  }

  [Test]
  public void A_hit_follows_the_outline_and_not_its_box() {
    var chart = Map(ChartType.Choropleth, new MapRegion("triangle", 1, new PointF(0, 0), new(100, 0), new(0, 100)));
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(chart.HitTest(plot.Left + plot.Width / 4, plot.Bottom - plot.Height / 4).PointIndex, Is.EqualTo(0));
      Assert.That(chart.HitTest(plot.Right - plot.Width / 8, plot.Top + plot.Height / 8).PointIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void The_axes_set_the_edges_of_the_map() {
    var chart = Map(ChartType.DotMap, new ChartPoint(10, 50), new ChartPoint(-20, 50));
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.YAxis.Minimum, chart.YAxis.Maximum) = (0, 20, 40, 60);
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Middle(Box(chart, 0, 0)), Is.EqualTo(Middle(chart.DefaultArea.Context.PlotArea)));
      Assert.That(Box(chart, 0, 1).IsEmpty, Is.True, "beyond the edge is not on the map");
    });
  }

  [Test]
  public void Bubbles_are_as_large_in_area_as_their_value() {
    var chart = Map(ChartType.BubbleMap, new ChartPoint(30, 50, 100), new ChartPoint(70, 50, 400));
    Paint(chart);
    Assert.That(Box(chart, 0, 1).Width, Is.EqualTo(Box(chart, 0, 0).Width * 2).Within(2));
  }

  [Test]
  public void Links_join_places_by_name_and_grow_with_their_value() {
    var chart = Map(ChartType.ConnectionMap, new ChartPoint(20, 20) { AxisLabel = "a" }, new ChartPoint(80, 20) { AxisLabel = "b" },
      new ChartLink("a", "b", 10), new ChartLink("b", "a", 1), new ChartLink("a", "nowhere"));
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 2).Left, Is.EqualTo(Middle(Box(chart, 0, 0)).X));
      Assert.That(Box(chart, 0, 2).Right, Is.EqualTo(Middle(Box(chart, 0, 1)).X));
      Assert.That(Box(chart, 0, 2).Y, Is.Not.EqualTo(Box(chart, 0, 3).Y), "there and back lie side by side");
      Assert.That(Box(chart, 0, 4).IsEmpty, Is.True);
      Assert.That(chart.ToolTipText(chart.Series[0], 2), Is.EqualTo("M\na → b: 10"));
    });
  }

  [Test]
  public void Tiles_are_square_and_fill_rows_unless_they_say_where_they_are() {
    var chart = Plain(ChartType.TileMap, [1, 2, 3, 4, 5]);
    chart.Series[0].Options.Columns = 3;
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Width, Is.EqualTo(Box(chart, 0, 0).Height).Within(1));
      Assert.That(Box(chart, 0, 3).X, Is.EqualTo(Box(chart, 0, 0).X));
      Assert.That(Box(chart, 0, 3).Y, Is.GreaterThan(Box(chart, 0, 0).Bottom));
    });

    chart = Map(ChartType.TileMap, new ChartCell(1, 1, 5), new ChartCell(0, 2, 6));
    Paint(chart);
    Assert.That(Box(chart, 0, 1).X, Is.GreaterThan(Box(chart, 0, 0).Right));
  }

  [Test]
  public void A_glow_is_strongest_where_places_are_close_together() {
    var chart = Map(ChartType.GeographicHeatmap, new ChartPoint(20, 50), new ChartPoint(79, 50), new ChartPoint(80, 50), new ChartPoint(81, 50));
    var g = Paint(chart);
    var color = chart.Series[0].EffectiveColor;
    var strongest = g.Operations.Last(o => o.Contains(Hex(Color.FromArgb(245, color))));
    var x = int.Parse(strongest.Split(' ')[2].Split(',')[0]);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.That(x, Is.EqualTo(plot.X + plot.Width * 0.8).Within(12), strongest);
  }
}
