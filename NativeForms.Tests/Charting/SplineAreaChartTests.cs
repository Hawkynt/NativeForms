using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Areas and ranges along curves (#1098).</summary>
[TestFixture]
internal sealed class SplineAreaChartTests {
  [Test]
  public void Given_ASplineArea_When_LaidOut_Then_TheFillFollowsTheCurveThroughEveryPoint() {
    var chart = Plain(ChartType.SplineArea, [1, 8, 7, 2]);
    Paint(chart);
    var geometry = chart.Series[0].Geometry;
    var fill = geometry.FillRun(0).ToArray();
    Assert.Multiple(() => {
      Assert.That(fill, Has.Length.EqualTo(3 * 12 + 1 + 2), "twelve steps between points, and the two corners on the base");
      Assert.That(geometry.Markers.Take(geometry.MarkerCount), Is.SubsetOf(fill));
      Assert.That(fill.Skip(1).Take(37).Min(static p => p.Y), Is.LessThan(geometry.Markers.Take(geometry.MarkerCount).Min(static p => p.Y)), "a curve swings over its peak");
    });
  }

  [Test]
  public void Given_NoTension_When_LaidOut_Then_TheCurveIsStraight() {
    Point[] corners = [new(0, 0), new(120, 60), new(240, 0)];
    Assert.That(LineRenderer.Smooth(corners, 0).Where(static p => p.X <= 120).All(static p => Math.Abs(p.Y * 2 - p.X) <= 1), Is.True);
  }

  // #1098: the full colour of DataVisualization, which the importer asks for.
  [Test]
  public void Given_ASolidFill_When_Drawn_Then_TheShapesHaveTheFullColour([Values(ChartType.Area, ChartType.StackedArea, ChartType.SplineArea, ChartType.RangeArea, ChartType.SplineRange, ChartType.Radar, ChartType.Bubble)] ChartType type) {
    var chart = Plain(type);
    var series = chart.Series.Add("Sales");
    series.Color = Color.FromArgb(10, 20, 30);
    foreach (var (low, high) in ((double, double)[])[(1, 3), (4, 8), (2, 5)])
      series.Points.AddXY(series.Points.Count + 1, low, high);
    var before = Fills();
    series.Options.SolidFill = true;
    Assert.That((before, Fills()), Is.EqualTo((false, true)));

    // A marker is always full, so only the shapes behind count.
    bool Fills() => Paint(chart).Operations.Any(o => o.Contains(Hex(series.Color)) && o.StartsWith(type == ChartType.Bubble ? "fillellipse" : "fillpoly", StringComparison.Ordinal));
  }

  [TestCase(ChartType.RangeArea)]
  [TestCase(ChartType.SplineRange)]
  public void Given_ARange_When_Drawn_Then_OnlyTheSplineIsCurved(ChartType type) {
    var chart = Plain(type);
    var series = chart.Series.Add("Range");
    foreach (var (low, high) in ((double, double)[])[(1, 3), (4, 8), (2, 5), (3, 6)])
      series.Points.AddXY(series.Points.Count + 1, low, high);
    var band = Paint(chart).Operations.First(static o => o.StartsWith("fillpoly", StringComparison.Ordinal));
    Assert.That(band.Split(' ').Length - 2, Is.EqualTo(type == ChartType.SplineRange ? 2 * 37 : 2 * 4));
  }
}
