using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Bars at their X values instead of one slot each (#1171).</summary>
[TestFixture]
internal sealed class ChartBarsAtXValuesTests {
  private static Chart Of(ChartType type, params double[] xs) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = type, BarsAtXValues = true };
    var series = chart.Series.Add("S1");
    foreach (var x in xs)
      series.Points.AddXY(x, type == ChartType.BoxPlot ? [1, 9, 3, 7, 5, 5] : [4d, 6d]);
    return chart;
  }

  private static string[] Labels(ChartAxis axis) => axis.Layout.Labels[..axis.Layout.Count];

  private static Rectangle Bar(Chart chart, int point) => chart.Series[0].Geometry.Rects[point];

  private static int Middle(Chart chart, int point) => Bar(chart, point).Left + Bar(chart, point).Width / 2;

  [TestCase(ChartType.Column)]
  [TestCase(ChartType.StackedColumn)]
  [TestCase(ChartType.RangeColumn)]
  public void Given_ColumnsWithAGap_When_Drawn_Then_TheGapShowsAndTheSmallestDistanceIsTheirWidth(ChartType type) {
    var chart = Of(type, 1, 2, 5);
    ChartTypeTests.Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That((context.IsCategorical, context.XMin, context.XMax), Is.EqualTo((false, 0d, 6d)), "a neighbour's distance is free at both ends");
      Assert.That(Middle(chart, 2) - Middle(chart, 1), Is.EqualTo(3 * (Middle(chart, 1) - Middle(chart, 0))).Within(3));
      Assert.That((double)Bar(chart, 0).Width, Is.EqualTo(context.PlotArea.Width / 6.0 * 0.8).Within(1));
      Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "0", "1", "2", "3", "4", "5", "6" }));
    });
  }

  [Test]
  public void Given_Bars_When_Drawn_Then_TheGapRunsUpwards() {
    var chart = Of(ChartType.Bar, 1, 2, 5);
    ChartTypeTests.Paint(chart);
    int[] tops = [Bar(chart, 0).Top, Bar(chart, 1).Top, Bar(chart, 2).Top];
    Assert.That(Math.Abs(tops[2] - tops[1]), Is.EqualTo(3 * Math.Abs(tops[1] - tops[0])).Within(3));
  }

  [Test]
  public void Given_ABoxPlot_When_Drawn_Then_TheBoxesStandAtTheirValues() {
    var chart = Of(ChartType.BoxPlot, 1, 2, 5);
    ChartTypeTests.Paint(chart);
    Assert.That(chart.DefaultArea.Context.IsCategorical, Is.False);
    Assert.That(chart.HitTest((int)chart.XAxis.ValueToPixelPosition(5), (int)chart.YAxis.ValueToPixelPosition(5)).PointIndex, Is.EqualTo(2));
  }

  [Test]
  public void Given_ARangeAndAnInterval_When_Drawn_Then_BothCountInValues() {
    var chart = Of(ChartType.Column, 15, 25, 35, 95);
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.XAxis.Interval) = (10, 100, 10);
    chart.Series[0]["PointWidth"] = "1";
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Labels(chart.XAxis), Is.EqualTo(Enumerable.Range(1, 10).Select(static i => (i * 10).ToString())));
      Assert.That((double)Bar(chart, 0).Left, Is.EqualTo(chart.XAxis.ValueToPixelPosition(10)).Within(1));
      Assert.That((double)Bar(chart, 0).Right, Is.EqualTo(chart.XAxis.ValueToPixelPosition(20)).Within(1));
    });
  }

  [Test]
  public void Given_ABarBeyondTheRange_When_Drawn_Then_NeitherItNorItsLabelShows() {
    var chart = Of(ChartType.Column, 1, 2, 9);
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.ShowDataLabels) = (0, 5, true);
    ChartTypeTests.Paint(chart);
    Assert.That(chart.Series[0].Geometry.MarkerCount, Is.EqualTo(2));
  }

  [TestCase(0.5, 1, 0.5, "1 2 3 4 5")]
  [TestCase(3, 5, 0, "3 8 13")]
  public void Given_AMinimumAndAnInterval_When_Drawn_Then_TheStepsStartAtTheMinimum(double minimum, double interval, double offset, string labels) {
    var chart = Of(ChartType.Line, 1, 2, 3);
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.XAxis.Interval) = (minimum, interval == 1 ? 5.5 : 15, interval);
    chart.XAxis.LabelStyle.IntervalOffset = offset;
    chart.StepsFromMinimum = true;
    ChartTypeTests.Paint(chart);
    Assert.That(string.Join(' ', Labels(chart.XAxis)), Is.EqualTo(labels));
  }

  [Test]
  public void Given_ATitleInsideThePiesArea_When_Drawn_Then_ItStandsBesideThePie() {
    var chart = Of(ChartType.Pie, 1, 2);
    chart.ChartAreas.Add("Area");
    chart.Titles.Add(new ChartTitle("Sales") { DockedToChartArea = "Area", Docking = ChartDocking.Left });
    ChartTypeTests.Paint(chart);
    Assert.That(chart.Titles[0].Bounds.Right, Is.LessThan(chart.ChartAreas[0].Context.PlotArea.Left));
  }

  [Test]
  public void Given_ColumnsOverDates_When_DaysAreMissing_Then_TheirPlaceStaysFree() {
    var chart = Of(ChartType.Column);
    foreach (var day in new[] { 1, 2, 3, 8 })
      chart.Series[0].Points.AddXY(new DateTime(2024, 1, day), day);
    ChartTypeTests.Paint(chart);
    Assert.That(Middle(chart, 3) - Middle(chart, 2), Is.EqualTo(5 * (Middle(chart, 1) - Middle(chart, 0))).Within(5));
  }

  [Test]
  public void Given_PointsWithoutXValues_When_Drawn_Then_TheyKeepTheirSlots() {
    var chart = Of(ChartType.Column);
    chart.Series[0].Points.AddY(1);
    chart.Series[0].Points.AddY(2);
    ChartTypeTests.Paint(chart);
    Assert.That((chart.DefaultArea.Context.IsCategorical, chart.DefaultArea.Context.CategoryCount), Is.EqualTo((true, 2)));
  }

  [Test]
  public void Given_PointsWithAxisLabels_When_Drawn_Then_TheyNameTheirValues() {
    var chart = Of(ChartType.Column, 1, 2, 4);
    chart.Series[0].Points[0].AxisLabel = "Jan";
    ChartTypeTests.Paint(chart);
    Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "0", "Jan", "2", "3", "4", "5" }));
    chart.Series[0].Points[2].AxisLabel = "Apr";
    ChartTypeTests.Paint(chart);
    Assert.That(Labels(chart.XAxis), Is.EqualTo(new[] { "", "Jan", "", "", "Apr", "" }), "only the named ones once the ends are named");
  }

  [Test]
  public void Given_OneValue_When_Drawn_Then_ItStandsInTheMiddle() {
    var chart = Of(ChartType.Column, 7);
    ChartTypeTests.Paint(chart);
    Assert.That((chart.DefaultArea.Context.XMin, chart.DefaultArea.Context.XMax), Is.EqualTo((6d, 8d)));
  }

  [Test]
  public void Given_BarsInTheirSlots_When_TheChartIsNotAsked_Then_NothingChanges() {
    var chart = Of(ChartType.Column, 1, 2, 5);
    chart.BarsAtXValues = false;
    ChartTypeTests.Paint(chart);
    Assert.That((chart.DefaultArea.Context.IsCategorical, Middle(chart, 2) - Middle(chart, 1)), Is.EqualTo((true, Middle(chart, 1) - Middle(chart, 0))));
  }

  // Microsoft's sample "Histogram": bars from 15 in steps of 10, which showed one label.
  [Test]
  public void Given_AHistogram_When_Drawn_Then_EveryStepHasItsLabel() {
    var chart = Of(ChartType.Column, [.. Enumerable.Range(0, 10).Select(static i => 5d + i * 10)]);
    (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.XAxis.Interval) = (0, 100, 10);
    ChartTypeTests.Paint(chart);
    Assert.That(Labels(chart.XAxis), Is.EqualTo(Enumerable.Range(0, 11).Select(static i => (i * 10).ToString())));
  }

  [Test]
  public void Given_TwoSeries_When_Drawn_Then_TheyShareTheRoomOfTheSmallestDistance() {
    var chart = Of(ChartType.Column, 1, 3, 9);
    var other = chart.Series.Add("S2");
    other.Points.AddXY(4, 5);
    ChartTypeTests.Paint(chart);
    var context = chart.DefaultArea.Context;
    Assert.Multiple(() => {
      Assert.That(context.BarStep, Is.EqualTo(1), "3 and 4 are of different series");
      Assert.That((double)Bar(chart, 0).Width, Is.EqualTo(context.SlotSize * 0.4).Within(1));
      Assert.That((double)Bar(chart, 1).Right, Is.EqualTo(chart.XAxis.ValueToPixelPosition(3)).Within(1));
      Assert.That((double)other.Geometry.Rects[0].Left, Is.EqualTo(chart.XAxis.ValueToPixelPosition(4)).Within(1));
    });
  }

  [Test]
  public void Given_ColumnsAndALine_When_Drawn_Then_BothStandAtTheSameValues() {
    var chart = Of(ChartType.Column, 1, 2, 5);
    var line = chart.Series.Add("Line");
    line.ChartType = ChartType.Line;
    foreach (var x in new[] { 1d, 2, 5 })
      line.Points.AddXY(x, 3);
    ChartTypeTests.Paint(chart);
    Assert.That(Enumerable.Range(0, 3).Select(i => Math.Abs(Middle(chart, i) - (int)chart.XAxis.ValueToPixelPosition(line.Points[i].XValue))), Is.All.LessThanOrEqualTo(1));
    Assert.That(chart.DefaultArea.Context.IsCategorical, Is.False);
  }

  [Test]
  public void Given_ColumnsOnBothCategoryAxes_When_Drawn_Then_EachHasItsOwnDistance() {
    var chart = Of(ChartType.Column, 1, 2, 5);
    var other = chart.Series.Add("S2");
    other.XAxisType = ChartAxisType.Secondary;
    foreach (var x in new[] { 100d, 200, 500 })
      other.Points.AddXY(x, 3);
    ChartTypeTests.Paint(chart);
    Assert.Multiple(() => {
      Assert.That(other.Geometry.MarkerCount, Is.EqualTo(3));
      Assert.That(other.Geometry.Rects[0].Width, Is.EqualTo(Bar(chart, 0).Width).Within(1));
      Assert.That(other.Geometry.Rects[2].Left, Is.EqualTo(Bar(chart, 2).Left).Within(1));
    });
  }

  [Test]
  public void Given_A3DArea_When_Drawn_Then_TheColumnsKeepTheirGap() {
    var chart = Of(ChartType.Column, 1, 2, 5);
    chart.DefaultArea.Area3DStyle.Enable3D = true;
    ChartTypeTests.Paint(chart);
    Assert.That(Middle(chart, 2) - Middle(chart, 1), Is.EqualTo(3 * (Middle(chart, 1) - Middle(chart, 0))).Within(3));
  }

  [Test]
  public void Given_ARangeOfOneValue_When_Drawn_Then_NothingIsThrown() {
    var chart = Of(ChartType.Column, 1, 2, 5);
    (chart.XAxis.Minimum, chart.XAxis.Maximum) = (2, 2);
    Assert.DoesNotThrow(() => ChartTypeTests.Paint(chart));
    Assert.That(double.IsFinite(chart.DefaultArea.Context.SlotSize), Is.True);
  }
}
