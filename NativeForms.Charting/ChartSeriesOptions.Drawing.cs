using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How the shape of a bar or column is shaded.</summary>
public enum ChartBarDrawingStyle : byte {
  /// <summary>Flat.</summary>
  Default,

  /// <summary>As a standing or lying cylinder.</summary>
  Cylinder,

  /// <summary>With a raised edge.</summary>
  Emboss,

  /// <summary>Light at the top, dark at the bottom.</summary>
  LightToDark,

  /// <summary>As a wedge with slanted sides.</summary>
  Wedge,
}

/// <summary>Where the value label of a point stands.</summary>
public enum ChartLabelPlacement : byte {
  /// <summary>Where the chart type puts it: over a point, beyond the end of a bar.</summary>
  Auto,

  /// <summary>Above the point.</summary>
  Top,

  /// <summary>Below the point.</summary>
  Bottom,

  /// <summary>Left of the point; at the start of a lying bar.</summary>
  Left,

  /// <summary>Right of the point; inside the end of a lying bar.</summary>
  Right,

  /// <summary>Above the point to the left.</summary>
  TopLeft,

  /// <summary>Above the point to the right.</summary>
  TopRight,

  /// <summary>Below the point to the left.</summary>
  BottomLeft,

  /// <summary>Below the point to the right.</summary>
  BottomRight,

  /// <summary>On the point; in the middle of a bar.</summary>
  Center,
}

/// <summary>Where the labels of a pie's slices stand.</summary>
public enum ChartPieLabelStyle : byte {
  /// <summary>In the slices.</summary>
  Inside,

  /// <summary>Beside the pie, joined to their slice by a line.</summary>
  Outside,

  /// <summary>Nowhere.</summary>
  Disabled,
}

/// <summary>How a pie or donut is shaded.</summary>
public enum ChartPieDrawingStyle : byte {
  /// <summary>Flat.</summary>
  Default,

  /// <summary>Darker towards its edge.</summary>
  SoftEdge,

  /// <summary>Hollow, lit from below.</summary>
  Concave,
}

/// <summary>How long error bars are.</summary>
public enum ChartErrorBarType : byte {
  /// <summary>As the points say, by their second and third value.</summary>
  None,

  /// <summary><see cref="ChartSeriesOptions.ErrorBarAmount"/>, 10 by default, to both sides.</summary>
  FixedValue,

  /// <summary><see cref="ChartSeriesOptions.ErrorBarAmount"/> percent of the value, 10 by default.</summary>
  Percentage,

  /// <summary>The standard deviation of the values, <see cref="ChartSeriesOptions.ErrorBarAmount"/> times.</summary>
  StandardDeviation,

  /// <summary>The standard error as DataVisualization works it out, <see cref="ChartSeriesOptions.ErrorBarAmount"/> times: half the root of the sum of squares over n(n − 1).</summary>
  StandardError,
}

/// <summary>Which halves of error bars show.</summary>
public enum ChartErrorBarStyle : byte {
  /// <summary>Both.</summary>
  Both,

  /// <summary>The one above the value.</summary>
  UpperError,

  /// <summary>The one below the value.</summary>
  LowerError,
}

/// <summary>How the names around a radar or polar chart stand.</summary>
public enum ChartCircularLabelsStyle : byte {
  /// <summary>Level, or along the spokes where there are more than 30.</summary>
  Auto,

  /// <summary>Level.</summary>
  Horizontal,

  /// <summary>Along the circle.</summary>
  Circular,

  /// <summary>Along the spokes.</summary>
  Radial,
}

/// <summary>What the values of a funnel or pyramid say.</summary>
public enum ChartStageLayout : byte {
  /// <summary>A funnel's width, each stage narrowing to the next, or a pyramid's heights from the top down; the names stand on the left.</summary>
  Narrowing,

  /// <summary>The height of the stages of a funnel that narrows evenly to its neck, or of a pyramid from its base up.</summary>
  Height,

  /// <summary>The width of a funnel at the ends of its stages, which are as high as the way between two points on the category axis: one stage less than points.</summary>
  Width,
}

/// <summary>The base of a funnel or pyramid in a 3-D area.</summary>
public enum ChartStageBase : byte {
  /// <summary>Round for a funnel, square for a pyramid.</summary>
  Auto,

  /// <summary>A circle.</summary>
  Round,

  /// <summary>A square with a corner in front.</summary>
  Square,
}

/// <summary>Where the value labels of a funnel or pyramid stand.</summary>
public enum ChartStageLabelStyle : byte {
  /// <summary>In a stage or, where it is too small, beside it; in a column with another <see cref="ChartSeriesOptions.StageLayout"/> than <see cref="ChartStageLayout.Narrowing"/>.</summary>
  Auto,

  /// <summary>In the stages.</summary>
  Inside,

  /// <summary>Beside the stages.</summary>
  Outside,

  /// <summary>Beside the plot below each other, joined to their stage by a line.</summary>
  OutsideInColumn,

  /// <summary>Nowhere.</summary>
  Disabled,
}

/// <summary>How a stock chart marks opening and closing prices.</summary>
public enum ChartOpenCloseStyle : byte {
  /// <summary>By a line to the left and one to the right.</summary>
  Line,

  /// <summary>By a triangle at the left and one at the right.</summary>
  Triangle,

  /// <summary>By a body as in a candlestick chart.</summary>
  Candlestick,
}

/// <summary>Which prices a stock chart marks.</summary>
public enum ChartOpenCloseMarks : byte {
  /// <summary>Both.</summary>
  Both,

  /// <summary>The opening one.</summary>
  Open,

  /// <summary>The closing one.</summary>
  Close,
}

/// <summary>A price of a point in a stock or candlestick chart, by its place among the point's values.</summary>
public enum ChartPriceValue : byte {
  /// <summary>The highest.</summary>
  High,

  /// <summary>The lowest.</summary>
  Low,

  /// <summary>The first.</summary>
  Open,

  /// <summary>The last.</summary>
  Close,
}

/// <summary>How the series of a radar are drawn.</summary>
public enum ChartRadarDrawingStyle : byte {
  /// <summary>Filled, with an outline.</summary>
  Area,

  /// <summary>Only the outline.</summary>
  Line,

  /// <summary>Only the markers.</summary>
  Marker,
}

/// <content>What DataVisualization sets through custom properties: shapes, slices, labels, bubbles, boxes.</content>
public sealed partial class ChartSeriesOptions {
  /// <summary>The share of a category's place its bars fill, 0 to 2.</summary>
  public double PointWidth {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? Renderers.BarRenderer.PointWidth : Math.Clamp(value, 0, 2));
  } = Renderers.BarRenderer.PointWidth;

  /// <summary>The width of a bar in pixels at 96 dpi; 0 (the default) follows <see cref="PointWidth"/>.</summary>
  public int PixelPointWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>The least width of a bar in pixels at 96 dpi.</summary>
  public int MinPixelPointWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>The greatest width of a bar in pixels at 96 dpi; 0 (the default) has no limit.</summary>
  public int MaxPixelPointWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>The depth of the points of a 3-D area in pixels at 96 dpi; 0 (the default) follows <see cref="ChartArea3DStyle.PointDepth"/>. The first series that has one counts for all.</summary>
  public int PixelPointDepth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>The gap between two rows of points in pixels at 96 dpi; 0 (the default) follows <see cref="ChartArea3DStyle.PointGapDepth"/>.</summary>
  public int PixelPointGapDepth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>Whether bars of several series stand side by side rather than behind each other; one series that says no is enough.</summary>
  public bool DrawSideBySide {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Stacked series of one group stand on each other, the groups beside each other.</summary>
  public string StackedGroupName {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>How bars and columns are shaded.</summary>
  public ChartBarDrawingStyle DrawingStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where value labels stand.</summary>
  public ChartLabelPlacement LabelPlacement {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How far a spline swings, 0 (straight) to 2.</summary>
  public double LineTension {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 0.5 : Math.Clamp(value, 0, 2));
  } = 0.5;

  /// <summary>Whether areas, ranges, radars and bubbles are filled in the full colour of the series, as in DataVisualization, instead of a translucent one.</summary>
  public bool SolidFill {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether an area shows a line from each point down to its base.</summary>
  public bool ShowMarkerLines {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where the first slice of a pie starts in degrees clockwise from the top.</summary>
  public double PieStartAngle {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? value % 360 : 0);
  } = 0;

  /// <summary>How a pie or donut is shaded.</summary>
  public ChartPieDrawingStyle PieDrawingStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where the labels of slices stand.</summary>
  public ChartPieLabelStyle PieLabelStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The lines to the labels beside a pie, funnel or pyramid; <see cref="Color.Empty"/> takes the text's colour.</summary>
  public Color PieLineColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The least size of a pie with labels beside it, 10 to 70 percent of the room.</summary>
  public double MinPieSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 30 : Math.Clamp(value, 10, 70));
  } = 30;

  /// <summary>The length of a label's line away from the pie in percent of its radius.</summary>
  public double LabelsRadialLineSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 1 : Math.Clamp(value, 0, 100));
  } = 1;

  /// <summary>The length of the level part of a label's line in percent of the radius.</summary>
  public double LabelsHorizontalLineSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 1 : Math.Clamp(value, 0, 100));
  } = 1;

  /// <summary>Whether every slice is pulled out of the pie.</summary>
  public bool Exploded {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Slices smaller than this are drawn as one, in percent of the total or, without <see cref="CollectedThresholdUsePercent"/>, as a value; 0 (the default) keeps them all.</summary>
  public double CollectedThreshold {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  } = 0;

  /// <summary>Whether <see cref="CollectedThreshold"/> is in percent.</summary>
  public bool CollectedThresholdUsePercent {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The colour of the collected slice; <see cref="Color.Empty"/> takes that of its first point.</summary>
  public Color CollectedColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The label of the collected slice; empty shows its value.</summary>
  public string CollectedLabel {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The collected slice's text in the legend.</summary>
  public string CollectedLegendText {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = "Other";

  /// <summary>The hover tip of the collected slice; empty shows its text and value.</summary>
  public string CollectedToolTip {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>Whether the collected slice is pulled out of the pie.</summary>
  public bool CollectedSliceExploded {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How a radar draws the series; a polar chart draws markers with <see cref="ChartRadarDrawingStyle.Marker"/> and an open line otherwise.</summary>
  public ChartRadarDrawingStyle RadarDrawingStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the web of a radar or polar chart has round rings or straight ones; <see langword="null"/> (the default) is straight for a radar, round for a polar chart.</summary>
  public bool? RoundWeb {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>What the values of a funnel or pyramid say.</summary>
  public ChartStageLayout StageLayout {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The space between the stages of a funnel or pyramid in percent of the plot's height; <see cref="double.NaN"/> (the default) takes two pixels, or none with a <see cref="StageLayout"/>.</summary>
  public double StageGap {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? value : Math.Clamp(value, 0, 100));
  } = double.NaN;

  /// <summary>The base of a funnel or pyramid in a 3-D area.</summary>
  public ChartStageBase StageBase {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How far a funnel or pyramid in a 3-D area is tilted, -10 to 10 degrees: above 0 its upper end shows, below 0 its lower one.</summary>
  public int StageTilt {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -10, 10));
  } = 5;

  /// <summary>The least height of a stage in percent of the total, with a <see cref="StageLayout"/>.</summary>
  public double MinStageHeight {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 100));
  }

  /// <summary>Whether the layers of a pyramid built from its base are weighed by the surface above them, as PyramidValueType=Surface does in DataVisualization.</summary>
  public bool WeighsBySurface {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where the labels of a funnel or pyramid stand.</summary>
  public ChartStageLabelStyle StageLabelStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether labels beside a funnel or pyramid stand on the left.</summary>
  public bool StageLabelsLeft {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where labels stand in their stage: <see cref="ChartLabelPlacement.Top"/>, <see cref="ChartLabelPlacement.Bottom"/>, else in the middle.</summary>
  public ChartLabelPlacement StageLabelAlignment {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How a stock chart marks opening and closing prices.</summary>
  public ChartOpenCloseStyle OpenCloseStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Which prices a stock chart marks.</summary>
  public ChartOpenCloseMarks OpenCloseMarks {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The price the labels of a stock or candlestick chart show; <see langword="null"/> (the default) is the first value, the highest price.</summary>
  public ChartPriceValue? LabelPrice {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The value of a point a rising column of a point and figure chart follows, counted from 0; -1 (the default) is <see cref="UsedYValue"/>.</summary>
  public int UsedHighValue {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>The value of a point a falling column of a point and figure chart follows, counted from 0; -1 (the default) is <see cref="UsedYValue"/>.</summary>
  public int UsedLowValue {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>Whether the crosses and circles of a point and figure chart are as wide as high; otherwise they fill their column.</summary>
  public bool ProportionalSymbols {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>How the names around a radar or polar chart stand.</summary>
  public ChartCircularLabelsStyle CircularLabelsStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The largest bubble's diameter in percent of the plot's shorter side.</summary>
  public double BubbleMaxSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 15 : Math.Clamp(value, 0, 100));
  } = 15;

  /// <summary>The smallest bubble's diameter in percent of the plot's shorter side.</summary>
  public double BubbleMinSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 100));
  } = 0;

  /// <summary>The size value the smallest bubble stands for; <see cref="double.NaN"/> (the default) is 0.</summary>
  public double BubbleScaleMin {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The size value the largest bubble stands for; <see cref="double.NaN"/> (the default) is the largest there is.</summary>
  public double BubbleScaleMax {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Whether a bubble's label shows its size instead of its value.</summary>
  public bool BubbleUseSizeForLabel {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether a box plot marks the average.</summary>
  public bool ShowAverage {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether a box plot marks the median.</summary>
  public bool ShowMedian {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether a box plot shows the values beyond its whiskers.</summary>
  public bool ShowUnusualValues {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The name of the series a box plot sums up, one or several separated by semicolons: each becomes a box.</summary>
  public string BoxPlotSeries {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>How many percent of the values lie below the box of <see cref="BoxPlotSeries"/>, and above it.</summary>
  public double BoxPlotPercentile {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 25 : Math.Clamp(value, 0, 50));
  } = 25;

  /// <summary>How many percent of the values lie below the lower whisker of <see cref="BoxPlotSeries"/>, and above the upper one.</summary>
  public double BoxPlotWhiskerPercentile {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 10 : Math.Clamp(value, 0, 50));
  } = 10;

  /// <summary>The name of the series error bars take their values, places and axes from; <c>"Name:Y2"</c> takes its second values.</summary>
  public string ErrorBarSeries {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>How long error bars are; <see langword="null"/> (the default) is the standard error with an <see cref="ErrorBarSeries"/> and the points' own values without.</summary>
  public ChartErrorBarType? ErrorBarType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The amount or factor of <see cref="ErrorBarType"/>; <see cref="double.NaN"/> (the default) takes the one of the type.</summary>
  public double ErrorBarAmount {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Which halves of error bars show.</summary>
  public ChartErrorBarStyle ErrorBarStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The marker at the value of error bars, in the size and colour of the points' markers.</summary>
  public ChartMarkerStyle ErrorBarCenterMarkerStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether a line as wide as the caps marks the value of error bars.</summary>
  public bool ErrorBarCenterLine {
    get => field;
    set => this.Set(ref field, value);
  }
}
