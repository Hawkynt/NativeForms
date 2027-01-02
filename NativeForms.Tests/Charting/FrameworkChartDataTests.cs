using System.Drawing;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.WinForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>
/// The collections an <c>AdvancedChart</c> keeps besides its series, on the toolkit's chart: what is in them is drawn by
/// the chart types that read them, and what changes after the first paint shows with the next, as in the original.
/// </summary>
[TestFixture]
internal sealed class FrameworkChartDataTests {
  /// <summary>One collection: the type that draws it, how it is filled, how an item of it changes, how it is emptied.</summary>
  internal sealed record Case(string Name, ChartType Type, Action<Chart> Fill, Action<Chart> Change, Action<Chart> Clear) {
    public override string ToString() => $"{this.Name} as {this.Type}";
  }

  private static readonly DateTime _day = new(2024, 3, 1);

  internal static IEnumerable<Case> Cases => [
    new("OHLCData", ChartType.Candlestick, FillPrices, static c => c.OHLCData[1].Close = 9, static c => c.OHLCData.Clear()),
    new("OHLCData", ChartType.OHLC, FillPrices, static c => c.OHLCData[1].Close = 9, static c => c.OHLCData.Clear()),
    new("BoxPlotData", ChartType.BoxPlot, FillBoxes, static c => c.BoxPlotData[0].Outliers!.Add(30), static c => c.BoxPlotData.Clear()),
    new("BoxPlotData", ChartType.Violin, FillBoxes, static c => c.BoxPlotData[0].Q3 = 9, static c => c.BoxPlotData.Clear()),
    new("HistogramData", ChartType.RadialHistogram, static c => {
      foreach (var bin in HistogramBinCollection.FromValues(c, [1, 2, 2, 3, 3, 3, 9], 4))
        c.HistogramData.Add(bin);
    }, static c => c.HistogramData[0].Count = 20, static c => c.HistogramData.Clear()),
    new("WaterfallData", ChartType.Waterfall, static c => {
      c.WaterfallData.Add(new("Start", 10));
      c.WaterfallData.Add(new("Loss", -4));
      c.WaterfallData.Add(new("Sum", 0, true));
    }, static c => c.WaterfallData[1].IsTotal = true, static c => c.WaterfallData.Clear()),
    new("MapData", ChartType.Choropleth, static c => {
      c.MapData.Add(new("n", "North", 3, new(0, 0, 50, 40)));
      c.MapData.Add(new("s", "South", 8, new(0, 40, 50, 40)));
      c.MapData.Add(new("x", "Nowhere", 8));
    }, static c => c.MapData[0].Value = 12, static c => c.MapData.Clear()),
    new("BubbleData", ChartType.BubbleMap, static c => {
      c.BubbleData.Add(new(20, 30, 4, "A"));
      c.BubbleData.Add(new(70, 60, 9, "B"));
    }, static c => c.BubbleData[0].Size = 9, static c => c.BubbleData.Clear()),
    new("NetworkData", ChartType.ConnectionMap, static c => {
      c.NetworkNodes.Add(new("a") { Position = new(10, 10) });
      c.NetworkData.Nodes.Add(new("b", "B", 2) { Position = new(80, 70) });
      c.NetworkEdges.Add(new("a", "b", 2));
    }, static c => c.NetworkNodes[0].Position = new(50, 90), static c => {
      c.NetworkEdges.Clear();
      c.NetworkNodes.Clear();
    }),
    new("RangeData", ChartType.RangePlot, static c => {
      c.RangeData.Add(new(1, 2, 6, 4));
      c.RangeData.Add(new(2, 3, 9));
    }, static c => c.RangeData[1].Mid = 5, static c => c.RangeData.Clear()),
    new("HeatmapData", ChartType.Heatmap, FillCells, static c => c.HeatmapData[0].Value = 9, static c => c.HeatmapData.Clear()),
    new("HeatmapData", ChartType.MatrixChart, FillCells, static c => c.HeatmapData[0].Value = 9, static c => c.HeatmapData.Clear()),
    new("HeatmapData", ChartType.Contour, FillCells, static c => c.HeatmapData[0].Value = 9, static c => c.HeatmapData.Clear()),
    new("FunnelStages", ChartType.Funnel, static c => {
      c.FunnelStages.Add(new("Visits", 100));
      c.FunnelStages.Add(new("Orders", 20) { Color = Color.Teal });
    }, static c => c.FunnelStages[1].Value = 60, static c => c.FunnelStages.Clear()),
    new("HierarchicalData", ChartType.Treemap, FillTree, static c => c.HierarchicalData[1].Value = 9, static c => c.HierarchicalData.Clear()),
    new("HierarchicalData", ChartType.Sunburst, FillTree, static c => c.HierarchicalData[1].Children!.Add(new("n", "New", 4)), static c => c.HierarchicalData.Clear()),
    new("HierarchicalData", ChartType.Icicle, FillTree, static c => c.HierarchicalData[1].Label = "Renamed", static c => c.HierarchicalData.Clear()),
    new("WordCloudData", ChartType.WordCloud, static c => {
      c.WordCloudData.Add(new("chart", 9));
      c.WordCloudData.Add(new("word", 4));
    }, static c => c.WordCloudData[1].Text = "other", static c => c.WordCloudData.Clear()),
    new("GanttTasks", ChartType.Gantt, static c => {
      c.GanttTasks.Add(new("a", "Plan", _day, _day.AddDays(4)) { Progress = 50 });
      c.GanttTasks.Add(new("b", "Build", _day.AddDays(4), _day.AddDays(9)));
    }, static c => c.GanttTasks[1].Dependencies!.Add("a"), static c => c.GanttTasks.Clear()),
    new("CalendarHeatmapData", ChartType.CalendarHeatmap, static c => {
      c.CalendarHeatmapData.Add(new(_day, 3));
      c.CalendarHeatmapData.Add(new(_day.AddDays(1), 5));
    }, static c => c.CalendarHeatmapData[0].Date = _day.AddDays(20), static c => c.CalendarHeatmapData.Clear()),
    new("TimelineEvents", ChartType.Timeline, static c => {
      c.TimelineEvents.Add(new(_day, "Begin"));
      c.TimelineEvents.Add(new(_day.AddDays(30), "End", "It is over"));
    }, static c => c.TimelineEvents[0].Title = "Start", static c => c.TimelineEvents.Clear()),
    new("BulletData", ChartType.Bullet, static c => c.BulletData.Add(new("Sales", 60, 80, 100, 40, 70, 100)), static c => c.BulletData[0].Target = 50, static c => c.BulletData.Clear()),
    new("RadarData", ChartType.Radar, static c => {
      c.RadarData.Add(new("Speed", 4));
      c.RadarData.Add(new("Range", 6));
      c.RadarData.Add(new("Price", 3));
    }, static c => c.RadarData[0].Value = 9, static c => c.RadarData.Clear()),
  ];

  private static void FillPrices(Chart chart) {
    chart.OHLCData.Add(new(_day, 4, 8, 3, 6));
    chart.OHLCData.Add(new(_day.AddDays(1), 6, 9, 5, 5));
  }

  private static void FillBoxes(Chart chart) {
    chart.BoxPlotData.Add(BoxPlotData.FromValues("A", [1, 2, 3, 4, 5, 6, 7]));
    chart.BoxPlotData.Add(new("B", 2, 3, 5, 7, 9));
  }

  private static void FillCells(Chart chart) {
    for (var row = 0; row < 3; ++row)
      for (var column = 0; column < 3; ++column)
        chart.HeatmapData.Add(new(row, column, row * column));
  }

  private static void FillTree(Chart chart) {
    chart.HierarchicalData.Add(new("a", "A", 5));
    chart.HierarchicalData.Add(new("b", "B", 3));
    chart.HierarchicalData.Add(new("c", "C", 2, "a"));
  }

  private static string[] Paint(HeadlessCanvasPeer canvas) => [.. canvas.RaisePaint().Operations];

  [TestCaseSource(nameof(Cases))]
  public void What_changes_after_the_first_paint_shows_with_the_next(Case data) {
    var chart = new Chart { ChartType = data.Type };
    var canvas = ChartTypeTests.Realize(chart);
    var empty = Paint(canvas);

    data.Fill(chart);
    var filled = Paint(canvas);
    var again = Paint(canvas);
    data.Change(chart);
    var changed = Paint(canvas);
    data.Clear(chart);
    var cleared = Paint(canvas);

    Assert.Multiple(() => {
      Assert.That(filled, Is.Not.EqualTo(empty), "filled");
      Assert.That(again, Is.EqualTo(filled), "a repaint");
      Assert.That(changed, Is.Not.EqualTo(filled), "changed");
      Assert.That(cleared, Is.EqualTo(empty), "cleared");
      Assert.That(chart.Series, Is.Empty, "the application's own series");
    });
  }

  [TestCaseSource(nameof(Cases))]
  public void A_repaint_of_a_collection_allocates_nothing(Case data) {
    var chart = new Chart { ChartType = data.Type };
    data.Fill(chart);
    var canvas = ChartTypeTests.Realize(chart);
    var sink = new NullGraphics();
    for (var i = 0; i < 3; ++i)
      canvas.RaisePaint(sink);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 50; ++i)
      canvas.RaisePaint(sink);
    Assert.That((GC.GetAllocatedBytesForCurrentThread() - before) / 50, Is.LessThan(256));
  }

  [TestCaseSource(nameof(Cases))]
  public void Adding_and_clearing_ask_for_a_repaint(Case data) {
    var chart = new Chart { ChartType = data.Type };
    var canvas = ChartTypeTests.Realize(chart);
    canvas.RaisePaint();
    var before = canvas.InvalidateCount;
    data.Fill(chart);
    var filled = canvas.InvalidateCount;
    data.Clear(chart);
    Assert.Multiple(() => {
      Assert.That(filled, Is.GreaterThan(before));
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(filled));
    });
  }

  [Test]
  public void A_collection_shows_what_the_same_series_shows() {
    var chart = new Chart { ChartType = ChartType.Funnel, ShowLegend = false };
    chart.FunnelStages.Add(new("Visits", 100));
    chart.FunnelStages.Add(new("Orders", 20));
    var expected = new Chart { ChartType = ChartType.Funnel, ShowLegend = false };
    expected.Series.Add("").Points.AddXY("Visits", 100);
    expected.Series[0].Points.AddXY("Orders", 20);
    Assert.That(ChartTypeTests.Paint(chart).Operations, Is.EqualTo(ChartTypeTests.Paint(expected).Operations));
  }

  [Test]
  public void A_type_that_does_not_read_the_collection_draws_the_series() {
    var chart = ChartTypeTests.Plain(ChartType.Funnel, [3, 2, 1]);
    var expected = ChartTypeTests.Paint(ChartTypeTests.Plain(ChartType.Column, [3, 2, 1])).Operations.ToArray();
    chart.FunnelStages.Add(new("Only here", 100));
    var canvas = ChartTypeTests.Realize(chart);
    var funnel = Paint(canvas);
    chart.ChartType = ChartType.Column;
    Assert.Multiple(() => {
      Assert.That(funnel, Has.Some.Contains("Only here"));
      Assert.That(Paint(canvas), Is.EqualTo(expected));
    });
  }

  [Test]
  public void A_node_listed_and_in_the_children_of_its_parent_counts_once() {
    var chart = new Chart { ChartType = ChartType.Sunburst, ShowLegend = false };
    FillTree(chart);
    var canvas = ChartTypeTests.Realize(chart);
    canvas.RaisePaint();
    var before = ChartTypeTests.Shapes(chart).Count;
    var root = chart.HierarchicalData.BuildTree();
    canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(root!.Id, Is.EqualTo("b"));
      Assert.That(chart.HierarchicalData[0].Children, Has.Count.EqualTo(1));
      Assert.That(chart.HierarchicalData[2].Depth, Is.EqualTo(1));
      Assert.That(ChartTypeTests.Shapes(chart).Count, Is.EqualTo(before));
    });
  }

  [Test]
  public void Zones_lie_on_the_dial_only_while_the_chart_is_a_gauge() {
    var chart = ChartTypeTests.Plain(ChartType.Gauge, [40]);
    var own = new ChartStripLine(10, 5);
    chart.YAxis.StripLines.Add(own);
    var canvas = ChartTypeTests.Realize(chart);
    canvas.RaisePaint();
    chart.GaugeZones.Add(new(0, 60, Color.Green));
    chart.GaugeZones.Add(new(60, 100, Color.Red, "High"));
    canvas.RaisePaint();
    var zones = chart.YAxis.StripLines.Select(static s => (s.IntervalOffset, s.StripWidth, s.BackColor)).ToArray();
    chart.GaugeZones[0].End = 50;
    canvas.RaisePaint();
    var changed = chart.YAxis.StripLines[1].StripWidth;
    chart.ChartType = ChartType.Column;
    canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(zones[1..], Is.EqualTo(new[] { (0d, 60d, Color.Green), (60d, 40d, Color.Red) }));
      Assert.That(changed, Is.EqualTo(50));
      Assert.That(chart.YAxis.StripLines, Is.EqualTo(new[] { own }));
    });
  }

  [Test]
  public void Quartiles_and_outliers_come_from_the_values() {
    var box = BoxPlotData.FromValues("A", [1, 2, 3, 4, 5, 100]);
    var bins = HistogramBinCollection.FromValues(null, [0, 1, 2, 3, 4], 2);
    Assert.Multiple(() => {
      Assert.That((box.Minimum, box.Q1, box.Median, box.Q3, box.Maximum), Is.EqualTo((1, 2.25, 3.5, 4.75, 5)));
      Assert.That(box.Outliers, Is.EqualTo(new[] { 100d }));
      Assert.That(bins.Select(static b => (b.Start, b.End, b.Count)), Is.EqualTo(new[] { (0d, 2d, 2), (2d, 4d, 3) }));
    });
  }

  [Test]
  public void The_members_are_set_in_an_object_initializer() {
    var chart = new Chart {
      ChartType = ChartType.Funnel,
      PlotAreaBackground = Color.Beige,
      PlotAreaBorderWidth = 2,
      XAxis = { ShowGrid = true, GridLineStyle = ChartGridLineStyle.Dotted, OptionalInterval = null },
      FunnelStages = { new("A", 1), new("B", 2) },
      LegendPosition = ChartDocking.Bottom,
    };
    Assert.Multiple(() => {
      Assert.That(chart.DefaultArea.BackColor, Is.EqualTo(Color.Beige));
      Assert.That(chart.DefaultArea.BorderWidth, Is.EqualTo(2));
      Assert.That(chart.XAxis.MajorGrid.LineDashStyle, Is.EqualTo(ChartLineStyle.Dot));
      Assert.That(chart.FunnelStages, Has.Count.EqualTo(2));
      Assert.That(chart.DefaultLegend.Position, Is.EqualTo(ChartDocking.Bottom));
    });
  }
}
