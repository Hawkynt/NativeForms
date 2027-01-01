using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.Renderers;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The settings by name of funnels, pyramids, stock and point and figure charts and small pies, as DataVisualization reads them (#1098).</summary>
[TestFixture]
internal sealed class ChartTypeSettingTests {
  private static Chart With(ChartType type, string settings, params double[] values) {
    var chart = Plain(type, values);
    chart.Series[0].CustomProperties = settings;
    return chart;
  }

  private static Rectangle[] Stages(Chart chart) {
    Paint(chart);
    return [.. Enumerable.Range(0, chart.Series[0].Points.Count).Select(i => Box(chart, 0, i))];
  }

  private static Rectangle Plot(Chart chart) => chart.DefaultArea.Context.PlotArea;

  [Test]
  public void Given_AFunnelByHeight_When_Drawn_Then_ItNarrowsEvenlyToItsNeck() {
    var chart = With(ChartType.Funnel, "FunnelStyle=YIsHeight, FunnelNeckWidth=20, FunnelNeckHeight=20", 10, 30, 40, 20);
    var stages = Stages(chart);
    var plot = Plot(chart);
    Assert.Multiple(() => {
      Assert.That(stages.Select(s => Math.Round(s.Height * 100.0 / plot.Height)), Is.EqualTo((double[])[10, 30, 40, 20]).Within(1));
      // The silhouette loses 80 percent of its width over the first 80 percent of its height.
      Assert.That(stages.Select(s => Math.Round(s.Width * 100.0 / plot.Width)), Is.EqualTo((double[])[100, 90, 60, 20]).Within(1));
    });
  }

  [Test]
  public void Given_AFunnelByWidth_When_Drawn_Then_AStageRunsFromOneValueToTheNext() {
    var chart = With(ChartType.Funnel, "FunnelStyle=YIsWidth", 100, 50, 20);
    var stages = Stages(chart);
    var plot = Plot(chart);
    Assert.Multiple(() => {
      Assert.That(stages[0], Is.EqualTo(Rectangle.Empty), "the first point is only the upper end of the second");
      Assert.That((stages[1].Width, stages[1].Height), Is.EqualTo((plot.Width, plot.Height / 2)).Using<(int, int)>(Near));
      Assert.That((stages[2].Width, stages[2].Height), Is.EqualTo((plot.Width / 2, plot.Height / 2)).Using<(int, int)>(Near));
    });
  }

  [Test]
  public void Given_AFunnelByWidthOverValues_When_Drawn_Then_StagesAreAsHighAsTheWayBetweenPoints() {
    var chart = Plain(ChartType.Funnel);
    var series = chart.Series.Add("S1");
    foreach (var (x, y) in new[] { (0, 100), (1, 50), (3, 20) })
      series.Points.AddXY(x, y);
    series["FunnelStyle"] = "YIsWidth";
    var stages = Stages(chart);
    Assert.That((stages[1].Height, stages[2].Height), Is.EqualTo((Plot(chart).Height / 4, Plot(chart).Height * 3 / 4)).Using<(int, int)>(Near));
  }

  [Test]
  public void Given_APyramidByHeight_When_Drawn_Then_TheFirstPointIsItsBase() {
    var chart = Plain(ChartType.Pyramid, [50, 25, 25]);
    chart.Series[0].Options.StageLayout = ChartStageLayout.Height;
    var stages = Stages(chart);
    var plot = Plot(chart);
    Assert.Multiple(() => {
      Assert.That((stages[0].Width, stages[0].Height, stages[0].Bottom), Is.EqualTo((plot.Width, plot.Height / 2, plot.Bottom)).Using<(int, int, int)>(static (a, b) => Near((a.Item1, a.Item2), (b.Item1, b.Item2)) && Math.Abs(a.Item3 - b.Item3) <= 2));
      Assert.That(stages[2].Top, Is.EqualTo(plot.Top).Within(1));
    });
  }

  [Test]
  public void Given_APyramidBySurface_When_Drawn_Then_LayersWeighTheRootOfTheShareBelow() {
    var chart = With(ChartType.Pyramid, "PyramidValueType=Surface", 25, 75);
    chart.Series[0].Options.StageLayout = ChartStageLayout.Height;
    var stages = Stages(chart);
    // 25 √0.25 = 12.5 and 75 √1 = 75, of 87.5.
    Assert.That(stages[0].Height, Is.EqualTo(Plot(chart).Height / 7).Within(2));
  }

  [Test]
  public void Given_AGapAndALeastHeight_When_Drawn_Then_StagesKeepThem() {
    var chart = With(ChartType.Funnel, "FunnelStyle=YIsHeight, FunnelPointGap=10, FunnelMinPointHeight=20", 100, 0, 0);
    var stages = Stages(chart);
    var plot = Plot(chart);
    Assert.Multiple(() => {
      Assert.That(stages[1].Top - stages[0].Bottom, Is.EqualTo(plot.Height / 10).Within(2));
      // 100, 20 and 20 share the 80 percent without the gaps.
      Assert.That(stages[1].Height, Is.EqualTo(plot.Height * 0.8 / 7).Within(2));
    });
  }

  /// <summary>Where a text begins.</summary>
  private static Point LabelAt(Chart chart, string text) {
    var one = Paint(chart).Operations.First(o => o.StartsWith($"text \"{text}\"", StringComparison.Ordinal));
    var numbers = System.Text.RegularExpressions.Regex.Match(one, @"@(-?\d+),(-?\d+)").Groups;
    return new(int.Parse(numbers[1].Value), int.Parse(numbers[2].Value));
  }

  [TestCase("Inside", 0)]
  [TestCase("Outside", 1)]
  [TestCase("OutsideInColumn", 1)]
  [TestCase("OutsideInColumn, FunnelOutsideLabelPlacement=Left", -1)]
  public void Given_AStyleOfLabels_When_Drawn_Then_TheyStandThere(string style, int side) {
    var chart = With(ChartType.Funnel, "FunnelStyle=YIsHeight, FunnelLabelStyle=" + style, 40, 60);
    chart.Series[0].IsValueShownAsLabel = true;
    var at = LabelAt(chart, "60");
    var stage = Box(chart, 0, 1);
    // Beside the slope, which is well within the box around the stage.
    Assert.That(at.X > Middle(stage).X + stage.Width / 4 ? 1 : at.X < stage.Left ? -1 : 0, Is.EqualTo(side));
  }

  [Test]
  public void Given_InsideLabels_When_Aligned_Then_TheyMoveInTheirStage() {
    int Top(string alignment) {
      var chart = With(ChartType.Funnel, "FunnelStyle=YIsHeight, FunnelLabelStyle=Inside, FunnelInsideLabelAlignment=" + alignment, 40, 60);
      chart.Series[0].IsValueShownAsLabel = true;
      return LabelAt(chart, "60").Y;
    }

    Assert.That((Top("Top") < Top("Center"), Top("Center") < Top("Bottom")), Is.EqualTo((true, true)));
  }

  [Test]
  public void Given_DisabledLabels_When_Drawn_Then_ThereAreNone() {
    var chart = With(ChartType.Pyramid, "PyramidLabelStyle=Disabled", 40, 61);
    chart.Series[0].Options.StageLayout = ChartStageLayout.Height;
    chart.Series[0].IsValueShownAsLabel = true;
    Assert.That(Paint(chart).Operations, Has.None.StartsWith("text \"61\""));
  }

  [Test]
  public void Given_ACalloutColour_When_LabelsStandInAColumn_Then_LinesHaveIt() {
    var chart = With(ChartType.Funnel, "FunnelStyle=YIsHeight, CalloutLineColor=#010203", 40, 60);
    chart.Series[0].IsValueShownAsLabel = true;
    Assert.That(Paint(chart).Operations.Count(static o => o.StartsWith("polyline", StringComparison.Ordinal) && o.Contains("#FF010203", StringComparison.Ordinal)), Is.EqualTo(2));
  }

  private static Chart Stock(string settings) {
    var chart = Plain(ChartType.OHLC);
    var series = chart.Series.Add("S1");
    series.Points.AddXY(1, 20, 10, 12, 18);
    series.CustomProperties = settings;
    return chart;
  }

  [TestCase("", 3, 0, 0)]
  [TestCase("ShowOpenClose=Open", 2, 0, 0)]
  [TestCase("OpenCloseStyle=Triangle", 1, 2, 0)]
  [TestCase("OpenCloseStyle=Triangle, ShowOpenClose=Close", 1, 1, 0)]
  [TestCase("OpenCloseStyle=Candlestick", 1, 0, 1)]
  public void Given_AStyleOfMarks_When_AStockChartIsDrawn_Then_PricesAreMarkedByIt(string settings, int lines, int triangles, int bodies) {
    var chart = Stock(settings);
    chart.Series[0].Points[0].Color = Color.FromArgb(1, 2, 3);
    var own = Paint(chart).Operations.Where(static o => o.Contains("#FF010203", StringComparison.Ordinal)).ToArray();
    Assert.That((own.Count(static o => o.StartsWith("line", StringComparison.Ordinal)), own.Count(static o => o.StartsWith("fillpoly", StringComparison.Ordinal)), own.Count(static o => o.StartsWith("fill ", StringComparison.Ordinal) || o.StartsWith("fillrect", StringComparison.Ordinal))),
      Is.EqualTo((lines, triangles, bodies)));
  }

  [TestCase("", "20")]
  [TestCase("LabelValueType=Low", "10")]
  [TestCase("LabelValueType=Open", "12")]
  [TestCase("LabelValueType=Close", "18")]
  public void Given_AKindOfPrice_When_LabelsShow_Then_TheyShowIt(string settings, string expected) {
    var chart = Stock(settings);
    Assert.That(chart.FormatLabel(chart.Series[0], 0, double.NaN), Is.EqualTo(expected));
  }

  [Test]
  public void Given_AHighAndALow_When_PointAndFigureColumnsAreBuilt_Then_TheyRiseByOneAndFallByTheOther() {
    var chart = Plain(ChartType.PointFigure);
    var series = chart.Series.Add("S1");
    foreach (var (high, low) in new[] { (10, 9), (15, 13), (14, 8) })
      series.Points.AddXY(series.Points.Count, high, low);
    series.CustomProperties = "BoxSize=1, ReversalAmount=3, UsedYValueHigh=0, UsedYValueLow=1";
    Paint(chart);
    Assert.That((PriceMoves.At(Shapes(chart), 0), PriceMoves.At(Shapes(chart), 1)), Is.EqualTo(((10d, 15d, 0), (14d, 8d, 2))));
  }

  [Test]
  public void Given_SymbolsThatNeedNotBeRound_When_Drawn_Then_TheyFillTheirColumn() {
    int Widest(string settings) {
      var chart = With(ChartType.PointFigure, "BoxSize=1, ReversalAmount=1" + settings, 20, 1, 20);
      return Paint(chart).Operations.Where(static o => o.StartsWith("ellipse", StringComparison.Ordinal)).Max(static o => int.Parse(o.Split(' ')[^1].Split(',')[2]));
    }

    Assert.That(Widest(", ProportionalSymbols=False"), Is.GreaterThan(Widest("") * 2));
  }

  [Test]
  public void Given_ALeastSize_When_LongLabelsStandBesideAPie_Then_ItKeepsIt() {
    int Size(string settings) {
      var chart = With(ChartType.Pie, "PieLabelStyle=Outside" + settings, 1, 2, 3);
      chart.Series[0].Label = new string('w', 60);
      Paint(chart);
      return Plot(chart).Width;
    }

    Assert.That(Size(", MinimumRelativePieSize=60"), Is.EqualTo(Size("") * 2).Within(3));
  }

  private static bool Near((int A, int B) a, (int A, int B) b) => Math.Abs(a.A - b.A) <= 2 && Math.Abs(a.B - b.B) <= 2;
}
