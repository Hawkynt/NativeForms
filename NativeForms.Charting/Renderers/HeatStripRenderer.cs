using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// One row of cells per series (<see cref="ChartType.OneDimensionalHeatmap"/>), a cell per category, the stronger the
/// series' first colour the higher the value; all rows share one scale, shown by a key.
/// </summary>
public sealed class HeatStripRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static HeatStripRenderer OneDimensionalHeatmap { get; } = new();

  private HeatStripRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.OneDimensionalHeatmap;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <summary>No legend: rows are named and the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point)) {
          min = Math.Min(min, point.Y);
          max = Math.Max(max, point.Y);
        }

    if (min > max)
      return;

    int columns = context.CategoryCount, rows = context.Series.Count;
    var color = context.Series[0].EffectiveColor;
    var plot = MatrixLayout.Frame(context, shapes, columns, rows, context.CategoryText, rows > 1 ? row => context.Series[row].LegendText ?? context.Series[row].Name : null,
      share => Shade(context, color, share), ValueText(context.Series[0], min), ValueText(context.Series[0], max));

    // A strip, not a wall: a single row is no higher than 50 pixels and stands on its names.
    var height = Math.Min(plot.Height, context.Scale(50) * rows);
    if (height < plot.Height && rows == 1)
      plot = new(plot.X, plot.Bottom - height, plot.Width, height);
    for (var s = 0; s < rows; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var fill = point.Color.IsEmpty ? Shade(context, color, max > min ? (point.Y - min) / (max - min) : 1) : point.Color;
        var box = MatrixLayout.Cell(plot, columns, rows, context.CategoryOf(series, i), s, 1);
        shapes.Rectangle(s, i, box, fill);
        LabelInside(context, series, i, box, fill);
      }
    }
  }
}
