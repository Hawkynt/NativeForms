using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Every series against every other (<see cref="ChartType.ScatterMatrix"/>): a grid of small scatter charts, a row's
/// series upwards and a column's to the right, point by point, with the names on the diagonal.
/// </summary>
public sealed class ScatterMatrixRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ScatterMatrixRenderer ScatterMatrix { get; } = new();

  private ScatterMatrixRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.ScatterMatrix;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: the diagonal names the series.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var count = context.Series.Count;
    var ranges = new (double Min, double Max)[count];
    for (var s = 0; s < count; ++s) {
      ranges[s] = (double.PositiveInfinity, double.NegativeInfinity);
      foreach (var point in context.Series[s].Points.Items)
        if (IsShown(point))
          ranges[s] = (Math.Min(ranges[s].Min, point.Y), Math.Max(ranges[s].Max, point.Y));
    }

    var plot = context.PlotArea = context.Bounds;
    var size = context.Scale(4);
    var pad = size / 2 + context.Scale(3);
    for (var row = 0; row < count; ++row)
      for (var column = 0; column < count; ++column) {
        var box = MatrixLayout.Cell(plot, count, count, column, row, context.Scale(4));
        ChartSeries across = context.Series[column], up = context.Series[row];
        if (row == column) {
          shapes.Rectangle(-1, -1, box, Surface(context));
          shapes.Text(up.LegendText ?? up.Name, context.Chart!.Font, context.Theme.ControlText, Rectangle.Inflate(box, -2, 0));
          continue;
        }

        shapes.Rectangle(-1, -1, box, default, context.Theme.GridLine);
        var points = Math.Min(across.Points.Count, up.Points.Count);
        for (var i = 0; i < points; ++i) {
          ChartPoint a = across.Points.Items[i], b = up.Points.Items[i];
          if (!IsShown(a) || !IsShown(b) || box.Width <= pad * 2 || box.Height <= pad * 2)
            continue;

          var center = new Point(
            box.X + pad + (int)Math.Round(Share(a.Y, ranges[column]) * (box.Width - pad * 2)),
            box.Bottom - pad - (int)Math.Round(Share(b.Y, ranges[row]) * (box.Height - pad * 2)));
          shapes.Circle(row, i, center, size / 2, WithAlpha(this.ColorOf(up, i), 170));
        }
      }

    static double Share(double value, (double Min, double Max) range) => range.Max > range.Min ? (value - range.Min) / (range.Max - range.Min) : 0.5;
  }
}
