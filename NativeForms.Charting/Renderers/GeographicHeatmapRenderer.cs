using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// How dense places lie on a map (<see cref="ChartType.GeographicHeatmap"/>), each weighted by its second value: a glow
/// in the first series' colour that grows where they are close together.
/// </summary>
public sealed class GeographicHeatmapRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static GeographicHeatmapRenderer GeographicHeatmap { get; } = new();

  private const int _Steps = 24;

  private GeographicHeatmapRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.GeographicHeatmap;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: the glow is one picture of all places.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var map = MapLayout.Land(context, shapes);
    var plot = map.Plot;

    // Each place adds a bump, a quartic kernel, to a grid of small squares.
    var step = Math.Max(3, context.Scale(3));
    double radius = Math.Max(step * 3.0, Math.Min(plot.Width, plot.Height) * 0.13);
    int columns = (plot.Width + step - 1) / step, rows = (plot.Height + step - 1) / step;
    if (columns <= 0 || rows <= 0)
      return;

    var density = new double[columns * rows];
    var most = 0d;
    Color? color = null;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items) {
        if (point is MapRegion || !IsShown(point) || !map.Contains(point.XValue, point.Y))
          continue;

        color ??= series.EffectiveColor;
        var weight = Math.Max(0, point.Value(1, 1));
        var place = map.At(point.XValue, point.Y);
        double x = (place.X - plot.X) / (double)step - 0.5, y = (place.Y - plot.Y) / (double)step - 0.5, reach = radius / step;
        for (var row = Math.Max(0, (int)Math.Ceiling(y - reach)); row <= Math.Min(rows - 1, (int)(y + reach)); ++row)
          for (var column = Math.Max(0, (int)Math.Ceiling(x - reach)); column <= Math.Min(columns - 1, (int)(x + reach)); ++column) {
            var distance = ((column - x) * (column - x) + (row - y) * (row - y)) / (reach * reach);
            if (distance < 1)
              most = Math.Max(most, density[row * columns + column] += weight * (1 - distance) * (1 - distance));
          }
      }

    if (most > 0)
      for (var row = 0; row < rows; ++row) {
        int start = 0, shade = 0, top = plot.Y + row * step, height = Math.Min(step, plot.Bottom - top);
        for (var column = 0; column <= columns; ++column) {
          var at = column == columns ? 0 : (int)Math.Ceiling(density[row * columns + column] / most * _Steps);
          if (at == shade)
            continue;

          if (shade > 0)
            shapes.Rectangle(-1, -1, new(plot.X + start * step, top, Math.Min(column * step, plot.Width) - start * step, height), WithAlpha(color!.Value, 245 * shade / _Steps));
          (start, shade) = (column, at);
        }
      }

    // Every place answers at its own spot.
    var slack = context.Scale(3);
    for (var s = 0; s < context.Series.Count; ++s)
      for (var i = 0; i < context.Series[s].Points.Count; ++i)
        if (context.Series[s].Points.Items[i] is var point and not MapRegion && IsShown(point) && map.Contains(point.XValue, point.Y)) {
          var place = map.At(point.XValue, point.Y);
          shapes.Hit(s, i, new(place.X - slack, place.Y - slack, slack * 2, slack * 2));
        }
  }
}
