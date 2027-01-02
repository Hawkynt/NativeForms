using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Lines that turn only when the price breaks the last ones, by the rules of DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class LineBreakChartTests {
  private static (double From, double To, int Point)[] Moves(Chart chart) {
    chart.YAxis.IsStartedFromZero = false;
    Paint(chart);
    var count = chart.Series[0].Renderer!.GetCategoryCount(chart.DefaultArea.Context);
    return [.. Enumerable.Range(0, count).Select(i => PriceMoves.At(Shapes(chart), i))];
  }

  [Test]
  public void Given_ThreeRisingLines_When_ThePriceFallsWithinThem_Then_NoLineIsDrawn()
    => Assert.That(Moves(Plain(ChartType.ThreeLineBreak, [10, 11, 12, 13, 11.5, 10, 13.5])),
      Is.EqualTo(new[] { (10d, 11d, 1), (11d, 12d, 2), (12d, 13d, 3), (13d, 13.5d, 6) }), "11.5 and 10 lie within the last three lines");

  [Test]
  public void Given_ThreeRisingLines_When_ThePriceFallsBelowThem_Then_ALineRunsDownFromTheLowOfTheLast()
    => Assert.That(Moves(Plain(ChartType.ThreeLineBreak, [10, 11, 12, 13, 9.5, 12.5])),
      Is.EqualTo(new[] { (10d, 11d, 1), (11d, 12d, 2), (12d, 13d, 3), (12d, 9.5d, 4), (12d, 12.5d, 5) }), "after a single line the last one is enough to turn");

  [Test]
  public void Given_PricesThatStay_When_Drawn_Then_TheyAddNothing()
    => Assert.That(Moves(Plain(ChartType.ThreeLineBreak, [10, 10, 12, 11, 12, 10])), Is.EqualTo(new[] { (10d, 12d, 2) }));

  [TestCase("2", 4)]
  [TestCase("3", 3)]
  public void Given_ANumberOfLines_When_ThePriceTurns_Then_SoManyHaveToBreak(string lines, int expected) {
    // 10.5 is below the last two lines, not below the third.
    var chart = Plain(ChartType.ThreeLineBreak, [10, 11, 12, 13, 10.5]);
    chart.Series[0]["NumberOfLinesInBreak"] = lines;
    Assert.That(Moves(chart), Has.Length.EqualTo(expected));
  }

  [Test]
  public void Given_PricesOfFourValues_When_OneIsPicked_Then_TheLinesFollowIt() {
    var chart = Plain(ChartType.ThreeLineBreak);
    var series = chart.Series.Add("Price");
    series.Points.AddXY(1, 20, 8, 9, 10);
    series.Points.AddXY(2, 25, 8, 9, 10);
    Assert.That(Moves(chart), Is.Empty, "the close stays");
    series["UsedYValue"] = "0";
    Assert.That(Moves(chart), Is.EqualTo(new[] { (20d, 25d, 1) }));
  }

  [TestCase(ChartType.ThreeLineBreak)]
  [TestCase(ChartType.Renko)]
  public void Given_AColourForRisingPrices_When_Drawn_Then_FallingOnesTakeTheSeriesColour(ChartType type) {
    var chart = Plain(type, [10, 12, 8]);
    chart.Series[0].Options.BoxSize = 1;
    chart.Series[0].Color = Color.FromArgb(1, 2, 3);
    chart.Series[0]["PriceUpColor"] = "White";
    var g = Paint(chart);
    Assert.Multiple(() => {
      Assert.That(chart.Series[0].Options.RisingColor.ToArgb(), Is.EqualTo(Color.White.ToArgb()));
      Assert.That(g.Operations, Has.Some.Matches<string>(static o => o.StartsWith("fill", StringComparison.Ordinal) && o.Contains("#FF010203", StringComparison.Ordinal)));
      Assert.That(g.Operations, Has.Some.Matches<string>(static o => o.StartsWith("rect", StringComparison.Ordinal) && o.Contains("#FF010203", StringComparison.Ordinal)), "the outline of the white ones");
    });
  }
}
