using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.WinForms;
using Hawkynt.NativeForms.Charting.WinForms.Renderers;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>What an <c>AdvancedChart</c> and a <c>SimpleChart</c> can beyond the toolkit's chart: zoom, pan, their events, renderers that paint with GDI+.</summary>
[TestFixture]
internal sealed class FrameworkChartTests {
  private static Chart Scatter() {
    var chart = new Chart { ChartType = ChartType.Scatter, ShowLegend = false };
    chart.AddSeries("S", (0, 0), (5, 5), (10, 10));
    return chart;
  }

  private static string[] Paint(HeadlessCanvasPeer canvas) => [.. canvas.RaisePaint().Operations];

  [Test]
  public void The_wheel_brings_the_data_closer_about_the_pointer_and_ResetZoom_shows_all() {
    var chart = Scatter();
    var zooms = new List<(double, double)>();
    void OnZoom(object? sender, ChartZoomEventArgs e) => zooms.Add((Math.Round(e.XZoomFactor, 3), Math.Round(e.YZoomFactor, 3)));
    chart.FrameworkEvents.ZoomChanged += OnZoom;
    var canvas = ChartTypeTests.Realize(chart);
    var whole = Paint(canvas);
    var context = chart.DefaultArea.Context;
    var range = context.XMax - context.XMin;
    var middle = ChartTypeTests.Middle(context.PlotArea);

    canvas.RaiseMouseWheel(120, middle.X, middle.Y);
    var off = Paint(canvas);
    chart.EnableZoom = true;
    canvas.RaiseMouseWheel(120, middle.X, middle.Y);
    var closer = Paint(canvas);
    var near = context.XMax - context.XMin;
    chart.ResetZoom();
    chart.FrameworkEvents.ZoomChanged -= OnZoom;
    chart.ResetZoom();

    Assert.Multiple(() => {
      Assert.That(off, Is.EqualTo(whole));
      Assert.That(closer, Is.Not.EqualTo(whole));
      Assert.That(near, Is.EqualTo(range * 0.9).Within(1e-9));
      Assert.That(Paint(canvas), Is.EqualTo(whole));
      Assert.That(zooms, Is.EqualTo(new[] { (1.111, 1.111), (1d, 1d) }));
    });
  }

  [Test]
  public void The_data_moves_with_the_pointer_while_the_button_is_down() {
    var chart = Scatter();
    chart.EnablePan = true;
    var canvas = ChartTypeTests.Realize(chart);
    canvas.RaisePaint();
    var context = chart.DefaultArea.Context;
    var (plot, from) = (context.PlotArea, context.XMin);
    var width = context.XMax - context.XMin;
    var start = new Point(plot.X + plot.Width / 2 + 30, plot.Y + 10);
    canvas.RaiseMouseDown(start.X, start.Y);
    canvas.RaiseMouseMove(start.X + plot.Width / 4, start.Y);
    canvas.RaisePaint();
    var moved = context.XMin;
    canvas.RaiseMouseUp(start.X + plot.Width / 4, start.Y);
    canvas.RaiseMouseMove(start.X, start.Y);
    canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(moved, Is.EqualTo(from - width / 4).Within(width / plot.Width));
      Assert.That(context.XMin, Is.EqualTo(moved));
    });
  }

  [Test]
  public void A_selection_is_told_with_its_points() {
    var chart = Scatter();
    ChartSelectionEventArgs? told = null;
    chart.FrameworkEvents.SelectionChanged += (_, e) => told = e;
    chart.SetSelected(chart.Series[0].Points[1], true);
    Assert.That(told!.SelectedPoints, Is.EqualTo(new[] { chart.Series[0].Points[1] }));
  }

  [Test]
  public void Fixed_ranges_count_while_AutoScale_is_off() {
    var chart = Scatter();
    chart.XAxisMax = 50;
    var free = chart.XAxis.AutoMaximum;
    chart.AutoScale = false;
    Assert.Multiple(() => {
      Assert.That(free, Is.True);
      Assert.That((chart.XAxis.Minimum, chart.XAxis.Maximum, chart.YAxis.Maximum), Is.EqualTo((0, 50, 100)));
    });
    chart.AutoScale = true;
    Assert.That(chart.XAxis.AutoMinimum, Is.True);
  }

  [Test]
  public void AddTypedSeries_takes_the_next_colour_at_once() {
    var chart = new Chart { ColorPalette = ChartColorPalette.Tableau10 };
    chart.AddTypedSeries("A", ChartType.Line);
    var second = chart.AddTypedSeries("B");
    Assert.Multiple(() => {
      Assert.That(second.Color, Is.EqualTo(chart.PaletteColor(1)));
      Assert.That(second.OwnChartType, Is.EqualTo(ChartType.Line));
      Assert.That(second.ChartType, Is.Null);
    });
  }

  [Test]
  public void Title_and_subtitle_have_their_own_font_and_colour() {
    var chart = new Chart { Title = "T", Subtitle = "S", TitleFont = new("Serif", 20), TitleColor = Color.Red, SubtitleFont = new("Mono", 7), SubtitleColor = Color.Blue };
    var painted = ChartTypeTests.Paint(chart).Operations;
    Assert.Multiple(() => {
      Assert.That(painted, Has.Some.Contains("\"T\"").And.Some.Contains(ChartTypeTests.Hex(Color.Red)));
      Assert.That(painted, Has.Some.Contains("\"S\"").And.Some.Contains(ChartTypeTests.Hex(Color.Blue)));
    });
  }

  [Test]
  public void Data_labels_show_names_where_asked() {
    var chart = ChartTypeTests.Plain(ChartType.Column, [3, 4]);
    chart.Series[0].Points[0].AxisLabel = "Three";
    chart.ShowDataLabels = chart.DataLabelsShowNames = true;
    var geometry = chart.Series[0].Geometry;
    ChartTypeTests.Paint(chart);
    Assert.That(geometry.Labels[..geometry.LabelCount], Is.EqualTo(new[] { "Three", "4" }));
  }

  #region Renderers

  /// <summary>A renderer as an application writes one against the original.</summary>
  private class Crosses : GraphicsChartRenderer {
    public GraphicsChartRenderContext? Seen;

    public override ChartType ChartType => ChartType.Scatter;

    public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

    public override void Render(GraphicsChartRenderContext context) {
      this.Seen = context;
      var g = context.Graphics;
      foreach (var series in context.Series)
        foreach (var point in series.Points) {
          var at = new PointF(ValueToPixelX(context, point.X), ValueToPixelY(context, point.Y));
          using var pen = new Pen(Lighten(Color.Navy), 2);
          g.DrawLine(pen, at.X - 4, at.Y, at.X + 4, at.Y);
          DrawMarker(g, at, ChartMarkerStyle.Diamond, 8, Color.Navy, Color.Black);
          DrawDataLabel(g, $"{point.Y:N0}!", at, context.Chart.Font, Color.Navy);
          context.RegisterHitTestRect(point, new(at.X - 4, at.Y - 4, 8, 8));
        }

      foreach (var bar in context.Chart.OHLCData) {
        using var path = CreateRoundedRectanglePath(new(context.PlotArea.X, context.PlotArea.Y, 20, 20), 4);
        using var brush = new SolidBrush(Color.Gold);
        g.FillPath(brush, path);
        context.RegisterHitTestRect(bar, context.PlotArea);
      }
    }

    public override IList<LegendItem> GetLegendItems(Chart chart) => [new("Crosses", Color.Navy)];
  }

  [Test]
  public void A_renderer_of_the_application_paints_into_the_plot_with_the_original_ranges() {
    var chart = Scatter();
    chart.ShowLegend = true;
    chart.Series[0].Points[0].X = 3;
    chart.Series[0].Points[0].Y = 21;
    var renderer = new Crosses();
    chart.CustomRenderer = renderer;
    var clicked = new List<ChartPoint>();
    chart.DataPointClicked += (_, e) => clicked.Add(e.DataPoint);
    var canvas = ChartTypeTests.Realize(chart);
    var painted = Paint(canvas);
    var seen = renderer.Seen!;
    var at = seen.HitTestRects[chart.Series[0].Points[1]];
    canvas.RaiseMouseDown((int)at.X + 4, (int)at.Y + 4);
    var plot = chart.DefaultArea.Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That((seen.XMin, seen.XMax, seen.YMin, seen.YMax), Is.EqualTo((2, 10, 5, 25)), "round bounds of the values, not from zero");
      Assert.That(painted, Has.Some.Contains("\"5!\"").And.Some.Contains("\"Crosses\""));
      Assert.That((float)plot.X, Is.EqualTo(seen.PlotArea.X));
      Assert.That(at.X + 4, Is.EqualTo(plot.X + plot.Width * 3 / 8f).Within(0.01));
      Assert.That(clicked, Is.EqualTo(new[] { chart.Series[0].Points[1] }));
      Assert.That(seen.AnimationProgress, Is.EqualTo(1));
    });

    chart.CustomRenderer = null;
    Assert.That(Paint(canvas), Has.None.Contains("5!"));
  }

  [Test]
  public void A_renderer_runs_on_a_collection_alone_and_reads_it_itself() {
    var chart = new Chart { ChartType = ChartType.Candlestick, CustomRenderer = new Crosses() };
    var canvas = ChartTypeTests.Realize(chart);
    var empty = Paint(canvas);
    chart.OHLCData.Add(new(new(2024, 1, 1), 1, 4, 0, 2));
    Assert.That(Paint(canvas), Is.Not.EqualTo(empty).And.Some.Contains(ChartTypeTests.Hex(Color.Gold)));
  }

  [Test]
  public void A_registered_renderer_draws_its_type_in_every_chart() {
    ChartRenderers.Register(ChartType.Scatter, new Crosses());
    try {
      Assert.That(ChartTypeTests.Paint(Scatter()).Operations, Has.Some.Contains("\"5!\""));
    } finally {
      ChartRenderers.Unregister(ChartType.Scatter);
    }
  }

  [Test]
  public void A_renderer_moves_its_data_by_the_eased_progress() {
    var chart = Scatter();
    var renderer = new Crosses();
    chart.CustomRenderer = renderer;
    var now = 0L;
    chart.Clock = () => now;
    chart.EnableAnimation = true;
    chart.AnimationDuration = 100;
    var backend = new HeadlessBackend { ClientAreaAnimation = true };
    var form = new Form { Bounds = new(0, 0, 800, 600) };
    chart.Bounds = new(0, 0, 480, 320);
    form.Controls.Add(chart);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
    now = 50;
    backend.Timers.Single(static t => t.IsRunning).FireTick();
    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();
    Assert.That(renderer.Seen!.AnimationProgress, Is.EqualTo(0.875).Within(1e-9));
  }

  /// <summary>A renderer that lets one of the original's draw and adds to it.</summary>
  private sealed class Framed : ColumnChartRenderer {
    public override void Render(GraphicsChartRenderContext context) {
      base.Render(context);
      context.Graphics.DrawString("on top", context.Chart.Font, Brushes.Red, context.PlotArea.X, context.PlotArea.Y);
    }
  }

  [Test]
  public void A_renderer_of_the_original_draws_as_the_type_and_can_be_drawn_over() {
    var expected = ChartTypeTests.Paint(ChartTypeTests.Plain(ChartType.Column, [3, 4])).Operations.ToArray();
    var plain = ChartTypeTests.Plain(ChartType.Line, [3, 4]);
    plain.CustomRenderer = new ColumnChartRenderer();
    var framed = ChartTypeTests.Plain(ChartType.Column, [3, 4]);
    framed.CustomRenderer = new Framed();
    var over = ChartTypeTests.Paint(framed).Operations.ToArray();
    Assert.Multiple(() => {
      Assert.That(ChartTypeTests.Paint(plain).Operations, Is.EqualTo(expected));
      Assert.That(over, Is.SupersetOf(expected));
      Assert.That(over, Has.Some.Contains("on top"));
    });
  }

  [Test]
  public void What_a_renderer_of_the_original_was_told_reaches_the_series() {
    var chart = ChartTypeTests.Plain(ChartType.Pie, [3, 4]);
    chart.CustomRenderer = new DonutChartRenderer(0.7f);
    ChartTypeTests.Paint(chart);
    var hole = chart.Series[0].Options.HoleRatio;
    chart.CustomRenderer = new HeatmapRenderer { HighColor = Color.Lime, LowColor = Color.Black };
    chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That(hole, Is.EqualTo(0.7).Within(1e-6));
      Assert.That((chart.Series[0].Options.LowColor, chart.Series[0].EffectiveColor), Is.EqualTo((Color.Black, Color.Lime)));
    });
  }

  private static readonly Color _own = Color.FromArgb(1, 2, 3);
  private static ChartPoint[] Prices => [new(1, 12, 8, 9, 11), new(2, 13, 6, 11, 7), new(3, 22, 6, 7, 21), new(4, 21, 4, 20, 5), new(5, 30, 4, 5, 28)];

  private static TestCaseData Setting<T>(string name, Action<T> set, params ChartPoint[] points) where T : BuiltInRenderer, new()
    => new TestCaseData(new T(), (Action<BuiltInRenderer>)(r => set((T)r)), points).SetArgDisplayNames(typeof(T).Name, name);

  private static ChartPoint[] Values(params double[] values) => [.. values.Select(static (v, i) => new ChartPoint(i, v))];

  private static ChartPoint[] Tasks => [
    new GanttTask("a", "First", new(2025, 1, 1), new(2025, 1, 11)) { Progress = 50 }, new GanttTask("b", "Second", new(2025, 1, 11), new(2025, 1, 21), "a"),
  ];

  private static ChartPoint[] Events => [new TimelineEvent(new(2025, 1, 1), "A"), new TimelineEvent(new(2025, 2, 1), "B"), new TimelineEvent(new(2025, 3, 1), "C")];

  private static ChartPoint[] Changes => [.. Values(5, -3, 4), new ChartTotal("Sum")];

  /// <summary>The settings of the original's renderers, each with a value that has to show.</summary>
  private static IEnumerable<TestCaseData> Settings => [
    Setting<CandlestickRenderer>("BullishColor", static r => r.BullishColor = _own, Prices),
    Setting<CandlestickRenderer>("BearishColor", static r => r.BearishColor = _own, Prices),
    Setting<OHLCRenderer>("BullishColor", static r => r.BullishColor = _own, Prices),
    Setting<OHLCRenderer>("BearishColor", static r => r.BearishColor = _own, Prices),
    Setting<RenkoChartRenderer>("BullishColor", static r => r.BullishColor = _own, Prices),
    Setting<RenkoChartRenderer>("BearishColor", static r => r.BearishColor = _own, Prices),
    Setting<KagiChartRenderer>("YangColor", static r => r.YangColor = _own, Prices),
    Setting<KagiChartRenderer>("YinColor", static r => r.YinColor = _own, Prices),
    Setting<PointFigureRenderer>("XColor", static r => r.XColor = _own, Prices),
    Setting<PointFigureRenderer>("OColor", static r => r.OColor = _own, Prices),
    Setting<WaterfallChartRenderer>("PositiveColor", static r => r.PositiveColor = _own, Changes),
    Setting<WaterfallChartRenderer>("NegativeColor", static r => r.NegativeColor = _own, Changes),
    Setting<WaterfallChartRenderer>("TotalColor", static r => r.TotalColor = _own, Changes),
    Setting<GanttChartRenderer>("CompletedColor", static r => r.CompletedColor = _own, Tasks),
    Setting<GanttChartRenderer>("RemainingColor", static r => r.RemainingColor = _own, Tasks),
    Setting<GanttChartRenderer>("ShowDependencies", static r => r.ShowDependencies = false, Tasks),
    Setting<TimelineChartRenderer>("AxisColor", static r => r.AxisColor = _own, Events),
    Setting<TimelineChartRenderer>("AlternatePosition", static r => r.AlternatePosition = false, Events),
    Setting<FunnelChartRenderer>("NeckWidth", static r => r.NeckWidth = 0.6f, Values(9, 6, 4, 2)),
    Setting<FunnelChartRenderer>("NeckHeight", static r => r.NeckHeight = 0.1f, Values(9, 6, 4, 2)),
    Setting<GaugeChartRenderer>("StartAngle", static r => r.StartAngle = 180, Values(40)),
    Setting<GaugeChartRenderer>("SweepAngle", static r => r.SweepAngle = 180, Values(40)),
    Setting<GaugeChartRenderer>("ArcThickness", static r => r.ArcThickness = 0.5f, Values(40)),
    Setting<TreemapRenderer>("Padding", static r => r.Padding = 12, Values(9, 6, 4, 2)),
    Setting<HeatmapRenderer>("CellPadding", static r => r.CellPadding = 6, new ChartCell(0, 0, 1), new ChartCell(1, 1, 5)),
    Setting<IconArrayRenderer>("TotalIcons", static r => r.TotalIcons = 40, Values(3, 1)),
  ];

  [TestCaseSource(nameof(Settings))]
  public void A_setting_of_the_original_shows_and_does_so_after_the_first_paint_too(BuiltInRenderer renderer, Action<BuiltInRenderer> set, ChartPoint[] points) {
    var chart = new Chart { ChartType = renderer.ChartType, ShowLegend = false, CustomRenderer = renderer };
    chart.Series.Add("S").Points.AddRange(points);
    var canvas = ChartTypeTests.Realize(chart);
    var before = Paint(canvas);
    set(renderer);
    var after = Paint(canvas);
    Assert.Multiple(() => {
      Assert.That(after, Is.Not.EqualTo(before));
      Assert.That(Paint(canvas), Is.EqualTo(after));
    });
  }

  [Test]
  public void Lists_of_the_applications_own_repaint_the_chart_and_leave_its_elements_alone() {
    var chart = new Chart { ShowLegend = false };
    var series = chart.Series.Add("S");
    series.Points.AddRange(Values(1, 2));
    var canvas = ChartTypeTests.Realize(chart);
    var before = Paint(canvas);
    var points = new ChartPointList(chart);
    var many = new ChartSeriesList(chart);
    var repaints = canvas.InvalidateCount;
    points.AddRange(series.Points);
    many.Add(series);
    many.Add(new ChartSeries("other"));
    Assert.That(canvas.InvalidateCount, Is.GreaterThan(repaints));
    Assert.That(Paint(canvas), Is.EqualTo(before), "the chart shows its own series");

    points.RemoveAt(0);
    points.Clear();
    many.Clear();
    var alone = new ChartPointList(null);
    alone.AddXY(1, 2);
    alone.AddXY(new DateTime(2026, 1, 1), 2);
    points.AddRange(series.Points);
    points.DataBindY([1d, 2], static v => v);
    Assert.Multiple(() => {
      Assert.That(series.Chart, Is.SameAs(chart));
      Assert.That(series.Points[0].Parent, Is.SameAs(series));
    });
    series.Points[0].Y = 9;
    Assert.That(Paint(canvas), Is.Not.EqualTo(before));
  }

  [Test]
  public void Every_renderer_of_the_original_draws_a_type() {
    foreach (var renderer in (BuiltInRenderer[])[new StackedBarRenderer(true), new StackedColumnRenderer(), new CandlestickRenderer(), new WordCloudRenderer(), new VennDiagramRenderer()])
      Assert.That(ChartRenderers.IsSupported(renderer.ChartType), renderer.GetType().Name);
    Assert.That(new StackedBarRenderer(true).ChartType, Is.EqualTo(ChartType.StackedBar100));
  }

  #endregion
}
