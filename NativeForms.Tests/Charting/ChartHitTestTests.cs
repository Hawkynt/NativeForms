using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>The parts of a chart a hit test tells apart, and small members of points, places and strip lines, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartHitTestTests {
  private static Chart Points(int count = 5) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = ChartType.Column };
    chart.ChartAreas.Add("Main");
    var series = chart.Series.Add("Sales");
    for (var i = 1; i <= count; ++i)
      series.Points.AddY(i);
    return chart;
  }

  private static RecordingGraphics Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
  }

  [Test]
  public void Lines_of_the_plot_are_told_apart_from_the_plot() {
    var chart = Points();
    var strip = new ChartStripLine { IntervalOffset = 4.2, StripWidth = 0.4, BackColor = Color.Red };
    chart.YAxis.StripLines.Add(strip);
    chart.YAxis.MajorTickMark.LineColor = Color.Blue;
    Realize(chart);
    var plot = chart.ChartAreas[0].Context.PlotArea;
    var y = chart.YAxis.Layout;
    var at = Array.IndexOf(y.Values, 4.0);
    Assert.That(at, Is.Positive, "a grid line at 4");

    // Left of the first column.
    var grid = chart.HitTest(plot.X + 3, y.Pixels[at]);
    var band = chart.HitTest(plot.X + 3, chart.ChartAreas[0].Context.YToPixel(4.4, ChartAxisType.Primary));
    var free = chart.HitTest(plot.X + 3, chart.ChartAreas[0].Context.YToPixel(3.7, ChartAxisType.Primary));
    var mark = chart.HitTest(plot.X - 2, y.Pixels[at]);
    Assert.Multiple(() => {
      Assert.That((grid.ElementType, grid.Object, grid.Axis), Is.EqualTo((ChartHitTestElement.Gridlines, (object)chart.YAxis.MajorGrid, chart.YAxis)));
      Assert.That((band.ElementType, band.Object, band.Axis), Is.EqualTo((ChartHitTestElement.StripLines, (object)strip, chart.YAxis)));
      Assert.That(free.ElementType, Is.EqualTo(ChartHitTestElement.PlotArea));
      Assert.That((mark.ElementType, mark.Object), Is.EqualTo((ChartHitTestElement.TickMarks, (object)chart.YAxis.MajorTickMark)));
    });
  }

  [Test]
  public void The_parts_of_a_scroll_bar_and_a_legend_are_told_apart() {
    var chart = Points(20);
    chart.XAxis.ScaleView.Zoom(5, 9);
    chart.Legends.Add(new ChartLegend("L") { Title = "Regions" });
    Realize(chart);
    var bar = chart.XAxis.ScrollBar;
    var title = chart.Legends[0].Details!.TitleBounds;
    Assert.Multiple(() => {
      foreach (var part in Enum.GetValues<ChartScrollBarPart>()) {
        var box = bar.Part(part);
        var hit = chart.HitTest(box.X + box.Width / 2, box.Y + box.Height / 2);
        Assert.That(hit.ElementType.ToString(), Is.EqualTo("ScrollBar" + part));
        Assert.That(hit.Object, Is.SameAs(bar));
      }

      Assert.That(chart.HitTest(title.X + 1, title.Y + 1).ElementType, Is.EqualTo(ChartHitTestElement.LegendTitle));
    });
  }

  [Test]
  public void A_place_can_be_handed_over_as_a_whole() {
    var chart = Points();
    chart.ChartAreas[0].Position = new(10, 20, 50, 40);
    chart.ChartAreas[0].InnerPlotPosition = new(0, 0, 100, 50);
    Realize(chart);
    Assert.That(chart.ChartAreas[0].Context.PlotArea, Is.EqualTo(new Rectangle(90, 80, 450, 80)));

    chart.ChartAreas[0].Position.Width = 60;
    chart.HitTest(0, 0);
    Assert.That(chart.ChartAreas[0].Context.PlotArea.Width, Is.EqualTo(540), "it belongs to the area now");
  }

  [Test]
  public void Labels_of_the_series_stand_for_points_without_their_own() {
    var chart = Points(3);
    chart.Series[0].Label = "v#VALY";
    chart.Series[0].AxisLabel = "all";
    chart.Series[0].Points[1].Label = "own";
    chart.Series[0].Points[1].AxisLabel = "mine";
    var added = chart.Series[0].Points.Add(7, 8);
    var g = Realize(chart);
    Assert.Multiple(() => {
      Assert.That(added.YValues, Is.EqualTo(new double[] { 7, 8 }));
      Assert.That(chart.Series[0].Points[3], Is.SameAs(added));
      Assert.That(chart.XAxis.Layout.Labels[..4], Is.EqualTo(new[] { "all", "mine", "all", "all" }));
      foreach (var text in (string[])["v1", "own", "v3", "v7"])
        Assert.That(g.Operations.Any(o => o.Contains($"\"{text}\"", StringComparison.Ordinal) || o.Contains(text, StringComparison.Ordinal)), Is.True, text);
    });
  }

  [Test]
  public void The_text_of_a_band_is_placed_by_column_and_row_and_can_be_turned() {
    var strip = new ChartStripLine { Alignment = ChartAlignment.Center, LineAlignment = ChartAlignment.Far };
    Assert.That((strip.TextAlignment, strip.Alignment, strip.LineAlignment), Is.EqualTo((Drawing.ContentAlignment.BottomCenter, ChartAlignment.Center, ChartAlignment.Far)));

    var chart = Points();
    (strip.IntervalOffset, strip.StripWidth, strip.Text, strip.TextOrientation) = (1, 3, "Goal", ChartTextOrientation.Rotated270);
    chart.YAxis.StripLines.Add(strip);
    var g = Realize(chart);
    Assert.That(g.Operations.Where(static o => o.Contains("Goal", StringComparison.Ordinal)), Has.Exactly(1).Matches("^vtext .* ccw "), string.Join("\n", g.Operations.Where(static o => o.Contains("Goal", StringComparison.Ordinal))));
  }
}
