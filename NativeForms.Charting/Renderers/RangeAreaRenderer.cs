using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The band between the low (<c>YValues[0]</c>) and the high value (<c>YValues[1]</c>) of each point, with a line
/// through an optional middle (<c>YValues[2]</c>) — <see cref="ChartType.RangeArea"/>.
/// </summary>
public sealed class RangeAreaRenderer : ShapeRenderer {
  /// <summary>Straight edges.</summary>
  public static RangeAreaRenderer RangeArea { get; } = new();

  private RangeAreaRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.RangeArea;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max)
    => MeasureAllValues(context, axis, ref min, ref max);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var color = series.EffectiveColor;
      var points = series.Points.Items;
      var line = context.Scale(series.LineWidth);

      // One band per stretch without gaps.
      for (var start = 0; start < points.Count;) {
        if (!IsShown(points[start])) {
          ++start;
          continue;
        }

        var end = start;
        while (end < points.Count && IsShown(points[end]))
          ++end;

        var low = new Point[end - start];
        var high = new Point[end - start];
        for (var i = start; i < end; ++i) {
          var x = context.PlotX(series, i);
          low[i - start] = context.ToPixel(x, points[i].Y, series.YAxisType);
          high[i - start] = context.ToPixel(x, points[i].Value(1, points[i].Y), series.YAxisType);
        }

        Ribbon(shapes, high, (Point[])low.Clone(), false);
        shapes.EndPolygon(s, -1, WithAlpha(color, 90));
        foreach (var edge in (ReadOnlySpan<Point[]>)[low, high]) {
          foreach (var at in edge)
            shapes.Vertex(at);
          shapes.EndLine(s, -1, color);
        }

        for (var i = start; i < end; ++i) {
          var middle = points[i].Value(2, double.NaN);
          if (double.IsFinite(middle))
            shapes.Vertex(context.ToPixel(context.PlotX(series, i), middle, series.YAxisType));
        }

        shapes.EndLine(s, -1, color, line, series.Dash);
        for (var i = start; i < end; ++i) {
          int k = i - start, reach = Reach(high, k), top = Math.Min(high[k].Y, low[k].Y);
          var middle = points[i].Value(2, double.NaN);
          var box = new Rectangle(high[k].X - reach, top, reach * 2, Math.Max(1, Math.Abs(low[k].Y - high[k].Y)));
          shapes.Hit(s, i, box, double.IsFinite(middle) ? context.ToPixel(context.PlotX(series, i), middle, series.YAxisType) : null);
          context.AddLabel(series, i, new(high[k].X, top));
        }

        start = end;
      }
    }
  }
}
