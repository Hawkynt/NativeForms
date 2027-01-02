using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Stephen Few's bullet graph (<see cref="ChartType.Bullet"/>): one lying bar per point for
/// <c>YValues[0]</c>, a cross line at the target <c>YValues[1]</c>, and behind them a band up to each
/// further value (poor, satisfactory, good), the first the darkest. A point without ranges has no bands.
/// </summary>
public sealed class BulletRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static BulletRenderer Bullet { get; } = new();

  private BulletRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Bullet;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max)
    => MeasureAllValues(context, axis, ref min, ref max);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var (offset, width) = Lane(context, s, 0.7);
      var baseline = context.Baseline(series.YAxisType);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var across = context.XToPixel(context.CategoryOf(series, i)) + offset;
        var ranges = point.YValues.Length - 2;
        var from = baseline;
        for (var r = 0; r < ranges; ++r) {
          var to = context.YToPixel(point.YValues[2 + r], series.YAxisType);
          shapes.Rectangle(s, i, Box(context, from, to, across, width), Surface(context, 0.30 - 0.20 * r / Math.Max(1, ranges - 1)));
          from = to;
        }

        var color = this.ColorOf(series, i);
        var value = context.YToPixel(point.Y, series.YAxisType);
        shapes.Rectangle(s, i, Box(context, baseline, value, across, width * 0.4), color);
        var end = At(context, value, across);
        var target = point.Value(1, double.NaN);
        if (double.IsFinite(target)) {
          var place = context.YToPixel(target, series.YAxisType);
          var half = width * 0.36;
          shapes.Line(s, i, At(context, place, across - half), At(context, place, across + half), context.Theme.ControlText, context.Scale(3));
          if (WantsLabel(context, series, point) && Math.Abs(place - value) < context.Scale(40))
            end = At(context, Math.Max(place, value), across);
        }

        context.AddLabel(series, i, end);
      }
    }
  }
}
