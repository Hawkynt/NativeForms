using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Bars without gaps (<see cref="ChartType.Histogram"/>): from a point's X to its upper bound
/// (<c>YValues[1]</c>), or around the X as wide as the nearest neighbour is far. Bent around a circle they are a
/// <see cref="ChartType.RadialHistogram"/>. <see cref="ChartStatistics.Histogram"/> counts raw values.
/// </summary>
public sealed class HistogramRenderer : ShapeRenderer {
  /// <summary>On axes.</summary>
  public static HistogramRenderer Histogram { get; } = new(ChartType.Histogram);

  /// <summary>Around a circle.</summary>
  public static HistogramRenderer RadialHistogram { get; } = new(ChartType.RadialHistogram);

  private HistogramRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => this.ChartType == ChartType.Histogram;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => this.ChartType == ChartType.Histogram;

  /// <inheritdoc/>
  public override void MeasureX(ChartRenderContext context, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series)
      for (var i = 0; i < series.Points.Count; ++i) {
        var (from, to) = Bin(context, series, i);
        if (!double.IsFinite(from) || !double.IsFinite(to))
          continue;

        min = Math.Min(min, from);
        max = Math.Max(max, to);
      }
  }

  private static (double From, double To) Bin(ChartRenderContext context, ChartSeries series, int index) {
    var x = context.PlotX(series, index);
    if (context.Chart!.IsIndexed(series))
      return (x - 0.5, x + 0.5);
    if (series.Points.Items[index].YValues.Length > 1)
      return (x, series.Points.Items[index].YValues[1]);

    var near = double.PositiveInfinity;
    for (var i = 0; i < series.Points.Count; ++i) {
      var distance = Math.Abs(series.Points.Items[i].XValue - x);
      if (distance > 0)
        near = Math.Min(near, distance);
    }

    return double.IsFinite(near) ? (x - near / 2, x + near / 2) : (x - 0.5, x + 0.5);
  }

  /// <inheritdoc/>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points[index];
    return point.YValues.Length > 1 ? $"{ValueText(series, point.XValue)} – {ValueText(series, point.YValues[1])}: {Chart.FormatNumber(point.Y, series.LabelFormat)}" : null;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (!this.UsesAxes) {
      this.Around(context, shapes);
      return;
    }

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var baseline = context.Baseline(series.YAxisType);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        var (from, to) = Bin(context, series, i);
        if (!IsShown(point) || !(to > from))
          continue;

        // Histograms on top of each other shine through.
        var color = this.ColorOf(series, i);
        if (context.Series.Count > 1)
          color = WithAlpha(color, 140);
        int left = context.XToPixel(from), right = context.XToPixel(to), value = context.YToPixel(point.Y, series.YAxisType);
        shapes.Rectangle(s, i, new(left, Math.Min(value, baseline), Math.Max(1, right - left), Math.Abs(baseline - value)), color, series.BorderColor.IsEmpty ? context.Chart!.BackColor : series.BorderColor);
        context.AddLabel(series, i, new((left + right) / 2, value));
      }
    }
  }

  private void Around(ChartRenderContext context, ChartShapes shapes) {
    var series = context.Series[0];
    var chart = context.Chart!;
    var count = series.Points.Count;
    var largest = 0d;
    int widest = 0, line = context.MeasureText("0", chart.Font).Height;
    for (var i = 0; i < count; ++i) {
      if (IsShown(series.Points.Items[i]))
        largest = Math.Max(largest, series.Points.Items[i].Y);
      widest = Math.Max(widest, context.MeasureText(NameOf(context, series, i), chart.Font).Width);
    }

    if (largest <= 0)
      return;

    var (center, radius) = Disc(context, Math.Min(Math.Max(widest, line), Math.Min(context.Bounds.Width, context.Bounds.Height) / 5) + context.Scale(6));
    var inner = radius * 0.3;
    var scale = RadialScale(context, 0, largest);
    for (var value = scale.Min; value <= scale.Max + scale.Interval * 1e-9; value += scale.Interval)
      shapes.Circle(-1, -1, center, (int)Math.Round(inner + (radius - inner) * (value - scale.Min) / (scale.Max - scale.Min)), default, context.Theme.GridLine);

    // As many names around the rim as fit side by side.
    var every = Math.Max(1, (int)Math.Ceiling(count * (widest + context.Scale(8)) / (2 * Math.PI * radius)));
    for (var i = 0; i < count; ++i) {
      double start = 360.0 * i / count, sweep = 360.0 / count;
      var point = series.Points.Items[i];
      if (i % every == 0) {
        var name = NameOf(context, series, i);
        var size = context.MeasureText(name, chart.Font);
        var at = ChartShapes.OnCircle(center, radius + Math.Max(size.Width, size.Height) / 2.0 + context.Scale(3), start + sweep / 2);
        shapes.Text(name, chart.Font, context.Theme.ControlText, new(at.X - size.Width / 2, at.Y - size.Height / 2, size.Width, size.Height));
      }

      if (!IsShown(point) || point.Y <= 0)
        continue;

      var outer = inner + (radius - inner) * Math.Clamp((point.Y - scale.Min) / (scale.Max - scale.Min), 0, 1);
      var color = this.ColorOf(series, i);
      shapes.Sector(0, i, center, inner, outer, start, sweep, color, chart.BackColor);
      if (WantsLabel(context, series, point))
        TextInSector(context, chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, color, center, inner, outer, start, sweep, series.LabelForeColor);
    }
  }
}
