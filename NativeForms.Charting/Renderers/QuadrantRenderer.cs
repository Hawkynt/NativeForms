using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A scatter chart in four quarters (<see cref="ChartType.QuadrantChart"/>) that meet at
/// <see cref="ChartSeriesOptions.CenterX"/> and <see cref="ChartSeriesOptions.CenterY"/> of the first series and carry
/// its <see cref="ChartSeriesOptions.QuadrantNames"/>.
/// </summary>
public sealed class QuadrantRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static QuadrantRenderer QuadrantChart { get; } = new();

  private static readonly string[] _Numbers = ["I", "II", "III", "IV"];

  private QuadrantRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.QuadrantChart;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var plot = context.PlotArea;
    var options = context.Series[0].OptionsOrDefault;
    var x = double.IsFinite(options.CenterX) ? Math.Clamp(context.XToPixel(options.CenterX), plot.Left, plot.Right) : plot.X + plot.Width / 2;
    var y = double.IsFinite(options.CenterY) ? Math.Clamp(context.YToPixel(options.CenterY), plot.Top, plot.Bottom) : plot.Y + plot.Height / 2;
    ReadOnlySpan<Rectangle> quarters = [
      Rectangle.FromLTRB(x, plot.Top, plot.Right, y), Rectangle.FromLTRB(plot.Left, plot.Top, x, y),
      Rectangle.FromLTRB(plot.Left, y, x, plot.Bottom), Rectangle.FromLTRB(x, y, plot.Right, plot.Bottom),
    ];

    // Two diagonal quarters stand on a quiet surface, so the four stay apart without a colour of their own.
    shapes.Rectangle(-1, -1, quarters[0], Surface(context, 0.05));
    shapes.Rectangle(-1, -1, quarters[2], Surface(context, 0.05));
    var ink = Mix(context.Chart!.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? 1 : 0.65);
    shapes.Line(-1, -1, new(x, plot.Top), new(x, plot.Bottom), ink);
    shapes.Line(-1, -1, new(plot.Left, y), new(plot.Right, y), ink);
    var names = options.QuadrantNames ?? _Numbers;
    ReadOnlySpan<ContentAlignment> corners = [ContentAlignment.TopRight, ContentAlignment.TopLeft, ContentAlignment.BottomLeft, ContentAlignment.BottomRight];
    for (var q = 0; q < Math.Min(4, names.Length); ++q)
      shapes.Text(names[q], context.Chart.Font, ink, Rectangle.Inflate(quarters[q], -context.Scale(6), -context.Scale(4)), corners[q]);

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var place = context.ToPixel(context.PlotX(series, i), point.Y, series.YAxisType);
        shapes.Marker(s, i, place, point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle), context.Scale(series.MarkerSize), this.ColorOf(series, i), context.Chart.BackColor);
        context.AddLabel(series, i, place);
      }
    }
  }
}
