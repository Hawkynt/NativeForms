using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Bars bent around a centre (<see cref="ChartType.RadialBar"/>): a ring per point, the first outside, three quarters
/// of a circle for the end of the scale; the names stand in the quarter that stays free.
/// </summary>
public sealed class RadialBarRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static RadialBarRenderer RadialBar { get; } = new();

  private const double _Sweep = 270;

  private RadialBarRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.RadialBar;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <summary>No legend: the rings are named.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    int count = 0, ring = 0;
    var largest = 0d;
    foreach (var point in series.Points.Items)
      if (IsShown(point)) {
        ++count;
        largest = Math.Max(largest, point.Y);
      }

    if (count == 0)
      return;

    var font = context.Chart!.Font;
    var line = context.MeasureText("0", font).Height;
    var (center, radius) = Disc(context, line);
    var scale = RadialScale(context, 0, largest);
    double inner = radius * 0.28, pitch = (radius - inner) / count, thickness = Math.Max(1, pitch - Math.Max(1, pitch * 0.2));
    var steps = (int)Math.Round((scale.Max - scale.Min) / scale.Interval);
    for (var k = 0; k <= steps; ++k) {
      var angle = _Sweep * k / steps;
      shapes.Line(-1, -1, ChartShapes.OnCircle(center, inner, angle), ChartShapes.OnCircle(center, radius + context.Scale(2), angle), context.Theme.GridLine);
      if (k == 0 || steps > 6 && k % 2 != 0)
        continue;

      var text = context.YAxis.FormatValue(scale.Min + k * scale.Interval);
      var size = context.MeasureText(text, font);
      var at = ChartShapes.OnCircle(center, radius + size.Height / 2.0 + context.Scale(3), angle);
      var x = angle < 170 ? angle < 10 ? at.X - size.Width / 2 : at.X - size.Height / 2 : angle > 190 ? at.X + size.Height / 2 - size.Width : at.X - size.Width / 2;
      shapes.Text(text, font, context.Theme.ControlText, new(Math.Clamp(x, context.Bounds.Left, Math.Max(context.Bounds.Left, context.Bounds.Right - size.Width)), at.Y - size.Height / 2, size.Width, size.Height));
    }

    for (var i = 0; i < series.Points.Count; ++i) {
      var point = series.Points.Items[i];
      if (!IsShown(point))
        continue;

      double outer = radius - ring * pitch, from = outer - thickness, share = Math.Clamp((point.Y - scale.Min) / (scale.Max - scale.Min), 0, 1);
      ++ring;
      var color = this.ColorOf(series, i);
      shapes.Sector(-1, -1, center, from, outer, 0, _Sweep, Surface(context));
      shapes.Sector(0, i, center, from, outer, 0, Math.Max(0.5, _Sweep * share), color);
      if (pitch < line * 0.8)
        continue;

      // The name before the start of its ring, the value after the end of the bar or in it.
      var name = NameOf(context, series, i);
      var room = center.X - context.Scale(6) - context.Bounds.Left;
      var width = Math.Min(room, context.MeasureText(name, font).Width);
      shapes.Text(name, font, context.Theme.ControlText, new(center.X - context.Scale(6) - width, center.Y - (int)Math.Round((from + outer) / 2) - line / 2, width, line), Drawing.ContentAlignment.MiddleRight);
      if (WantsLabel(context, series, point))
        TextInSector(context, context.Chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, color, center, from - 2, outer + 2, Math.Max(0, _Sweep * share - 40), Math.Min(40, _Sweep * share), series.LabelForeColor);
    }
  }
}
