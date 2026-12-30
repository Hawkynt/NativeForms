using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The geometry of the part-to-whole charts: donuts, treemaps, sunburst, icicle, waffle, units, seats and mosaics.</summary>
[TestFixture]
internal sealed class PartToWholeChartTests {
  private static Chart Tree(ChartType type, params (string Id, string? Parent, double Value)[] nodes) {
    var chart = new Chart { ChartType = type, ShowLegend = false };
    var series = chart.Series.Add("T");
    foreach (var (id, parent, value) in nodes)
      series.Points.Add(new ChartNode(id, id, value, parent));
    return chart;
  }

  private static long Area(Rectangle box) => (long)box.Width * box.Height;

  private static int Found(Chart chart, int point) {
    var count = 0;
    for (var y = 0; y < 320; y += 2)
      for (var x = 0; x < 480; x += 2)
        if (chart.HitTest(x, y)?.PointIndex == point)
          ++count;
    return count;
  }

  [Test]
  public void A_semi_circle_runs_from_left_to_right_above_its_centre() {
    var chart = Plain(ChartType.SemiCircleDonut, [1, 1]);
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Left, Is.EqualTo(plot.Left).Within(1));
      Assert.That(Box(chart, 0, 0).Right, Is.EqualTo(plot.Left + plot.Width / 2).Within(1));
      Assert.That(Box(chart, 0, 1).Bottom, Is.EqualTo(plot.Bottom).Within(1));
    });
  }

  [Test]
  public void Nested_donuts_put_the_first_series_outside_and_share_colours_by_index() {
    var chart = Plain(ChartType.NestedDonut, [3, 1], [1, 1]);
    chart.ShowLegend = true;
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Width, Is.GreaterThan(Box(chart, 1, 0).Width));
      Assert.That(chart.HitTest(Middle(chart.DefaultArea.Context.PlotArea)).ElementType, Is.Not.EqualTo(ChartHitTestElement.DataPoint), "the hole");
    });

    chart.Series[0].Points[0].Hidden = true;
    chart.ModelChanged();
    Realized(chart);
    Assert.That(Box(chart, 1, 0), Is.EqualTo(Rectangle.Empty), "hiding an entry hides it in every ring");

    static void Realized(Chart chart) => chart.EnsureLayout(null);
  }

  [TestCase(TreemapLayout.Squarify)]
  [TestCase(TreemapLayout.Slice)]
  [TestCase(TreemapLayout.Dice)]
  [TestCase(TreemapLayout.SliceDice)]
  [TestCase(TreemapLayout.Binary)]
  public void Treemap_areas_follow_the_values_in_every_layout(TreemapLayout layout) {
    var chart = Plain(ChartType.Treemap, [60, 30, 20, 10]);
    chart.Series[0].Options.TreemapLayout = layout;
    Paint(chart);
    var whole = Area(chart.DefaultArea.Context.Bounds);
    for (var i = 0; i < 4; ++i)
      Assert.That(Area(Box(chart, 0, i)) / (double)whole, Is.EqualTo(chart.Series[0].Points[i].Y / 120).Within(0.01));
  }

  [Test]
  public void A_squarified_treemap_keeps_its_cells_near_squares() {
    var chart = Plain(ChartType.Treemap, [6, 6, 4, 3, 2, 2, 1]);
    Paint(chart);
    for (var i = 0; i < 7; ++i) {
      var box = Box(chart, 0, i);
      Assert.That(Math.Max(box.Width, box.Height) / (double)Math.Min(box.Width, box.Height), Is.LessThan(3));
    }
  }

  [Test]
  public void Children_lie_inside_their_parent_and_make_up_its_value() {
    var chart = Tree(ChartType.Treemap, ("a", null, 0), ("b", null, 50), ("a1", "a", 30), ("a2", "a", 20));
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Contains(Box(chart, 0, 2)), Is.True);
      Assert.That(Box(chart, 0, 0).Contains(Box(chart, 0, 3)), Is.True);
      Assert.That(Area(Box(chart, 0, 0)), Is.EqualTo(Area(Box(chart, 0, 1))).Within(2).Percent);
    });
  }

  [Test]
  public void Nodes_that_are_their_own_ancestors_or_name_no_known_parent_are_on_top() {
    var chart = Tree(ChartType.Icicle, ("a", "b", 10), ("b", "a", 10), ("c", "nowhere", 10), ("d", "d", 10));
    Assert.That(() => Paint(chart), Throws.Nothing);
    for (var i = 0; i < 4; ++i)
      Assert.That(Box(chart, 0, i).Top, Is.EqualTo(chart.DefaultArea.Context.Bounds.Top));
  }

  [Test]
  public void The_legend_of_a_hierarchy_lists_the_level_below_a_single_root() {
    var chart = Tree(ChartType.Sunburst, ("all", null, 0), ("x", "all", 1), ("y", "all", 2), ("x1", "x", 1));
    chart.ShowLegend = true;
    var g = Paint(chart);
    Assert.That(g.DrewText("x") && g.DrewText("y"), Is.True);
    Assert.That(ChartTree.TopLevel(chart.Series[0]), Is.EqualTo(new[] { 1, 2 }));
  }

  [Test]
  public void Packed_circles_do_not_overlap_and_their_areas_follow_the_values() {
    var circles = Enumerable.Range(1, 60).Select(static i => new CirclePacking.Circle { Radius = 1 + i * 7 % 13 }).ToArray();
    var radius = CirclePacking.Pack(circles);
    for (var i = 0; i < circles.Length; ++i) {
      Assert.That(Math.Sqrt(circles[i].X * circles[i].X + circles[i].Y * circles[i].Y) + circles[i].Radius, Is.LessThanOrEqualTo(radius + 1e-6));
      for (var j = i + 1; j < circles.Length; ++j)
        Assert.That(Math.Sqrt(Math.Pow(circles[i].X - circles[j].X, 2) + Math.Pow(circles[i].Y - circles[j].Y, 2)), Is.GreaterThan(circles[i].Radius + circles[j].Radius - 1e-4));
    }

    var chart = Plain(ChartType.CircularTreemap, [100, 25, 25]);
    Paint(chart);
    Assert.That(Box(chart, 0, 0).Width, Is.EqualTo(Box(chart, 0, 1).Width * 2).Within(3));
  }

  [Test]
  public void Convex_cells_share_the_ellipse_by_value() {
    var chart = Plain(ChartType.ConvexTreemap, [40, 30, 20, 10]);
    Paint(chart);
    var found = Enumerable.Range(0, 4).Select(i => Found(chart, i)).ToArray();
    for (var i = 0; i < 4; ++i)
      Assert.That(found[i] / (double)found.Sum(), Is.EqualTo(chart.Series[0].Points[i].Y / 100).Within(0.015));
  }

  [Test]
  public void A_sunburst_ring_and_an_icicle_row_lie_over_the_extent_of_the_children() {
    var icicle = Tree(ChartType.Icicle, ("a", null, 0), ("b", null, 10), ("a1", "a", 10), ("a2", "a", 20));
    Paint(icicle);
    Assert.Multiple(() => {
      Assert.That(Box(icicle, 0, 0).Width, Is.EqualTo(Box(icicle, 0, 2).Width + Box(icicle, 0, 3).Width).Within(1));
      Assert.That(Box(icicle, 0, 2).Top, Is.EqualTo(Box(icicle, 0, 0).Bottom));
    });

    var burst = Tree(ChartType.Sunburst, ("a", null, 10), ("b", null, 0), ("b1", "b", 10));
    Paint(burst);
    var plot = burst.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Box(burst, 0, 0).Left, Is.EqualTo(plot.Left + plot.Width / 2).Within(1), "the first half on the right");
      Assert.That(Box(burst, 0, 2).Left, Is.EqualTo(plot.Left).Within(1), "the child in the outer ring");
    });
  }

  [Test]
  public void A_waffle_always_has_a_hundred_squares() {
    var chart = Plain(ChartType.Waffle, [1, 1, 1]);
    Paint(chart);
    Assert.That(Shapes(chart).Count, Is.EqualTo(100));
    var counts = new int[3];
    UnitRenderer.Apportion([new(0, 1), new(0, 1), new(0, 1)], 3, 100, counts);
    Assert.That(counts, Is.EqualTo(new[] { 34, 33, 33 }));
  }

  [Test]
  public void A_unit_chart_has_a_dot_per_unit_and_says_what_one_stands_for_when_there_are_too_many() {
    var chart = Plain(ChartType.Unit, [12, 5]);
    Paint(chart);
    Assert.That(Shapes(chart).Count, Is.EqualTo(17));

    var many = Plain(ChartType.Unit, [120_000, 50_000]);
    Paint(many);
    Assert.That(Shapes(many).Count, Is.EqualTo(850));
    Assert.That(Shapes(many).TextCount, Is.EqualTo(1));
  }

  [Test]
  public void Parties_sit_in_wedges_from_left_to_right() {
    var chart = Plain(ChartType.Parliament, [30, 40, 30]);
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Shapes(chart).Count, Is.EqualTo(100));
      Assert.That(Box(chart, 0, 0).X, Is.LessThan(plot.Left + plot.Width / 2));
      Assert.That(Box(chart, 0, 2).X, Is.GreaterThan(plot.Left + plot.Width / 2));
      Assert.That(Found(chart, 0), Is.EqualTo(Found(chart, 2)).Within(12).Percent);
    });
  }

  [Test]
  public void A_mosaic_column_is_as_wide_as_its_total_and_divided_by_its_shares() {
    var chart = Plain(ChartType.Mosaic, [10, 30], [60, 20]);
    var g = Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Width, Is.EqualTo(plot.Width / 3).Within(1));
      Assert.That(Box(chart, 0, 1).Height, Is.EqualTo(plot.Height * 3 / 4).Within(1));
      Assert.That(Box(chart, 1, 0).Left, Is.EqualTo(Box(chart, 0, 0).Right));
      Assert.That(g.DrewText("S1"), Is.True);
    });
  }
}
