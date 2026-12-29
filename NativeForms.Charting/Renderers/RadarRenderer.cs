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

    var web = RadialWeb.Lay(context, shapes, spokes, context.CategoryText, 0, false);
    var center = web.Center;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var values = shapes.Values.Length < spokes ? shapes.Values = new double[spokes] : shapes.Values;
      var points = shapes.Order.Length < spokes ? shapes.Order = new int[spokes] : shapes.Order;
      Array.Fill(points, -1);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          var slot = context.CategoryOf(series, i);
          points[slot] = i;
          values[slot] = web.Distance(series.Points.Items[i].Y);
        }

      // A category the series has no value for is left out of the polygon instead of pulling it to the centre.
      var style = series.OptionsOrDefault.RadarDrawingStyle;
      if (style != ChartRadarDrawingStyle.Marker) {
        for (var i = 0; i < spokes; ++i)
          if (points[i] >= 0)
            shapes.Vertex(ChartShapes.OnCircle(center, values[i], 360.0 * i / spokes));
        shapes.EndPolygon(s, -1, style == ChartRadarDrawingStyle.Line ? default : series.OptionsOrDefault.SolidFill ? series.EffectiveColor : WithAlpha(series.EffectiveColor, 50), series.EffectiveColor, context.Scale(series.LineWidth));
      }

      for (var i = 0; i < spokes; ++i)
        if (points[i] >= 0) {
          var at = ChartShapes.OnCircle(center, values[i], 360.0 * i / spokes);
          shapes.Marker(s, points[i], at, series.HasMarkers ? series.MarkerStyle : style == ChartRadarDrawingStyle.Marker ? ChartMarkerStyle.Circle : ChartMarkerStyle.None, context.Scale(series.MarkerSize), this.ColorOf(series, points[i]), chart.BackColor);
          context.AddLabel(series, points[i], at);
        }
    }

    web.NameRings(context, 0);
  }
}
