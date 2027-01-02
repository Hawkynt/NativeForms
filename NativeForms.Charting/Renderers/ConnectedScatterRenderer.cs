using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Markers joined in the order of the points (<see cref="ChartType.ConnectedScatter"/>), an arrow on each stretch
/// showing the way; it starts at a diamond and ends at a square.
/// </summary>
public sealed class ConnectedScatterRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ConnectedScatterRenderer ConnectedScatter { get; } = new();

  private ConnectedScatterRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.ConnectedScatter;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var order = new List<int>(series.Points.Count);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]))
          order.Add(i);

      var path = new Point[order.Count];
      for (var k = 0; k < path.Length; ++k)
        path[k] = context.ToPixel(context.PlotX(series, order[k]), series.Points.Items[order[k]].Y, series.YAxisType);
      var color = series.EffectiveColor;
      foreach (var place in path)
        shapes.Vertex(place);
      shapes.EndLine(s, -1, color, context.Scale(series.LineWidth), series.Dash);
      for (var k = 1; k < path.Length; ++k)
        Arrow(shapes, s, path[k - 1], path[k], context.Scale(6), color);

      for (var k = 0; k < path.Length; ++k) {
        var style = series.Points.Items[order[k]].MarkerStyle
          ?? (path.Length > 1 && k == 0 ? ChartMarkerStyle.Diamond : path.Length > 1 && k == path.Length - 1 ? ChartMarkerStyle.Square : series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle);
        shapes.Marker(s, order[k], path[k], style, context.Scale(series.MarkerSize + (style == ChartMarkerStyle.Diamond ? 5 : 2)), this.ColorOf(series, order[k]), context.Chart!.BackColor);
        context.AddLabel(series, order[k], path[k]);
      }
    }
  }

  /// <summary>Adds an arrow head halfway between two places, unless they are too close for one.</summary>
  private static void Arrow(ChartShapes shapes, int series, Point from, Point to, int size, Color color) {
    double dx = to.X - from.X, dy = to.Y - from.Y, length = Math.Sqrt(dx * dx + dy * dy);
    if (length < size * 5)
      return;

    dx /= length;
    dy /= length;
    double x = (from.X + to.X) / 2.0, y = (from.Y + to.Y) / 2.0;
    shapes.Vertex(new((int)Math.Round(x + dx * size), (int)Math.Round(y + dy * size)));
    shapes.Vertex(new((int)Math.Round(x - dx * size * 0.6 - dy * size * 0.8), (int)Math.Round(y - dy * size * 0.6 + dx * size * 0.8)));
    shapes.Vertex(new((int)Math.Round(x - dx * size * 0.6 + dy * size * 0.8), (int)Math.Round(y - dy * size * 0.6 - dx * size * 0.8)));
    shapes.EndPolygon(series, -1, color);
  }
}
