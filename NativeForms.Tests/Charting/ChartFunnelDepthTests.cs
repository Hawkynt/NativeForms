using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Funnels and pyramids in a 3-D area (#1096).</summary>
[TestFixture]
internal sealed class ChartFunnelDepthTests {
  private static Chart Of(ChartType type, string settings = "", ChartStageLayout layout = ChartStageLayout.Height, bool isDeep = true) {
    var chart = Plain(type, [50, 30, 20]);
    chart.DefaultArea.Area3DStyle.Enable3D = isDeep;
    var series = chart.Series[0];
    series.CustomProperties = settings;
    series.Options.StageLayout = layout;
    for (var i = 0; i < 3; ++i)
      series.Points[i].Color = (Color[])[Color.Red, Color.Lime, Color.Blue] is var all ? all[i] : default;
    return chart;
  }

  private static string[] Fills(Chart chart) => [.. Paint(chart).Operations.Where(static o => o.StartsWith("fillpolygon", StringComparison.Ordinal))];

  // Mixed with 40 percent of black.
  private const string RedEnd = "#FF990000", LimeEnd = "#FF009900", BlueEnd = "#FF000099";

  private static int Ends(Chart chart) => Fills(chart).Count(static o => o.Contains(RedEnd, StringComparison.Ordinal) || o.Contains(LimeEnd, StringComparison.Ordinal) || o.Contains(BlueEnd, StringComparison.Ordinal));

  [TestCase(ChartType.Funnel, "", true)]
  [TestCase(ChartType.Funnel, "Funnel3DDrawingStyle=SquareBase", false)]
  [TestCase(ChartType.Pyramid, "", false)]
  [TestCase(ChartType.Pyramid, "Pyramid3DDrawingStyle=CircularBase", true)]
  public void Given_ABase_When_Drawn_Then_ItIsRoundOrHasTwoSides(ChartType type, string settings, bool isRound) {
    var fills = Fills(Of(type, settings));
    // Two sides a stage, and the end of a funnel; a pyramid ends in its tip.
    Assert.That(fills, isRound ? Has.Length.GreaterThan(30) : Has.Length.EqualTo(type == ChartType.Funnel ? 7 : 6));
  }

  [TestCase("Funnel3DRotationAngle=5", RedEnd)]
  [TestCase("Funnel3DRotationAngle=-5", BlueEnd)]
  public void Given_ATilt_When_Drawn_Then_OneEndShows(string settings, string end) {
    var chart = Of(ChartType.Funnel, settings);
    Assert.That((Ends(chart), Fills(chart).Count(o => o.Contains(end, StringComparison.Ordinal))), Is.EqualTo((1, 1)));
  }

  [Test]
  public void Given_NoTilt_When_Drawn_Then_NoEndShows() => Assert.That(Ends(Of(ChartType.Funnel, "Funnel3DRotationAngle=0")), Is.Zero);

  [Test]
  public void Given_GapsBetweenStages_When_Drawn_Then_EachHasItsEnd() => Assert.That(Ends(Of(ChartType.Funnel, "FunnelPointGap=5")), Is.EqualTo(3));

  [TestCase(ChartType.Funnel, ChartStageLayout.Height)]
  [TestCase(ChartType.Funnel, ChartStageLayout.Width)]
  [TestCase(ChartType.Funnel, ChartStageLayout.Narrowing)]
  [TestCase(ChartType.Pyramid, ChartStageLayout.Height)]
  [TestCase(ChartType.Pyramid, ChartStageLayout.Narrowing)]
  public void Given_ALayout_When_Drawn_Then_TheBodyStaysInTheAreaAndIsHit(ChartType type, ChartStageLayout layout) {
    foreach (var settings in new[] { "", "Funnel3DRotationAngle=10, Pyramid3DRotationAngle=10", "Funnel3DRotationAngle=-10, Funnel3DDrawingStyle=SquareBase, Pyramid3DDrawingStyle=CircularBase" }) {
      var chart = Of(type, settings, layout);
      Paint(chart);
      var context = chart.DefaultArea.Context;
      var plot = context.PlotArea;
      var points = Enumerable.Range(context.Bounds.Top, context.Bounds.Height).Select(y => chart.HitTest(plot.X + plot.Width / 2, y)).Where(static h => h.ElementType == ChartHitTestElement.DataPoint).Select(static h => h.PointIndex).Distinct().Count();
      Assert.Multiple(() => {
        Assert.That(points, Is.EqualTo(layout == ChartStageLayout.Width ? 2 : 3), settings);
        Assert.That(chart.HitTest(plot.X + plot.Width / 2, context.Bounds.Bottom + 1).ElementType, Is.Not.EqualTo(ChartHitTestElement.DataPoint));
        Assert.That(plot.Height, Is.LessThan(context.Bounds.Height), "room for the ends");
      });
    }
  }

  [Test]
  public void Given_ABorder_When_ABodyIsDrawn_Then_ItIsOutlined() {
    var chart = Of(ChartType.Funnel);
    chart.Series[0].BorderColor = Color.FromArgb(1, 2, 3);
    Assert.That(Paint(chart).Operations.Count(static o => o.StartsWith("polyline", StringComparison.Ordinal) && o.Contains("#FF010203", StringComparison.Ordinal)), Is.EqualTo(3));
  }

  [TestCase(ChartType.Funnel)]
  [TestCase(ChartType.Pyramid)]
  public void Given_AFlatArea_When_Drawn_Then_AStageIsOneShape(ChartType type) => Assert.That(Fills(Of(type, isDeep: false)), Has.Length.EqualTo(3));

  [Test]
  public void Given_ATiltBeyondTheRange_When_Set_Then_ItIsLimited() {
    var options = new ChartSeriesOptions { StageTilt = 40 };
    Assert.That(options.StageTilt, Is.EqualTo(10));
  }
}
