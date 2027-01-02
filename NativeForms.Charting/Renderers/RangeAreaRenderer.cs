using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The band between the low (<c>YValues[0]</c>) and the high value (<c>YValues[1]</c>) of each point, with a line
/// through an optional middle (<c>YValues[2]</c>) — <see cref="ChartType.RangeArea"/>, or <see cref="ChartType.SplineRange"/> with curves.
/// </summary>
public sealed class RangeAreaRenderer : ShapeRenderer {
  /// <summary>Straight edges.</summary>
  public static RangeAreaRenderer RangeArea { get; } = new(ChartType.RangeArea);

  /// <summary>Smooth curves through the values.</summary>
  public static RangeAreaRenderer SplineRange { get; } = new(ChartType.SplineRange);

  private RangeAreaRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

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

        Point[] under = this.Edge(series, low), over = this.Edge(series, high);
        Ribbon(shapes, over, (Point[])under.Clone(), false);
        if (context.Scene is not null)
          // A solid hides what is behind it, and has its edges.
          shapes.EndPolygon(s, -1, color, series.BorderColor, line);
        else {
          shapes.EndPolygon(s, -1, series.OptionsOrDefault.SolidFill ? color : WithAlpha(color, 90));
          foreach (var edge in (ReadOnlySpan<Point[]>)[under, over]) {
            foreach (var at in edge)
              shapes.Vertex(at);
            shapes.EndLine(s, -1, color);
          }
        }

        var middles = new List<Point>();
        for (var i = start; i < end; ++i) {
          var middle = points[i].Value(2, double.NaN);
          if (double.IsFinite(middle))
            middles.Add(context.ToPixel(context.PlotX(series, i), middle, series.YAxisType));
        }

        foreach (var at in this.Edge(series, [.. middles]))
          shapes.Vertex(at);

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

  /// <summary>Each range stands in a row of its own, as an area does.</summary>
  internal override bool SharesDepth(ChartRenderContext context) => false;

  private Point[] Edge(ChartSeries series, Point[] points)
    => this.ChartType == ChartType.SplineRange ? LineRenderer.Smooth(points, series.OptionsOrDefault.LineTension) : points;
}
