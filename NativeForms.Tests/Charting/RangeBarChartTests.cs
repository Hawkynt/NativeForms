using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Bars from one value to another, upright and lying (#1098).</summary>
[TestFixture]
internal sealed class RangeBarChartTests {
  private static Chart Ranges(ChartType type, params (double X, double From, double To)[] bars) {
    var chart = Plain(type);
    chart.Series.Add("S1");
    foreach (var (x, from, to) in bars)
      chart.Series[0].Points.AddXY(x, from, to);
    return chart;
  }

  private static Rectangle Bar(Chart chart, int series, int point) => chart.Series[series].Geometry.Rects[point];

  [Test]
  public void Given_ARange_When_DrawnAsColumn_Then_ItStandsBetweenItsValues() {
    var chart = Ranges(ChartType.RangeColumn, (1, 20, 50), (2, 60, 30));
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That((Bar(chart, 0, 0).Top, Bar(chart, 0, 0).Bottom), Is.EqualTo((context.YToPixel(50), context.YToPixel(20))));
      Assert.That((Bar(chart, 0, 1).Top, Bar(chart, 0, 1).Bottom), Is.EqualTo((context.YToPixel(60), context.YToPixel(30))), "the values may come the other way round");
      Assert.That((context.YMin > 0, context.IsHorizontal), Is.EqualTo((true, false)), "the axis need not start at zero");
    });
  }

  [Test]
  public void Given_TwoRangesOfOneTask_When_DrawnAsBars_Then_BothLieInItsRow() {
    var chart = Ranges(ChartType.RangeBar, (1, 0, 4), (2, 5, 7), (1, 12, 15));
    Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That((context.IsHorizontal, context.CategoryCount), Is.EqualTo((true, 2)));
      Assert.That((Bar(chart, 0, 0).Top, Bar(chart, 0, 0).Height), Is.EqualTo((Bar(chart, 0, 2).Top, Bar(chart, 0, 2).Height)));
      Assert.That((Bar(chart, 0, 2).Left, Bar(chart, 0, 2).Right), Is.EqualTo((context.YToPixel(12), context.YToPixel(15))));
    });
  }

  [TestCase(ChartType.RangeBar)]
  [TestCase(ChartType.Bar)]
  public void Given_SeriesBehindEachOther_When_Drawn_Then_EachKeepsItsOwnWidthInTheMiddle(ChartType type) {
    var chart = Ranges(type, (1, 1, 4), (2, 5, 7));
    var progress = chart.Series.Add("Progress");
    progress.Points.AddXY(1, 1, 3);
    chart.Series[0]["PointWidth"] = "0.7";
    progress.CustomProperties = "DrawSideBySide=false, PointWidth=0.2";
    Paint(chart);
    var slot = chart.DefaultArea.Context.SlotSize;
    Rectangle task = Bar(chart, 0, 0), done = Bar(chart, 1, 0);
    Assert.Multiple(() => {
      Assert.That((double)task.Height, Is.EqualTo(slot * 0.7).Within(1));
      Assert.That((double)done.Height, Is.EqualTo(slot * 0.2).Within(1));
      Assert.That(Middle(done).Y, Is.EqualTo(Middle(task).Y).Within(1));
    });
  }

  [Test]
  public void Given_AShadedRange_When_Drawn_Then_ItIsShadedAsAColumn() {
    int Operations(string style) {
      var chart = Ranges(ChartType.RangeColumn, (1, 20, 50));
      chart.Series[0]["DrawingStyle"] = style;
      return Paint(chart).Operations.Count();
    }

    Assert.That(Operations("Cylinder"), Is.GreaterThan(Operations("Default") + 5));
  }
}
