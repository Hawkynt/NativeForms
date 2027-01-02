using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Error bars: their amounts by the rules of DataVisualization, the series they belong to, their look (#1098).</summary>
[TestFixture]
internal sealed class ErrorBarChartTests {
  /// <summary>A series of values and error bars that take them.</summary>
  private static Chart Linked(ChartType type, string settings, params double[] values) {
    var chart = Plain(type, values);
    chart.Series.Add("Error").ChartType = ChartType.ErrorBar;
    chart.Series[1].CustomProperties = "ErrorBarSeries=S1" + (settings.Length == 0 ? "" : ", " + settings);
    return chart;
  }

  private static double[] Bar(Chart chart, int point) => chart.Series[1].Points[point].YValues;

  // The deviation of 2, 4, 6 is 2. DataVisualization's standard error is half the root of the sum of squares over n(n - 1).
  [TestCase("ErrorBarType=FixedValue(3)", 1, 7)]
  [TestCase("ErrorBarType=FixedValue", -6, 14)]
  [TestCase("ErrorBarType=Percentage(25)", 3, 5)]
  [TestCase("ErrorBarType=Percentage", 3.6, 4.4)]
  [TestCase("ErrorBarType=StandardDeviation(2)", 0, 8)]
  [TestCase("ErrorBarType=StandardDeviation", 2, 6)]
  [TestCase("ErrorBarType=StandardError(1)", 2.472474769, 5.527525231)]
  [TestCase("", 2.472474769, 5.527525231)]
  public void Given_ASeries_When_ErrorBarsNameIt_Then_TheyTakeItsValuesAndWorkOutTheirAmount(string settings, double low, double high) {
    var chart = Linked(ChartType.Line, settings, 2, 4, 6);
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(chart.Series[1].Points, Has.Count.EqualTo(3));
      Assert.That(Bar(chart, 1), Is.EqualTo((double[])[4, low, high]).Within(1e-8));
    });
  }

  [Test]
  public void Given_EmptyPointsAndASingleValue_When_WorkedOut_Then_TheyCountForNothing() {
    var chart = Linked(ChartType.Line, "ErrorBarType=StandardDeviation", 2, 100, 6);
    chart.Series[0].Points[1].IsEmpty = true;
    Paint(chart);
    Assert.That(Bar(chart, 0), Is.EqualTo((double[])[2, 2 - Math.Sqrt(8), 2 + Math.Sqrt(8)]).Within(1e-9));

    chart = Linked(ChartType.Line, "ErrorBarType=StandardDeviation", 5);
    Paint(chart);
    Assert.That(Bar(chart, 0), Is.EqualTo((double[])[5, 5, 5]));
  }

  [Test]
  public void Given_ValuesThatChange_When_PaintedAgain_Then_TheBarsFollow() {
    var chart = Linked(ChartType.Line, "ErrorBarType=FixedValue(1)", 2, 4, 6);
    var canvas = Realize(chart);
    canvas.RaisePaint();
    chart.Series[0].Points[0].YValues = [20];
    chart.Series[0].Points.RemoveAt(2);
    canvas.RaisePaint();
    Assert.That((chart.Series[1].Points.Count, Bar(chart, 0)[2]), Is.EqualTo((2, 21d)));
  }

  [Test]
  public void Given_ASecondValueOfASeriesOnTheOtherAxis_When_Named_Then_TheBarsStandThere() {
    var chart = Plain(ChartType.Line);
    var source = chart.Series.Add("Data");
    source.YAxisType = ChartAxisType.Secondary;
    source.Points.AddXY(3, 1, 50);
    source.Points.AddXY(5, 1, 70);
    var bars = chart.Series.Add("Error");
    bars.ChartType = ChartType.ErrorBar;
    bars["ErrorBarSeries"] = "Data:Y2";
    bars["ErrorBarType"] = "FixedValue(5)";
    Paint(chart);
    Assert.That((bars.YAxisType, bars.Points[1].XValue, bars.Points[1].YValues[1]), Is.EqualTo((ChartAxisType.Secondary, 5d, 65d)));
  }

  [Test]
  public void Given_OwnValues_When_Drawn_Then_LineAndCapsStandAtThem() {
    var chart = Plain(ChartType.ErrorBar);
    chart.Series.Add("E").Points.AddXY(1, 10, 5, 20);
    Paint(chart);
    var context = chart.DefaultArea.Context;
    var box = Box(chart, 0, 0);
    Assert.That((box.Top, box.Bottom), Is.EqualTo((context.YToPixel(20), context.YToPixel(5))));
  }

  [TestCase("UpperError", 20, 10)]
  [TestCase("LowerError", 10, 5)]
  [TestCase("Both", 20, 5)]
  public void Given_AStyle_When_Drawn_Then_OnlyThatHalfShows(string style, double top, double bottom) {
    var chart = Plain(ChartType.ErrorBar);
    chart.Series.Add("E").Points.AddXY(1, 10, 5, 20);
    chart.Series[0]["ErrorBarStyle"] = style;
    Paint(chart);
    var context = chart.DefaultArea.Context;
    var box = Box(chart, 0, 0);
    Assert.That((box.Top, box.Bottom), Is.EqualTo((context.YToPixel(top), context.YToPixel(bottom))));
  }

  [Test]
  public void Given_ColumnsSideBySide_When_ErrorBarsNameOne_Then_TheyStandOnIt() {
    var chart = Plain(ChartType.Column, [10, 20], [30, 15]);
    var bars = chart.Series.Add("E");
    bars.ChartType = ChartType.ErrorBar;
    bars.CustomProperties = "ErrorBarSeries=S2, ErrorBarType=FixedValue(2)";
    Paint(chart);
    var shapes = chart.DefaultArea.Context.Groups.First(static g => g.Renderer.ChartType == ChartType.ErrorBar).Shapes;
    Assert.Multiple(() => {
      for (var i = 0; i < 2; ++i)
        Assert.That(Middle(shapes.BoundsOf(0, i)).X, Is.EqualTo(Middle(chart.Series[1].Geometry.Rects[i]).X).Within(1));
    });
  }

  [Test]
  public void Given_AMarkerForTheValue_When_Drawn_Then_ItStandsInTheMiddle() {
    int Ellipses(string center) {
      var chart = Plain(ChartType.ErrorBar);
      chart.Series.Add("E").Points.AddXY(1, 10, 5, 20);
      chart.Series[0]["ErrorBarCenterMarkerStyle"] = center;
      return Paint(chart).Operations.Count(static o => o.StartsWith("fillellipse", StringComparison.OrdinalIgnoreCase));
    }

    Assert.That((Ellipses("Circle") - Ellipses("None"), Ellipses("Line") - Ellipses("None")), Is.EqualTo((1, 0)));
  }

  [Test]
  public void Given_ANameNoSeriesHas_When_Drawn_Then_NothingHappens() {
    var chart = Plain(ChartType.ErrorBar);
    chart.Series.Add("E")["ErrorBarSeries"] = "gone";
    chart.Series.Add("Self")["ErrorBarSeries"] = "Self";
    Assert.That(() => Paint(chart), Throws.Nothing);
  }
}
