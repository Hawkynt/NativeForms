using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The running sum of each series over its X values as a share of its total, in steps
/// (<see cref="ChartType.Cumulative"/>). Raw values are points with the value as X and 1 as Y.
/// </summary>
public sealed class CumulativeRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static CumulativeRenderer Cumulative { get; } = new();

  private CumulativeRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Cumulative;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  public override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) => (0, 100, 20);

  /// <inheritdoc/>
  public override string? FormatAxisValue(ChartRenderContext context, double value) => (value / 100).ToString("P0", System.Globalization.CultureInfo.CurrentCulture);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var order = ShownByX(context, series);
      var total = 0d;
      foreach (var index in order)
        total += Math.Max(0, series.Points.Items[index].Y);
      if (total <= 0)
        continue;

      var places = new Point[order.Length];
      var sum = 0d;
      var y = context.YToPixel(0, series.YAxisType);
      for (var k = 0; k < order.Length; ++k) {
        var x = context.XToPixel(context.PlotX(series, order[k]));
        shapes.Vertex(new(x, y));
        sum += Math.Max(0, series.Points.Items[order[k]].Y);
        y = context.YToPixel(sum / total * 100, series.YAxisType);
        places[k] = new(x, y);
        shapes.Vertex(places[k]);
      }

      // Nothing comes after the last value: the line stays at the whole.
      shapes.Vertex(new(context.PlotArea.Right, y));
      shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      sum = 0;
      for (var k = 0; k < order.Length; ++k) {
        var point = series.Points.Items[order[k]];
        sum += Math.Max(0, point.Y);
        shapes.Marker(s, order[k], places[k], point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.None), context.Scale(series.MarkerSize), this.ColorOf(series, order[k]), context.Chart!.BackColor);
        if (series.IsValueShownAsLabel || point.IsValueShownAsLabel || point.ShownLabel is not null) {
          var text = point.ShownLabel is null ? (sum / total).ToString("P0", System.Globalization.CultureInfo.CurrentCulture) : context.Chart.FormatLabel(series, order[k], sum / total);
          var size = context.MeasureText(text, series.Geometry.LabelFont);
          shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), new(places[k].X - size.Width - context.Scale(4), places[k].Y - size.Height, size.Width, size.Height));
        }
      }
    }
  }
}
