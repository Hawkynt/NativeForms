using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A line per series without axes, grid or legend (<see cref="ChartType.Sparkline"/>), each in a row and a scale
/// of its own, with a dot at the last point and, when labels are on, its value beside it.
/// </summary>
public sealed class SparklineRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static SparklineRenderer Sparkline { get; } = new();

  private SparklineRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Sparkline;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: with more than one series each row is named.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var all = context.Series;
    var chart = context.Chart!;
    var bounds = context.Bounds;
    var margin = context.Scale(5);
    int names = 0, values = 0;
    foreach (var series in all) {
      if (all.Count > 1)
        names = Math.Max(names, context.MeasureText(series.LegendText ?? series.Name, chart.Font).Width);
      var last = Last(series);
      if (last >= 0 && WantsLabel(context, series, series.Points.Items[last]))
        values = Math.Max(values, context.MeasureText(chart.FormatLabel(series, last, double.NaN), series.Geometry.LabelFont).Width);
    }

    names = Math.Min(names, bounds.Width / 3);
    var left = bounds.X + margin + (names > 0 ? names + margin : 0);
    var right = bounds.Right - margin - (values > 0 ? values + margin : 0);
    var height = bounds.Height / all.Count;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var last = Last(series);
      if (last < 0)
        continue;

      double min = double.PositiveInfinity, max = double.NegativeInfinity;
      foreach (var point in series.Points.Items)
        if (IsShown(point)) {
          min = Math.Min(min, point.Y);
          max = Math.Max(max, point.Y);
        }

      var row = new Rectangle(left, bounds.Y + s * height + margin, Math.Max(1, right - left), Math.Max(1, height - margin * 2));
      var pixels = new Point[series.Points.Count];
      var line = context.Scale(series.LineWidth);
      for (var i = 0; i < pixels.Length; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point)) {
          shapes.EndLine(s, -1, series.EffectiveColor, line, series.Dash);
          pixels[i] = i > 0 ? pixels[i - 1] : row.Location;
          continue;
        }

        pixels[i] = new(row.X + (pixels.Length == 1 ? row.Width : i * row.Width / (pixels.Length - 1)),
          max > min ? row.Bottom - (int)Math.Round((point.Y - min) / (max - min) * row.Height) : row.Y + row.Height / 2);
        shapes.Vertex(pixels[i]);
      }

      shapes.EndLine(s, -1, series.EffectiveColor, line, series.Dash);
      for (var i = 0; i < pixels.Length; ++i)
        if (i != last && IsShown(series.Points.Items[i])) {
          var reach = Reach(pixels, i);
          shapes.Hit(s, i, new(pixels[i].X - reach, row.Y, reach * 2, row.Height), pixels[i]);
        }

      shapes.Marker(s, last, pixels[last], ChartMarkerStyle.Circle, context.Scale(7), series.EffectiveColor);
      var text = context.MeasureText("0", chart.Font).Height;
      if (names > 0)
        shapes.Text(series.LegendText ?? series.Name, chart.Font, context.Theme.ControlText, new(bounds.X + margin, row.Y + (row.Height - text) / 2, names, text), ContentAlignment.MiddleLeft);
      if (values > 0 && WantsLabel(context, series, series.Points.Items[last]))
        shapes.Text(chart.FormatLabel(series, last, double.NaN), series.Geometry.LabelFont, LabelInk(context, series),
          new(right + margin, Math.Clamp(pixels[last].Y - text / 2, bounds.Y, bounds.Bottom - text), values, text), ContentAlignment.MiddleLeft);
    }
  }

  private static int Last(ChartSeries series) {
    for (var i = series.Points.Count - 1; i >= 0; --i)
      if (IsShown(series.Points.Items[i]))
        return i;

    return -1;
  }
}
