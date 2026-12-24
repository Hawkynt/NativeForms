using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A marker per point and no line (<see cref="ChartType.Scatter"/>), or a circle per point sized by its
/// second value (<see cref="ChartType.Bubble"/>, the area of the largest bubble 15 % of the plot's shorter side across).
/// </summary>
public sealed class ScatterRenderer : ChartRenderer {
  /// <summary>Markers.</summary>
  public static ScatterRenderer Scatter { get; } = new(ChartType.Scatter);

  /// <summary>Bubbles sized by the second Y value.</summary>
  public static ScatterRenderer Bubble { get; } = new(ChartType.Bubble);

  private ScatterRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The largest bubble's diameter as a share of the plot's shorter side, as Windows Forms charts' <c>BubbleMaxSize</c> 15.</summary>
  public const double BubbleMaxSize = 0.15;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    if (this.ChartType == ChartType.Scatter) {
      base.MeasureValues(context, axis, ref min, ref max);
      return;
    }

    // Room above and below for the bubbles themselves, as far as the largest reaches.
    double low = double.PositiveInfinity, high = double.NegativeInfinity;
    base.MeasureValues(context, axis, ref low, ref high);
    if (low > high)
      return;

    var pad = Math.Max(high - low, Math.Abs(high)) * BubbleMaxSize;
    min = Math.Min(min, low - pad);
    max = Math.Max(max, high + pad);
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (this.ChartType == ChartType.Scatter) {
      foreach (var series in context.Series) {
        var geometry = series.Geometry;
        var hit = Math.Max(context.Scale(series.MarkerSize), context.Scale(8)) / 2 + context.Scale(2);
        var points = series.Points.Items;
        for (var i = 0; i < points.Count; ++i) {
          var point = points[i];
          if (point.IsEmpty || !double.IsFinite(point.Y))
            continue;

          var pixel = context.ToPixel(context.PlotX(series, i), point.Y, series.YAxisType);
          geometry.AddMarker(pixel, Rectangle.Empty, point.Color.IsEmpty ? series.EffectiveColor : point.Color, i);
          geometry.AddHit(new(pixel.X - hit, pixel.Y - hit, hit * 2, hit * 2), i);
          context.AddLabel(series, i, pixel);
        }
      }

      return;
    }

    var largest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (!point.IsEmpty)
          largest = Math.Max(largest, Math.Abs(point.Value(1, 0)));

    var maxRadius = Math.Max(context.Scale(4), Math.Min(context.PlotArea.Width, context.PlotArea.Height) * BubbleMaxSize / 2);
    var minRadius = context.Scale(3);
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      var points = series.Points.Items;
      for (var i = 0; i < points.Count; ++i) {
        var point = points[i];
        if (point.IsEmpty || !double.IsFinite(point.Y))
          continue;

        var pixel = context.ToPixel(context.PlotX(series, i), point.Y, series.YAxisType);
        var share = largest > 0 ? Math.Sqrt(Math.Abs(point.Value(1, 0)) / largest) : 1;
        var radius = (int)Math.Round(minRadius + share * (maxRadius - minRadius));
        var box = new Rectangle(pixel.X - radius, pixel.Y - radius, radius * 2, radius * 2);
        geometry.AddMarker(pixel, box, point.Color.IsEmpty ? series.EffectiveColor : point.Color, i);
        geometry.AddHit(box, i);
        context.AddLabel(series, i, pixel, box);
      }
    }
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    if (this.ChartType == ChartType.Scatter) {
      foreach (var series in context.Series)
        DrawMarkers(context, graphics, series, ChartMarkerStyle.Circle);
      return;
    }

    var chart = context.Chart!;
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      for (var i = 0; i < geometry.MarkerCount; ++i) {
        var color = geometry.Colors[i];
        var pointIndex = geometry.MarkerPoints[i];
        var fill = WithAlpha(color, chart.IsHovered(series, pointIndex) ? 230 : 170);
        graphics.FillEllipse(fill, geometry.Rects[i]);
        graphics.DrawEllipse(Outline(series, color), geometry.Rects[i]);
        if (chart.IsSelected(series.Points.Items[pointIndex]))
          graphics.DrawEllipse(context.Theme.SelectionBackground, Rectangle.Inflate(geometry.Rects[i], 2, 2), 2);
      }
    }
  }

  /// <inheritdoc/>
  public override ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    if (this.ChartType == ChartType.Scatter)
      return base.HitTest(context, location);

    // The smallest bubble under the pointer wins, so one inside a larger stays reachable.
    ChartSeries? best = null;
    int bestPoint = -1, bestArea = int.MaxValue;
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      for (var i = 0; i < geometry.MarkerCount; ++i) {
        var box = geometry.Rects[i];
        var r = box.Width / 2.0;
        double dx = location.X - (box.X + r), dy = location.Y - (box.Y + r);
        if (dx * dx + dy * dy > r * r || box.Width * box.Height >= bestArea)
          continue;

        best = series;
        bestPoint = geometry.MarkerPoints[i];
        bestArea = box.Width * box.Height;
      }
    }

    return best is null ? null : new() {
      ElementType = ChartHitTestElement.DataPoint,
      Series = best,
      SeriesIndex = context.Chart!.Series.IndexOf(best),
      PointIndex = bestPoint,
      DataPoint = best.Points[bestPoint],
      ChartArea = context.Area,
    };
  }
}
