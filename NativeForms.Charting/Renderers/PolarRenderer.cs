using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Points by their angle (X, clockwise from the top) and distance (Y) on a web of round rings, joined by a line that stays
/// open (<see cref="ChartType.Polar"/>). The range of the category axis is the whole circle, 0 to 360 by default, its
/// <see cref="ChartAxis.Crossing"/> the direction 0 points to. The angles follow PolarChart and ChartAreaCircular of
/// winforms-datavisualization (MIT, see THIRD-PARTY-NOTICE.DataVisualization.txt).
/// </summary>
public sealed class PolarRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static PolarRenderer Polar { get; } = new();

  private PolarRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Polar;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var axis = context.XAxis;
    var start = axis.AutoMinimum ? 0 : axis.Minimum;
    var range = Math.Abs((axis.AutoMaximum ? 360 : axis.Maximum) - start);
    if (!(range > 0) || !double.IsFinite(range))
      (start, range) = (0, 360);
    var turn = Math.Abs(axis.Crossing) <= 1e6 ? axis.Crossing : 0;

    var interval = axis.LabelStyle.Interval > 0 ? axis.LabelStyle.Interval : axis.Interval;
    var spokes = interval > 0 ? (int)Math.Clamp(Math.Round(range / interval, 9), 1, 360) : 12;
    var custom = axis.Custom is { Count: > 0 } own ? own : null;
    var web = RadialWeb.Lay(context, shapes, spokes, Name, turn, true);

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      // Points without angles share the circle.
      var spread = series.Indexed && series.Points.Count > 1;
      var markers = series.OptionsOrDefault.RadarDrawingStyle == ChartRadarDrawingStyle.Marker;
      if (!markers) {
        for (var i = 0; i < series.Points.Count; ++i)
          if (IsShown(series.Points.Items[i]))
            shapes.Vertex(Place(i));
          else
            shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
        shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      }

      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          var point = series.Points.Items[i];
          var at = Place(i);
          var style = point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : markers ? ChartMarkerStyle.Circle : ChartMarkerStyle.None);
          shapes.Marker(s, i, at, style, context.Scale(point.MarkerSize), point.MarkerColor.IsEmpty ? this.ColorOf(series, i) : point.MarkerColor, context.Chart!.BackColor);
          context.AddLabel(series, i, at);
        }

      Point Place(int index) {
        var point = series.Points.Items[index];
        var angle = spread ? 360.0 * index / series.Points.Count : point.XValue * 360 / range;
        return ChartShapes.OnCircle(web.Center, web.Distance(point.Y), angle + turn);
      }
    }

    web.NameRings(context, turn);

    string Name(int spoke) {
      if (custom is not null)
        return spoke < custom.Count ? custom[spoke].Text : string.Empty;

      // The value within the range that lies on the spoke.
      var value = spoke * range / spokes;
      value += Math.Ceiling((start - value) / range - 1e-9) * range;
      return axis.FormatValue(Math.Round(value, 10));
    }
  }
}
