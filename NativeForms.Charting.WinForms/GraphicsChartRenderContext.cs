using System.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>What a <see cref="GraphicsChartRenderer"/> draws with: the surface, the plot, the ranges and the series, as an <c>AdvancedChart</c> gave them.</summary>
public class GraphicsChartRenderContext {
  /// <summary>The surface, clipped to <see cref="PlotArea"/>.</summary>
  public Graphics Graphics { get; set; } = null!;

  /// <summary>The chart.</summary>
  public Chart Chart { get; set; } = null!;

  /// <summary>The whole chart.</summary>
  public RectangleF TotalBounds { get; set; }

  /// <summary>Where the data goes.</summary>
  public RectangleF PlotArea { get; set; }

  /// <summary>The X axis.</summary>
  public ChartAxis XAxis { get; set; } = null!;

  /// <summary>The Y axis on the left.</summary>
  public ChartAxis YAxis { get; set; } = null!;

  /// <summary>The Y axis on the right.</summary>
  public ChartAxis Y2Axis { get; set; } = null!;

  /// <summary>The lowest X value shown.</summary>
  public double XMin { get; set; }

  /// <summary>The highest X value shown.</summary>
  public double XMax { get; set; }

  /// <summary>The lowest Y value shown.</summary>
  public double YMin { get; set; }

  /// <summary>The highest Y value shown.</summary>
  public double YMax { get; set; }

  /// <summary>The lowest value shown on the right axis.</summary>
  public double Y2Min { get; set; }

  /// <summary>The highest value shown on the right axis.</summary>
  public double Y2Max { get; set; }

  /// <summary>The visible series.</summary>
  public IList<ChartSeries> Series { get; set; } = [];

  /// <summary>Where the data was drawn, by <see cref="RegisterHitTestRect"/>.</summary>
  public Dictionary<object, RectangleF> HitTestRects { get; } = [];

  /// <summary>The index of the series the pointer rests on.</summary>
  public int? HighlightedSeriesIndex { get; set; }

  /// <summary>The index of the point to bring forward, for renderers that set it themselves.</summary>
  public int? HighlightedPointIndex { get; set; }

  /// <summary>Whether data labels are wanted.</summary>
  public bool ShowDataLabels { get; set; }

  /// <summary>Where data labels go.</summary>
  public ChartDataLabelPosition DataLabelPosition { get; set; }

  /// <summary>How far the data is on its way, 0 to 1.</summary>
  public double AnimationProgress { get; set; } = 1;

  /// <summary>Says where a data point was drawn, so that it can be hovered and clicked.</summary>
  public void RegisterHitTestRect(object dataPoint, RectangleF rect) => this.HitTestRects[dataPoint] = rect;

  /// <summary>What a built-in renderer put into <see cref="HitTestRects"/>, which its own hit test knows better.</summary>
  internal Dictionary<object, RectangleF>? Known { get; set; }

  /// <summary>The toolkit's own context, for the renderers that hand over to it.</summary>
  internal ChartRenderContext Toolkit { get; init; } = null!;
}
