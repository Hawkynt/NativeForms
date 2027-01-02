using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A grid of cells shaded by their value (<see cref="ChartType.Heatmap"/>), with the values written into them
/// (<see cref="ChartType.MatrixChart"/>): <see cref="ChartCell"/>s, or a row per series and a column per category.
/// </summary>
public sealed class HeatmapRenderer : ShapeRenderer {
  /// <summary>Shades.</summary>
  public static HeatmapRenderer Heatmap { get; } = new(ChartType.Heatmap);

  /// <summary>Shades and numbers.</summary>
  public static HeatmapRenderer MatrixChart { get; } = new(ChartType.MatrixChart);

  private HeatmapRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <summary>No legend: rows are named and the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  public override string? DescribeValues(ChartSeries series, int index) => DescribeCell(series, index);

  /// <summary>A cell's row and value.</summary>
  internal static string? DescribeCell(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    return series.Points[index] is ChartCell cell
      ? $"{cell.RowLabel ?? (cell.Row + 1).ToString(System.Globalization.CultureInfo.CurrentCulture)}: {Chart.FormatNumber(cell.Y, series.LabelFormat)}"
      : null;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    var grid = CellGrid.Read(context);
    var format = context.Series[0];
    var matrix = this.ChartType == ChartType.MatrixChart;
    var plot = MatrixLayout.Frame(context, shapes, grid.Columns, grid.Rows, c => grid.ColumnNames[c], r => grid.RowNames[r], scale.At, ValueText(format, scale.Min), ValueText(format, scale.Max));
    for (var row = 0; row < grid.Rows; ++row)
      for (var column = 0; column < grid.Columns; ++column) {
        var (s, i) = grid[row, column];
        if (s < 0 || !IsShown(context.Series[s].Points.Items[i]))
          continue;

        var series = context.Series[s];
        var point = series.Points.Items[i];
        var fill = point.Color.IsEmpty ? scale.Of(point.Y) : point.Color;
        var box = MatrixLayout.Cell(plot, grid.Columns, grid.Rows, column, row, context.Series[0].OptionsOrDefault.CellGap is >= 0 and var gap ? gap : matrix ? 2 : 1);
        shapes.Rectangle(s, i, box, fill);
        if (matrix)
          TextInside(context, context.Chart!.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, fill, box, series.LabelForeColor);
        else
          LabelInside(context, series, i, box, fill);
      }
  }
}
