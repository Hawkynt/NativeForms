using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>What the application adds to a chart while it paints and tells, and what it finds in the points, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartHookTests {
  private Chart _chart = null!;
  private ChartSeries _series = null!;
  private HeadlessBackend _backend = null!;
  private HeadlessCanvasPeer _peer = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 400, 200), ShowLegend = false, ChartType = ChartType.Column };
    _chart.ChartAreas.Add("Main");
    _series = _chart.Series.Add("Sales");
    foreach (var y in (double[])[3, 8, 5, 6])
      _series.Points.AddY(y);
    _backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(_chart);
    Application.Run(form, _backend);
    _peer = _backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  [Test]
  public void Given_PaintHandlers_When_Painted_Then_EachPartIsToldOnceBeforeAndAfter() {
    var (title, legend, log) = (new ChartTitle("Year"), _chart.Legends.Add("Key"), new List<string>());
    _chart.Titles.Add(title);
    _chart.PrePaint += (_, e) => log.Add("+" + Name(e.ChartElement));
    _chart.PostPaint += (_, e) => log.Add("-" + Name(e.ChartElement));

    _peer.RaisePaint();

    Assert.That(log, Is.EqualTo(new[] { "+chart", "+area", "+series", "-series", "-area", "+title", "-title", "+legend", "-legend", "-chart" }));

    string Name(object part) => part == _chart ? "chart" : part == _chart.ChartAreas[0] ? "area" : part == _series ? "series" : part == title ? "title" : part == legend ? "legend" : part.ToString()!;
  }

  [Test]
  public void Given_ASeriesHandler_When_ItConverts_Then_PercentPixelsAndAxisValuesAgree() {
    PointF top = default;
    RectangleF plot = default;
    _chart.PostPaint += (_, e) => {
      if (e.ChartElement is not ChartSeries)
        return;

      var g = e.ChartGraphics;
      plot = g.GetAbsoluteRectangle(e.Position.ToRectangleF());
      top = g.GetAbsolutePoint(new((float)g.GetPositionFromAxis("Main", ChartAxisName.X, 2), (float)g.GetPositionFromAxis("Main", ChartAxisName.Y, 8)));
      Assert.That(g.GetRelativePoint(g.GetAbsolutePoint(new(20, 30))), Is.EqualTo(new PointF(20, 30)));
    };

    _peer.RaisePaint();

    var bar = _series.Geometry.Hits[1];
    Assert.That(Rectangle.Round(plot), Is.EqualTo(_chart.ChartAreas[0].Context.PlotArea));
    Assert.That((top.X, top.Y), Is.EqualTo((bar.X + bar.Width / 2f, (float)bar.Y)).Within(1.01f));
  }

  [Test]
  public void Given_AnAutomaticPlace_When_LaidOut_Then_ItTellsWhereAndStaysAutomatic() {
    var area = _chart.ChartAreas[0];
    var (outer, inner) = (area.Position.ToRectangleF(), area.InnerPlotPosition.ToRectangleF());
    var (bounds, plot) = (area.Context.Bounds, area.Context.PlotArea);

    Assert.Multiple(() => {
      Assert.That(area.Position.Auto && area.InnerPlotPosition.Auto);
      Assert.That(outer.Width * 400 / 100, Is.EqualTo(bounds.Width).Within(0.01));
      Assert.That(bounds.X + inner.X * bounds.Width / 100, Is.EqualTo(plot.X).Within(0.01));
      Assert.That(inner.Height * bounds.Height / 100, Is.EqualTo(plot.Height).Within(0.01));
    });

    area.Position.X = 10;
    Assert.That(area.Position.Auto, Is.False);
  }

  [Test]
  public void Given_ATipHandler_When_ThePointerMoves_Then_ItGetsEveryPartAndItsTextIsTheTip() {
    var parts = new List<ChartHitTestElement>();
    _peer.RaisePaint();
    _chart.GetToolTipText += (_, e) => {
      parts.Add(e.HitTestResult.ElementType);
      e.Text = e.HitTestResult.ElementType == ChartHitTestElement.DataPoint ? $"Bar {e.HitTestResult.PointIndex} at {e.X}" : "";
    };
    var (bar, plot) = (_series.Geometry.Hits[1], _chart.ChartAreas[0].Context.PlotArea);

    _peer.RaiseMouseMove(plot.X + 1, plot.Y + 3);
    _peer.RaiseMouseMove(bar.X + 3, bar.Y + 5);
    _backend.Timers.Last(static t => t.IsRunning).FireTick();
    _peer.RaiseMouseMove(bar.X + 3, bar.Y + 6);

    Assert.That(parts, Has.Count.EqualTo(3).And.Exactly(2).EqualTo(ChartHitTestElement.DataPoint));
    Assert.That(TipText(), Is.EqualTo($"Bar 1 at {bar.X + 3}"));
    _peer.RaiseMouseMove(plot.X + 1, plot.Y + 3);
    Assert.That(TipText(), Is.Null);
  }

  private string? TipText() => _backend.Created.OfType<HeadlessPopupPeer>().LastOrDefault(static p => p.IsShown)?.RaisePaint().TextDraws.Single().Text;

  [Test]
  public void Given_Points_When_Searched_Then_TheFirstMatchIsFoundAndEmptyPointsHaveNoValue() {
    var points = _series.Points;
    points.AddY(8);
    points.AddXY(3, 99, 1);
    points[5].IsEmpty = true;

    Assert.Multiple(() => {
      Assert.That(points.FindMaxByValue(), Is.SameAs(points[1]));
      Assert.That(points.FindMaxByValue("Y", 2), Is.SameAs(points[4]));
      Assert.That(points.FindMinByValue(), Is.SameAs(points[0]));
      Assert.That(points.FindMaxByValue("X"), Is.SameAs(points[5]));
      Assert.That(points.FindByValue(5), Is.SameAs(points[2]));
      Assert.That(points.FindByValue(1, "Y2"), Is.SameAs(points[5]));
      Assert.That(points.FindByValue(7), Is.Null);
      Assert.That(points.FindAllByValue(8), Is.EqualTo(new[] { points[1], points[4] }));
      Assert.That(() => points.FindMaxByValue("Z"), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_TheAxesOfAnArea_Then_EachHasItsNameUntilItIsNamed() {
    var area = _chart.ChartAreas[0];
    Assert.That((string[])[area.XAxis.Name, area.YAxis.Name, area.Y2Axis.Name], Is.EqualTo(new[] { "X axis", "Y (Value) axis", "Secondary Y (Value) axis" }));

    area.XAxis.Name = "Months";
    Assert.That(area.XAxis.Name, Is.EqualTo("Months"));
  }

  [Test]
  public void Given_APoint_When_Cloned_Then_TheCopyStandsAlone() {
    var point = _series.Points[1];
    point.BorderWidth = 3;
    point.SetCustomProperty("Exploded", "true");

    var copy = point.Clone();
    copy.YValues[0] = 1;
    copy.BorderWidth = 5;
    copy.SetCustomProperty("Exploded", "false");
    _series.Points.Add(copy);

    Assert.That((point.Y, point.BorderWidth, point.GetCustomProperty("Exploded")), Is.EqualTo((8d, 3, "true")));
    Assert.That((copy.Y, copy.BorderWidth, copy.GetCustomProperty("Exploded")), Is.EqualTo((1d, 5, "false")));
  }

  [TestCase(ChartType.Column, LegendItemOrder.Auto, "Sales Costs")]
  [TestCase(ChartType.StackedColumn, LegendItemOrder.Auto, "Costs Sales")]
  [TestCase(ChartType.StackedColumn, LegendItemOrder.SameAsSeriesOrder, "Sales Costs")]
  [TestCase(ChartType.Column, LegendItemOrder.ReversedSeriesOrder, "Costs Sales")]
  public void Given_ALegend_When_LaidOut_Then_ItsItemsRunInTheOrderAsked(ChartType type, LegendItemOrder order, string expected) {
    _chart.Series.Add("Costs").Points.AddY(2);
    foreach (var series in _chart.Series)
      series.ChartType = type;
    var legend = _chart.Legends.Add("Key");
    legend.LegendItemOrder = order;

    _chart.UpdateLayout();

    Assert.That(string.Join(" ", legend.Items.Select(static i => i.Text)), Is.EqualTo(expected));
  }
}
