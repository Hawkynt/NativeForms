using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The series as smooth bands stacked around a middle line (<see cref="ChartType.StreamGraph"/>), the whole as
/// wide as the sum at each index. Negative values count by their size. The value axis is hidden: a band's
/// width reads, its position does not.
/// </summary>
public sealed class StreamGraphRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static StreamGraphRenderer StreamGraph { get; } = new();

  private StreamGraphRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.StreamGraph;

  /// <inheritdoc/>
  public override bool ShowsValueAxis => false;

  /// <inheritdoc/>
  public override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var widest = 0d;
    for (var i = Longest(context) - 1; i >= 0; --i)
      widest = Math.Max(widest, Total(context, i));
    if (widest <= 0)
      widest = 1;
    return (-widest * 0.52, widest * 0.52, widest);
  }

  private static int Longest(ChartRenderContext context) {
    var count = 0;
    foreach (var series in context.Series)
      count = Math.Max(count, series.Points.Count);
    return count;
  }

  private static double Total(ChartRenderContext context, int index) {
    var total = 0d;
    foreach (var series in context.Series)
      total += Size(series, index);
    return total;
  }

  private static double Size(ChartSeries series, int index)
    => index < series.Points.Count && IsShown(series.Points.Items[index]) ? Math.Abs(series.Points.Items[index].Y) : 0;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var count = Longest(context);
    var from = new double[count];
    for (var i = 0; i < count; ++i)
      from[i] = Total(context, i) / 2;

    var upper = new Point[count];
    var lower = new Point[count];
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var points = series.Points.Count;
      for (var i = 0; i < points; ++i) {
        var x = context.PlotX(series, i);
        upper[i] = context.ToPixel(x, from[i]);
        from[i] -= Size(series, i);
        lower[i] = context.ToPixel(x, from[i]);
      }

      // The first series is on top; the edge two bands share is the same curve.
      var top = upper.AsSpan(0, points);
      var bottom = lower.AsSpan(0, points);
      var back = bottom.ToArray();
      Ribbon(shapes, top, back, true);
      shapes.EndPolygon(s, -1, series.EffectiveColor, context.Chart!.BackColor);
      for (var i = 0; i < points; ++i)
        if (IsShown(series.Points.Items[i])) {
          var reach = Reach(top, i);
          var box = new Rectangle(top[i].X - reach, top[i].Y, reach * 2, Math.Max(1, bottom[i].Y - top[i].Y));
          shapes.Hit(s, i, box);
          if (series.Points.Items[i].ShownLabel is not null || series.Points.Items[i].IsValueShownAsLabel || series.IsValueShownAsLabel)
            LabelInside(context, series, i, box, series.EffectiveColor);
        }
    }
  }
}
