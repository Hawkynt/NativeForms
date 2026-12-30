using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Bars stacked outwards from a centre line (<see cref="ChartType.DivergingStackedBar"/>): each series with
/// negative values to the left, with positive ones to the right, the first series next to the centre. Both
/// sides share one scale and the axis shows amounts without a sign.
/// </summary>
public sealed class DivergingBarRenderer : ShapeRenderer {
  /// <summary>Stacked per category.</summary>
  public static DivergingBarRenderer StackedBar { get; } = new();

  private DivergingBarRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.DivergingStackedBar;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    double low = double.PositiveInfinity, high = double.NegativeInfinity;
    Stacking.Measure(context.Series, axis, false, ref low, ref high);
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
    var all = context.Series;
    var thickness = context.SlotSize * 0.7;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point) || point.Y == 0)
          continue;

        var (below, above) = Stacking.Range(all, s, i, series.YAxisType, false);
        var color = this.ColorOf(series, i);
        var box = Box(context, context.YToPixel(below, series.YAxisType), context.YToPixel(above, series.YAxisType), context.XToPixel(context.CategoryOf(series, i)), thickness);
        shapes.Rectangle(s, i, box, color, series.BorderColor.IsEmpty ? context.Chart!.BackColor : series.BorderColor);
        if (WantsLabel(context, series, point))
          TextInside(context, point.ShownLabel is null ? ValueText(series, Math.Abs(point.Y)) : context.Chart!.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, color, box, series.LabelForeColor);
      }
    }

    var center = context.Baseline();
    var plot = context.PlotArea;
    shapes.Line(-1, -1, new(center, plot.Top), new(center, plot.Bottom), context.Theme.ControlText);
  }
}
