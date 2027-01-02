using System.Drawing;
using System.Globalization;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Palettes of a series, tips of legends, labels and axes, and other members imported charts use (#1098).</summary>
[TestFixture]
internal sealed class ChartLastMembersTests {
  private Chart _chart = null!;
  private ChartSeries _series = null!;
  private HeadlessBackend _backend = null!;
  private HeadlessCanvasPeer _peer = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 400, 240), ChartType = ChartType.Column };
    _chart.ChartAreas.Add("Main");
    _chart.Legends.Add("Key");
    _series = _chart.Series.Add("Sales");
    foreach (var y in (double[])[3, 8, 5, 6])
      _series.Points.AddY(y);
    _backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(_chart);
    Application.Run(form, _backend);
    _peer = _backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private string? TipAt(Rectangle box) {
    _peer.RaiseMouseMove(1, 1);
    _peer.RaiseMouseMove(box.X + box.Width / 2, box.Y + box.Height / 2);
    _backend.Timers.LastOrDefault(static t => t.IsRunning)?.FireTick();
    return _backend.Created.OfType<HeadlessPopupPeer>().LastOrDefault(static p => p.IsShown)?.RaisePaint().TextDraws.Single().Text;
  }

  private Color[] BarColours() {
    var operations = _peer.RaisePaint().Operations;
    return [.. _series.Geometry.Hits.Take(4).Select(b => operations.First(o => o.StartsWith("fill #", StringComparison.Ordinal) && o.EndsWith($" {b.X},{b.Y},{b.Width},{b.Height}", StringComparison.Ordinal)))
      .Select(static o => Color.FromArgb(int.Parse(o.Split(' ')[1][1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)))];
  }

  private static int[] Argb(params Color[] colours) => [.. colours.Select(static c => c.ToArgb())];

  [Test]
  public void Given_APaletteOfTheSeries_When_Painted_Then_EachPointTakesItsColour() {
    _series.Palette = ChartColorPalette.Bright;
    _series.Points[2].Color = Color.Black;
    var bright = ChartPalettes.Table(ChartColorPalette.Bright)!;

    Assert.That(Argb(this.BarColours()), Is.EqualTo(Argb(bright[0], bright[1], Color.Black, bright[3])));

    _chart.ApplyPaletteColors();
    Assert.That((_series.Color.IsEmpty, _series.Points[1].Color), Is.EqualTo((true, bright[1])), "the points have the colours, not the series");
  }

  [Test]
  public void Given_PiePoints_When_NotForTheLegend_Then_ItLeavesThemOut() {
    _chart.ChartType = ChartType.Pie;
    _series.Points[1].IsVisibleInLegend = false;
    _peer.RaisePaint();
    Assert.That(_chart.Legends[0].Items.Select(static i => i.PointIndex), Is.EqualTo(new[] { 0, 2, 3 }));

    _series.IsVisibleInLegend = false;
    Assert.That(_series.Points[0].IsVisibleInLegend, Is.False, "as its series");
  }

  [Test]
  public void Given_TipsOfLegendLabelAndAxis_When_ThePointerRests_Then_EachShowsItsOwn() {
    _series.LegendToolTip = "All of #SERIESNAME";
    _series.LabelToolTip = "Label #VALY";
    _series.ToolTip = "Bar #VALY";
    _series.IsValueShownAsLabel = true;
    _chart.ChartAreas[0].YAxis.ToolTip = "Axis tip";
    _series.Points[1].LabelToolTip = "Own";
    _peer.RaisePaint();
    var geometry = _series.Geometry;

    Assert.Multiple(() => {
      Assert.That(this.TipAt(_chart.Legends[0].Items[0].Bounds), Is.EqualTo("All of Sales"));
      Assert.That(this.TipAt(geometry.LabelBounds[0]), Is.EqualTo("Label 3"));
      Assert.That(this.TipAt(geometry.LabelBounds[1]), Is.EqualTo("Own"));
      Assert.That(this.TipAt(geometry.Hits[0]), Is.EqualTo("Bar 3"));
      Assert.That(this.TipAt(_chart.ChartAreas[0].YAxis.Layout.LabelBounds[0]), Is.EqualTo("Axis tip"));
    });
  }

  [Test]
  public void Given_ADashedAxisWithATitleAtItsEnd_When_Painted_Then_BothShow() {
    var axis = _chart.ChartAreas[0].XAxis;
    (axis.LineDashStyle, axis.LineColor, axis.Title, axis.TitleAlignment) = (ChartLineStyle.Dash, Color.Red, "Month", ChartAlignment.Far);

    var g = _peer.RaisePaint();

    Assert.That(g.Operations, Has.Some.StartsWith("line #FFFF0000").And.Some.Contains("Dash"));
    Assert.That(g.Operations, Has.Some.StartsWith("text \"Month\"").And.Some.Contains("MiddleRight"));
  }

  [Test]
  public void Given_OneSizeForAllAxes_When_OneShrinks_Then_TheOthersDoAsWell() {
    _backend.FontScaleBase = 9;
    _chart.ShowLegend = false;
    _chart.Legends.Clear();
    var area = _chart.ChartAreas[0];
    for (var i = 0; i < 4; ++i)
      _series.Points[i].AxisLabel = "One long month";
    area.XAxis.LabelAutoFitStyle = ChartLabelAutoFitStyles.DecreaseFont;
    _chart.EnsureLayout(null); // measured by the backend, whose text grows with the font
    Assert.That(area.XAxis.Layout.Font.SizeInPoints, Is.LessThan(area.YAxis.Layout.Font.SizeInPoints), "each for itself");

    area.IsSameFontSizeForAllAxes = true;
    _chart.EnsureLayout(null); // measured by the backend, whose text grows with the font
    Assert.That(area.YAxis.Layout.Font.SizeInPoints, Is.EqualTo(area.XAxis.Layout.Font.SizeInPoints));

    area.YAxis.ScaleView.Zoom(2, 4);
    _chart.EnsureLayout(null);
    Assert.That((area.YAxis.Layout.Zoomed, area.YAxis.Layout.Min, area.YAxis.Layout.Max), Is.EqualTo((true, 2d, 4d)), "the second pass keeps the view");
  }

  [Test]
  public void Given_APlaceAndASeries_Then_TheEdgesAndANewPointFollow() {
    var place = new ChartElementPosition(10, 20, 30, 40);
    Assert.That((place.Right, place.Bottom, place.Size), Is.EqualTo((40f, 60f, new SizeF(30, 40))));
    _series.Points.AddXY(1, 2, 3);
    Assert.That(new ChartPoint(_series).YValues, Is.EqualTo(new double[2]));
  }

  // #1098: an indexed series of dates counts the days in the format of its axis.
  [Test]
  public void Given_PointsWithoutXOfADateSeries_When_TheAxisHasAFormat_Then_ItsLabelsAreDates() {
    _series.XValueType = ChartValueType.DateTime;
    Assert.That(_peer.RaisePaint().TextDraws.Select(static t => t.Text), Does.Contain("1").And.Contain("4"));
    _chart.XAxis.LabelStyle.Format = "yyyy-MM-dd";
    Assert.That(_peer.RaisePaint().TextDraws.Select(static t => t.Text), Does.Contain("1899-12-31").And.Contain("1900-01-03"));
  }

  [Test]
  public void Given_ASliceWithALabel_When_TheLegendIsDrawn_Then_ItIsNamedByIt() {
    _chart.ChartType = ChartType.Pie;
    _series.Points[0].Label = "Canada #VALY";
    (_series.Points[1].Label, _series.Points[1].AxisLabel) = ("38 %", "Spain");
    (_series.Points[2].Label, _series.Points[2].LegendText) = ("23 %", "Italy");
    _peer.RaisePaint();
    var items = new List<LegendItem>();
    ChartRenderers.Get(ChartType.Pie).GetLegendItems(_series, items);
    Assert.That(items.Select(static i => i.Text), Is.EqualTo(new[] { "Canada 3", "Spain", "Italy", "4" }));
  }
}
