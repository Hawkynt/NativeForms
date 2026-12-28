using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The points of one series as slices of equal angle, clockwise from the top. The value is the slice's
/// radius (<see cref="ChartType.PolarArea"/>) or its area (<see cref="ChartType.Nightingale"/>), on rings at round values.
/// </summary>
public sealed class PolarAreaRenderer : ShapeRenderer {
  /// <summary>The radius follows the value.</summary>
  public static PolarAreaRenderer PolarArea { get; } = new(ChartType.PolarArea);

  /// <summary>The area follows the value.</summary>
  public static PolarAreaRenderer Nightingale { get; } = new(ChartType.Nightingale);

  private PolarAreaRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var chart = context.Chart!;
    var (center, radius) = Disc(context, context.Scale(4));
    var count = 0;
    var largest = 0d;
    foreach (var point in series.Points.Items)
      if (IsShown(point)) {
        ++count;
        largest = Math.Max(largest, Math.Abs(point.Y));
      }

    if (count == 0 || largest <= 0)
      return;

    var byArea = this.ChartType == ChartType.Nightingale;
    var scale = RadialScale(context, 0, largest);
    for (var value = scale.Min + scale.Interval; value <= scale.Max + scale.Interval * 1e-9; value += scale.Interval)
      shapes.Circle(-1, -1, center, Radius(value), default, context.Theme.GridLine);

    var start = 0d;
    for (var i = 0; i < series.Points.Count; ++i) {
      var point = series.Points.Items[i];
      if (!IsShown(point))
        continue;

      var sweep = 360.0 / count;
      var outer = Radius(Math.Abs(point.Y));
      var color = this.ColorOf(series, i);
      shapes.Sector(0, i, center, 0, outer, start, sweep, color, series.BorderColor.IsEmpty ? chart.BackColor : series.BorderColor, context.Scale(2));
      if (WantsLabel(context, series, point)) {
        // Inside where the slice is wide enough, else past its rim.
        var text = chart.FormatLabel(series, i, double.NaN);
        var size = context.MeasureText(text, series.Geometry.LabelFont);
        var inside = outer * 0.72 * Math.Min(1, 2 * Math.Tan(Math.Min(85, sweep / 2) * Math.PI / 180)) > size.Width + context.Scale(4) && outer > size.Height * 3;
        var at = ChartShapes.OnCircle(center, inside ? outer * 0.72 : Math.Min(radius - size.Height / 2, outer + size.Height * 0.8), start + sweep / 2);
        shapes.Text(text, series.Geometry.LabelFont, inside ? InkOn(context, color) : context.Theme.ControlText, new(at.X - size.Width / 2, at.Y - size.Height / 2, size.Width, size.Height));
      }

      start += sweep;
    }

    int Radius(double value) {
      var share = Math.Clamp((value - scale.Min) / (scale.Max - scale.Min), 0, 1);
      return (int)Math.Round((byArea ? Math.Sqrt(share) : share) * radius);
    }
  }
}
