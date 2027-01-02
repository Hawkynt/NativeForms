using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The points of all series counted in hexagons (<see cref="ChartType.Hexbin"/>), each point in the one whose centre is
/// nearest; the stronger the colour, the more points. Value labels show the counts.
/// </summary>
public sealed class HexbinRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static HexbinRenderer Hexbin { get; } = new();

  /// <summary>The distance from the centre of a hexagon to its corners, in pixels.</summary>
  private const int _Radius = 12;

  private HexbinRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Hexbin;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var plot = context.PlotArea;
    double radius = context.Scale(_Radius), width = radius * Math.Sqrt(3), height = radius * 1.5;
    var bins = new Dictionary<(int Column, int Row), int>();
    var most = 0;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        if (!IsShown(series.Points.Items[i]))
          continue;

        var place = context.ToPixel(context.PlotX(series, i), series.Points.Items[i].Y, series.YAxisType);
        var bin = Nearest(place.X - plot.X, plot.Bottom - place.Y, width, height);
        most = Math.Max(most, bins[bin] = bins.GetValueOrDefault(bin) + 1);
      }
    }

    if (most == 0)
      return;

    var color = context.Series[0].EffectiveColor;
    var labels = context.ShowDataLabels || context.Series[0].IsValueShownAsLabel;
    foreach (var (bin, count) in bins) {
      var (x, y) = Center(bin.Column, bin.Row, width, height);
      double left = plot.X + x, top = plot.Bottom - y;
      var fill = Shade(context, color, most > 1 ? (count - 1.0) / (most - 1) : 1);
      for (var k = 0; k < 6; ++k) {
        var (sin, cos) = Math.SinCos(Math.PI / 3 * k + Math.PI / 6);
        shapes.Vertex(new(Math.Clamp((int)Math.Round(left + radius * cos), plot.Left, plot.Right), Math.Clamp((int)Math.Round(top + radius * sin), plot.Top, plot.Bottom)));
      }

      shapes.EndPolygon(-1, -1, fill, context.Chart!.BackColor);
      if (labels)
        TextInside(context, Chart.FormatNumber(count, null), context.Chart.Font, fill, new((int)(left - width / 2), (int)(top - radius / 2), (int)width + context.Scale(4), (int)radius + context.Scale(4)));
    }

    // Every point still answers at its own place.
    var reach = context.Scale(3);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          var place = context.ToPixel(context.PlotX(series, i), series.Points.Items[i].Y, series.YAxisType);
          shapes.Hit(s, i, new(place.X - reach, place.Y - reach, reach * 2, reach * 2));
        }
    }
  }

  private static (double X, double Y) Center(int column, int row, double width, double height)
    => ((column + ((row & 1) == 0 ? 0 : 0.5)) * width, row * height);

  /// <summary>The bin whose centre is nearest: one of the two rows around the point.</summary>
  internal static (int Column, int Row) Nearest(double x, double y, double width, double height) {
    var best = (0, 0);
    var closest = double.PositiveInfinity;
    var low = (int)Math.Floor(y / height);
    for (var row = low; row <= low + 1; ++row) {
      var column = (int)Math.Round(x / width - ((row & 1) == 0 ? 0 : 0.5));
      var (cx, cy) = Center(column, row, width, height);
      var distance = (cx - x) * (cx - x) + (cy - y) * (cy - y);
      if (distance < closest)
        (closest, best) = (distance, (column, row));
    }

    return best;
  }
}
