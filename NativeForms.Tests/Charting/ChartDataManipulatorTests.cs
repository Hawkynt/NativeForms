using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Sorting, filling, filtering and grouping the points of series, and their statistics, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartDataManipulatorTests {
  private Chart _chart = null!;
  private ChartDataManipulator _data = null!;

  [SetUp]
  public void SetUp() => _data = (_chart = new()).DataManipulator;

  private ChartSeries Series(string name, params (double X, double Y)[] points) => _chart.AddSeries(name, points);

  private static (double, double)[] Of(ChartSeries series) => [.. series.Points.Select(static p => (p.XValue, p.Y))];

  [Test]
  public void Given_SeriesSideBySide_When_Sorted_Then_AllFollowTheFirst() {
    var first = this.Series("A", (1, 5), (2, 9), (3, 7));
    var second = this.Series("B", (1, 10), (2, 20), (3, 30));

    _data.Sort(ChartPointSortOrder.Descending, "A, B");
    Assert.That(Of(first), Is.EqualTo(new[] { (2d, 9d), (3, 7), (1, 5) }));
    Assert.That(Of(second), Is.EqualTo(new[] { (2d, 20d), (3, 30), (1, 10) }));

    _data.Sort(ChartPointSortOrder.Ascending, "X", "*");
    Assert.That(Of(second), Is.EqualTo(new[] { (1d, 10d), (2, 20), (3, 30) }));
  }

  [Test]
  public void Given_ASeries_When_SortedByLabelOrAComparer_Then_EqualPointsKeepTheirOrder() {
    var series = this.Series("A", (1, 5), (2, 9), (3, 7));
    (series.Points[0].AxisLabel, series.Points[1].AxisLabel, series.Points[2].AxisLabel) = ("b", "a", "b");

    series.Sort(ChartPointSortOrder.Ascending, "AxisLabel");
    Assert.That(series.Points.Select(static p => p.XValue), Is.EqualTo(new[] { 2d, 1, 3 }));
    series.Sort(Comparer<ChartPoint>.Create(static (a, b) => b.XValue.CompareTo(a.XValue)));
    Assert.That(series.Points.Select(static p => p.XValue), Is.EqualTo(new[] { 3d, 2, 1 }));
    Assert.That(() => series.Sort(ChartPointSortOrder.Ascending, "Y2"), Throws.ArgumentException, "no point has two values");
    Assert.That(() => _data.Sort(ChartPointSortOrder.Ascending, "Nobody"), Throws.ArgumentException);
  }

  [Test]
  public void Given_SeriesThatDoNotMatch_When_SortedTogether_Then_ItFails() {
    this.Series("A", (1, 5), (2, 9));
    this.Series("B", (1, 5), (3, 9));
    Assert.That(() => _data.Sort(ChartPointSortOrder.Ascending, "A,B"), Throws.ArgumentException);
  }

  [Test]
  public void Given_MissingDays_When_Filled_Then_EmptyPointsStandForThem() {
    double day = new DateTime(2024, 2, 27).ToOADate();
    var series = this.Series("A", (day, 5), (day + 3, 9), (day + 4, 2));

    _data.InsertEmptyPoints(1, ChartIntervalType.Days, "A");

    Assert.That(series.Points.Select(p => (p.XValue - day, p.IsEmpty)), Is.EqualTo(new[] { (0d, false), (1, true), (2, true), (3, false), (4, false) }));
    _data.InsertEmptyPoints(1, ChartIntervalType.Number, 0, ChartIntervalType.Number, day - 1, day + 5, series);
    Assert.That(series.Points, Has.Count.EqualTo(7));
    Assert.That(series.Points[0].IsEmpty && series.Points[^1].IsEmpty, Is.True);
    Assert.That(() => _data.InsertEmptyPoints(0, ChartIntervalType.Days, "A"), Throws.InstanceOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Given_ACondition_When_Filtered_Then_PointsThatFitGoOrBecomeEmpty() {
    var series = this.Series("A", (1, 5), (2, 9), (3, 7));

    _data.Filter(ChartCompareMethod.LessThan, 6, "A", "Rest");
    Assert.That(Of(_chart.Series["Rest"]), Is.EqualTo(new[] { (2d, 9d), (3, 7) }), "into a series made for it");
    Assert.That(series.Points, Has.Count.EqualTo(3), "the input stays");

    _data.FilterMatchedPoints = false;
    _data.FilterSetEmptyPoints = true;
    _data.Filter(ChartCompareMethod.EqualTo, 2, series, null, "X");
    Assert.That(series.Points.Select(static p => (p.IsEmpty, p.Y)), Is.EqualTo(new[] { (true, 0d), (false, 9), (true, 0) }));
  }

  [TestCase(ChartDateRange.DayOfWeek, "0,6", 2)]
  [TestCase(ChartDateRange.DayOfMonth, "1-5", 5)]
  [TestCase(ChartDateRange.Month, "2", 0)]
  public void Given_ADateRange_When_Filtered_Then_ItsPointsGo(ChartDateRange range, string elements, int gone) {
    double start = new DateTime(2024, 1, 1).ToOADate(); // a Monday
    var series = this.Series("A", [.. Enumerable.Range(0, 8).Select(i => (start + i, (double)i))]);

    _data.Filter(range, elements, series);

    Assert.That(series.Points, Has.Count.EqualTo(8 - gone));
    Assert.That(() => _data.Filter(range, "1-2-3", series), Throws.ArgumentException);
  }

  private sealed class EverySecond : IChartPointFilter {
    public bool FilterDataPoint(ChartPoint point, ChartSeries series, int pointIndex) => pointIndex % 2 == 1;
  }

  [Test]
  public void Given_AFilterOfTheApplicationOrATop_When_Filtered_Then_TheOthersGo() {
    var series = this.Series("A", (1, 5), (2, 9), (3, 7), (4, 1));

    _data.FilterTopN(2, "A", "Top");
    Assert.That(Of(_chart.Series["Top"]), Is.EqualTo(new[] { (2d, 9d), (3, 7) }));
    _data.FilterTopN(1, series, _chart.Series["Top"], "X", false);
    Assert.That(Of(_chart.Series["Top"]), Is.EqualTo(new[] { (1d, 5d) }));
    _data.Filter(new EverySecond(), series);
    Assert.That(Of(series), Is.EqualTo(new[] { (1d, 5d), (3, 7) }));
  }

  [Test]
  public void Given_DaysOfTwoWeeks_When_Grouped_Then_EachWeekIsAPoint() {
    double sunday = new DateTime(2024, 1, 7).ToOADate();
    var series = this.Series("A", (sunday, 1), (sunday + 1, 5), (sunday + 3, 3), (sunday + 8, 10), (sunday + 9, 20));
    series.Points[2].IsEmpty = true;

    _data.Group("AVE, X:CENTER", 1, ChartIntervalType.Weeks, "A", "Weeks");
    Assert.That(Of(_chart.Series["Weeks"]), Is.EqualTo(new[] { (sunday + 3.5, 3d), (sunday + 10.5, 15) }), "an empty point doesn't count");

    _data.Group("Y:HILOOPCL", 1, ChartIntervalType.Weeks, "A", "Range");
    Assert.That(_chart.Series["Range"].Points[1].YValues, Is.EqualTo(new[] { 20d, 10, 10, 20 }));

    _data.Group("SUM", 1, ChartIntervalType.Weeks, series);
    Assert.That(Of(series), Is.EqualTo(new[] { (sunday, 6d), (sunday + 7, 30) }), "in place, at the start of the week");
  }

  [TestCase("MIN", 2)]
  [TestCase("MAX", 6)]
  [TestCase("SUM", 12)]
  [TestCase("AVE", 4)]
  [TestCase("COUNT", 3)]
  [TestCase("DISTINCTCOUNT", 3)]
  [TestCase("FIRST", 4)]
  [TestCase("LAST", 6)]
  [TestCase("Y1:VARIANCE", 8 / 3d)]
  [TestCase("Deviation", 1.632993161855452)]
  public void Given_AFormula_When_Grouped_Then_ItCombinesTheValues(string formula, double expected) {
    var series = this.Series("A", (0, 4), (1, 2), (2, 6));
    foreach (var point in series.Points)
      point.AxisLabel = "same";

    _data.GroupByAxisLabel(formula, "A", "Out");

    Assert.That(_chart.Series["Out"].Points.Single().Y, Is.EqualTo(expected).Within(1e-12));
    Assert.That(_chart.Series["Out"].Points[0].AxisLabel, Is.EqualTo("same"));
  }

  [Test]
  public void Given_AWrongFormulaOrOrder_When_Grouped_Then_ItFails() {
    this.Series("A", (2, 4), (1, 2));
    Assert.That(() => _data.Group("NOPE", 1, ChartIntervalType.Number, "A"), Throws.ArgumentException);
    Assert.That(() => _data.Group("Y2:SUM", 1, ChartIntervalType.Number, "A"), Throws.ArgumentException);
    Assert.That(() => _data.Group("X:SUM", 1, ChartIntervalType.Number, "A"), Throws.ArgumentException);
    Assert.That(() => _data.Group("SUM", 1, ChartIntervalType.Number, "A"), Throws.InvalidOperationException);
  }

  [Test]
  public void Given_AnOffset_When_Grouped_Then_TheIntervalsStartThere() {
    var series = this.Series("A", (0, 1), (1, 2), (2, 4), (3, 8), (4, 16));
    _data.Group("SUM", 2, ChartIntervalType.Number, 1, ChartIntervalType.Number, series);
    Assert.That(Of(series), Is.EqualTo(new[] { (-1d, 1d), (1, 6), (3, 24) }));
  }

  [Test]
  public void Given_AnotherSeries_When_ValuesAreCopied_Then_TheNamedOnesAre() {
    var stock = _chart.Series.Add("Stock");
    stock.Points.AddXY(1, 10, 20);
    stock.Points.AddXY(2, 30, 40);
    var copy = _chart.Series.Add("Copy");

    _data.CopySeriesValues("Stock:Y2", "Copy:Y1");

    Assert.That(Of(copy), Is.EqualTo(new[] { (1d, 20d), (2, 40) }));
  }

  [Test]
  public void Given_Values_When_Measured_Then_TheStatisticsAreRight() {
    var a = this.Series("A", (1, 2), (2, 4), (3, 6), (4, 100));
    this.Series("B", (1, 1), (2, 3), (3, 8), (4, 0));
    a.Points[3].IsEmpty = _chart.Series["B"].Points[3].IsEmpty = true;

    var statistics = _data.Statistics;
    Assert.Multiple(() => {
      Assert.That(statistics.Mean("A"), Is.EqualTo(4));
      Assert.That(statistics.Median("A"), Is.EqualTo(4));
      Assert.That(statistics.Variance("A", true), Is.EqualTo(4));
      Assert.That(statistics.Variance("A", false), Is.EqualTo(8 / 3d).Within(1e-12));
      Assert.That(statistics.Covariance("A", "B"), Is.EqualTo(14 / 3d).Within(1e-12));
      Assert.That(statistics.Correlation("A", "B"), Is.EqualTo(0.970725343394151).Within(1e-12));
      Assert.That(() => statistics.Mean("Nobody"), Throws.ArgumentException);
    });
  }
}
