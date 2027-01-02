using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Figures to count: a <see cref="ChartType.Pictogram"/> has a row per point, a figure for each
/// <see cref="ChartSeriesOptions.UnitValue"/> and the last one cut to the rest; an <see cref="ChartType.IconArray"/>
/// divides a hundred of them. A marker style other than the circle replaces the figure.
/// </summary>
public sealed class PictogramRenderer : ShapeRenderer {
  /// <summary>Rows of figures.</summary>
  public static PictogramRenderer Pictogram { get; } = new(ChartType.Pictogram);

  /// <summary>A hundred figures shared out.</summary>
  public static PictogramRenderer IconArray { get; } = new(ChartType.IconArray);

  private PictogramRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <summary>The rows of a pictogram have their names beside them, the parts of an icon array only their colour.</summary>
  protected override bool ColorsByPoint => this.ChartType == ChartType.IconArray;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    double total = 0, most = 0;
    foreach (var point in series.Points.Items)
      if (IsShown(point) && point.Y > 0) {
        total += point.Y;
        most = Math.Max(most, point.Y);
      }

    if (total <= 0)
      return;

    if (this.ChartType == ChartType.IconArray)
      this.Array(context, shapes, series, total);
    else
      this.Rows(context, shapes, series, most);
  }

  private void Array(ChartRenderContext context, ChartShapes shapes, ChartSeries series, double total) {
    var count = series.OptionsOrDefault.SymbolCount;
    var points = series.Points.Items;
    var counts = new int[points.Count];
    UnitRenderer.Apportion(points, total, count, counts);
    var bounds = context.Bounds;
    var columns = series.OptionsOrDefault.Columns > 0 ? series.OptionsOrDefault.Columns : 10;
    var rows = (count + columns - 1) / columns;
    var cell = Math.Min((double)bounds.Width / columns, (double)bounds.Height / rows);
    double x = bounds.X + (bounds.Width - cell * columns) / 2, y = bounds.Y + (bounds.Height - cell * rows) / 2;
    context.PlotArea = new((int)x, (int)y, (int)(cell * columns), (int)(cell * rows));
    int point = 0, used = 0;
    for (var i = 0; i < count; ++i) {
      while (used >= counts[point]) {
        ++point;
        used = 0;
      }

      ++used;
      Figure(shapes, series, point, new((int)Math.Round(x + i % columns * cell), (int)Math.Round(y + i / columns * cell), (int)cell, (int)cell), this.ColorOf(series, point));
    }
  }

  private void Rows(ChartRenderContext context, ChartShapes shapes, ChartSeries series, double most) {
    var points = series.Points.Items;
    var options = series.OptionsOrDefault;
    var font = context.Chart!.Font;
    var columns = options.Columns > 0 ? options.Columns : 10;
    var unit = options.UnitValue > 0 ? options.UnitValue : Round(most / columns);
    if (most / unit > 100)
      unit = Round(most / columns);
    columns = Math.Max(1, (int)Math.Ceiling(most / unit - 1e-9));
    int shown = 0, names = 0, values = 0;
    for (var i = 0; i < points.Count; ++i)
      if (IsShown(points[i])) {
        ++shown;
        names = Math.Max(names, context.MeasureText(NameOf(context, series, i), font).Width);
        if (WantsLabel(context, series, points[i]))
          values = Math.Max(values, context.MeasureText(context.Chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont).Width + context.Scale(6));
      }

    var bounds = context.Bounds;
    var line = context.MeasureText("0", font).Height;
    names = Math.Min(names, bounds.Width / 3);
    var plot = new Rectangle(bounds.X + names + context.Scale(8), bounds.Y, bounds.Width - names - context.Scale(8) - values, bounds.Height - line - context.Scale(6));
    if (plot.Width <= 0 || plot.Height <= 0)
      return;

    context.PlotArea = plot;
    var row = (double)plot.Height / shown;
    var size = (int)Math.Max(2, Math.Min(row * 0.86, (double)plot.Width / columns));
    var at = 0;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]))
        continue;

      var top = plot.Y + (int)Math.Round(row * at++ + (row - size) / 2);
      shapes.Text(NameOf(context, series, i), font, context.Theme.ControlText, new(bounds.X, top + (size - line) / 2, names, line), ContentAlignment.MiddleRight);
      var color = this.ColorOf(series, i);
      var units = Math.Max(0, points[i].Y / unit);
      var figures = (int)Math.Ceiling(units - 1e-9);
      for (var k = 0; k < figures; ++k) {
        var box = new Rectangle(plot.X + k * size, top, size, size);
        if (units - k < 1 - 1e-9) {
          Figure(shapes, series, i, box, Shade(context, color, 0.12));
          shapes.Clip = new(box.X, box.Y, Math.Max(1, (int)Math.Round(Cut(series, i, units - k) * size)), size);
        }

        Figure(shapes, series, i, box, color);
        shapes.Clip = Rectangle.Empty;
      }

      if (WantsLabel(context, series, points[i]))
        shapes.Text(context.Chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, LabelInk(context, series), new(plot.X + figures * size + context.Scale(6), top, values - context.Scale(6), size), ContentAlignment.MiddleLeft);
    }

    // Counting only works when the reader knows what is counted.
    var key = "= " + ValueText(series, unit);
    var width = context.MeasureText(key, font).Width;
    var left = bounds.X + (bounds.Width - width - line) / 2;
    Figure(shapes, series, -1, new(left, bounds.Bottom - line, line, line), series.EffectiveColor);
    shapes.Text(key, font, context.Theme.ControlText, new(left + line + context.Scale(2), bounds.Bottom - line, width + 2, line), ContentAlignment.MiddleLeft);
  }

  /// <summary>How far across its box a figure has shown <paramref name="share"/> of its width: the box leaves room at both sides.</summary>
  private static double Cut(ChartSeries series, int point, double share) => Style(series, point) is null ? 0.2 + 0.6 * share : 0.07 + 0.86 * share;

  /// <summary>1, 2 or 5 times a power of ten, at least <paramref name="value"/>.</summary>
  private static double Round(double value) {
    var power = Math.Pow(10, Math.Floor(Math.Log10(value)));
    var lead = value / power;
    return (lead <= 1 + 1e-9 ? 1 : lead <= 2 + 1e-9 ? 2 : lead <= 5 + 1e-9 ? 5 : 10) * power;
  }

  /// <summary>The marker that replaces the figure, or <see langword="null"/>.</summary>
  private static ChartMarkerStyle? Style(ChartSeries series, int point) {
    var style = (point >= 0 ? series.Points.Items[point].MarkerStyle : null) ?? series.MarkerStyle;
    return style is ChartMarkerStyle.Circle or ChartMarkerStyle.None ? null : style;
  }

  private static void Figure(ChartShapes shapes, ChartSeries series, int point, Rectangle box, Color color) {
    var middle = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
    if (Style(series, point) is { } style) {
      shapes.Marker(0, point, middle, style, (int)(box.Width * 0.86), color);
      return;
    }

    // A head over a body with round shoulders that runs out straight.
    var size = box.Height;
    var head = Math.Max(1, (int)Math.Round(size * 0.14));
    shapes.Circle(0, point, new(middle.X, box.Y + (int)Math.Round(size * 0.21)), head, color);
    double half = size * 0.24, shoulder = box.Y + size * 0.62;
    shapes.ArcVertices(new(middle.X, (int)Math.Round(shoulder)), half, -90, 180);
    shapes.Vertex(new(middle.X + (int)Math.Round(half), box.Y + (int)Math.Round(size * 0.93)));
    shapes.Vertex(new(middle.X - (int)Math.Round(half), box.Y + (int)Math.Round(size * 0.93)));
    shapes.EndPolygon(0, point, color);
  }
}
