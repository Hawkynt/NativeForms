using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>What a line shows over points without a value (#1098).</summary>
[TestFixture]
internal sealed class ChartEmptyPointTests {
  private Chart _chart = null!;
  private ChartSeries _series = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 400, 200), ShowLegend = false };
    _chart.ChartAreas.Add("Main");
    _series = _chart.Series.Add("Sales");
    (_series.ChartType, _series.ShowMarkers, _series.Color) = (ChartType.Line, false, Color.Blue);
    foreach (var (x, y) in ((double, double)[])[(1, 2), (2, 4), (3, double.NaN), (4, 8), (5, 6)])
      _series.Points.AddXY(x, y);
  }

  private string[] Lines(Color color) {
    _chart.UpdateLayout();
    var graphics = new RecordingGraphics();
    _chart.DrawTo(graphics);
    return [.. graphics.Operations.Where(o => o.Contains($"{color.ToArgb():X8}", StringComparison.OrdinalIgnoreCase) && o.StartsWith("polyline", StringComparison.Ordinal))];
  }

  private Point At(double x, double y) => _chart.ChartAreas[0].Context.ToPixel(x, y, ChartAxisType.Primary);

  [Test]
  public void Given_AGap_When_NothingIsSet_Then_ItStaysOne()
    => Assert.That((this.Lines(Color.Blue).Length, _series.Geometry.RunCount), Is.EqualTo((2, 2)));

  [TestCase(null, 6)]
  [TestCase("Zero", 0)]
  public void Given_AColourForEmptyPoints_When_Painted_Then_TheLineRunsOverTheGap(string? value, double y) {
    _series.EmptyPointStyle.Color = Color.Gray;
    _series.EmptyPointStyle.BorderWidth = 3;
    if (value is not null)
      _series.EmptyPointStyle.SetCustomProperty("EmptyPointValue", value);

    var line = this.Lines(Color.Gray).Single();
    Point from = this.At(2, 4), middle = this.At(3, y), to = this.At(4, 8);
    Assert.That(line, Does.Contain($"{from.X},{from.Y} {middle.X},{middle.Y} {to.X},{to.Y}"));
    Assert.That(this.Lines(Color.Blue), Has.Length.EqualTo(2), "the series' own line is as before");
  }

  [Test]
  public void Given_AnAreaWithAGap_When_ItHasAColour_Then_ItIsFilledDownToTheBaseline() {
    _series.ChartType = ChartType.Area;
    _series.EmptyPointStyle.Color = Color.Gray;
    _chart.UpdateLayout();
    var graphics = new RecordingGraphics();
    _chart.DrawTo(graphics);

    Assert.That(graphics.Operations.Count(o => o.StartsWith("fillpolygon", StringComparison.Ordinal) && o.Contains("808080")), Is.EqualTo(1));
  }

  [Test]
  public void Given_AMarkerForEmptyPoints_When_LaidOut_Then_OnlyTheEmptyPointHasOne() {
    _series.EmptyPointStyle.MarkerStyle = ChartMarkerStyle.Cross;
    _chart.UpdateLayout();
    Assert.That(_series.Look!.Empty!.Markers, Is.EqualTo(new[] { this.At(3, 6) }));

    _series.Points[2].Y = 5;
    _chart.UpdateLayout();
    Assert.That(_series.Look.Empty.Markers, Is.Empty);
  }

  [Test]
  public void Given_TheStyle_Then_ItDoesNotTakeTheSeriesValues() {
    _series.LineWidth = 7;
    Assert.That((_series.EmptyPointStyle.BorderWidth, _series.EmptyPointStyle.Color), Is.EqualTo((1, Color.Empty)));
  }
}
