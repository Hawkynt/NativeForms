using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Each series a polygon over one spoke per category (<see cref="ChartType.Radar"/>), clockwise from the
/// top, on a web of rings at round values. The value axis' range and interval set the rings.
/// </summary>
public sealed class RadarRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static RadarRenderer Radar { get; } = new();

  private RadarRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Radar;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var chart = context.Chart!;
    var spokes = context.CategoryCount;
    if (spokes < 3)
      return;

    // The names stand around the web: it shrinks until the widest at the sides and the ones above and below fit.
    int side = 0, text = context.MeasureText("0", chart.Font).Height, gap = context.Scale(6);
    for (var i = 0; i < spokes; ++i)
      if (Math.Abs(Math.Sin(2 * Math.PI * i / spokes)) > 0.05)
        side = Math.Max(side, context.MeasureText(context.CategoryText(i), chart.Font).Width);
    var bounds = context.Bounds;
    side = Math.Min(side, bounds.Width / 4);
    var radius = Math.Max(1, Math.Min(bounds.Width / 2 - side - gap * 2, bounds.Height / 2 - text - gap));
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius * 2);

    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    MeasureAllValues(context, ChartAxisType.Primary, ref min, ref max);
    MeasureAllValues(context, ChartAxisType.Secondary, ref min, ref max);
    var scale = RadialScale(context, min, max);

    var grid = context.Theme.GridLine;
    for (var i = 0; i < spokes; ++i) {
      var angle = 360.0 * i / spokes;
      shapes.Line(-1, -1, center, ChartShapes.OnCircle(center, radius, angle), grid);
      var name = context.CategoryText(i);
      var size = context.MeasureText(name, chart.Font);
      var at = ChartShapes.OnCircle(center, radius + gap, angle);
      var sin = Math.Sin(angle * Math.PI / 180);
      // Up to the edge: a slanting spoke ends before the web's widest point.
      var width = Math.Min(size.Width, Math.Abs(sin) < 0.05 ? side + bounds.Width / 2 : Math.Max(side, sin > 0 ? bounds.Right - at.X : at.X - bounds.Left));
      var x = Math.Abs(sin) < 0.05 ? at.X - width / 2 : sin > 0 ? at.X : at.X - width;
      var y = at.Y - (int)Math.Round(size.Height * (1 + Math.Cos(angle * Math.PI / 180)) / 2);
      shapes.Text(name, chart.Font, context.Theme.ControlText, new(x, y, width, size.Height));
    }

    var round = false;
    foreach (var series in context.Series)
      round |= series.OptionsOrDefault.RoundWeb;
    for (var value = scale.Min + scale.Interval; value <= scale.Max + scale.Interval * 1e-9; value += scale.Interval) {
      var ring = (value - scale.Min) / (scale.Max - scale.Min) * radius;
      if (round)
        shapes.Circle(-1, -1, center, (int)Math.Round(ring), default, grid);
      else {
        for (var i = 0; i < spokes; ++i)
          shapes.Vertex(ChartShapes.OnCircle(center, ring, 360.0 * i / spokes));
        shapes.EndPolygon(-1, -1, default, grid);
      }
    }

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var values = shapes.Values.Length < spokes ? shapes.Values = new double[spokes] : shapes.Values;
      var points = shapes.Order.Length < spokes ? shapes.Order = new int[spokes] : shapes.Order;
      Array.Fill(points, -1);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          var slot = context.CategoryOf(series, i);
          points[slot] = i;
          values[slot] = Math.Clamp((series.Points.Items[i].Y - scale.Min) / (scale.Max - scale.Min), 0, 1) * radius;
        }

      // A category the series has no value for is left out of the polygon instead of pulling it to the centre.
      var style = series.OptionsOrDefault.RadarDrawingStyle;
      if (style != ChartRadarDrawingStyle.Marker) {
        for (var i = 0; i < spokes; ++i)
          if (points[i] >= 0)
            shapes.Vertex(ChartShapes.OnCircle(center, values[i], 360.0 * i / spokes));
        shapes.EndPolygon(s, -1, style == ChartRadarDrawingStyle.Line ? default : WithAlpha(series.EffectiveColor, 50), series.EffectiveColor, context.Scale(series.LineWidth));
      }

      for (var i = 0; i < spokes; ++i)
        if (points[i] >= 0) {
          var at = ChartShapes.OnCircle(center, values[i], 360.0 * i / spokes);
          shapes.Marker(s, points[i], at, series.HasMarkers ? series.MarkerStyle : style == ChartRadarDrawingStyle.Marker ? ChartMarkerStyle.Circle : ChartMarkerStyle.None, context.Scale(series.MarkerSize), this.ColorOf(series, points[i]), chart.BackColor);
          context.AddLabel(series, points[i], at);
        }
    }

    RingLabels(context, center, radius, scale);
  }

  /// <summary>Adds the values of the rings beside the spoke that points up.</summary>
  private static void RingLabels(ChartRenderContext context, Point center, int radius, (double Min, double Max, double Interval) scale) {
    var font = context.Chart!.Font;
    var last = center.Y;
    for (var value = scale.Min + scale.Interval; value <= scale.Max + scale.Interval * 1e-9; value += scale.Interval) {
      var share = (value - scale.Min) / (scale.Max - scale.Min);
      var y = center.Y - (int)Math.Round(share * radius);
      var text = context.YAxis.FormatValue(Math.Round(value, 10));
      var size = context.MeasureText(text, font);
      if (last - y < size.Height)
        continue;

      last = y;
      context.Shapes.Text(text, font, Mix(context.Chart.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? 1 : 0.7), new(center.X + context.Scale(4), y, size.Width, size.Height));
    }
  }
}
