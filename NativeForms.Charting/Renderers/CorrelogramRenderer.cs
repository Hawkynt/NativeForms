using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// How closely every two series go together (<see cref="ChartType.Correlogram"/>): a grid of Pearson's correlation
/// coefficients of their values, point by point, from -1 (opposite) over 0 (unrelated) to 1 (alike).
/// </summary>
public sealed class CorrelogramRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static CorrelogramRenderer Correlogram { get; } = new();

  private CorrelogramRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Correlogram;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: rows and columns are named.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <summary>Pearson's correlation coefficient of two series, over the points both show; NaN when one of them does not vary.</summary>
  public static double Correlation(ChartSeries first, ChartSeries second) {
    ArgumentNullException.ThrowIfNull(first);
    ArgumentNullException.ThrowIfNull(second);
    int count = Math.Min(first.Points.Count, second.Points.Count), used = 0;
    double meanX = 0, meanY = 0, varianceX = 0, varianceY = 0, both = 0;
    for (var i = 0; i < count; ++i) {
      ChartPoint a = first.Points.Items[i], b = second.Points.Items[i];
      if (!IsShown(a) || !IsShown(b))
        continue;

      // Welford's update: one pass and no loss of digits for large values.
      ++used;
      double dx = a.Y - meanX, dy = b.Y - meanY;
      meanX += dx / used;
      meanY += dy / used;
      varianceX += dx * (a.Y - meanX);
      varianceY += dy * (b.Y - meanY);
      both += dx * (b.Y - meanY);
    }

    return varianceX > 0 && varianceY > 0 ? Math.Clamp(both / Math.Sqrt(varianceX * varianceY), -1, 1) : double.NaN;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var count = context.Series.Count;
    var scale = new HeatScale(context, -1, 1);
    string Name(int index) => context.Series[index].LegendText ?? context.Series[index].Name;
    var plot = MatrixLayout.Frame(context, shapes, count, count, Name, Name, scale.At, "-1", "1", square: true);
    for (var row = 0; row < count; ++row)
      for (var column = 0; column < count; ++column) {
        var value = Correlation(context.Series[row], context.Series[column]);
        var box = MatrixLayout.Cell(plot, count, count, column, row, 2);
        if (!double.IsFinite(value)) {
          shapes.Rectangle(-1, -1, box, default, context.Theme.GridLine);
          continue;
        }

        var fill = scale.Of(value);
        shapes.Rectangle(-1, -1, box, fill);
        TextInside(context, value.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture), context.Chart!.Font, fill, box);
      }
  }
}
