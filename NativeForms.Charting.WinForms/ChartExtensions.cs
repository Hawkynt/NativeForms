using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>The members of <c>AdvancedChart</c> and <c>SimpleChart</c> the toolkit's <see cref="Chart"/> does not carry, under their names.</summary>
public static class ChartExtensions {
  extension(Chart chart) {
    #region Data of single chart types

    /// <summary>The price bars of <see cref="ChartType.Candlestick"/> and <see cref="ChartType.OHLC"/>; drawn instead of the series while there are any.</summary>
    public OHLCDataCollection OHLCData => ChartCompanion.Of(chart).OHLCData;

    /// <summary>The boxes of <see cref="ChartType.BoxPlot"/> and <see cref="ChartType.Violin"/>.</summary>
    public BoxPlotDataCollection BoxPlotData => ChartCompanion.Of(chart).BoxPlotData;

    /// <summary>The nodes of <see cref="ChartType.Treemap"/>, <see cref="ChartType.Sunburst"/> and <see cref="ChartType.Icicle"/>.</summary>
    public HierarchicalDataCollection HierarchicalData => ChartCompanion.Of(chart).HierarchicalData;

    /// <summary>The places of <see cref="ChartType.ConnectionMap"/>.</summary>
    public NetworkNodeCollection NetworkNodes => ChartCompanion.Of(chart).NetworkData.Nodes;

    /// <summary>The connections of <see cref="ChartType.ConnectionMap"/>.</summary>
    public NetworkEdgeCollection NetworkEdges => ChartCompanion.Of(chart).NetworkData.Edges;

    /// <summary>The places and connections of <see cref="ChartType.ConnectionMap"/>.</summary>
    public NetworkData NetworkData => ChartCompanion.Of(chart).NetworkData;

    /// <summary>The tasks of <see cref="ChartType.Gantt"/>.</summary>
    public GanttTaskCollection GanttTasks => ChartCompanion.Of(chart).GanttTasks;

    /// <summary>The events of <see cref="ChartType.Timeline"/>.</summary>
    public TimelineEventCollection TimelineEvents => ChartCompanion.Of(chart).TimelineEvents;

    /// <summary>The days of <see cref="ChartType.CalendarHeatmap"/>.</summary>
    public CalendarHeatmapCollection CalendarHeatmapData => ChartCompanion.Of(chart).CalendarHeatmapData;

    /// <summary>The stages of <see cref="ChartType.Funnel"/>.</summary>
    public FunnelStageCollection FunnelStages => ChartCompanion.Of(chart).FunnelStages;

    /// <summary>The zones of <see cref="ChartType.Gauge"/>.</summary>
    public GaugeZoneCollection GaugeZones => ChartCompanion.Of(chart).GaugeZones;

    /// <summary>The words of <see cref="ChartType.WordCloud"/>.</summary>
    public WordCloudCollection WordCloudData => ChartCompanion.Of(chart).WordCloudData;

    /// <summary>The cells of <see cref="ChartType.Heatmap"/>, <see cref="ChartType.MatrixChart"/> and <see cref="ChartType.Contour"/>.</summary>
    public HeatmapCellCollection HeatmapData => ChartCompanion.Of(chart).HeatmapData;

    /// <summary>The steps of <see cref="ChartType.Waterfall"/>.</summary>
    public WaterfallStepCollection WaterfallData => ChartCompanion.Of(chart).WaterfallData;

    /// <summary>The bars of <see cref="ChartType.RadialHistogram"/>.</summary>
    public HistogramBinCollection HistogramData => ChartCompanion.Of(chart).HistogramData;

    /// <summary>The bars of <see cref="ChartType.Bullet"/>, drawn while the chart has no series.</summary>
    public BulletDataCollection BulletData => ChartCompanion.Of(chart).BulletData;

    /// <summary>The ranges of <see cref="ChartType.RangePlot"/>.</summary>
    public RangePointCollection RangeData => ChartCompanion.Of(chart).RangeData;

    /// <summary>The values of <see cref="ChartType.Radar"/>, drawn while the chart has no series.</summary>
    public RadarPointCollection RadarData => ChartCompanion.Of(chart).RadarData;

    /// <summary>The regions of <see cref="ChartType.Choropleth"/>.</summary>
    public MapRegionCollection MapData => ChartCompanion.Of(chart).MapData;

    /// <summary>The circles of <see cref="ChartType.BubbleMap"/>.</summary>
    public BubbleMapPointCollection BubbleData => ChartCompanion.Of(chart).BubbleData;

    #endregion

    /// <summary>The renderer that draws this chart whatever its type; <see langword="null"/> takes the type's.</summary>
    public ChartRenderer? CustomRenderer {
      get => ChartCompanion.Of(chart).Renderer;
      set => ChartCompanion.Of(chart).Renderer = value;
    }

    /// <summary>The events of an <c>AdvancedChart</c> with their own arguments.</summary>
    public FrameworkChartEvents FrameworkEvents => ChartCompanion.Of(chart).Events;

    /// <summary>The colour behind the data.</summary>
    public Color PlotAreaBackground {
      get => chart.DefaultArea.BackColor;
      set => chart.DefaultArea.BackColor = value;
    }

    /// <summary>The colour of the frame around the data.</summary>
    public Color PlotAreaBorderColor {
      get => chart.DefaultArea.BorderColor;
      set => chart.DefaultArea.BorderColor = value;
    }

    /// <summary>The width of the frame around the data.</summary>
    public int PlotAreaBorderWidth {
      get => chart.DefaultArea.BorderWidth;
      set => chart.DefaultArea.BorderWidth = value;
    }

    /// <summary>Whether the wheel brings the data under the pointer closer.</summary>
    public bool EnableZoom {
      get => ChartCompanion.Of(chart).EnableZoom;
      set => ChartCompanion.Of(chart).EnableZoom = value;
    }

    /// <summary>Whether the data moves with the pointer while the left button is down.</summary>
    public bool EnablePan {
      get => ChartCompanion.Of(chart).EnablePan;
      set => ChartCompanion.Of(chart).EnablePan = value;
    }

    /// <summary>Shows all the data again.</summary>
    public void ResetZoom() => ChartCompanion.Of(chart).ResetZoom();

    /// <summary>The <c>AddSeries</c> of the original: adds a series drawn as <paramref name="type"/>, in the next colour of the palette, which its <see cref="ChartSeries.Color"/> says at once; returns it.</summary>
    public ChartSeries AddTypedSeries(string name, ChartType? type = null) {
      var series = new ChartSeries(name) { ChartType = type, Color = chart.PaletteColor(chart.Series.Count) };
      chart.Series.Add(series);
      return series;
    }

    /// <summary>Draws the chart again, in motion where <see cref="Chart.EnableAnimation"/> is on.</summary>
    public void Redraw() {
      chart.ModelChanged();
      chart.Refresh();
      chart.Animate();
    }

    #region SimpleChart

    /// <summary>The heading of the X axis.</summary>
    public string XAxisTitle {
      get => chart.XAxis.Title;
      set => chart.XAxis.Title = value;
    }

    /// <summary>The heading of the Y axis.</summary>
    public string YAxisTitle {
      get => chart.YAxis.Title;
      set => chart.YAxis.Title = value;
    }

    /// <summary>Where the legend is.</summary>
    public ChartDocking LegendPosition {
      get => chart.DefaultLegend.Position;
      set => chart.DefaultLegend.Position = value;
    }

    /// <summary>Whether both axes draw grid lines.</summary>
    public bool ShowGrid {
      get => chart.YAxis.MajorGrid.Enabled;
      set => chart.XAxis.MajorGrid.Enabled = chart.YAxis.MajorGrid.Enabled = value;
    }

    /// <summary>How the grid lines of both axes are drawn.</summary>
    public ChartGridLineStyle GridLineStyle {
      get => chart.YAxis.GridLineStyle;
      set => chart.XAxis.GridLineStyle = chart.YAxis.GridLineStyle = value;
    }

    /// <summary>The colour of the grid lines of both axes.</summary>
    public Color GridColor {
      get => chart.YAxis.MajorGrid.LineColor;
      set => chart.XAxis.MajorGrid.LineColor = chart.YAxis.MajorGrid.LineColor = value;
    }

    /// <summary>Whether the axes follow the data rather than <see cref="get_XAxisMin(Chart)"/> and its like.</summary>
    public bool AutoScale {
      get => ChartCompanion.Of(chart).AutoScale;
      set => ChartCompanion.Of(chart).AutoScale = value;
    }

    /// <summary>The lowest X value shown while <c>AutoScale</c> is off.</summary>
    public double XAxisMin {
      get => ChartCompanion.Of(chart).Ranges[0];
      set => ChartCompanion.Of(chart).SetRange(0, value);
    }

    /// <summary>The highest X value shown while <c>AutoScale</c> is off.</summary>
    public double XAxisMax {
      get => ChartCompanion.Of(chart).Ranges[1];
      set => ChartCompanion.Of(chart).SetRange(1, value);
    }

    /// <summary>The lowest Y value shown while <c>AutoScale</c> is off.</summary>
    public double YAxisMin {
      get => ChartCompanion.Of(chart).Ranges[2];
      set => ChartCompanion.Of(chart).SetRange(2, value);
    }

    /// <summary>The highest Y value shown while <c>AutoScale</c> is off.</summary>
    public double YAxisMax {
      get => ChartCompanion.Of(chart).Ranges[3];
      set => ChartCompanion.Of(chart).SetRange(3, value);
    }

    #endregion
  }

  extension(ChartAxis axis) {
    /// <summary>Whether the axis draws grid lines across the plot.</summary>
    public bool ShowGrid {
      get => axis.MajorGrid.Enabled;
      set => axis.MajorGrid.Enabled = value;
    }

    /// <summary>The colour of the grid lines.</summary>
    public Color GridColor {
      get => axis.MajorGrid.LineColor;
      set => axis.MajorGrid.LineColor = value;
    }

    /// <summary>How the grid lines are drawn.</summary>
    public ChartGridLineStyle GridLineStyle {
      get => axis.MajorGrid.LineDashStyle switch {
        ChartLineStyle.Solid => ChartGridLineStyle.Solid,
        ChartLineStyle.Dot => ChartGridLineStyle.Dotted,
        _ => ChartGridLineStyle.Dashed,
      };
      set => axis.MajorGrid.LineDashStyle = value switch {
        ChartGridLineStyle.Dashed => ChartLineStyle.Dash,
        ChartGridLineStyle.Dotted => ChartLineStyle.Dot,
        _ => ChartLineStyle.Solid,
      };
    }

    /// <summary>The font of the labels.</summary>
    public Font? LabelFont {
      get => axis.LabelStyle.Font;
      set => axis.LabelStyle.Font = value;
    }

    /// <summary>The colour of the labels.</summary>
    public Color LabelColor {
      get => axis.LabelStyle.ForeColor;
      set => axis.LabelStyle.ForeColor = value;
    }

    /// <summary>The format of the labels.</summary>
    public string? LabelFormat {
      get => axis.LabelStyle.Format;
      set => axis.LabelStyle.Format = value;
    }

    /// <summary><see cref="ChartIntervalElement.Interval"/> with <see langword="null"/> for one the chart chooses.</summary>
    public double? OptionalInterval {
      get => axis.Interval > 0 ? axis.Interval : null;
      set => axis.Interval = value ?? 0;
    }
  }

  extension(ChartPoint point) {
    /// <summary><see cref="ChartPoint.Color"/> with <see langword="null"/> for the series' colour.</summary>
    public Color? OptionalColor {
      get => point.Color.IsEmpty ? null : point.Color;
      set => point.Color = value ?? default;
    }
  }

  extension(ChartSeries series) {
    /// <summary>Adds a point that shows <paramref name="name"/> on the axis, in the legend of a pie and in its tip.</summary>
    public void AddNamedPoint(double x, double y, string? name = null) => series.Points.Add(new ChartPoint(x, y) { AxisLabel = name });

    /// <summary>How the series is drawn; never <see langword="null"/>, as a <c>SimpleChart</c> has it.</summary>
    public ChartType OwnChartType {
      get => series.ChartType ?? series.Chart?.ChartType ?? ChartType.Line;
      set => series.ChartType = value;
    }
  }
}

/// <summary>A point of a bubble chart whose <see cref="Size"/> has a name.</summary>
public class BubblePoint : ChartPoint {
  /// <summary>A bubble at 0 of size 1.</summary>
  public BubblePoint() : this(0, 0, 1) { }

  /// <summary>A bubble.</summary>
  public BubblePoint(double x, double y, double size, string? label = null) : base(x, y, size) => this.AxisLabel = label;

  /// <summary>How large the bubble is, against the others.</summary>
  public double Size {
    get => this.YValues.Length > 1 ? this.YValues[1] : 1;
    set => this.YValues = [this.Y, value];
  }

  /// <summary>A third coordinate; not drawn.</summary>
  public double? Z { get; set; }
}
