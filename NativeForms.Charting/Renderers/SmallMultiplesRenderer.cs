using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A small line chart per series in a grid of panels (<see cref="ChartType.SmallMultiples"/>), each headed by
/// its series' name. Every panel has the same scales, so heights compare across panels.
/// </summary>
public sealed class SmallMultiplesRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static SmallMultiplesRenderer SmallMultiples { get; } = new();

  private SmallMultiplesRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.SmallMultiples;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: each panel is headed by its series' name.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var chart = context.Chart!;
    var all = context.Series;
    var bounds = context.Bounds;
    double min = double.PositiveInfinity, max = double.NegativeInfinity, first = double.PositiveInfinity, last = double.NegativeInfinity;
    MeasureAllValues(context, ChartAxisType.Primary, ref min, ref max);
    MeasureAllValues(context, ChartAxisType.Secondary, ref min, ref max);
    foreach (var series in all)
      for (var i = 0; i < series.Points.Count; ++i) {
        first = Math.Min(first, X(series, i));
        last = Math.Max(last, X(series, i));
      }

    var scale = RadialScale(context, min, max);
    var span = last > first ? last - first : 1;

    // Panels near 3:2, as many columns as that takes.
    var gap = context.Scale(8);
    var columns = 1;
    var best = double.MaxValue;
    for (var c = 1; c <= all.Count; ++c) {
      var r = (all.Count + c - 1) / c;
      var ratio = Math.Abs(Math.Log((double)bounds.Width / c / Math.Max(1.0, (double)bounds.Height / r) / 1.5)) + 0.15 * (c * r - all.Count);
      if (ratio >= best)
        continue;

      best = ratio;
      columns = c;
    }

    var rows = (all.Count + columns - 1) / columns;
    int width = (bounds.Width - gap * (columns - 1)) / columns, height = (bounds.Height - gap * (rows - 1)) / rows;
    var line = context.MeasureText("0", chart.Font).Height;
    var text = Mix(chart.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? 1 : 0.7);
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var panel = new Rectangle(bounds.X + s % columns * (width + gap), bounds.Y + s / columns * (height + gap), width, height);
      shapes.Rectangle(-1, -1, panel, default, context.Theme.GridLine);
      shapes.Text(series.LegendText ?? series.Name, chart.Font, context.Theme.ControlText, new(panel.X + gap, panel.Y + gap / 2, panel.Width - gap * 2, line), Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleLeft);
      var plot = new Rectangle(panel.X + gap, panel.Y + line + gap, Math.Max(1, panel.Width - gap * 2), Math.Max(1, panel.Height - line - gap * 2));
      foreach (var value in (ReadOnlySpan<double>)[scale.Min, scale.Max]) {
        var y = Y(plot, value);
        shapes.Line(-1, -1, new(plot.Left, y), new(plot.Right, y), context.Theme.GridLine);
        if (s % columns == 0 && plot.Height > line * 2)
          shapes.Text(context.YAxis.FormatValue(value), chart.Font, text, new(plot.X, value == scale.Max ? y : y - line, plot.Width, line), Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleLeft);
      }

      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]))
          shapes.Vertex(At(plot, series, i));
        else
          shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);

      var hit = context.Scale(5);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          var at = At(plot, series, i);
          shapes.Hit(s, i, new(at.X - hit, at.Y - hit, hit * 2, hit * 2));
        }
    }

    double X(ChartSeries series, int index) => chart.IsIndexed(series) ? index + 1 : series.Points.Items[index].XValue;

    int Y(Rectangle plot, double value) => plot.Bottom - (int)Math.Round((value - scale.Min) / (scale.Max - scale.Min) * plot.Height);

    Point At(Rectangle plot, ChartSeries series, int index)
      => new(plot.X + (int)Math.Round((X(series, index) - first) / span * plot.Width), Y(plot, series.Points.Items[index].Y));
  }
}
