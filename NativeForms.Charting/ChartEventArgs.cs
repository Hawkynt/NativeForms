using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The surface of <see cref="Chart.PrePaint"/> and <see cref="Chart.PostPaint"/>. One instance per chart, reused by every paint.</summary>
public sealed class ChartPaintEventArgs : EventArgs {
  internal ChartPaintEventArgs(Chart chart) => this.Chart = chart;

  /// <summary>The chart being painted.</summary>
  public Chart Chart { get; }

  /// <summary>The surface to draw on.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>Where <see cref="ChartElement"/> is, in pixels: the client rectangle for the chart, the plot for an area and a series.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>
  /// What was painted or is about to be: a <see cref="ChartArea"/>, <see cref="ChartSeries"/>, <see cref="ChartLegend"/>, <see cref="LegendCell"/>,
  /// <see cref="ChartTitle"/> or, first and last, the <see cref="Chart"/> itself.
  /// </summary>
  public object ChartElement { get; private set; } = null!;

  /// <summary>Where <see cref="ChartElement"/> is, in percent of the chart; the plot for an area and a series.</summary>
  public ChartElementPosition Position => new(this.Bounds.X * 100f / this.Chart.Extent.Width, this.Bounds.Y * 100f / this.Chart.Extent.Height,
    this.Bounds.Width * 100f / this.Chart.Extent.Width, this.Bounds.Height * 100f / this.Chart.Extent.Height);

  /// <summary>The surface with conversions between pixels, percent of the chart and values of an axis.</summary>
  public ChartGraphics ChartGraphics => field ??= new(this);

  internal ChartPaintEventArgs Reset(IGraphics graphics, object element, Rectangle bounds) {
    this.ChartElement = element;
    this.Graphics = graphics;
    this.Bounds = bounds;
    return this;
  }
}

/// <summary>A point of a series that was clicked or hovered.</summary>
public sealed class ChartPointEventArgs(ChartSeries series, int seriesIndex, int pointIndex, Point location, MouseButtons button) : EventArgs {
  /// <summary>The series.</summary>
  public ChartSeries Series { get; } = series;

  /// <summary>The series' index in <see cref="Chart.Series"/>.</summary>
  public int SeriesIndex { get; } = seriesIndex;

  /// <summary>The point's index in its series.</summary>
  public int PointIndex { get; } = pointIndex;

  /// <summary>The point.</summary>
  public ChartPoint DataPoint => this.Series.Points[this.PointIndex];

  /// <summary>Where the pointer was, in the chart's coordinates.</summary>
  public Point Location { get; } = location;

  /// <summary>The button pressed, for a click.</summary>
  public MouseButtons Button { get; } = button;
}

/// <summary>The text of a tip that is about to show for what the pointer rests on; <see cref="Text"/> may change it.</summary>
public sealed class ChartToolTipEventArgs(int x, int y, string text, ChartHitTestResult result) : EventArgs {
  /// <summary>Where the pointer is, from the left of the chart.</summary>
  public int X { get; } = x;

  /// <summary>Where the pointer is, from the top of the chart.</summary>
  public int Y { get; } = y;

  /// <summary>What the pointer rests on.</summary>
  public ChartHitTestResult HitTestResult { get; } = result;

  /// <summary>The tip; empty shows none.</summary>
  public string Text { get; set; } = text;
}

/// <summary>A legend item that was clicked.</summary>
public sealed class ChartLegendItemEventArgs(LegendItem item) : EventArgs {
  /// <summary>The item.</summary>
  public LegendItem Item { get; } = item;

  /// <summary>Set to keep the chart from toggling what the item stands for.</summary>
  public bool Handled { get; set; }
}

/// <summary>The points that are selected after a change of the selection.</summary>
public class ChartSelectionEventArgs(IList<ChartPoint> selectedPoints) : EventArgs {
  /// <summary>The selected points, in no particular order.</summary>
  public IList<ChartPoint> SelectedPoints { get; } = selectedPoints;
}

/// <summary>How far a zoom brought the data closer.</summary>
public class ChartZoomEventArgs(double xZoomFactor, double yZoomFactor) : EventArgs {
  /// <summary>How many times the whole range of X values is wider than the one shown.</summary>
  public double XZoomFactor { get; } = xZoomFactor;

  /// <summary>How many times the whole range of Y values is higher than the one shown.</summary>
  public double YZoomFactor { get; } = yZoomFactor;
}
