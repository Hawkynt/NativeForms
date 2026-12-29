using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Crossing axes, arrows, interlaced steps, scale breaks and areas in line, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartAxisScaleTests {
  private static Chart Points(params double[] values) => Points(ChartType.Column, values);

  private static Chart Points(ChartType type, params double[] values) {
    var chart = new Chart { Bounds = new(0, 0, 900, 400), ShowLegend = false, ChartType = type };
    chart.ChartAreas.Add("Main");
    var series = chart.Series.Add("Sales");
    foreach (var value in values)
      series.Points.AddY(value);
    return chart;
  }

  private static RecordingGraphics Realize(Chart chart) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1000, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
  }

  private static ChartRenderContext Context(Chart chart, int area = 0) => chart.ChartAreas[area].Context;

  [Test]
  public void An_axis_runs_where_the_other_one_says() {
    var chart = Points(-20, 30, 50, -10);
    Realize(chart);
    Assert.That(chart.XAxis.Layout.Line, Is.EqualTo(Context(chart).PlotArea.Bottom), "at the edge by default");
    var room = Context(chart).PlotArea.Height;

    chart.YAxis.Crossing = 0;
    chart.HitTest(0, 0);
    var zero = Context(chart).YToPixel(0, ChartAxisType.Primary);
    Assert.Multiple(() => {
      Assert.That(chart.XAxis.Layout.Line, Is.EqualTo(zero));
      Assert.That(chart.XAxis.Layout.LabelBounds[0].Top, Is.InRange(zero, zero + 20), "the labels go along");
      Assert.That(Context(chart).PlotArea.Height, Is.GreaterThan(room), "and leave their room to the plot");
    });

    chart.XAxis.IsMarksNextToAxis = false;
    chart.XAxis.Crossing = double.MaxValue;
    chart.HitTest(0, 0);
    Assert.Multiple(() => {
      Assert.That(chart.XAxis.Layout.LabelBounds[0].Top, Is.GreaterThan(Context(chart).PlotArea.Bottom), "or stay at the edge");
      Assert.That(chart.YAxis.Layout.Line, Is.EqualTo(Context(chart).PlotArea.Right));
    });
  }

  [TestCase(ChartAxisArrowStyle.Triangle, 1)]
  [TestCase(ChartAxisArrowStyle.SharpTriangle, 1)]
  [TestCase(ChartAxisArrowStyle.Lines, 0)]
  public void An_arrow_points_beyond_the_high_end(ChartAxisArrowStyle style, int polygons) {
    var chart = Points(10, 20);
    chart.XAxis.ArrowStyle = style;
    chart.XAxis.LineColor = Color.Magenta;
    var g = Realize(chart);
    var plot = Context(chart).PlotArea;
    Assert.Multiple(() => {
      Assert.That(plot.Right, Is.LessThanOrEqualTo(900 - 12), "it has room");
      Assert.That(g.Operations.Count(static o => o.StartsWith("fillpolygon", StringComparison.OrdinalIgnoreCase) && o.Contains("FF00FF", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(polygons), string.Join("\n", g.Operations));
    });
  }

  [Test]
  public void Every_second_step_is_shaded() {
    var chart = Points(10, 40);
    (chart.YAxis.Maximum, chart.YAxis.Interval, chart.YAxis.IsInterlaced, chart.YAxis.InterlacedColor) = (40, 10, true, Color.Beige);
    var g = Realize(chart);
    var plot = Context(chart).PlotArea;
    var bands = g.Operations.Where(static o => o.Contains("F5F5DC", StringComparison.OrdinalIgnoreCase)).ToArray();
    Assert.Multiple(() => {
      Assert.That(bands, Has.Length.EqualTo(2), string.Join("\n", bands));
      Assert.That(bands[0], Does.Contain($"{plot.X},{Context(chart).YToPixel(10, ChartAxisType.Primary)},{plot.Width},"));
    });
  }

  [Test]
  public void A_logarithmic_axis_counts_by_its_base() {
    var chart = Points(ChartType.Line, 3, 30);
    (chart.YAxis.ScaleType, chart.YAxis.LogarithmBase) = (ChartScaleType.Logarithmic, 2);
    Realize(chart);
    Assert.That(chart.YAxis.Layout.Values[..chart.YAxis.Layout.Count], Is.EqualTo(new double[] { 2, 4, 8, 16, 32 }).Within(1e-9));
  }

  [Test]
  public void A_value_axis_takes_five_steps_when_told_so() {
    var chart = Points(7, 98);
    chart.Height = 900;
    Realize(chart);
    var many = chart.YAxis.Layout.Count;
    chart.YAxis.IntervalAutoMode = ChartIntervalAutoMode.FixedCount;
    chart.HitTest(0, 0);
    Assert.That((many, chart.YAxis.Layout.Count), Is.EqualTo((11, 6)));
  }

  [Test]
  public void A_scale_break_leaves_out_what_the_data_skips() {
    var chart = Points(12, 25, 18, 2010, 22, 2040);
    chart.YAxis.ScaleBreakStyle.Enabled = true;
    chart.YAxis.ScaleBreakStyle.LineColor = Color.Magenta;
    var g = Realize(chart);
    var layout = chart.YAxis.Layout;
    var plot = Context(chart).PlotArea;
    int Pixel(double value) => Context(chart).YToPixel(value, ChartAxisType.Primary);
    Assert.That(layout.Segments, Has.Length.EqualTo(2));
    Assert.Multiple(() => {
      Assert.That(plot.Bottom - Pixel(25), Is.GreaterThan(plot.Height / 3), "the low values are worth reading");
      Assert.That(Pixel(2010) - Pixel(2040), Is.GreaterThan(plot.Height / 20), "and so is the distance of the high ones");
      Assert.That(layout.Values[..layout.Count], Has.None.InRange(100, 1900));
      Assert.That(layout.Values[..layout.Count], Is.Ordered);
      Assert.That(layout.Labels[0], Is.EqualTo("0"));
      Assert.That(chart.YAxis.PixelPositionToValue(Pixel(2020)), Is.EqualTo(2020).Within(1));
      Assert.That(chart.YAxis.PixelPositionToValue(Pixel(20)), Is.EqualTo(20).Within(1));
      Assert.That(g.Operations.Count(static o => o.StartsWith("line", StringComparison.Ordinal) && o.Contains("FF00FF", StringComparison.OrdinalIgnoreCase)), Is.GreaterThan(20), "torn edges");
    });
  }

  [Test]
  public void An_axis_stays_whole_without_a_gap_or_with_stacked_series() {
    var even = Points(10, 20, 30, 40, 50, 60);
    even.YAxis.ScaleBreakStyle.Enabled = true;
    Realize(even);
    Assert.That(even.YAxis.Layout.Segments, Is.Null);

    var stacked = Points(ChartType.StackedColumn, 12, 25, 2000);
    stacked.YAxis.ScaleBreakStyle.Enabled = true;
    Realize(stacked);
    Assert.That(stacked.YAxis.Layout.Segments, Is.Null);
  }

  [Test]
  public void Areas_in_line_share_the_edges_of_their_plots_views_and_cursors() {
    var chart = Points(1, 2, 3, 4, 5, 6, 7, 8);
    chart.Series[0].ChartType = ChartType.Line;
    var volume = chart.ChartAreas.Add("Volume");
    volume.AlignWithChartArea = "Main";
    var series = chart.Series.Add("Traded");
    series.ChartArea = "Volume";
    for (var i = 1; i <= 8; ++i)
      series.Points.AddY(i * 1_000_000);
    Realize(chart);
    Rectangle price = Context(chart).PlotArea, traded = Context(chart, 1).PlotArea;
    Assert.That((price.Left, price.Right), Is.EqualTo((traded.Left, traded.Right)));
    Assert.That(chart.Series[0].Geometry.PathCount, Is.EqualTo(8), "each point once");

    chart.ChartAreas[0].XAxis.ScaleView.Zoom(2, 4);
    volume.CursorX.Position = 3;
    Assert.Multiple(() => {
      Assert.That((volume.XAxis.ScaleView.Position, volume.XAxis.ScaleView.Size), Is.EqualTo((2d, 2d)));
      Assert.That(chart.ChartAreas[0].CursorX.Position, Is.EqualTo(3));
    });

    volume.AlignmentStyle = ChartAreaAlignmentStyles.None;
    chart.HitTest(0, 0);
    Assert.That(Context(chart, 1).PlotArea.Left, Is.Not.EqualTo(Context(chart).PlotArea.Left), "each its own way");
  }
}
