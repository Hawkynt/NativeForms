using System.Drawing;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>What the extension members keep with a chart: the control-level collections, the zoomed view, the chart's own renderer.</summary>
internal sealed class ChartCompanion : IChartCompanion {
  private readonly Chart _chart;
  private ChartSeriesCollection? _projected;
  private int _fingerprint;
  private List<ChartStripLine>? _zoneStrips;

  private ChartCompanion(Chart chart) => _chart = chart;

  /// <summary>The companion of a chart, made with the first member that needs it.</summary>
  public static ChartCompanion Of(Chart chart) {
    ArgumentNullException.ThrowIfNull(chart);
    if (chart.Companion is ChartCompanion companion)
      return companion;

    companion = new(chart);
    chart.Companion = companion;
    return companion;
  }

  public FrameworkChartEvents Events => field ??= new(_chart);

  #region Collections

  public OHLCDataCollection OHLCData => field ??= new(_chart);
  public BoxPlotDataCollection BoxPlotData => field ??= new(_chart);
  public HierarchicalDataCollection HierarchicalData => field ??= new(_chart);
  public NetworkData NetworkData => field ??= new(new(_chart), new(_chart));
  public GanttTaskCollection GanttTasks => field ??= new(_chart);
  public TimelineEventCollection TimelineEvents => field ??= new(_chart);
  public CalendarHeatmapCollection CalendarHeatmapData => field ??= new(_chart);
  public FunnelStageCollection FunnelStages => field ??= new(_chart);
  public GaugeZoneCollection GaugeZones => field ??= new(_chart);
  public WordCloudCollection WordCloudData => field ??= new(_chart);
  public HeatmapCellCollection HeatmapData => field ??= new(_chart);
  public WaterfallStepCollection WaterfallData => field ??= new(_chart);
  public HistogramBinCollection HistogramData => field ??= new(_chart);
  public BulletDataCollection BulletData => field ??= new(_chart);
  public RangePointCollection RangeData => field ??= new(_chart);
  public RadarPointCollection RadarData => field ??= new(_chart);
  public MapRegionCollection MapData => field ??= new(_chart);
  public BubbleMapPointCollection BubbleData => field ??= new(_chart);

  #endregion

  /// <inheritdoc/>
  public ChartRenderer? Renderer {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      _chart.ModelChanged();
    }
  }

  /// <inheritdoc/>
  public bool IsOutdated => _fingerprint != this.Fingerprint(this.DrawnType(_chart.ChartType));

  /// <summary>The type that is drawn: that of the chart's own renderer, or the chart's.</summary>
  private ChartType DrawnType(ChartType type) => this.Renderer?.ChartType ?? type;

  /// <inheritdoc/>
  public ChartSeriesCollection? SeriesFor(ChartType type) {
    type = this.DrawnType(type);
    _fingerprint = this.Fingerprint(type);
    this.PlaceZones(type);
    if (_chart.RendererOf(type) is GraphicsChartRenderer { PaintsByItself: true })
      return null; // It reads the collections itself.

    var series = type switch {
      ChartType.BoxPlot or ChartType.Violin => Project(this.BoxPlotData),
      ChartType.RadialHistogram => Project(this.HistogramData),
      ChartType.Candlestick or ChartType.OHLC => Project(this.OHLCData),
      ChartType.Waterfall => Project(this.WaterfallData),
      ChartType.Choropleth => Project(this.MapData),
      ChartType.BubbleMap => Project(this.BubbleData),
      ChartType.ConnectionMap => this.ProjectNetwork(),
      ChartType.RangePlot => Project(this.RangeData),
      ChartType.Heatmap or ChartType.MatrixChart or ChartType.Contour => Project(this.HeatmapData),
      ChartType.Funnel => Project(this.FunnelStages),
      ChartType.Treemap or ChartType.Sunburst or ChartType.Icicle => ProjectTree(this.HierarchicalData, type != ChartType.Treemap),
      ChartType.WordCloud => Project(this.WordCloudData),
      ChartType.Gantt => Project(this.GanttTasks),
      ChartType.CalendarHeatmap => Project(this.CalendarHeatmapData),
      ChartType.Timeline => Project(this.TimelineEvents),

      // The original takes these two and never draws them; they show where there is nothing else.
      ChartType.Bullet when _chart.Series.Count == 0 => Project(this.BulletData),
      ChartType.Radar when _chart.Series.Count == 0 => Project(this.RadarData),
      _ => null,
    };
    if (series is null)
      return null;

    var projected = _projected ??= new(_chart);
    projected.Clear();
    projected.Add(series);
    return projected;
  }

  /// <summary>Everything that shows of the collections a chart of <paramref name="type"/> draws; allocates nothing.</summary>
  private int Fingerprint(ChartType type) {
    var hash = new HashCode();
    switch (type) {
      case ChartType.BoxPlot or ChartType.Violin: Mix(ref hash, this.BoxPlotData); break;
      case ChartType.RadialHistogram: Mix(ref hash, this.HistogramData); break;
      case ChartType.Candlestick or ChartType.OHLC: Mix(ref hash, this.OHLCData); break;
      case ChartType.Waterfall: Mix(ref hash, this.WaterfallData); break;
      case ChartType.Choropleth: Mix(ref hash, this.MapData); break;
      case ChartType.BubbleMap: Mix(ref hash, this.BubbleData); break;
      case ChartType.ConnectionMap: Mix(ref hash, this.NetworkData.Nodes); Mix(ref hash, this.NetworkData.Edges); break;
      case ChartType.RangePlot: Mix(ref hash, this.RangeData); break;
      case ChartType.Heatmap or ChartType.MatrixChart or ChartType.Contour: Mix(ref hash, this.HeatmapData); break;
      case ChartType.Funnel: Mix(ref hash, this.FunnelStages); break;
      case ChartType.Treemap or ChartType.Sunburst or ChartType.Icicle: Mix(ref hash, this.HierarchicalData); break;
      case ChartType.WordCloud: Mix(ref hash, this.WordCloudData); break;
      case ChartType.Gantt: Mix(ref hash, this.GanttTasks); break;
      case ChartType.CalendarHeatmap: Mix(ref hash, this.CalendarHeatmapData); break;
      case ChartType.Timeline: Mix(ref hash, this.TimelineEvents); break;
      case ChartType.Gauge:
        foreach (var zone in this.GaugeZones)
          hash.Add((zone.Start, zone.End, zone.Color, zone.Label));
        break;
      case ChartType.Bullet: Mix(ref hash, this.BulletData); break;
      case ChartType.Radar: Mix(ref hash, this.RadarData); break;
    }

    return hash.ToHashCode();
  }

  private static void Mix<T>(ref HashCode hash, ChartItemCollection<T> items) where T : class, IChartItem {
    hash.Add(items.Count);
    foreach (var item in items)
      item.AddTo(ref hash);
  }

  private static ChartSeries NewSeries() => new() { IsVisibleInLegend = false };

  private static ChartSeries? Project<T>(ChartItemCollection<T> items) where T : class, IChartItem {
    if (items.Count == 0)
      return null;

    var series = NewSeries();
    foreach (var item in items)
      series.Points.Add(item.ToPoint());
    return series;
  }

  private ChartSeries? ProjectNetwork() {
    var series = Project(this.NetworkData.Nodes);
    if (series is not null)
      foreach (IChartItem edge in this.NetworkData.Edges)
        series.Points.Add(edge.ToPoint());
    return series;
  }

  /// <summary>The nodes of a tree, those in the children of others as well; a treemap shows the listed ones only, as the original does.</summary>
  private static ChartSeries? ProjectTree(HierarchicalDataCollection items, bool children) {
    if (items.Count == 0)
      return null;

    var series = NewSeries();
    if (!children) {
      foreach (IChartItem item in items)
        series.Points.Add(item.ToPoint());
      return series;
    }

    // A node may be listed and be in the children of its parent (after BuildTree): it counts once.
    var parents = new Dictionary<HierarchicalDataPoint, string?>(ReferenceEqualityComparer.Instance);
    var nested = new HashSet<HierarchicalDataPoint>(ReferenceEqualityComparer.Instance);
    foreach (var item in items)
      foreach (var child in item.Children ?? [])
        nested.Add(child);
    foreach (var item in items)
      if (!nested.Contains(item))
        Add(item, item.ParentId, 0);
    return series;

    void Add(HierarchicalDataPoint item, string? parentId, int depth) {
      if (depth > HierarchicalDataPoint.MaxDepth || !parents.TryAdd(item, parentId))
        return;

      var id = string.IsNullOrEmpty(item.Id) ? $"\0{parents.Count}" : item.Id;
      var point = item.ToPoint(id, parentId);
      if (string.IsNullOrEmpty(item.Id))
        point.AxisLabel = item.Label ?? string.Empty;
      series.Points.Add(point);
      foreach (var child in item.Children ?? [])
        Add(child, id, depth + 1);
    }
  }

  /// <summary>Keeps the zones among the strip lines of the value axis while the chart is a gauge, and only then.</summary>
  private void PlaceZones(ChartType type) {
    var strips = _chart.YAxis.StripLines;
    if (_zoneStrips is { } old) {
      foreach (var strip in old)
        strips.Remove(strip);
      _zoneStrips = null;
    }

    if (type != ChartType.Gauge || this.GaugeZones.Count == 0)
      return;

    _zoneStrips = [];
    foreach (var zone in this.GaugeZones) {
      var strip = new ChartStripLine(zone.Start, zone.End - zone.Start, zone.Color, zone.Label ?? string.Empty);
      _zoneStrips.Add(strip);
      strips.Add(strip);
    }
  }

  #region SimpleChart's fixed ranges

  public bool AutoScale {
    get => field;
    set {
      field = value;
      this.ApplyRanges();
    }
  } = true;

  /// <summary>Lowest X, highest X, lowest Y, highest Y while <see cref="AutoScale"/> is off.</summary>
  public double[] Ranges { get; } = [0, 100, 0, 100];

  public void SetRange(int index, double value) {
    this.Ranges[index] = value;
    if (!this.AutoScale)
      this.ApplyRanges();
  }

  private void ApplyRanges() {
    var (x, y) = (_chart.XAxis, _chart.YAxis);
    x.Minimum = this.AutoScale ? double.NaN : this.Ranges[0];
    x.Maximum = this.AutoScale ? double.NaN : this.Ranges[1];
    y.Minimum = this.AutoScale ? double.NaN : this.Ranges[2];
    y.Maximum = this.AutoScale ? double.NaN : this.Ranges[3];
  }

  #endregion

  #region Zoom

  private (double XMin, double XMax, double YMin, double YMax) _whole, _shown;
  private bool _zoomed;
  private Point? _panFrom;

  public bool EnableZoom {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value)
        _chart.MouseWheel += this.OnMouseWheel;
      else
        _chart.MouseWheel -= this.OnMouseWheel;
    }
  }

  public bool EnablePan {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value) {
        _chart.MouseDown += this.OnMouseDown;
        _chart.MouseMove += this.OnMouseMove;
        _chart.MouseUp += this.OnMouseUp;
      } else {
        _chart.MouseDown -= this.OnMouseDown;
        _chart.MouseMove -= this.OnMouseMove;
        _chart.MouseUp -= this.OnMouseUp;
      }
    }
  }

  /// <inheritdoc/>
  public void RaiseZoomChanged(ChartZoomEventArgs e) => this.Events.RaiseZoomChanged(e);

  public void ResetZoom() {
    _zoomed = false;
    _chart.ModelChanged();
    _chart.OnZoomChanged(new(1, 1));
  }

  /// <inheritdoc/>
  public void AdjustRanges(ChartRenderContext context) {
    if (!ReferenceEquals(context.Area, _chart.DefaultArea))
      return;

    _whole = (context.XMin, context.XMax, context.YMin, context.YMax);
    if (!_zoomed)
      return;

    (context.XMin, context.XMax, context.YMin, context.YMax) = _shown;
    if (!context.IsCategorical && context.XAxis.Interval <= 0)
      context.XAxis.Layout.Interval = ChartAxis.CalculateNiceBounds(_shown.XMin, _shown.XMax).Interval;
    if (context.YAxis.Interval <= 0)
      context.YAxis.Layout.Interval = ChartAxis.CalculateNiceBounds(_shown.YMin, _shown.YMax).Interval;
  }

  private Rectangle Plot {
    get {
      _chart.EnsureLayout(null);
      return _chart.DefaultArea.Context.PlotArea;
    }
  }

  private bool BeginZoom() {
    if (!_chart.DefaultArea.Context.UsesAxes)
      return false;

    if (!_zoomed)
      _shown = _whole;
    return _zoomed = true;
  }

  private void OnMouseWheel(object? sender, MouseEventArgs e) {
    var plot = this.Plot;
    if (e.Delta == 0 || !plot.Contains(e.X, e.Y) || !this.BeginZoom())
      return;

    var factor = e.Delta > 0 ? 0.9 : 1.1;
    double right = (e.X - plot.Left) / (double)plot.Width, up = (plot.Bottom - e.Y) / (double)plot.Height;
    var (alongX, alongY) = _chart.DefaultArea.Context.IsHorizontal ? (up, right) : (right, up);
    Scale(ref _shown.XMin, ref _shown.XMax, alongX);
    Scale(ref _shown.YMin, ref _shown.YMax, alongY);
    _chart.ModelChanged();
    _chart.OnZoomChanged(new((_whole.XMax - _whole.XMin) / (_shown.XMax - _shown.XMin), (_whole.YMax - _whole.YMin) / (_shown.YMax - _shown.YMin)));

    void Scale(ref double min, ref double max, double at) {
      var pivot = min + at * (max - min);
      min = pivot - (pivot - min) * factor;
      max = pivot + (max - pivot) * factor;
    }
  }

  private void OnMouseDown(object? sender, MouseEventArgs e) {
    if (e.Button == MouseButtons.Left && this.Plot.Contains(e.X, e.Y))
      _panFrom = new(e.X, e.Y);
  }

  private void OnMouseMove(object? sender, MouseEventArgs e) {
    if (_panFrom is not { } from || from == new Point(e.X, e.Y))
      return;

    var plot = this.Plot;
    if (!this.BeginZoom())
      return;

    double right = (e.X - from.X) / (double)plot.Width, up = (from.Y - e.Y) / (double)plot.Height;
    var (alongX, alongY) = _chart.DefaultArea.Context.IsHorizontal ? (up, right) : (right, up);
    var x = alongX * (_shown.XMax - _shown.XMin);
    var y = alongY * (_shown.YMax - _shown.YMin);
    _shown = (_shown.XMin - x, _shown.XMax - x, _shown.YMin - y, _shown.YMax - y);
    _panFrom = new(e.X, e.Y);
    _chart.ModelChanged();
  }

  private void OnMouseUp(object? sender, MouseEventArgs e) => _panFrom = null;

  #endregion

  #region Custom renderers

  /// <summary>Where a <see cref="GraphicsChartRenderer"/> said its data is, in the order it said so.</summary>
  public Dictionary<object, RectangleF> HitRects => field ??= [];

  #endregion
}
