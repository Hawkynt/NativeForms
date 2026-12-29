using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Labels that make room for each other, as DataVisualization's smart labels do (#1098).</summary>
[TestFixture]
internal sealed class ChartSmartLabelTests {
  private Chart _chart = null!;
  private ChartSeries _series = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 400, 300), ShowLegend = false };
    _chart.ChartAreas.Add("Main");
    _series = _chart.Series.Add("Sales");
    (_series.ChartType, _series.IsValueShownAsLabel) = (ChartType.Scatter, true);
    (_chart.YAxis.Minimum, _chart.YAxis.Maximum, _chart.XAxis.Minimum, _chart.XAxis.Maximum) = (0, 100, 0, 100);
  }

  private Rectangle[] Boxes(params (double X, double Y)[] points) {
    _series.Points.Clear();
    foreach (var (x, y) in points)
      _series.Points.AddXY(x, y);
    _chart.UpdateLayout();
    return _series.Geometry.LabelBounds[.._series.Geometry.LabelCount];
  }

  [Test]
  public void Given_LabelsApart_When_LaidOut_Then_TheyStayAboveTheirPoints() {
    var boxes = this.Boxes((20, 50), (60, 50));
    Assert.That(boxes.Select(static b => b.Bottom).Distinct().Single(), Is.LessThan(_series.Geometry.Markers[0].Y));
    Assert.That(_series.Geometry.LabelCallouts, Is.Null);
  }

  [Test]
  public void Given_PointsCloseTogether_When_LaidOut_Then_NoLabelCoversAnotherOrAMarker() {
    var points = Enumerable.Range(0, 12).Select(static i => (40.0 + i * 1.5, 50.0 + i % 3)).ToArray();
    var boxes = this.Boxes(points);

    Assert.That(boxes, Has.Length.GreaterThan(6));
    for (var i = 0; i < boxes.Length; ++i) {
      Assert.That(boxes.Skip(i + 1).Any(b => b.IntersectsWith(boxes[i])), Is.False, $"label {i}");
      Assert.That(_series.Geometry.Markers.Take(12).Any(m => boxes[i].Contains(m)), Is.False, $"label {i}");
    }

    Assert.That(_series.Geometry.LabelCallouts!.Take(boxes.Length).Any(static c => c.Side != 0), "some have lines to their points");
  }

  [Test]
  public void Given_TheStyleSwitchedOff_When_LaidOut_Then_EveryLabelKeepsItsPlace() {
    _series.SmartLabelStyle.Enabled = false;
    var boxes = this.Boxes((40, 50), (40.5, 50), (41, 50));
    Assert.That(boxes, Has.Length.EqualTo(3));
    Assert.That(boxes[0].IntersectsWith(boxes[1]));
  }

  [TestCase(true, 1)]
  [TestCase(false, 3)]
  public void Given_NoRoomToMove_When_Overlapped_Then_TheLabelIsHiddenOnlyWhenAllowed(bool hidden, int count) {
    (_series.SmartLabelStyle.IsOverlappedHidden, _series.SmartLabelStyle.MaxMovingDistance, _series.SmartLabelStyle.MovingDirection) = (hidden, 0, ChartLabelAlignmentStyles.Top);
    Assert.That(this.Boxes((40, 50), (40.2, 50), (40.4, 50)), Has.Length.EqualTo(count));
  }

  [Test]
  public void Given_APointAtTheTop_When_ItsLabelWouldLeaveThePlot_Then_ItGoesBelowUnlessAllowed() {
    Assert.That(this.Boxes((50, 100))[0].Top, Is.GreaterThan(_series.Geometry.Markers[0].Y));

    _series.SmartLabelStyle.AllowOutsidePlotArea = ChartLabelOutsidePlotAreaStyle.Yes;
    _chart.Title = "Room above";
    Assert.That(this.Boxes((50, 100))[0].Bottom, Is.LessThanOrEqualTo(_series.Geometry.Markers[0].Y));
  }

  [Test]
  public void Given_AMovedLabel_When_Painted_Then_ALineLeadsToItsPoint() {
    (_series.SmartLabelStyle.MovingDirection, _series.SmartLabelStyle.CalloutStyle) = (ChartLabelAlignmentStyles.Right, ChartLabelCalloutStyle.Box);
    (_series.SmartLabelStyle.CalloutLineColor, _series.SmartLabelStyle.CalloutLineAnchorCapStyle) = (Color.Red, ChartLineCapStyle.None);
    this.Boxes((40, 50), (40.5, 52));
    var graphics = new RecordingGraphics();
    _chart.DrawTo(graphics);

    var from = _series.Geometry.Markers[0];
    Assert.That(graphics.Operations.Where(static o => o.Contains("FF0000", StringComparison.OrdinalIgnoreCase)).ToArray(), Has.Length.EqualTo(2).And.Some.Contains($"{from.X},{from.Y}"));
  }

  [Test]
  public void Given_ManyLabels_When_LaidOut_Then_ItStaysQuick() {
    var random = new Random(3);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    this.Boxes([.. Enumerable.Range(0, 5000).Select(_ => (random.NextDouble() * 100, random.NextDouble() * 100))]);
    Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
  }

  [Test]
  public void Given_ATextAtAnAnchor_When_ALabelIsThere_Then_TheTextMoves() {
    var label = this.Boxes((50, 50))[0];
    var text = new RectangleAnnotation { Text = "Best", AnchorDataPoint = _series.Points[0] };
    _chart.Annotations.Add(text);
    _chart.UpdateLayout();
    Assert.That(text.Box.IntersectsWith(label), Is.False);

    text.SmartLabelStyle.Enabled = false;
    _chart.UpdateLayout();
    Assert.That(text.Box.IntersectsWith(label), Is.True);
  }

  [Test]
  public void Given_NoDirection_When_Set_Then_ItIsRefused()
    => Assert.That(() => _series.SmartLabelStyle.MovingDirection = 0, Throws.ArgumentException);
}
