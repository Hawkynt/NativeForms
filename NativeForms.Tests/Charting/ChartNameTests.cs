using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>#1098: what code written for DataVisualization does with names and values of points.</summary>
[TestFixture]
internal sealed class ChartNameTests {
  [TestCase("Point", ChartType.Scatter)]
  [TestCase("FastLine", ChartType.Line)]
  [TestCase("Doughnut", ChartType.Donut)]
  [TestCase("Donut", ChartType.Donut)]
  [TestCase("SplineArea", ChartType.SplineArea)]
  public void Given_AName_When_Parsed_Then_BothLibrariesNamesAreKnown(string name, ChartType type)
    => Assert.That((ChartNames.Parse<ChartType>(name), ChartNames.Parse<ChartType>(name.ToLowerInvariant(), true)), Is.EqualTo((type, type)));

  [Test]
  public void Given_AnUnknownName_When_Parsed_Then_ItIsRefusedAsByEnum() {
    Assert.That(() => ChartNames.Parse<ChartType>("doughnut"), Throws.ArgumentException);
    Assert.That((ChartNames.TryParse("Nothing", out ChartType _), ChartNames.TryParse(null, out ChartType _), ChartNames.TryParse("star5", true, out ChartMarkerStyle star), star), Is.EqualTo((false, false, true, ChartMarkerStyle.Star)));
  }

  [Test]
  public void Given_ASeriesOfSeveralValues_When_APointIsAddedWithOne_Then_TheOthersCanBeSet() {
    var series = new ChartSeries();
    series.Points.AddXY(1, 9);
    series.YValuesPerPoint = 4;
    series.Points.AddXY(2, 8);
    series.Points[1].YValues[3] = 7;
    series.Points.AddXY(3, 1, 2, 3, 4, 5);
    Assert.Multiple(() => {
      Assert.That(series.Points.Select(static p => p.YValues), Is.EqualTo(new double[][] { [9, 0, 0, 0], [8, 0, 0, 7], [1, 2, 3, 4, 5] }));
      Assert.That(new ChartPoint(series).YValues, Has.Length.EqualTo(5));
      Assert.That(() => series.YValuesPerPoint = 0, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }
}
