using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A smooth band per series at its rank over time (<see cref="ChartType.BumpArea"/>): the value is the rank,
/// rank 1 on top. A second value sets the band's width in proportion to the largest; without one every band
/// is as wide as its rank.
/// </summary>
public sealed class BumpAreaRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static BumpAreaRenderer BumpArea { get; } = new();

  private BumpAreaRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.BumpArea;

  /// <inheritdoc/>
  public override bool InvertsValues => true;

  /// <inheritdoc/>
  public override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) => RankRange(context);

  /// <summary>Half a rank of room above the first and below the last.</summary>
  internal static (double Min, double Max, double Interval) RankRange(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point)) {
          min = Math.Min(min, point.Y);
          max = Math.Max(max, point.Y);
        }

    if (min > max)
      (min, max) = (1, 1);
    return (min - 0.5, max + 0.5, Math.Max(1, Math.Ceiling((max - min) / 12)));
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var widest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point))
          widest = Math.Max(widest, Math.Abs(point.Value(1, 0)));

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var count = 0;
      var upper = new Point[series.Points.Count];
      var lower = new Point[series.Points.Count];
      var indexes = new int[series.Points.Count];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var half = widest > 0 ? Math.Max(0.04, 0.42 * Math.Abs(point.Value(1, 0)) / widest) : 0.42;
        var x = context.PlotX(series, i);
        upper[count] = context.ToPixel(x, point.Y - half);
        lower[count] = context.ToPixel(x, point.Y + half);
        indexes[count++] = i;
      }

      if (count == 0)
        continue;

      var top = upper.AsSpan(0, count);
      Ribbon(shapes, top, lower.AsSpan(0, count).ToArray(), true, true);
      shapes.EndPolygon(s, -1, WithAlpha(series.EffectiveColor, 200), context.Chart!.BackColor);
      for (var k = 0; k < count; ++k) {
        var reach = Reach(top, k);
        var box = new Rectangle(top[k].X - reach, top[k].Y, reach * 2, Math.Max(1, lower[k].Y - top[k].Y));
        shapes.Hit(s, indexes[k], box);
        LabelInside(context, series, indexes[k], box, WithAlpha(series.EffectiveColor, 200));
      }
    }
  }
}
