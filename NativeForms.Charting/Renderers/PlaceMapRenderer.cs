using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Places on a map: circles whose area is the second value (<see cref="ChartType.BubbleMap"/>), small dots
/// (<see cref="ChartType.DotMap"/>), or places joined by <see cref="ChartLink"/>s (<see cref="ChartType.ConnectionMap"/>).
/// The <see cref="MapRegion"/>s of any series lie under them as land.
/// </summary>
public sealed class PlaceMapRenderer : ShapeRenderer {
  /// <summary>Circles.</summary>
  public static PlaceMapRenderer BubbleMap { get; } = new(ChartType.BubbleMap);

  /// <summary>Places and links.</summary>
  public static PlaceMapRenderer ConnectionMap { get; } = new(ChartType.ConnectionMap);

  /// <summary>Dots.</summary>
  public static PlaceMapRenderer DotMap { get; } = new(ChartType.DotMap);

  private PlaceMapRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => this.ChartType == ChartType.ConnectionMap ? LegendSymbolType.Line : LegendSymbolType.Circle;

  /// <summary>The size or, for a named place without one, nothing but its name.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points[index];
    return point is ChartLink || point.YValues.Length < 2 ? null : Chart.FormatNumber(point.YValues[1], series.LabelFormat);
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var map = new MapLayout(context, context.Bounds);
    var largest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsPlace(map, point))
          largest = Math.Max(largest, point.Value(1, 0));

    var reach = Math.Min(map.Plot.Width, map.Plot.Height) * (this.ChartType == ChartType.BubbleMap ? 0.13 : 0.045);
    int Radius(ChartPoint point) => this.ChartType == ChartType.DotMap ? context.Scale(2)
      : Math.Max(context.Scale(4), (int)Math.Round((largest > 0 ? Math.Sqrt(Math.Max(0, point.Value(1, 0)) / largest) : 0) * reach));

    // Circles near the edge push the map inwards rather than leaving the chart.
    var margin = 0;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsPlace(map, point)) {
          var place = map.At(point.XValue, point.Y);
          var radius = Radius(point);
          if (!Rectangle.Inflate(map.Plot, -radius, -radius).Contains(place))
            margin = Math.Max(margin, radius + 1);
        }

    map = MapLayout.Land(context, shapes, margin);
    if (this.ChartType == ChartType.ConnectionMap)
      this.Links(context, shapes, map);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsPlace(map, point))
          continue;

        var color = this.ColorOf(series, i);
        var place = map.At(point.XValue, point.Y);
        var radius = Radius(point);
        switch (this.ChartType) {
          case ChartType.DotMap:
            shapes.Circle(s, i, place, radius, WithAlpha(color, 200));
            break;
          case ChartType.BubbleMap:
            shapes.Circle(s, i, place, radius, WithAlpha(color, 170), color);
            break;
          default:
            shapes.Circle(s, i, place, radius, color, context.Chart!.BackColor, 2);
            break;
        }

        if (!WantsLabel(context, series, point))
          continue;

        // In the circle where it fits, else above it.
        var text = point.ShownLabel is null && point.YValues.Length > 1 ? ValueText(series, point.YValues[1]) : context.Chart!.FormatLabel(series, i, double.NaN);
        var measured = context.MeasureText(text, series.Geometry.LabelFont);
        var inside = measured.Width < radius * 1.7 && measured.Height < radius * 1.4;
        shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series, inside ? WithAlpha(color, 170) : default), new(
          Math.Clamp(place.X - measured.Width / 2, map.Plot.Left, Math.Max(map.Plot.Left, map.Plot.Right - measured.Width)),
          inside ? place.Y - measured.Height / 2 : Math.Max(map.Plot.Top, place.Y - radius - measured.Height - 1), measured.Width, measured.Height));
      }
    }
  }

  private static bool IsPlace(MapLayout map, ChartPoint point) => point is not (MapRegion or ChartLink) && IsShown(point) && map.Contains(point.XValue, point.Y);

  /// <summary>Links as flat arcs, so the ways there and back lie side by side.</summary>
  private void Links(ChartRenderContext context, ChartShapes shapes, MapLayout map) {
    var places = new Dictionary<string, Point>();
    var widest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (point is ChartLink)
          widest = IsShown(point) ? Math.Max(widest, Math.Abs(point.Y)) : widest;
        else if (IsPlace(map, point) && (point is ChartNode { Id.Length: > 0 } node ? node.Id : point.ShownAxisLabel) is { } name)
          places.TryAdd(name, map.At(point.XValue, point.Y));

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        if (series.Points.Items[i] is not ChartLink link || !IsShown(link) || !places.TryGetValue(link.Source, out var from) || !places.TryGetValue(link.Target, out var to) || from == to)
          continue;

        double dx = to.X - from.X, dy = to.Y - from.Y, middleX = (from.X + to.X) / 2.0 + dy * 0.18, middleY = (from.Y + to.Y) / 2.0 - dx * 0.18;
        for (var k = 0; k <= 16; ++k) {
          double t = k / 16.0, a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t;
          shapes.Vertex(new(
            Math.Clamp((int)Math.Round(a * from.X + b * middleX + c * to.X), map.Plot.Left, map.Plot.Right),
            Math.Clamp((int)Math.Round(a * from.Y + b * middleY + c * to.Y), map.Plot.Top, map.Plot.Bottom)));
        }

        shapes.EndLine(s, i, WithAlpha(this.ColorOf(series, i), 200), context.Scale(1) + (int)Math.Round(context.Scale(5) * (widest > 0 ? Math.Abs(link.Y) / widest : 0)), series.Dash);
      }
    }
  }
}
