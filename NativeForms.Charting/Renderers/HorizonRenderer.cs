using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A row per series (<see cref="ChartType.Horizon"/>): the area under its line is cut into
/// <see cref="ChartSeriesOptions.Bands"/> bands that are laid over each other, each stronger in colour, so a row a
/// fraction as high still shows every step. Values below zero are folded up in <see cref="ChartSeriesOptions.LowColor"/>.
/// All rows share one scale.
/// </summary>
public sealed class HorizonRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static HorizonRenderer Horizon { get; } = new();

  private HorizonRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Horizon;

  /// <inheritdoc/>
  public override bool InvertsValues => true;

  /// <inheritdoc/>
  public override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return (-0.5, Math.Max(1, context.Series.Count) - 0.5, 1);
  }

  /// <inheritdoc/>
  public override string? FormatAxisValue(ChartRenderContext context, double value) => DensityRenderer.RowName(context, value);

  /// <summary>No legend: the value axis names the rows.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var chart = context.Chart!;
    var highest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point))
          highest = Math.Max(highest, Math.Abs(point.Y));
    if (highest <= 0)
      highest = 1;

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var options = series.OptionsOrDefault;
      int top = context.YToPixel(s - 0.5) + 1, bottom = context.YToPixel(s + 0.5) - 1;
      var order = ShownByX(context, series);
      if (order.Length == 0)
        continue;

      var width = highest / options.Bands;
      var low = options.LowColor.IsEmpty ? chart.PaletteColor(1) : options.LowColor;
      var high = series.Color.IsEmpty ? chart.PaletteColor(0) : series.Color;
      for (var side = 1; side >= -1; side -= 2)
        for (var band = 0; band < options.Bands; ++band) {
          var floor = band * width;
          var any = false;
          var last = double.NaN;
          var from = 0;
          foreach (var index in order) {
            var value = series.Points.Items[index].Y * side;
            var x = context.XToPixel(context.PlotX(series, index));
            if (double.IsNaN(last))
              shapes.Vertex(new(x, bottom));
            else {
              // The line bends where it enters and leaves the band, between the points.
              var enters = value > last ? floor : floor + width;
              var leaves = value > last ? floor + width : floor;
              Bend(enters);
              Bend(leaves);
            }

            shapes.Vertex(new(x, Height(value)));
            any |= value > floor;
            last = value;
            from = x;

            void Bend(double at) {
              if ((last - at) * (value - at) < 0)
                shapes.Vertex(new(from + (int)Math.Round((x - from) * (at - last) / (value - last)), Height(at)));
            }
          }

          shapes.Vertex(new(from, bottom));
          if (any)
            shapes.EndPolygon(s, -1, Shade(context, side > 0 ? high : low, (band + 1.0) / options.Bands * 0.95));
          else
            shapes.DropVertices();

          int Height(double value) => bottom - (int)Math.Round(Math.Clamp((value - floor) / width, 0, 1) * (bottom - top));
        }

      var columns = new Point[order.Length];
      for (var k = 0; k < order.Length; ++k)
        columns[k] = new(context.XToPixel(context.PlotX(series, order[k])), (top + bottom) / 2);
      for (var k = 0; k < order.Length; ++k) {
        var reach = Reach(columns, k);
        shapes.Hit(s, order[k], new(columns[k].X - reach, top, reach * 2, Math.Max(1, bottom - top)));
      }
    }
  }
}
