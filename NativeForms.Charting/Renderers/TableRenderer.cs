using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The values as a table (<see cref="ChartType.TableChart"/>): a column per series, in the series' own label format, and
/// a row per category; shaded, each column on its own scale (<see cref="ChartType.TableHeatmap"/>).
/// </summary>
public sealed class TableRenderer : ShapeRenderer {
  /// <summary>Numbers.</summary>
  public static TableRenderer TableChart { get; } = new(ChartType.TableChart);

  /// <summary>Numbers on shades.</summary>
  public static TableRenderer TableHeatmap { get; } = new(ChartType.TableHeatmap);

  private TableRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <summary>No legend: the head of the table names the series.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var all = context.Series;
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var bounds = context.Bounds;
    var pad = context.Scale(6);
    var line = context.MeasureText("0", font).Height;
    int rows = context.CategoryCount, names = 0;
    for (var row = 0; row < rows; ++row)
      names = Math.Max(names, context.MeasureText(context.CategoryText(row), font).Width);
    names = Math.Min(names + pad * 2, bounds.Width / 3);

    // Rows as high as there is room, up to twice a line; what does not fit is counted in the last row.
    var height = Math.Clamp(bounds.Height / (rows + 1), line + 2, line * 2);
    var fit = Math.Max(0, bounds.Height / height - 1);
    var shown = rows <= fit ? rows : Math.Max(0, fit - 1);
    var plot = context.PlotArea = new(bounds.X, bounds.Y, bounds.Width, Math.Min(bounds.Height, height * (1 + Math.Min(rows, fit))));
    var shaded = this.ChartType == ChartType.TableHeatmap;
    for (var row = 0; row < shown; ++row) {
      if (!shaded && row % 2 == 0)
        shapes.Rectangle(-1, -1, new(plot.X, Top(row), plot.Width, height), Surface(context, 0.05));
      shapes.Text(context.CategoryText(row), font, ink, new(plot.X + pad, Top(row), names - pad, height), ContentAlignment.MiddleLeft);
    }

    if (shown < rows)
      shapes.Text($"… +{rows - shown}", font, ink, new(plot.X + pad, Top(shown), plot.Width - pad * 2, height), ContentAlignment.MiddleLeft);

    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      int left = plot.X + names + (plot.Width - names) * s / all.Count, right = plot.X + names + (plot.Width - names) * (s + 1) / all.Count;
      shapes.Text(series.LegendText ?? series.Name, font, ink, new(left, plot.Y, right - left - pad, height), ContentAlignment.MiddleRight);
      double min = double.PositiveInfinity, max = double.NegativeInfinity;
      foreach (var point in series.Points.Items)
        if (IsShown(point))
          (min, max) = (Math.Min(min, point.Y), Math.Max(max, point.Y));

      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point) || context.CategoryOf(series, i) is var row && row >= shown)
          continue;

        var box = new Rectangle(left, Top(row), right - left, height);
        var fill = !point.Color.IsEmpty ? point.Color : shaded ? Shade(context, all[0].EffectiveColor, max > min ? (point.Y - min) / (max - min) * 0.8 : 0.4) : default;
        if (fill.IsEmpty)
          shapes.Hit(s, i, box);
        else
          shapes.Rectangle(s, i, new(box.X + 1, box.Y + 1, box.Width - 1, box.Height - 1), fill);
        shapes.Text(context.Chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, fill.IsEmpty ? ink : InkOn(context, fill), new(box.X, box.Y, box.Width - pad, box.Height), ContentAlignment.MiddleRight);
      }
    }

    shapes.Line(-1, -1, new(plot.Left, plot.Y + height), new(plot.Right - 1, plot.Y + height), ink);

    int Top(int row) => plot.Y + height * (row + 1);
  }
}
