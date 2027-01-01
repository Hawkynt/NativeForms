// The renderers of System.Windows.Forms.Charting.Renderers by their names, each the toolkit's renderer of its type.

using System.Drawing;

namespace Hawkynt.NativeForms.Charting.WinForms.Renderers;

/// <summary>Draws <see cref="ChartType.Area"/>.</summary>
public class AreaChartRenderer() : BuiltInRenderer(ChartType.Area);

/// <summary>Draws <see cref="ChartType.StackedArea"/>, or <see cref="ChartType.StackedArea100"/> as shares.</summary>
public class StackedAreaRenderer(bool percentage = false) : BuiltInRenderer(percentage ? ChartType.StackedArea100 : ChartType.StackedArea);

/// <summary>Draws <see cref="ChartType.StepArea"/>.</summary>
public class StepAreaRenderer() : BuiltInRenderer(ChartType.StepArea);

/// <summary>Draws <see cref="ChartType.RangeArea"/>.</summary>
public class RangeAreaRenderer() : BuiltInRenderer(ChartType.RangeArea);

/// <summary>Draws <see cref="ChartType.StreamGraph"/>.</summary>
public class StreamGraphRenderer() : BuiltInRenderer(ChartType.StreamGraph);

/// <summary>Draws <see cref="ChartType.Sparkline"/>.</summary>
public class SparklineRenderer() : BuiltInRenderer(ChartType.Sparkline);

/// <summary>Draws <see cref="ChartType.BumpArea"/>.</summary>
public class BumpAreaRenderer() : BuiltInRenderer(ChartType.BumpArea);

/// <summary>Draws <see cref="ChartType.Barcode"/>.</summary>
public class BarcodeChartRenderer() : BuiltInRenderer(ChartType.Barcode);

/// <summary>Draws <see cref="ChartType.Bar"/>.</summary>
public class BarChartRenderer() : BuiltInRenderer(ChartType.Bar);

/// <summary>Draws <see cref="ChartType.Column"/>.</summary>
public class ColumnChartRenderer() : BuiltInRenderer(ChartType.Column);

/// <summary>Draws <see cref="ChartType.Bar"/>.</summary>
public class GroupedBarRenderer() : BuiltInRenderer(ChartType.Bar);

/// <summary>Draws <see cref="ChartType.Column"/>.</summary>
public class GroupedColumnRenderer() : BuiltInRenderer(ChartType.Column);

/// <summary>Draws <see cref="ChartType.StackedBar"/>, or <see cref="ChartType.StackedBar100"/> as shares.</summary>
public class StackedBarRenderer(bool percentage = false) : BuiltInRenderer(percentage ? ChartType.StackedBar100 : ChartType.StackedBar);

/// <summary>Draws <see cref="ChartType.StackedColumn"/>, or <see cref="ChartType.StackedColumn100"/> as shares.</summary>
public class StackedColumnRenderer(bool percentage = false) : BuiltInRenderer(percentage ? ChartType.StackedColumn100 : ChartType.StackedColumn);

/// <summary>Draws <see cref="ChartType.Lollipop"/>.</summary>
public class LollipopChartRenderer() : BuiltInRenderer(ChartType.Lollipop);

/// <summary>Draws <see cref="ChartType.DotPlot"/>.</summary>
public class DotPlotRenderer() : BuiltInRenderer(ChartType.DotPlot);

/// <summary>Draws <see cref="ChartType.DivergingStackedBar"/>.</summary>
public class DivergingStackedBarRenderer() : BuiltInRenderer(ChartType.DivergingStackedBar);

/// <summary>Draws <see cref="ChartType.Dumbbell"/>.</summary>
public class DumbbellChartRenderer() : BuiltInRenderer(ChartType.Dumbbell);

/// <summary>Draws <see cref="ChartType.Histogram"/>.</summary>
public class HistogramRenderer() : BuiltInRenderer(ChartType.Histogram);

/// <summary>Draws <see cref="ChartType.BoxPlot"/>.</summary>
public class BoxPlotRenderer() : BuiltInRenderer(ChartType.BoxPlot);

/// <summary>Draws <see cref="ChartType.Violin"/>.</summary>
public class ViolinPlotRenderer() : BuiltInRenderer(ChartType.Violin);

/// <summary>Draws <see cref="ChartType.Density"/>.</summary>
public class DensityPlotRenderer() : BuiltInRenderer(ChartType.Density);

/// <summary>Draws <see cref="ChartType.StripPlot"/>.</summary>
public class StripPlotRenderer() : BuiltInRenderer(ChartType.StripPlot);

/// <summary>Draws <see cref="ChartType.Beeswarm"/>.</summary>
public class BeeswarmRenderer() : BuiltInRenderer(ChartType.Beeswarm);

/// <summary>Draws <see cref="ChartType.Ridgeline"/>.</summary>
public class RidgelineRenderer() : BuiltInRenderer(ChartType.Ridgeline);

/// <summary>Draws <see cref="ChartType.Cumulative"/>.</summary>
public class CumulativeRenderer() : BuiltInRenderer(ChartType.Cumulative);

/// <summary>Draws <see cref="ChartType.PopulationPyramid"/>.</summary>
public class PopulationPyramidRenderer() : BuiltInRenderer(ChartType.PopulationPyramid);

/// <summary>Draws <see cref="ChartType.RadialHistogram"/>.</summary>
public class RadialHistogramRenderer() : BuiltInRenderer(ChartType.RadialHistogram);

/// <summary>Draws <see cref="ChartType.JitterPlot"/>.</summary>
public class JitterPlotRenderer() : BuiltInRenderer(ChartType.JitterPlot);

/// <summary>Draws <see cref="ChartType.Horizon"/>.</summary>
public class HorizonChartRenderer() : BuiltInRenderer(ChartType.Horizon);

/// <summary>Draws <see cref="ChartType.OneDimensionalHeatmap"/>.</summary>
public class OneDimensionalHeatmapRenderer() : BuiltInRenderer(ChartType.OneDimensionalHeatmap);

/// <summary>Draws <see cref="ChartType.Candlestick"/>.</summary>
public class CandlestickRenderer() : BuiltInRenderer(ChartType.Candlestick);

/// <summary>Draws <see cref="ChartType.OHLC"/>.</summary>
public class OHLCRenderer() : BuiltInRenderer(ChartType.OHLC);

/// <summary>Draws <see cref="ChartType.Waterfall"/>.</summary>
public class WaterfallChartRenderer() : BuiltInRenderer(ChartType.Waterfall);

/// <summary>Draws <see cref="ChartType.Kagi"/>.</summary>
public class KagiChartRenderer() : BuiltInRenderer(ChartType.Kagi) {
  /// <summary>How many percent the price must turn by.</summary>
  public double ReversalAmount { get; set; } = 4.0;

  internal override void Prepare(ChartSeries series) {
    series.Options.ReversalAmount = this.ReversalAmount;
  }
}

/// <summary>Draws <see cref="ChartType.Renko"/>.</summary>
public class RenkoChartRenderer() : BuiltInRenderer(ChartType.Renko) {
  /// <summary>How much a brick stands for; 0 lets the chart choose.</summary>
  public double BrickSize { get; set; }

  internal override void Prepare(ChartSeries series) {
    series.Options.BoxSize = this.BrickSize;
  }
}

/// <summary>Draws <see cref="ChartType.PointFigure"/>.</summary>
public class PointFigureRenderer() : BuiltInRenderer(ChartType.PointFigure) {
  /// <summary>How much a mark stands for; 0 lets the chart choose.</summary>
  public double BoxSize { get; set; }

  /// <summary>By how many marks the price must turn.</summary>
  public int ReversalBoxes { get; set; } = 3;

  internal override void Prepare(ChartSeries series) {
    series.Options.BoxSize = this.BoxSize;
    series.Options.ReversalAmount = this.ReversalBoxes;
  }
}

/// <summary>Draws <see cref="ChartType.Choropleth"/>.</summary>
public class ChoroplethRenderer() : BuiltInRenderer(ChartType.Choropleth);

/// <summary>Draws <see cref="ChartType.GeographicHeatmap"/>.</summary>
public class GeographicHeatmapRenderer() : BuiltInRenderer(ChartType.GeographicHeatmap);

/// <summary>Draws <see cref="ChartType.TileMap"/>.</summary>
public class TileMapRenderer() : BuiltInRenderer(ChartType.TileMap);

/// <summary>Draws <see cref="ChartType.BubbleMap"/>.</summary>
public class BubbleMapRenderer() : BuiltInRenderer(ChartType.BubbleMap);

/// <summary>Draws <see cref="ChartType.ConnectionMap"/>.</summary>
public class ConnectionMapRenderer() : BuiltInRenderer(ChartType.ConnectionMap);

/// <summary>Draws <see cref="ChartType.DotMap"/>.</summary>
public class DotMapRenderer() : BuiltInRenderer(ChartType.DotMap);

/// <summary>Draws <see cref="ChartType.Line"/>.</summary>
public class LineChartRenderer() : BuiltInRenderer(ChartType.Line);

/// <summary>Draws <see cref="ChartType.Spline"/>.</summary>
public class SplineChartRenderer() : BuiltInRenderer(ChartType.Spline);

/// <summary>Draws <see cref="ChartType.Step"/>.</summary>
public class StepChartRenderer() : BuiltInRenderer(ChartType.Step);

/// <summary>Draws <see cref="ChartType.Pie"/>.</summary>
public class PieChartRenderer() : BuiltInRenderer(ChartType.Pie);

/// <summary>Draws <see cref="ChartType.Donut"/>.</summary>
public class DonutChartRenderer(float holeRatio = 0.5f) : BuiltInRenderer(ChartType.Donut) {
  internal override void Prepare(ChartSeries series) => series.Options.HoleRatio = holeRatio;
}

/// <summary>Draws <see cref="ChartType.NestedDonut"/>.</summary>
public class NestedDonutRenderer() : BuiltInRenderer(ChartType.NestedDonut);

/// <summary>Draws <see cref="ChartType.SemiCircleDonut"/>.</summary>
public class SemiCircleDonutRenderer() : BuiltInRenderer(ChartType.SemiCircleDonut);

/// <summary>Draws <see cref="ChartType.Radar"/>.</summary>
public class RadarChartRenderer() : BuiltInRenderer(ChartType.Radar);

/// <summary>Draws <see cref="ChartType.PolarArea"/>.</summary>
public class PolarAreaRenderer() : BuiltInRenderer(ChartType.PolarArea);

/// <summary>Draws <see cref="ChartType.Bullet"/>.</summary>
public class BulletChartRenderer() : BuiltInRenderer(ChartType.Bullet);

/// <summary>Draws <see cref="ChartType.Nightingale"/>.</summary>
public class NightingaleChartRenderer() : BuiltInRenderer(ChartType.Nightingale);

/// <summary>Draws <see cref="ChartType.RangePlot"/>.</summary>
public class RangePlotRenderer() : BuiltInRenderer(ChartType.RangePlot);

/// <summary>Draws <see cref="ChartType.SmallMultiples"/>.</summary>
public class SmallMultiplesRenderer() : BuiltInRenderer(ChartType.SmallMultiples);

/// <summary>Draws <see cref="ChartType.Slope"/>.</summary>
public class SlopeChartRenderer() : BuiltInRenderer(ChartType.Slope);

/// <summary>Draws <see cref="ChartType.Bump"/>.</summary>
public class BumpChartRenderer() : BuiltInRenderer(ChartType.Bump);

/// <summary>Draws <see cref="ChartType.ParallelCoordinates"/>.</summary>
public class ParallelCoordinatesRenderer() : BuiltInRenderer(ChartType.ParallelCoordinates);

/// <summary>Draws <see cref="ChartType.RadialBar"/>.</summary>
public class RadialBarRenderer() : BuiltInRenderer(ChartType.RadialBar);

/// <summary>Draws <see cref="ChartType.OrderedBar"/>.</summary>
public class OrderedBarRenderer() : BuiltInRenderer(ChartType.OrderedBar);

/// <summary>Draws <see cref="ChartType.TableHeatmap"/>.</summary>
public class TableHeatmapRenderer() : BuiltInRenderer(ChartType.TableHeatmap) {
  /// <summary>The colour of the lowest value.</summary>
  public Color LowColor { get; set; } = Color.FromArgb(255, 255, 255);

  /// <summary>The colour of the highest value.</summary>
  public Color HighColor { get; set; } = Color.FromArgb(52, 152, 219);

  internal override void Prepare(ChartSeries series) {
    series.Options.LowColor = this.LowColor;
    series.EffectiveColor = this.HighColor;
  }
}

/// <summary>Draws <see cref="ChartType.TableChart"/>.</summary>
public class TableChartRenderer() : BuiltInRenderer(ChartType.TableChart);

/// <summary>Draws <see cref="ChartType.Scatter"/>.</summary>
public class ScatterChartRenderer() : BuiltInRenderer(ChartType.Scatter);

/// <summary>Draws <see cref="ChartType.Bubble"/>.</summary>
public class BubbleChartRenderer() : BuiltInRenderer(ChartType.Bubble);

/// <summary>Draws <see cref="ChartType.ConnectedScatter"/>.</summary>
public class ConnectedScatterRenderer() : BuiltInRenderer(ChartType.ConnectedScatter);

/// <summary>Draws <see cref="ChartType.CategoricalScatter"/>.</summary>
public class CategoricalScatterRenderer() : BuiltInRenderer(ChartType.CategoricalScatter);

/// <summary>Draws <see cref="ChartType.Correlogram"/>.</summary>
public class CorrelogramRenderer() : BuiltInRenderer(ChartType.Correlogram);

/// <summary>Draws <see cref="ChartType.ScatterMatrix"/>.</summary>
public class ScatterMatrixRenderer() : BuiltInRenderer(ChartType.ScatterMatrix);

/// <summary>Draws <see cref="ChartType.Hexbin"/>.</summary>
public class HexbinRenderer() : BuiltInRenderer(ChartType.Hexbin);

/// <summary>Draws <see cref="ChartType.Contour"/>.</summary>
public class ContourPlotRenderer() : BuiltInRenderer(ChartType.Contour);

/// <summary>Draws <see cref="ChartType.QuadrantChart"/>.</summary>
public class QuadrantChartRenderer() : BuiltInRenderer(ChartType.QuadrantChart);

/// <summary>Draws <see cref="ChartType.MatrixChart"/>.</summary>
public class MatrixChartRenderer() : BuiltInRenderer(ChartType.MatrixChart);

/// <summary>Draws <see cref="ChartType.Funnel"/>.</summary>
public class FunnelChartRenderer() : BuiltInRenderer(ChartType.Funnel);

/// <summary>Draws <see cref="ChartType.Pyramid"/>.</summary>
public class PyramidChartRenderer() : BuiltInRenderer(ChartType.Pyramid);

/// <summary>Draws <see cref="ChartType.Gauge"/>.</summary>
public class GaugeChartRenderer() : BuiltInRenderer(ChartType.Gauge);

/// <summary>Draws <see cref="ChartType.Treemap"/>.</summary>
public class TreemapRenderer() : BuiltInRenderer(ChartType.Treemap);

/// <summary>Draws <see cref="ChartType.Sunburst"/>.</summary>
public class SunburstRenderer() : BuiltInRenderer(ChartType.Sunburst);

/// <summary>Draws <see cref="ChartType.Heatmap"/>.</summary>
public class HeatmapRenderer() : BuiltInRenderer(ChartType.Heatmap) {
  /// <summary>The colour of the lowest value.</summary>
  public Color LowColor { get; set; } = Color.FromArgb(255, 255, 255);

  /// <summary>The colour of the highest value.</summary>
  public Color HighColor { get; set; } = Color.FromArgb(231, 76, 60);

  internal override void Prepare(ChartSeries series) {
    series.Options.LowColor = this.LowColor;
    series.EffectiveColor = this.HighColor;
  }
}

/// <summary>Draws <see cref="ChartType.WordCloud"/>.</summary>
public class WordCloudRenderer() : BuiltInRenderer(ChartType.WordCloud) {
  /// <summary>The size of the least word, in points.</summary>
  public float MinFontSize { get; set; } = 10;

  /// <summary>The size of the first word, in points.</summary>
  public float MaxFontSize { get; set; } = 60;

  internal override void Prepare(ChartSeries series) {
    series.Options.MinFontSize = this.MinFontSize;
    series.Options.MaxFontSize = this.MaxFontSize;
  }
}

/// <summary>Draws <see cref="ChartType.Venn"/>.</summary>
public class VennDiagramRenderer() : BuiltInRenderer(ChartType.Venn);

/// <summary>Draws <see cref="ChartType.IconArray"/>.</summary>
public class IconArrayRenderer() : BuiltInRenderer(ChartType.IconArray) {
  /// <summary>How many icons stand in a row.</summary>
  public int IconsPerRow { get; set; } = 10;

  internal override void Prepare(ChartSeries series) {
    series.Options.Columns = this.IconsPerRow;
  }
}

/// <summary>Draws <see cref="ChartType.Waffle"/>.</summary>
public class WaffleChartRenderer() : BuiltInRenderer(ChartType.Waffle) {
  /// <summary>How many squares stand in a row.</summary>
  public int GridSize { get; set; } = 10;

  internal override void Prepare(ChartSeries series) {
    series.Options.Columns = this.GridSize;
  }
}

/// <summary>Draws <see cref="ChartType.Icicle"/>.</summary>
public class IcicleChartRenderer() : BuiltInRenderer(ChartType.Icicle);

/// <summary>Draws <see cref="ChartType.Mosaic"/>.</summary>
public class MosaicChartRenderer() : BuiltInRenderer(ChartType.Mosaic);

/// <summary>Draws <see cref="ChartType.Parliament"/>.</summary>
public class ParliamentChartRenderer() : BuiltInRenderer(ChartType.Parliament);

/// <summary>Draws <see cref="ChartType.Unit"/>.</summary>
public class UnitChartRenderer() : BuiltInRenderer(ChartType.Unit) {
  /// <summary>How many units stand in a row.</summary>
  public int UnitsPerRow { get; set; } = 10;

  internal override void Prepare(ChartSeries series) {
    series.Options.Columns = this.UnitsPerRow;
  }
}

/// <summary>Draws <see cref="ChartType.Pictogram"/>.</summary>
public class PictogramRenderer() : BuiltInRenderer(ChartType.Pictogram) {
  /// <summary>How many icons the largest value has.</summary>
  public int IconsPerRow { get; set; } = 5;

  internal override void Prepare(ChartSeries series) {
    series.Options.Columns = this.IconsPerRow;
  }
}

/// <summary>Draws <see cref="ChartType.CircularTreemap"/>.</summary>
public class CircularTreemapRenderer() : BuiltInRenderer(ChartType.CircularTreemap);

/// <summary>Draws <see cref="ChartType.ConvexTreemap"/>.</summary>
public class ConvexTreemapRenderer() : BuiltInRenderer(ChartType.ConvexTreemap);

/// <summary>Draws <see cref="ChartType.CircularGauge"/>.</summary>
public class CircularGaugeRenderer() : BuiltInRenderer(ChartType.CircularGauge);

/// <summary>Draws <see cref="ChartType.EulerDiagram"/>.</summary>
public class EulerDiagramRenderer() : BuiltInRenderer(ChartType.EulerDiagram);

/// <summary>Draws <see cref="ChartType.Gantt"/>.</summary>
public class GanttChartRenderer() : BuiltInRenderer(ChartType.Gantt);

/// <summary>Draws <see cref="ChartType.CalendarHeatmap"/>.</summary>
public class CalendarHeatmapRenderer() : BuiltInRenderer(ChartType.CalendarHeatmap) {
  /// <summary>The colour of the lowest value.</summary>
  public Color LowColor { get; set; } = Color.FromArgb(238, 238, 238);

  /// <summary>The colour of the highest value.</summary>
  public Color HighColor { get; set; } = Color.FromArgb(39, 174, 96);

  internal override void Prepare(ChartSeries series) {
    series.Options.LowColor = this.LowColor;
    series.EffectiveColor = this.HighColor;
  }
}

/// <summary>Draws <see cref="ChartType.Timeline"/>.</summary>
public class TimelineChartRenderer() : BuiltInRenderer(ChartType.Timeline);

/// <summary>Draws <see cref="ChartType.Seasonal"/>.</summary>
public class SeasonalChartRenderer() : BuiltInRenderer(ChartType.Seasonal) {
  /// <summary>What the seasons are.</summary>
  public SeasonalPeriod Period { get; set; } = SeasonalPeriod.Monthly;

  internal override void Prepare(ChartSeries series) {
    series.Options.Period = this.Period;
  }
}

/// <summary>Draws <see cref="ChartType.Spiral"/>.</summary>
public class SpiralPlotRenderer() : BuiltInRenderer(ChartType.Spiral) {
  /// <summary>How often the spiral goes around.</summary>
  public int Turns { get; set; } = 3;

  internal override void Prepare(ChartSeries series) {
    series.Options.Turns = this.Turns;
  }
}
