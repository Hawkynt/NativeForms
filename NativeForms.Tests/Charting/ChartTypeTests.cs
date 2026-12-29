using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Demo;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>
/// What every chart type owes: a renderer of its own, sample data on the gallery's Chart types page, points a
/// pointer can reach where they were drawn, the same picture on a repaint, and a repaint that allocates nothing.
/// </summary>
[TestFixture]
internal sealed class ChartTypeTests {
  internal static IEnumerable<ChartType> Sampled => ChartSamples.Families.SelectMany(static f => f.Types);

  internal static HeadlessCanvasPeer Realize(Chart chart, int width = 480, int height = 320) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    chart.Bounds = new(0, 0, width, height);
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  /// <summary>Lays a chart out and paints it once.</summary>
  internal static RecordingGraphics Paint(Chart chart) => Realize(chart).RaisePaint();

  /// <summary>A chart without title and legend, one series per row, points placed by index.</summary>
  internal static Chart Plain(ChartType type, params double[][] rows) {
    var chart = new Chart { ChartType = type, ShowLegend = false };
    foreach (var row in rows) {
      var series = chart.Series.Add($"S{chart.Series.Count + 1}");
      foreach (var value in row)
        series.Points.AddY(value);
    }

    return chart;
  }

  internal static ChartShapes Shapes(Chart chart) => chart.DefaultArea.Context.Shapes;

  internal static Rectangle Box(Chart chart, int series, int point) => Shapes(chart).BoundsOf(series, point);

  internal static Point Middle(Rectangle box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);

  internal static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  [Test]
  public void Every_chart_type_has_a_renderer_of_its_own() {
    foreach (var type in Enum.GetValues<ChartType>())
      Assert.That(ChartRenderers.Get(type).ChartType, Is.EqualTo(type));
  }

  [Test]
  public void Every_type_after_the_core_ones_is_on_the_gallery_page_once()
    => Assert.That(Sampled, Is.EquivalentTo(Enum.GetValues<ChartType>().Where(static t => t > ChartType.OHLC)));

  [TestCaseSource(nameof(Sampled))]
  public void A_sample_paints_its_data_and_paints_the_same_again(ChartType type) {
    var chart = ChartSamples.Create(type);
    var canvas = Realize(chart);
    var first = canvas.RaisePaint().Operations.ToArray();
    var second = canvas.RaisePaint().Operations.ToArray();
    Assert.Multiple(() => {
      Assert.That(Shapes(chart).Count + chart.Series.Sum(static s => s.Geometry.MarkerCount), Is.GreaterThan(0));
      Assert.That(second, Is.EqualTo(first));
    });
  }

  [TestCaseSource(nameof(Sampled))]
  public void Most_points_of_a_sample_are_found_where_they_are_drawn(ChartType type) {
    var chart = ChartSamples.Create(type);
    Realize(chart, 640, 420).RaisePaint();
    var hit = new HashSet<(int, int)>();
    for (var y = 0; y < 420; y += 2)
      for (var x = 0; x < 640; x += 2)
        if (chart.HitTest(x, y) is { ElementType: ChartHitTestElement.DataPoint } found)
          hit.Add((found.SeriesIndex, found.PointIndex));

    if (type == ChartType.Correlogram) {
      Assert.That(hit, Is.Empty, "its cells stand for pairs of series, not for points");
      return;
    }

    if (type is ChartType.Kagi or ChartType.Renko or ChartType.PointFigure or ChartType.ThreeLineBreak) {
      Assert.That(hit, Is.Not.Empty, "they show the moves of a price, not every price");
      return;
    }

    // Dots on one line cover each other by design, and land is only the ground of a map.
    var points = chart.Series.Sum(s => s.Points.Count(p => p is not MapRegion || type == ChartType.Choropleth)) * (type == ChartType.StripPlot ? 6 : 10) / 10;
    Assert.That(hit, Has.Count.GreaterThanOrEqualTo(points * 6 / 10), $"{hit.Count} of {points} points can be pointed at");
  }

  [TestCaseSource(nameof(Sampled))]
  public void Nothing_is_drawn_without_data_and_nothing_throws(ChartType type) {
    foreach (var chart in new[] {
               new Chart { ChartType = type },
               Plain(type, []),
               Plain(type, [0]),
               Plain(type, [double.NaN, 1], [2]),
               Plain(type, [-3, 4, -5, 0], [1, double.PositiveInfinity]),
             })
      Assert.That(() => Realize(chart, 40, 30).RaisePaint(), Throws.Nothing);
  }

  [Test]
  public void A_value_inside_a_bar_is_written_in_ink_that_reads_on_the_bar() {
    foreach (var type in new[] { ChartType.StackedBar, ChartType.StackedColumn, ChartType.DivergingStackedBar })
      foreach (var (fill, ink) in new[] { (Color.Yellow, Color.Black), (Color.DarkBlue, Color.White) }) {
        var chart = Plain(type, [500, 400]);
        chart.Series[0].Color = fill;
        chart.Series[0].IsValueShownAsLabel = true;
        Assert.That(Paint(chart).Operations, Has.Some.Matches<string>(o => o.StartsWith("text \"500\" " + Hex(ink), StringComparison.Ordinal)), $"{type} {fill}");

        chart.Series[0].LabelForeColor = Color.Red;
        Assert.That(Paint(chart).Operations, Has.Some.Matches<string>(static o => o.StartsWith("text \"500\" " + Hex(Color.Red), StringComparison.Ordinal)), "an own colour wins");
      }
  }

  [Test]
  public void Colours_and_dashes_of_a_series_reach_shapes_that_are_laid_out() {
    var chart = Plain(ChartType.DivergingStackedBar, [5]);
    var canvas = Realize(chart);
    canvas.RaisePaint();
    var before = canvas.RaisePaint().Operations.ToArray();
    chart.Series[0].BorderColor = Color.Magenta;
    Assert.That(canvas.RaisePaint().Operations.ToArray(), Is.Not.EqualTo(before));

    chart.Series[0].BorderColor = Color.Empty;
    chart.BackColor = Color.Black;
    Assert.That(canvas.RaisePaint().Operations.Count(static o => o.Contains("#FF000000")), Is.GreaterThan(1), "gaps between shapes show the background");
  }

  [TestCaseSource(nameof(Sampled))]
  public void No_shape_leaves_the_control(ChartType type) {
    var chart = ChartSamples.Create(type);
    Realize(chart);
    chart.EnsureLayout(null);
    var client = Rectangle.Inflate(new Rectangle(0, 0, 480, 320), 2, 2);
    for (var s = 0; s < chart.Series.Count; ++s)
      for (var p = 0; p < chart.Series[s].Points.Count; ++p) {
        var box = Box(chart, s, p);
        if (!box.IsEmpty)
          Assert.That(client.Contains(box), Is.True, $"{type} series {s} point {p}: {box}");
      }
  }
}
