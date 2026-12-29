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
          geometry.AddMarker(pixel, Rectangle.Empty, series.ColorOf(i), i);
          geometry.AddHit(new(pixel.X - hit, pixel.Y - hit, hit * 2, hit * 2), i);
          context.AddLabel(series, i, pixel);
        }

        series.Look?.Empty?.Layout(context, series, false, false);
      }

      return;
    }

    // The bubbles of every series are to scale; the first series with options of its own sets it.
    var largest = 0d;
    var options = ChartSeriesOptions.Default;
    foreach (var series in context.Series) {
      if (ReferenceEquals(options, ChartSeriesOptions.Default))
        options = series.OptionsOrDefault;
      foreach (var point in series.Points.Items)
        if (!point.IsEmpty)
          largest = Math.Max(largest, Math.Abs(point.Value(1, 0)));
    }

    var smallest = double.IsNaN(options.BubbleScaleMin) ? 0 : options.BubbleScaleMin;
    if (!double.IsNaN(options.BubbleScaleMax) && options.BubbleScaleMax > smallest)
      largest = options.BubbleScaleMax;
    var side = Math.Min(context.PlotArea.Width, context.PlotArea.Height);
    var maxRadius = Math.Max(context.Scale(4), side * options.BubbleMaxSize / 200);
    var minRadius = Math.Min(maxRadius, Math.Max(context.Scale(3), side * options.BubbleMinSize / 200));
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      var points = series.Points.Items;
      for (var i = 0; i < points.Count; ++i) {
        var point = points[i];
        if (point.IsEmpty || !double.IsFinite(point.Y))
          continue;

        var pixel = context.ToPixel(context.PlotX(series, i), point.Y, series.YAxisType);
        var measure = Math.Abs(point.Value(1, 0));
        var share = largest > smallest ? Math.Sqrt(Math.Clamp((measure - smallest) / (largest - smallest), 0, 1)) : 1;
        var radius = (int)Math.Round(minRadius + share * (maxRadius - minRadius));
        var box = new Rectangle(pixel.X - radius, pixel.Y - radius, radius * 2, radius * 2);
        geometry.AddMarker(pixel, box, series.ColorOf(i), i);
        geometry.AddHit(box, i);
        if (series.OptionsOrDefault.BubbleUseSizeForLabel && point.ShownLabel is null && (series.IsValueShownAsLabel || point.IsValueShownAsLabel || context.ShowDataLabels))
          context.AddLabel(series, i, Chart.FormatNumber(point.Value(1, 0), point.LabelFormat), pixel, box);
        else
          context.AddLabel(series, i, pixel, box);
      }
    }
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    if (this.ChartType == ChartType.Scatter) {
      foreach (var series in context.Series) {
        series.Look?.Empty?.Render(context, graphics, series, false);
        DrawMarkers(context, graphics, series, ChartMarkerStyle.Circle);
      }

      return;
    }

    var chart = context.Chart!;
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      for (var i = 0; i < geometry.MarkerCount; ++i) {
        var color = geometry.Colors[i];
        var pointIndex = geometry.MarkerPoints[i];
        var hovered = chart.IsHovered(series, pointIndex);
        var fill = series.OptionsOrDefault.SolidFill ? hovered ? Lighten(color, 0.15f) : color : WithAlpha(color, hovered ? 230 : 170);
        var point = series.Points.Items[pointIndex];
        if ((point.Look ?? series.Look) is not null && point.MarkerImage is { Length: > 0 } image
            && ImagePainter.Marker(graphics, chart, geometry.Markers[i], image, point.MarkerImageTransparentColor, geometry.Rects[i], context.Scale(series.ShadowOffset))) {
          if (chart.IsSelected(point))
            graphics.DrawRectangle(context.Theme.SelectionBackground, Rectangle.Inflate(geometry.Rects[i], 2, 2), 2);
          continue;
        }

        if (series.ShadowOffset != 0)
          graphics.FillEllipse(series.ShadowColor, geometry.Rects[i] with { X = geometry.Rects[i].X + context.Scale(series.ShadowOffset), Y = geometry.Rects[i].Y + context.Scale(series.ShadowOffset) });
        graphics.FillEllipse(fill, geometry.Rects[i]);
        graphics.DrawEllipse(point.BorderColor.IsEmpty ? Outline(series, color) : point.BorderColor, geometry.Rects[i]);
        if (chart.IsSelected(point))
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
      SeriesIndex = context.Chart!.IndexOf(best),
      PointIndex = bestPoint,
      DataPoint = best.Points[bestPoint],
      ChartArea = context.Area,
    };
  }
}
