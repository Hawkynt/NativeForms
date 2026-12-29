using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A line from the low (<c>YValues[0]</c>) to the high value (<c>YValues[1]</c>) of each point, capped at
/// both ends, with a dot at an optional middle (<c>YValues[2]</c>) — <see cref="ChartType.RangePlot"/>.
/// </summary>
public sealed class RangePlotRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static RangePlotRenderer RangePlot { get; } = new();

  private RangePlotRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.RangePlot;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max)
    => MeasureAllValues(context, axis, ref min, ref max);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var (offset, width) = Lane(context, s);
      var cap = Math.Min(width * 0.4, context.Scale(7));
      var line = context.Scale(series.LineWidth);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var color = this.ColorOf(series, i);
        var across = context.XToPixel(context.CategoryOf(series, i)) + offset;
        var low = context.YToPixel(point.Y, series.YAxisType);
        var high = context.YToPixel(point.Value(1, point.Y), series.YAxisType);
        shapes.Line(s, i, At(context, low, across), At(context, high, across), color, line);
        shapes.Line(s, -1, At(context, low, across - cap), At(context, low, across + cap), color, line);
        shapes.Line(s, -1, At(context, high, across - cap), At(context, high, across + cap), color, line);
        var middle = point.Value(2, double.NaN);
        if (double.IsFinite(middle))
          shapes.Marker(s, i, At(context, context.YToPixel(middle, series.YAxisType), across), series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle, context.Scale(series.MarkerSize + 3), color, context.Chart!.BackColor);

        if (!WantsLabel(context, series, point))
          continue;

        if (point.ShownLabel is not null) {
          context.AddLabel(series, i, At(context, Math.Min(low, high), across));
          continue;
        }

        // Both ends are labelled, the high one above, the low one below.
        foreach (var (value, place) in (ReadOnlySpan<(double, int)>)[(point.Y, low), (point.Value(1, point.Y), high)]) {
          var text = ValueText(series, value);
          var size = context.MeasureText(text, series.Geometry.LabelFont);
          var lower = place == Math.Max(low, high);
          shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series),
            new((int)across - size.Width / 2, lower ? place + context.Scale(3) : place - context.Scale(3) - size.Height, size.Width, size.Height));
        }
      }
    }
  }
}
