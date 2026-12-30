using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A stripe at each X value across the row of its series (<see cref="ChartType.Barcode"/>), in a step from the
/// background to the series' colour that follows the value. <see cref="ChartSeries.LineWidth"/> is the stripe's width.
/// </summary>
public sealed class BarcodeRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static BarcodeRenderer Barcode { get; } = new();

  private BarcodeRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Barcode;

  /// <inheritdoc/>
  public override bool ShowsValueAxis => false;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point)) {
          min = Math.Min(min, point.Y);
          max = Math.Max(max, point.Y);
        }

    var plot = context.PlotArea;
    var gap = context.Series.Count > 1 ? context.Scale(4) : 0;
    var height = (plot.Height - gap * (context.Series.Count - 1)) / context.Series.Count;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var width = context.Scale(Math.Max(1, series.LineWidth));
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var x = context.XToPixel(context.PlotX(series, i));
        var color = point.Color.IsEmpty ? Shade(context, series.EffectiveColor, max > min ? (point.Y - min) / (max - min) : 1) : point.Color;
        shapes.Rectangle(s, i, new(x - width / 2, plot.Y + s * (height + gap), width, Math.Max(1, height)), color);
      }
    }
  }
}
