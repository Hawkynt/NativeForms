using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Points by angle and distance, with the angles of DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class PolarChartTests {
  private static Chart Polar(params (double Angle, double Distance)[] points) {
    var chart = Plain(ChartType.Polar);
    chart.YAxis.Minimum = 0;
    chart.YAxis.Maximum = 10;
    var series = chart.Series.Add("S1");
    foreach (var (angle, distance) in points)
      series.Points.AddXY(angle, distance);
    return chart;
  }

  /// <summary>Where a point lies from the centre, in hundredths of the radius to the right and up.</summary>
  private static (int Right, int Up) Place(Chart chart, int point) {
    var plot = chart.DefaultArea.Context.PlotArea;
    var (at, center) = (Middle(Box(chart, 0, point)), Middle(plot));
    return ((int)Math.Round((at.X - center.X) * 200.0 / plot.Width), (int)Math.Round((center.Y - at.Y) * 200.0 / plot.Height));
  }

  private static string[] Texts(RecordingGraphics g) => [.. g.Operations.Where(static o => o.StartsWith("text \"", StringComparison.Ordinal)).Select(static o => o.Split('"')[1])];

  [Test]
  public void Given_Angles_When_Drawn_Then_TheyRunClockwiseFromTheTop() {
    var chart = Polar((0, 10), (90, 5), (180, 10), (270, 10), (450, 10), (-90, 5));
    Paint(chart);
    (int, int)[] expected = [(0, 100), (50, 0), (0, -100), (-100, 0), (100, 0), (-50, 0)];
    Assert.Multiple(() => {
      for (var i = 0; i < expected.Length; ++i) {
        var (right, up) = Place(chart, i);
        Assert.That((right, up), Is.EqualTo(expected[i]).Using<(int, int)>(static (a, b) => Math.Abs(a.Item1 - b.Item1) <= 1 && Math.Abs(a.Item2 - b.Item2) <= 1), $"point {i}");
      }
    });
  }

  [Test]
  public void Given_AnotherRangeAndACrossing_When_Drawn_Then_TheyScaleAndTurnTheCircle() {
    var chart = Polar((0, 10), (6, 10));
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.XAxis.Crossing) = (0, 24, 90);
    Paint(chart);
    Assert.That((Place(chart, 0).Right, Place(chart, 1).Up), Is.EqualTo((100, -100)).Using<(int, int)>(static (a, b) => Math.Abs(a.Item1 - b.Item1) <= 1 && Math.Abs(a.Item2 - b.Item2) <= 1), "hours of a day, midnight to the right");
  }

  [Test]
  public void Given_NoInterval_When_Drawn_Then_TwelveSpokesAreNamed() {
    var chart = Polar((0, 1));
    Assert.That(Texts(Paint(chart)), Is.SupersetOf((string[])["0", "30", "60", "90", "330"]).And.Not.Contain("360"));
    chart.XAxis.Interval = 90;
    Assert.That(Texts(Paint(chart)), Is.SupersetOf((string[])["0", "90", "180", "270"]).And.Not.Contain("30"));
  }

  [Test]
  public void Given_ALine_When_Drawn_Then_ItStaysOpenAndRingsAreRound() {
    var chart = Polar((0, 10), (90, 5), (180, 10));
    chart.Series[0].Color = Color.FromArgb(1, 2, 3);
    var lines = Paint(chart).Operations.Where(static o => o.Contains("#FF010203", StringComparison.Ordinal)).ToArray();
    Assert.That(lines, Has.Some.StartsWith("polyline"));
    Assert.That(lines, Has.None.StartsWith("fillpoly"));

    int Circles(string? style) {
      var one = Polar((0, 10), (90, 5));
      one.Series[0].MarkerStyle = ChartMarkerStyle.None;
      if (style is not null)
        one.Series[0]["AreaDrawingStyle"] = style;
      return Paint(one).Operations.Count(static o => o.StartsWith("ellipse", StringComparison.OrdinalIgnoreCase) || o.StartsWith("drawellipse", StringComparison.OrdinalIgnoreCase));
    }

    Assert.That((Circles(null) > 0, Circles("Circle") > 0, Circles("Polygon")), Is.EqualTo((true, true, 0)));
  }

  [Test]
  public void Given_MarkersOnly_When_Drawn_Then_NoLineJoinsThem() {
    var chart = Polar((0, 10), (90, 5), (180, 10));
    chart.Series[0].Color = Color.FromArgb(1, 2, 3);
    chart.Series[0]["PolarDrawingStyle"] = "Marker";
    var own = Paint(chart).Operations.Where(static o => o.Contains("#FF010203", StringComparison.Ordinal)).ToArray();
    Assert.That((own.Count(static o => o.StartsWith("polyline", StringComparison.Ordinal)), own.Length >= 3), Is.EqualTo((0, true)));
  }

  [TestCase(ChartType.Polar)]
  [TestCase(ChartType.Radar)]
  public void Given_AStyleOfLabels_When_Drawn_Then_TheyTurnWithTheCircle(ChartType type) {
    string[] Turned(string style) {
      var chart = type == ChartType.Polar ? Polar((45, 10)) : Plain(type, [1, 2, 3, 4, 5]);
      chart.Series[0]["CircularLabelsStyle"] = style;
      return [.. Paint(chart).Operations.Where(static o => o.StartsWith("text", StringComparison.Ordinal))];
    }

    Assert.Multiple(() => {
      Assert.That(Turned("Auto"), Is.EqualTo(Turned("Horizontal")));
      Assert.That(Turned("Circular"), Is.Not.EqualTo(Turned("Horizontal")));
      Assert.That(Turned("Radial"), Is.Not.EqualTo(Turned("Circular")));
    });
  }

  [Test]
  public void Given_PointsWithoutAngles_When_Drawn_Then_TheyShareTheCircle() {
    var chart = Polar((0, 10), (0, 10), (0, 10), (0, 10));
    Paint(chart);
    Assert.That((Place(chart, 1).Right, Place(chart, 2).Up), Is.EqualTo((100, -100)));
  }
}
