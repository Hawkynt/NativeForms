using Hawkynt.NativeForms.Charting.Renderers;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The renderer of every <see cref="ChartType"/>: the built-in ones by a switch, more by
/// <see cref="Register(ChartRenderer)"/>. No reflection: a renderer is an instance someone constructed.
/// </summary>
public static class ChartRenderers {
  private static readonly Dictionary<ChartType, ChartRenderer> _registered = [];
  private static readonly Lock _lock = new();

  /// <summary>Makes <paramref name="renderer"/> draw its <see cref="ChartRenderer.ChartType"/>, replacing the built-in one.</summary>
  public static void Register(ChartRenderer renderer) {
    ArgumentNullException.ThrowIfNull(renderer);
    lock (_lock)
      _registered[renderer.ChartType] = renderer;
  }

  /// <summary>Makes <paramref name="renderer"/> draw <paramref name="type"/>, whichever type it names itself.</summary>
  public static void Register(ChartType type, ChartRenderer renderer) {
    ArgumentNullException.ThrowIfNull(renderer);
    lock (_lock)
      _registered[type] = renderer;
  }

  /// <summary>Removes a registered renderer, so the built-in one draws its type again.</summary>
  public static bool Unregister(ChartType type) {
    lock (_lock)
      return _registered.Remove(type);
  }

  /// <summary>The renderer of <paramref name="type"/>: a registered one, else the built-in one, else the line renderer.</summary>
  public static ChartRenderer Get(ChartType type) {
    if (_registered.Count > 0)
      lock (_lock)
        if (_registered.TryGetValue(type, out var registered))
          return registered;

    return BuiltInOrLine(type);
  }

  /// <summary>Whether a renderer, built in or registered, draws <paramref name="type"/>.</summary>
  public static bool IsSupported(ChartType type) {
    lock (_lock)
      if (_registered.ContainsKey(type))
        return true;

    return BuiltIn(type) is not null;
  }

  /// <summary>The toolkit's own renderer of <paramref name="type"/>, whatever is registered.</summary>
  internal static ChartRenderer BuiltInOrLine(ChartType type) => BuiltIn(type) ?? LineRenderer.Line;

  private static ChartRenderer? BuiltIn(ChartType type) => type switch {
    ChartType.Line => LineRenderer.Line,
    ChartType.Spline => LineRenderer.Spline,
    ChartType.Step => LineRenderer.Step,
    ChartType.Area => AreaRenderer.Area,
    ChartType.SplineArea => AreaRenderer.SplineArea,
    ChartType.StepArea => AreaRenderer.StepArea,
    ChartType.StackedArea => AreaRenderer.Stacked,
    ChartType.StackedArea100 => AreaRenderer.Stacked100,
    ChartType.Column => BarRenderer.Column,
    ChartType.Bar => BarRenderer.Bar,
    ChartType.StackedColumn => BarRenderer.StackedColumn,
    ChartType.StackedBar => BarRenderer.StackedBar,
    ChartType.StackedColumn100 => BarRenderer.StackedColumn100,
    ChartType.StackedBar100 => BarRenderer.StackedBar100,
    ChartType.Pie => PieRenderer.Pie,
    ChartType.Donut => PieRenderer.Donut,
    ChartType.Scatter => ScatterRenderer.Scatter,
    ChartType.Bubble => ScatterRenderer.Bubble,
    ChartType.Candlestick => FinancialRenderer.Candlestick,
    ChartType.OHLC => FinancialRenderer.Ohlc,
    ChartType.DivergingStackedBar => DivergingBarRenderer.StackedBar,
    ChartType.Lollipop => LollipopRenderer.Lollipop,
    ChartType.DotPlot => LollipopRenderer.DotPlot,
    ChartType.Dumbbell => DumbbellRenderer.Dumbbell,
    ChartType.Bullet => BulletRenderer.Bullet,
    ChartType.Radar => RadarRenderer.Radar,
    ChartType.PolarArea => PolarAreaRenderer.PolarArea,
    ChartType.Nightingale => PolarAreaRenderer.Nightingale,
    ChartType.RangePlot => RangePlotRenderer.RangePlot,
    ChartType.SmallMultiples => SmallMultiplesRenderer.SmallMultiples,
    ChartType.StreamGraph => StreamGraphRenderer.StreamGraph,
    ChartType.Sparkline => SparklineRenderer.Sparkline,
    ChartType.RangeArea => RangeAreaRenderer.RangeArea,
    ChartType.SplineRange => RangeAreaRenderer.SplineRange,
    ChartType.BumpArea => BumpAreaRenderer.BumpArea,
    ChartType.Barcode => BarcodeRenderer.Barcode,
    ChartType.SemiCircleDonut => RingRenderer.SemiCircleDonut,
    ChartType.NestedDonut => RingRenderer.NestedDonut,
    ChartType.Treemap => TreemapRenderer.Treemap,
    ChartType.CircularTreemap => TreemapRenderer.CircularTreemap,
    ChartType.ConvexTreemap => TreemapRenderer.ConvexTreemap,
    ChartType.Sunburst => PartitionRenderer.Sunburst,
    ChartType.Waffle => UnitRenderer.Waffle,
    ChartType.Icicle => PartitionRenderer.Icicle,
    ChartType.Mosaic => MosaicRenderer.Mosaic,
    ChartType.Marimekko => MosaicRenderer.Marimekko,
    ChartType.Parliament => UnitRenderer.Parliament,
    ChartType.Unit => UnitRenderer.Unit,
    ChartType.Histogram => HistogramRenderer.Histogram,
    ChartType.RadialHistogram => HistogramRenderer.RadialHistogram,
    ChartType.BoxPlot => BoxPlotRenderer.BoxPlot,
    ChartType.Violin => BoxPlotRenderer.Violin,
    ChartType.Density => DensityRenderer.Density,
    ChartType.Beeswarm => SwarmRenderer.Beeswarm,
    ChartType.StripPlot => SwarmRenderer.StripPlot,
    ChartType.JitterPlot => SwarmRenderer.JitterPlot,
    ChartType.Ridgeline => DensityRenderer.Ridgeline,
    ChartType.Horizon => HorizonRenderer.Horizon,
    ChartType.Cumulative => CumulativeRenderer.Cumulative,
    ChartType.PopulationPyramid => PopulationPyramidRenderer.PopulationPyramid,
    ChartType.OneDimensionalHeatmap => HeatStripRenderer.OneDimensionalHeatmap,
    ChartType.CategoricalScatter => CategoricalScatterRenderer.CategoricalScatter,
    ChartType.ConnectedScatter => ConnectedScatterRenderer.ConnectedScatter,
    ChartType.QuadrantChart => QuadrantRenderer.QuadrantChart,
    ChartType.Heatmap => HeatmapRenderer.Heatmap,
    ChartType.MatrixChart => HeatmapRenderer.MatrixChart,
    ChartType.Correlogram => CorrelogramRenderer.Correlogram,
    ChartType.ScatterMatrix => ScatterMatrixRenderer.ScatterMatrix,
    ChartType.Hexbin => HexbinRenderer.Hexbin,
    ChartType.Contour => ContourRenderer.Contour,
    ChartType.OrderedBar => OrderedBarRenderer.OrderedBar,
    ChartType.Slope => SlopeRenderer.Slope,
    ChartType.Bump => SlopeRenderer.Bump,
    ChartType.ParallelCoordinates => ParallelCoordinatesRenderer.ParallelCoordinates,
    ChartType.RadialBar => RadialBarRenderer.RadialBar,
    ChartType.TableHeatmap => TableRenderer.TableHeatmap,
    ChartType.TableChart => TableRenderer.TableChart,
    ChartType.Choropleth => ChoroplethRenderer.Choropleth,
    ChartType.GeographicHeatmap => GeographicHeatmapRenderer.GeographicHeatmap,
    ChartType.TileMap => TileMapRenderer.TileMap,
    ChartType.BubbleMap => PlaceMapRenderer.BubbleMap,
    ChartType.ConnectionMap => PlaceMapRenderer.ConnectionMap,
    ChartType.DotMap => PlaceMapRenderer.DotMap,
    ChartType.Timeline => TimelineRenderer.Timeline,
    ChartType.Gantt => GanttRenderer.Gantt,
    ChartType.CalendarHeatmap => CalendarHeatmapRenderer.CalendarHeatmap,
    ChartType.Seasonal => SeasonalRenderer.Seasonal,
    ChartType.Spiral => SpiralRenderer.Spiral,
    ChartType.Waterfall => WaterfallRenderer.Waterfall,
    ChartType.Kagi => KagiRenderer.Kagi,
    ChartType.Renko => BrickRenderer.Renko,
    ChartType.PointFigure => BrickRenderer.PointFigure,
    ChartType.Funnel => FunnelRenderer.Funnel,
    ChartType.Pyramid => FunnelRenderer.Pyramid,
    ChartType.Gauge => GaugeRenderer.Gauge,
    ChartType.CircularGauge => GaugeRenderer.CircularGauge,
    ChartType.WordCloud => WordCloudRenderer.WordCloud,
    ChartType.Pictogram => PictogramRenderer.Pictogram,
    ChartType.IconArray => PictogramRenderer.IconArray,
    ChartType.Venn => SetDiagramRenderer.Venn,
    ChartType.EulerDiagram => SetDiagramRenderer.EulerDiagram,
    ChartType.RangeColumn => BarRenderer.RangeColumn,
    ChartType.RangeBar => BarRenderer.RangeBar,
    ChartType.ThreeLineBreak => BrickRenderer.ThreeLineBreak,
    ChartType.ErrorBar => ErrorBarRenderer.ErrorBar,
    ChartType.Polar => PolarRenderer.Polar,
    _ => null,
  };
}
