using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Donuts of a different shape: the points of one series over a half circle from left to right
/// (<see cref="ChartType.SemiCircleDonut"/>), or a ring per series, the first outside, in which points of the
/// same index share a colour (<see cref="ChartType.NestedDonut"/>).
/// </summary>
public sealed class RingRenderer : ShapeRenderer {
  /// <summary>A half circle.</summary>
  public static RingRenderer SemiCircleDonut { get; } = new(ChartType.SemiCircleDonut);

  /// <summary>Rings inside each other.</summary>
  public static RingRenderer NestedDonut { get; } = new(ChartType.NestedDonut);

  private RingRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <summary>The points of the first series: the others share their colours.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    if (this.IsFirstOfItsKind(series))
      base.GetLegendItems(series, items);
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var hole = context.Series[0].OptionsOrDefault.HoleRatio;
    if (this.ChartType == ChartType.SemiCircleDonut) {
      var bounds = context.Bounds;
      var margin = context.Scale(4);
      var radius = Math.Max(1, Math.Min(bounds.Width / 2, bounds.Height) - margin * 2);
      var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + (bounds.Height + radius) / 2);
      context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius);
      this.Ring(context, shapes, 0, center, radius * (double.IsNaN(hole) ? 0.6 : hole), radius, -90, 180);
      return;
    }

    var (middle, outer) = Disc(context, context.Scale(4));
    var inner = outer * (double.IsNaN(hole) ? 1.0 / (context.Series.Count + 1) : hole);
    var width = (outer - inner) / context.Series.Count;
    for (var s = 0; s < context.Series.Count; ++s)
      this.Ring(context, shapes, s, middle, outer - (s + 1) * width + (s < context.Series.Count - 1 ? context.Scale(2) : 0), outer - s * width, 0, 360);
  }

  private void Ring(ChartRenderContext context, ChartShapes shapes, int index, Point center, double inner, double outer, double start, double sweep) {
    var series = context.Series[index];
    var points = series.Points.Items;
    var total = 0d;
    for (var i = 0; i < points.Count; ++i)
      total += Size(context, series, i);
    if (total <= 0)
      return;

    for (var i = 0; i < points.Count; ++i) {
      var share = Size(context, series, i) / total;
      if (share <= 0)
        continue;

      var part = sweep * share;
      var color = this.ColorOf(series, i);
      shapes.Sector(index, i, center, inner, outer, start, part, color, series.BorderColor.IsEmpty ? context.Chart!.BackColor : series.BorderColor, context.Scale(1));
      if (WantsLabel(context, series, points[i]))
        TextInSector(context, context.Chart!.FormatLabel(series, i, share), series.Geometry.LabelFont, color, center, inner, outer, start, part, series.LabelForeColor);
      start += part;
    }
  }

  /// <summary>The size of a point; the legend item of the first series hides its index in every ring.</summary>
  internal static double Size(ChartRenderContext context, ChartSeries series, int index) {
    var first = context.Series[0].Points.Items;
    var point = series.Points.Items[index];
    return !IsShown(point) || index < first.Count && first[index].Hidden ? 0 : Math.Abs(point.Y);
  }
}
