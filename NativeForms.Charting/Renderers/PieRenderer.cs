using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The points of one series as slices of a circle (<see cref="ChartType.Pie"/>) or of a ring
/// (<see cref="ChartType.Donut"/>), clockwise from the top, each in its palette colour.
/// </summary>
public sealed class PieRenderer : ChartRenderer {
  /// <summary>A full pie.</summary>
  public static PieRenderer Pie { get; } = new(ChartType.Pie);

  /// <summary>A ring.</summary>
  public static PieRenderer Donut { get; } = new(ChartType.Donut);

  private PieRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The inner radius of a ring, as a share of the outer.</summary>
  public const double DonutRatio = 0.5;

  /// <summary>The longest arc one polygon edge spans, in degrees.</summary>
  private const double _ArcStep = 3;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(items);
    var chart = series.Chart;
    var points = series.Points.Items;
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      items.Add(new LegendItem {
        Text = point.LegendText ?? point.AxisLabel ?? (series.Indexed || chart is null ? (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture) : chart.AreaOf(series).XAxis.FormatValue(point.XValue)),
        Color = SliceColor(series, i),
        SymbolType = LegendSymbolType.Rectangle,
        Visible = series.Visible && !point.Hidden,
        Series = series,
        PointIndex = i,
        Tag = point,
      });
    }
  }

  /// <summary>A slice's colour: its own, else the palette's at its index.</summary>
  internal static Color SliceColor(ChartSeries series, int index) {
    var point = series.Points.Items[index];
    if (!point.Color.IsEmpty)
      return point.Color;

    return series.Chart?.PaletteColor(index) ?? series.EffectiveColor;
  }

  private static bool Counts(ChartPoint point) => !point.IsEmpty && !point.Hidden && double.IsFinite(point.Y) && point.Y != 0;

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0)
      return;

    var series = context.Series[0];
    var geometry = series.Geometry;
    var points = series.Points.Items;
    var total = 0d;
    foreach (var point in points)
      if (Counts(point))
        total += Math.Abs(point.Y);

    var bounds = context.Bounds;
    var radius = Math.Max(1, Math.Min(bounds.Width, bounds.Height) / 2 - context.Scale(4));
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    var inner = this.ChartType == ChartType.Donut ? radius * DonutRatio : 0;
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius * 2);

    // Values: centre, radii, then start and sweep (in degrees) per slice, in marker order.
    var values = geometry.EnsureValues(4 + points.Count * 2);
    values[0] = center.X;
    values[1] = center.Y;
    values[2] = radius;
    values[3] = inner;
    if (total <= 0)
      return;

    var start = 0d;
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (!Counts(point))
        continue;

      var sweep = Math.Abs(point.Y) / total * 360;
      var color = SliceColor(series, i);
      geometry.BeginFill(color);
      var steps = Math.Max(2, (int)Math.Ceiling(sweep / _ArcStep));
      if (inner <= 0 && sweep < 360)
        geometry.AddFill(center);
      for (var k = 0; k <= steps; ++k)
        geometry.AddFill(OnCircle(center, radius, start + sweep * k / steps));
      if (inner > 0)
        for (var k = steps; k >= 0; --k)
          geometry.AddFill(OnCircle(center, inner, start + sweep * k / steps));

      var middle = OnCircle(center, inner > 0 ? (radius + inner) / 2 : radius * 0.62, start + sweep / 2);
      var marker = geometry.MarkerCount;
      geometry.AddMarker(middle, context.PlotArea, color, i);
      values[4 + marker * 2] = start;
      values[5 + marker * 2] = sweep;
      context.AddLabel(series, i, middle, new(middle.X - 1, middle.Y - 1, 2, 2), Math.Abs(point.Y) / total);
      start += sweep;
    }
  }

  /// <summary>A point on a circle, <paramref name="degrees"/> clockwise from the top.</summary>
  private static Point OnCircle(Point center, double radius, double degrees) {
    var radians = (degrees - 90) * Math.PI / 180;
    return new(center.X + (int)Math.Round(radius * Math.Cos(radians)), center.Y + (int)Math.Round(radius * Math.Sin(radians)));
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    if (context.Series.Count == 0)
      return;

    var chart = context.Chart!;
    var series = context.Series[0];
    var geometry = series.Geometry;
    var separator = chart.BackColor;
    for (var r = 0; r < geometry.FillRunCount; ++r) {
      var polygon = geometry.FillRun(r);
      var pointIndex = geometry.MarkerPoints[r];
      var color = geometry.Colors[r];
      if (chart.IsHovered(series, pointIndex))
        color = Lighten(color, 0.25f);

      graphics.FillPolygon(color, polygon);
      graphics.DrawPolygon(series.BorderColor.IsEmpty ? separator : series.BorderColor, polygon);
      if (chart.IsSelected(series.Points.Items[pointIndex]))
        graphics.DrawPolygon(context.Theme.SelectionBackground, polygon, 2);
    }
  }

  /// <inheritdoc/>
  public override ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0)
      return null;

    var series = context.Series[0];
    var geometry = series.Geometry;
    if (geometry.MarkerCount == 0)
      return null;

    var values = geometry.Values;
    double dx = location.X - values[0], dy = location.Y - values[1];
    var distance = Math.Sqrt(dx * dx + dy * dy);
    if (distance > values[2] || distance < values[3])
      return null;

    var angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
    for (var i = 0; i < geometry.MarkerCount; ++i) {
      var start = values[4 + i * 2];
      if (angle < start || angle >= start + values[5 + i * 2])
        continue;

      var pointIndex = geometry.MarkerPoints[i];
      return new() {
        ElementType = ChartHitTestElement.DataPoint,
        Series = series,
        SeriesIndex = context.Chart!.Series.IndexOf(series),
        PointIndex = pointIndex,
        DataPoint = series.Points[pointIndex],
        ChartArea = context.Area,
      };
    }

    return null;
  }
}
