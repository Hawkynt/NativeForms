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

  /// <summary>The chart's client rectangle.</summary>
  public Rectangle Bounds { get; private set; }

  internal ChartPaintEventArgs Reset(IGraphics graphics, Rectangle bounds) {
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

/// <summary>A legend item that was clicked.</summary>
public sealed class ChartLegendItemEventArgs(LegendItem item) : EventArgs {
  /// <summary>The item.</summary>
  public LegendItem Item { get; } = item;

  /// <summary>Set to keep the chart from toggling what the item stands for.</summary>
  public bool Handled { get; set; }
}
