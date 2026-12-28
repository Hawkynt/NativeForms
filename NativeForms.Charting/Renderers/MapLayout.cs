using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>The coordinates of a map: 0 to 100 to the right and upwards, or what the axes set as minimum and maximum.</summary>
internal readonly struct MapLayout {
  private readonly double _left, _bottom, _width, _height;

  public MapLayout(ChartRenderContext context, Rectangle plot) {
    ChartAxis x = context.XAxis, y = context.YAxis;
    _left = x.AutoMinimum ? 0 : x.Minimum;
    _bottom = y.AutoMinimum ? 0 : y.Minimum;
    _width = (x.AutoMaximum ? 100 : x.Maximum) - _left;
    _height = (y.AutoMaximum ? 100 : y.Maximum) - _bottom;
    if (!(_width > 0))
      _width = 1;
    if (!(_height > 0))
      _height = 1;
    this.Plot = plot;
  }

  public Rectangle Plot { get; }

  /// <summary>Whether a place is on the map.</summary>
  public bool Contains(double x, double y) => x >= _left && x <= _left + _width && y >= _bottom && y <= _bottom + _height;

  /// <summary>The pixel of a place, at the edge for one that is not on the map.</summary>
  public Point At(double x, double y) => new(
    this.Plot.X + (int)Math.Round(Math.Clamp((x - _left) / _width, 0, 1) * this.Plot.Width),
    this.Plot.Bottom - (int)Math.Round(Math.Clamp((y - _bottom) / _height, 0, 1) * this.Plot.Height));

  /// <summary>Adds the outline of a region as the vertices of a polygon the caller ends; false when it has no area.</summary>
  public bool Trace(ChartShapes shapes, MapRegion region) {
    if (region.Outline.Length < 3)
      return false;

    foreach (var corner in region.Outline)
      if (!float.IsFinite(corner.X) || !float.IsFinite(corner.Y))
        return false;

    foreach (var corner in region.Outline)
      shapes.Vertex(this.At(corner.X, corner.Y));
    return true;
  }

  /// <summary>Lays out the map: the regions of all series as land, or the whole plot when there are none, inside a <paramref name="margin"/>.</summary>
  public static MapLayout Land(ChartRenderContext context, ChartShapes shapes, int margin = 0) {
    var bounds = context.Bounds;
    context.PlotArea = new(bounds.X + margin, bounds.Y + margin, Math.Max(1, bounds.Width - margin * 2), Math.Max(1, bounds.Height - margin * 2));
    var map = new MapLayout(context, context.PlotArea);
    var land = ShapeRenderer.Mix(context.Chart!.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? 0.15 : 0.12);
    var any = false;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (point is MapRegion { IsEmpty: false } region && map.Trace(shapes, region)) {
          shapes.EndPolygon(-1, -1, region.Color.IsEmpty ? land : region.Color, context.Chart.BackColor);
          any = true;
        }

    if (!any)
      shapes.Rectangle(-1, -1, map.Plot, land);
    return map;
  }
}
