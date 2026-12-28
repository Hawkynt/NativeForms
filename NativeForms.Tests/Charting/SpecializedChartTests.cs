using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Funnels, gauges, words, figures and sets.</summary>
[TestFixture]
internal sealed class SpecializedChartTests {
  private static Chart Sets(ChartType type, params (string Name, double Value)[] sets) {
    var chart = Plain(type);
    chart.Series.Add("Sets");
    foreach (var (name, value) in sets)
      chart.Series[0].Points.AddXY(name, value);
    chart.ShowDataLabels = true;
    return chart;
  }

  [Test]
  public void A_funnel_is_as_wide_as_its_values_and_a_pyramid_as_high() {
    var funnel = Plain(ChartType.Funnel, [100, 50, 25]);
    Paint(funnel);
    var pyramid = Plain(ChartType.Pyramid, [10, 30, 60]);
    Paint(pyramid);
    Assert.Multiple(() => {
      Assert.That(Box(funnel, 0, 1).Width, Is.EqualTo(Box(funnel, 0, 0).Width / 2).Within(1));
      Assert.That(Box(funnel, 0, 2).Width, Is.EqualTo(Box(funnel, 0, 0).Width / 4).Within(1));
      Assert.That(Box(funnel, 0, 1).Height, Is.EqualTo(Box(funnel, 0, 0).Height).Within(3));
      Assert.That(Box(pyramid, 0, 2).Height, Is.EqualTo(Box(pyramid, 0, 1).Height * 2).Within(4));
      Assert.That(Box(pyramid, 0, 0).Top, Is.LessThan(Box(pyramid, 0, 1).Top));
      Assert.That(Box(pyramid, 0, 2).Width, Is.EqualTo(pyramid.DefaultArea.Context.PlotArea.Width).Within(2));
    });
  }

  [Test]
  public void A_funnel_with_a_neck_narrows_to_it_and_keeps_its_width_below() {
    var chart = Plain(ChartType.Funnel, [100, 100, 100, 100]);
    chart.Series[0].Options.NeckWidth = 0.25;
    chart.Series[0].Options.NeckHeight = 0.5;
    Paint(chart);
    var plot = chart.DefaultArea.Context.PlotArea.Width;
    Assert.Multiple(() => {
      Assert.That(Box(chart, 0, 0).Width, Is.EqualTo(plot).Within(2));
      Assert.That(Box(chart, 0, 1).Width, Is.EqualTo(plot * 0.625).Within(2), "half way down to the neck");
      Assert.That(Box(chart, 0, 2).Width, Is.EqualTo(plot * 0.25).Within(2));
      Assert.That(Box(chart, 0, 3).Width, Is.EqualTo(plot * 0.25).Within(2));
    });
  }

  [Test]
  public void A_gauge_of_half_a_circle_uses_the_room_the_other_half_leaves() {
    var whole = Plain(ChartType.Gauge, [50]);
    Realize(whole, 480, 200).RaisePaint();
    var half = Plain(ChartType.Gauge, [50]);
    half.Series[0].Options.StartAngle = -90;
    half.Series[0].Options.SweepAngle = 180;
    var g = Realize(half, 480, 200).RaisePaint();
    var needle = g.Operations.Last(static o => o.StartsWith("fillpoly", StringComparison.OrdinalIgnoreCase));
    Assert.Multiple(() => {
      Assert.That(Box(half, 0, 0).Width, Is.GreaterThanOrEqualTo(Box(whole, 0, 0).Width));
      Assert.That(needle, Does.Contain($" {Middle(Box(half, 0, 0)).X},"), "half way is straight up");
      Assert.That(half.DefaultArea.Context.Bounds.Contains(Box(half, 0, 0)), Is.True);
    });
  }

  [TestCase(-1)]
  [TestCase(0)]
  [TestCase(8)]
  public void The_gap_of_a_treemap_is_the_one_asked_for(int gap) {
    var chart = Plain(ChartType.Treemap, [1, 1]);
    chart.Series[0].Options.TreemapLayout = TreemapLayout.Dice;
    chart.Series[0].Options.CellGap = gap;
    Paint(chart);
    Assert.That(Box(chart, 0, 1).Left - Box(chart, 0, 0).Right, Is.EqualTo(Math.Max(0, gap)).Within(1));
  }

  [Test]
  public void An_icon_array_shares_out_as_many_figures_as_asked_for() {
    static int Figures(int count) {
      var chart = Plain(ChartType.IconArray, [3, 1]);
      chart.Series[0].Options.SymbolCount = count;
      Paint(chart);
      return Shapes(chart).Count;
    }

    Assert.That(Figures(100), Is.EqualTo(Figures(20) * 5));
  }

  [Test]
  public void A_gauge_points_at_its_value_between_the_ends_of_its_scale() {
    var chart = Plain(ChartType.Gauge, [50]);
    var g = Paint(chart);
    var hub = Middle(Box(chart, 0, 0));
    var needle = g.Operations.Last(static o => o.StartsWith("fillpoly", StringComparison.OrdinalIgnoreCase));
    Assert.Multiple(() => {
      Assert.That(needle, Does.Contain($" {hub.X},"), "half way is straight up");
      Assert.That(g.DrewText("0") && g.DrewText("100") && g.DrewText("50"), Is.True);
    });

    chart = Plain(ChartType.Gauge, [150]);
    chart.YAxis.Maximum = 200;
    chart.YAxis.StripLines.Add(new(100, 100, Color.Gold));
    g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(g.DrewText("200"), Is.True);
      Assert.That(g.Operations, Has.Some.Contains(Hex(Color.Gold)));
    });
  }

  [Test]
  public void A_circular_gauge_fills_its_ring_by_the_value_and_takes_the_colour_of_its_zone() {
    var chart = Plain(ChartType.CircularGauge, [25, 90]);
    chart.YAxis.StripLines.Add(new(0, 50, Color.Tomato));
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(g.DrewText("25") && g.DrewText("90"), Is.True);
      Assert.That(g.Operations, Has.Some.Contains(Hex(Color.Tomato)));
      Assert.That(Box(chart, 0, 0).IntersectsWith(Box(chart, 0, 1)), Is.False);
    });
  }

  [Test]
  public void Words_grow_with_their_value_and_never_touch() {
    var chart = ChartSamples_WordCloud();
    var g = Paint(chart);
    var points = chart.Series[0].Points;
    var boxes = Enumerable.Range(0, points.Count).Select(i => Box(chart, 0, i)).ToArray();
    Assert.Multiple(() => {
      Assert.That(boxes.Select(static b => b.Height), Is.Ordered.Descending);
      Assert.That(boxes.All(static b => !b.IsEmpty), Is.True);
      Assert.That(points.All(p => g.DrewText(p.AxisLabel!)), Is.True);
      for (var i = 0; i < boxes.Length; ++i)
        for (var k = 0; k < i; ++k)
          Assert.That(Rectangle.Inflate(boxes[i], 0, -boxes[i].Height / 6).IntersectsWith(Rectangle.Inflate(boxes[k], 0, -boxes[k].Height / 6)), Is.False, $"{i} and {k}");
    });
  }

  private static Chart ChartSamples_WordCloud() => Demo.ChartSamples.Create(ChartType.WordCloud);

  [Test]
  public void A_pictogram_cuts_its_last_figure_and_says_what_one_stands_for() {
    var chart = Plain(ChartType.Pictogram, [25, 10]);
    chart.Series[0].Options.UnitValue = 10;
    chart.Series[0].MarkerStyle = ChartMarkerStyle.Square;
    var g = Paint(chart);
    var fills = g.Operations.Where(o => o.StartsWith($"fill {Hex(chart.Series[0].EffectiveColor)}")).ToArray();
    Assert.Multiple(() => {
      Assert.That(fills, Has.Length.EqualTo(3 + 1 + 1), "two and a half, one, and the key");
      Assert.That(g.Operations.Count(static o => o.StartsWith("clip", StringComparison.OrdinalIgnoreCase) || o.StartsWith("pushclip", StringComparison.OrdinalIgnoreCase)), Is.GreaterThanOrEqualTo(2));
      Assert.That(g.DrewText("= 10"), Is.True);
    });
  }

  [Test]
  public void An_icon_array_always_has_a_hundred_figures() {
    var chart = Plain(ChartType.IconArray, [1, 1, 1]);
    var g = Paint(chart);
    Assert.That(g.Operations.Count(static o => o.StartsWith("fillpoly", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(100));
  }

  [Test]
  public void The_lens_of_two_circles_has_the_area_asked_for() {
    foreach (var area in new[] { 0.1, 0.5, 1.2 })
      Assert.That(CircleSets.Lens(1, 0.7, CircleSets.Distance(1, 0.7, area)), Is.EqualTo(area).Within(1e-6));
    Assert.Multiple(() => {
      Assert.That(CircleSets.Distance(1, 0.7, 0), Is.GreaterThan(1.7));
      Assert.That(CircleSets.Distance(1, 0.5, 5), Is.LessThan(0.5), "all of the small one is inside");
    });
  }

  [Test]
  public void Euler_circles_overlap_only_where_the_sets_do() {
    var chart = Sets(ChartType.EulerDiagram, ("A", 100), ("B", 100), ("C", 25));
    chart.Series[0].Points.Add(new SetOverlap(30, "A", "B"));
    Paint(chart);
    Rectangle a = Box(chart, 0, 0), b = Box(chart, 0, 1), c = Box(chart, 0, 2);
    Assert.Multiple(() => {
      Assert.That(a.Width, Is.EqualTo(b.Width));
      Assert.That(c.Width, Is.EqualTo(a.Width / 2).Within(2), "a quarter of the area");
      Assert.That(Apart(a, b), Is.LessThan(a.Width - 4));
      Assert.That(Apart(a, c), Is.GreaterThanOrEqualTo((a.Width + c.Width) / 2 - 2));
      Assert.That(Apart(b, c), Is.GreaterThanOrEqualTo((b.Width + c.Width) / 2 - 2));
    });

    static double Apart(Rectangle a, Rectangle b) {
      Point p = Middle(a), q = Middle(b);
      return Math.Sqrt(Math.Pow(p.X - q.X, 2) + Math.Pow(p.Y - q.Y, 2));
    }
  }

  [Test]
  public void A_venn_diagram_takes_sets_from_series_and_names_its_overlaps() {
    var chart = Plain(ChartType.Venn, [10], [20]);
    chart.ShowDataLabels = true;
    chart.Series[0].Points.Add(new SetOverlap(4, "S1", "S2"));
    chart.Series[1].Points.Add(new SetOverlap(7, "S1", "Unknown"));
    var g = Paint(chart);
    var hit = chart.HitTest(Middle(Box(chart, 0, 1)).X, Middle(Box(chart, 0, 1)).Y);
    Assert.Multiple(() => {
      Assert.That(new[] { "S1", "S2", "10", "20", "4" }.All(t => g.DrewText(t)), Is.True);
      Assert.That(g.DrewText("7"), Is.False, "a set that does not exist shares nothing");
      Assert.That(hit!.PointIndex, Is.EqualTo(1));
      Assert.That(chart.ToolTipText(chart.Series[0], 1), Does.Contain("S1 ∩ S2"));
    });
  }
}
