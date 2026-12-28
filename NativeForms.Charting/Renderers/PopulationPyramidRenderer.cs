using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Lying bars back to back (<see cref="ChartType.PopulationPyramid"/>): the first series to the left of the centre
/// line, the second to the right, both on one scale of amounts without a sign. The first category is on top.
/// </summary>
public sealed class PopulationPyramidRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static PopulationPyramidRenderer PopulationPyramid { get; } = new();

  private PopulationPyramidRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.PopulationPyramid;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    double low = double.PositiveInfinity, high = double.NegativeInfinity;
    base.MeasureValues(context, axis, ref low, ref high);
    if (low > high)
      return;

    var reach = Math.Max(Math.Abs(low), Math.Abs(high));
    min = Math.Min(min, -reach);
    max = Math.Max(max, reach);
  }

  /// <inheritdoc/>
  public override string? FormatAxisValue(ChartRenderContext context, double value) {
    ArgumentNullException.ThrowIfNull(context);
    return context.YAxis.FormatValue(Math.Abs(value));
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var center = context.YToPixel(0);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var side = s % 2 == 0 ? -1 : 1;
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var color = this.ColorOf(series, i);
        var box = Box(context, center, context.YToPixel(side * Math.Abs(point.Y)), context.XToPixel(context.CategoryOf(series, i)), context.SlotSize * 0.86);
        shapes.Rectangle(s, i, box, color, series.BorderColor);
        LabelInside(context, series, i, box, color);
      }
    }

    shapes.Line(-1, -1, new(center, context.PlotArea.Top), new(center, context.PlotArea.Bottom), context.Chart!.BackColor, context.Scale(2));
  }
}
