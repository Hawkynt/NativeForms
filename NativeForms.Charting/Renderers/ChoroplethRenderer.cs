using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Regions shaded by their value (<see cref="ChartType.Choropleth"/>), with a key; a region without a value
/// (<see cref="ChartPoint.IsEmpty"/>) keeps its outline.
/// </summary>
public sealed class ChoroplethRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ChoroplethRenderer Choropleth { get; } = new();

  private ChoroplethRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Choropleth;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    var plot = MatrixLayout.Frame(context, shapes, 1, 1, null, null, scale.At, ValueText(context.Series[0], scale.Min), ValueText(context.Series[0], scale.Max));
    var map = new MapLayout(context, plot);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        if (series.Points.Items[i] is not MapRegion region || !map.Trace(shapes, region))
          continue;

        if (!IsShown(region)) {
          shapes.EndPolygon(-1, -1, default, context.Theme.GridLine);
          continue;
        }

        var fill = region.Color.IsEmpty ? scale.Of(region.Y) : region.Color;
        shapes.EndPolygon(s, i, fill, series.BorderColor.IsEmpty ? context.Chart!.BackColor : series.BorderColor);
        if (WantsLabel(context, series, region)) {
          var middle = Centroid(region);
          var at = map.At(middle.X, middle.Y);
          var text = context.Chart!.FormatLabel(series, i, double.NaN);
          var size = context.MeasureText(text, series.Geometry.LabelFont);
          shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series, fill), new(at.X - size.Width / 2, at.Y - size.Height / 2, size.Width, size.Height));
        }
      }
    }
  }

  /// <summary>The middle of a region's area.</summary>
  private static (double X, double Y) Centroid(MapRegion region) {
    var corners = region.Outline;
    double area = 0, x = 0, y = 0;
    for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++) {
      double cross = (double)corners[j].X * corners[i].Y - (double)corners[i].X * corners[j].Y;
      area += cross;
      x += (corners[j].X + corners[i].X) * cross;
      y += (corners[j].Y + corners[i].Y) * cross;
    }

    return area != 0 ? (x / (3 * area), y / (3 * area)) : (corners[0].X, corners[0].Y);
  }
}
