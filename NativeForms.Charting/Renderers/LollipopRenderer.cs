using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A dot at each value: on a stem from zero (<see cref="ChartType.Lollipop"/>, upright) or on a guide line
/// across the plot (<see cref="ChartType.DotPlot"/>, lying). Several series sit side by side in their slot.
/// </summary>
public sealed class LollipopRenderer : ShapeRenderer {
  /// <summary>Upright, on stems.</summary>
  public static LollipopRenderer Lollipop { get; } = new(ChartType.Lollipop);

  /// <summary>Lying, on guide lines.</summary>
  public static LollipopRenderer DotPlot { get; } = new(ChartType.DotPlot);

  private LollipopRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => this.ChartType == ChartType.DotPlot ? ChartOrientation.Horizontal : ChartOrientation.Vertical;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var plot = context.PlotArea;
    var stems = this.ChartType == ChartType.Lollipop;
    if (!stems)
      for (var slot = 0; slot < context.CategoryCount; ++slot) {
        var across = context.XToPixel(slot);
        shapes.Line(-1, -1, At(context, context.IsHorizontal ? plot.Left : plot.Bottom, across), At(context, context.IsHorizontal ? plot.Right : plot.Top, across), context.Theme.GridLine, 1, DashStyle.Dot);
      }

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var (offset, _) = Lane(context, s, 0.6);
      var baseline = context.Baseline(series.YAxisType);
      var size = context.Scale(stems ? series.MarkerSize * 2 : Math.Max(8, series.MarkerSize + 2));
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var color = this.ColorOf(series, i);
        var across = context.XToPixel(context.CategoryOf(series, i)) + offset;
        var value = context.YToPixel(point.Y, series.YAxisType);
        var tip = At(context, value, across);
        if (stems)
          shapes.Line(s, -1, At(context, baseline, across), tip, color, context.Scale(series.LineWidth));
        shapes.Marker(s, i, tip, point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle), size, color, context.Chart!.BackColor);

        // The label clears the dot: past it, away from zero.
        var past = point.Y < 0 ? -1 : 1;
        var anchor = context.IsHorizontal ? new Point(tip.X + size / 2, tip.Y) : new Point(tip.X, past < 0 ? tip.Y + size / 2 + context.Scale(24) : tip.Y - size / 2);
        context.AddLabel(series, i, anchor);
      }
    }
  }
}
