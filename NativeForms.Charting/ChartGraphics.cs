using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The surface a chart is being painted on, with the conversions between pixels and the percent of the chart that
/// <see cref="ChartElementPosition"/> and <see cref="ChartAxis.ValueToPosition(double)"/> use.
/// </summary>
public sealed class ChartGraphics {
  private readonly ChartPaintEventArgs _paint;

  internal ChartGraphics(ChartPaintEventArgs paint) => _paint = paint;

  /// <summary>The surface to draw on, in pixels.</summary>
  public IGraphics Graphics => _paint.Graphics;

  private Size Extent => _paint.Chart.Extent;

  /// <summary>A place in pixels, in percent of the chart.</summary>
  public PointF GetRelativePoint(PointF point) => new(point.X * 100 / this.Extent.Width, point.Y * 100 / this.Extent.Height);

  /// <summary>A size in pixels, in percent of the chart.</summary>
  public SizeF GetRelativeSize(SizeF size) => new(size.Width * 100 / this.Extent.Width, size.Height * 100 / this.Extent.Height);

  /// <summary>A rectangle in pixels, in percent of the chart.</summary>
  public RectangleF GetRelativeRectangle(RectangleF rectangle) => new(this.GetRelativePoint(rectangle.Location), this.GetRelativeSize(rectangle.Size));

  /// <summary>A place in percent of the chart, in pixels.</summary>
  public PointF GetAbsolutePoint(PointF point) => new(point.X * this.Extent.Width / 100, point.Y * this.Extent.Height / 100);

  /// <summary>A size in percent of the chart, in pixels.</summary>
  public SizeF GetAbsoluteSize(SizeF size) => new(size.Width * this.Extent.Width / 100, size.Height * this.Extent.Height / 100);

  /// <summary>A rectangle in percent of the chart, in pixels.</summary>
  public RectangleF GetAbsoluteRectangle(RectangleF rectangle) => new(this.GetAbsolutePoint(rectangle.Location), this.GetAbsoluteSize(rectangle.Size));

  /// <summary>Where a value of an axis is, in percent of the chart: across at a level axis and down at an upright one.</summary>
  /// <param name="chartAreaName">The name of the area.</param>
  /// <param name="axis">Which of its axes.</param>
  /// <param name="axisValue">The value; categories and indexed points count from 1.</param>
  public double GetPositionFromAxis(string chartAreaName, ChartAxisName axis, double axisValue) {
    var area = _paint.Chart.ChartAreas[chartAreaName];
    return (axis switch {
      ChartAxisName.Y => area.YAxis,
      ChartAxisName.X2 => area.X2Axis,
      ChartAxisName.Y2 => area.Y2Axis,
      _ => area.XAxis,
    }).ValueToPosition(axisValue);
  }
}
