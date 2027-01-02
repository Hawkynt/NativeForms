using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>An area without a point to show, with and without its axes (#1098).</summary>
[TestFixture]
internal sealed class ChartEmptyAreaTests {
  private static Chart Of(bool hasAxes, out HeadlessCanvasPeer peer) {
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    var chart = new Chart { Bounds = new(0, 0, 700, 400), ShowLegend = false, ShowEmptyAxes = hasAxes, ChartType = ChartType.Column };
    var area = chart.ChartAreas.Add("Area");
    (area.XAxis.Title, area.YAxis.Title) = ("Months", "Sales");
    area.XAxis.MajorGrid.Enabled = area.YAxis.MajorGrid.Enabled = true;
    area.YAxis.StripLines.Add(new ChartStripLine { IntervalOffset = 0.2, StripWidth = 0.2, Text = "Target" });
    chart.Titles.Add(new ChartTitle("Report"));
    chart.Annotations.Add(new TextAnnotation { Text = "Note", X = 10, Y = 10 });
    chart.Series.Add("S1").Points.AddXY(1, 1);
    form.Controls.Add(chart);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    peer = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return chart;
  }

  private static string[] Texts(HeadlessCanvasPeer peer) => [.. peer.RaisePaint().TextDraws.Select(static t => t.Text)];

  [Test]
  public void Given_AllSeriesHidden_When_EmptyAxesAreOff_Then_AxesGridAndStripsAreGoneAndTheRestStays() {
    var chart = Of(false, out var peer);
    Assert.That(Texts(peer), Does.Contain("Months").And.Contain("Sales").And.Contain("Target"));

    chart.Series[0].Visible = false;
    var texts = Texts(peer);
    var area = chart.ChartAreas[0];
    var plot = area.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(texts, Is.EquivalentTo(new[] { "Report", "Note" }));
      Assert.That((area.XAxis.Layout.Shown, area.YAxis.Layout.Shown, area.Y2Axis.Layout.Shown), Is.EqualTo((false, false, false)));
      Assert.That(Enumerable.Range(plot.Top, plot.Height).Select(y => chart.HitTest(plot.Left + plot.Width / 2, y).ElementType).Distinct(), Is.EqualTo(new[] { ChartHitTestElement.PlotArea }));
    });
  }

  [Test]
  public void Given_AllSeriesHidden_When_AnAxisIsSwitchedOn_Then_ItStays() {
    var chart = Of(false, out var peer);
    (chart.Series[0].Visible, chart.ChartAreas[0].XAxis.Enabled) = (false, ChartAxisEnabled.True);
    Assert.That(Texts(peer), Does.Contain("Months").And.Not.Contain("Sales"));
  }

  [Test]
  public void Given_ASeriesWithoutPoints_When_EmptyAxesAreOff_Then_TheAxesAreGone() {
    var chart = Of(false, out var peer);
    chart.Series[0].Points.Clear();
    Assert.That(Texts(peer), Is.EquivalentTo(new[] { "Report", "Note" }));
  }

  [Test]
  public void Given_AllSeriesHidden_When_NothingIsAsked_Then_TheAxesStay() {
    var chart = Of(true, out var peer);
    chart.Series[0].Visible = false;
    Assert.That(Texts(peer), Does.Contain("Months").And.Contain("Sales"));
  }
}
