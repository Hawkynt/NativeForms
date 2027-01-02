using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Equal square tiles shaded by value and named (<see cref="ChartType.TileMap"/>): <see cref="ChartCell"/>s where they
/// say, other points row by row in <see cref="ChartSeriesOptions.Columns"/> columns.
/// </summary>
public sealed class TileMapRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static TileMapRenderer TileMap { get; } = new();

  private const int _Limit = 512;

  private TileMapRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.TileMap;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: tiles are named and the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    var count = 0;
    foreach (var series in context.Series)
      count += series.Points.Count;
    var across = context.Series[0].OptionsOrDefault.Columns;
    if (across <= 0)
      across = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(count * (double)Math.Max(1, context.Bounds.Width) / Math.Max(1, context.Bounds.Height))));

    int columns = 1, rows = 1, order = 0;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (Place(point, order++, across) is { Row: >= 0 and < _Limit, Column: >= 0 and < _Limit } place) {
          rows = Math.Max(rows, place.Row + 1);
          columns = Math.Max(columns, place.Column + 1);
        }

    var plot = MatrixLayout.Frame(context, shapes, columns, rows, null, null, scale.At, ValueText(context.Series[0], scale.Min), ValueText(context.Series[0], scale.Max), square: true);
    var font = context.Chart!.Font;
    var line = context.MeasureText("0", font).Height;
    order = 0;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (Place(point, order++, across) is not { Row: >= 0 and < _Limit, Column: >= 0 and < _Limit } place)
          continue;

        var box = MatrixLayout.Cell(plot, columns, rows, place.Column, place.Row, 2);
        if (!IsShown(point)) {
          shapes.Rectangle(-1, -1, box, Surface(context));
          continue;
        }

        var fill = point.Color.IsEmpty ? scale.Of(point.Y) : point.Color;
        shapes.Rounded(s, i, box, Math.Min(context.Scale(4), box.Width / 6), fill);
        var name = NameOf(context, series, i);
        if (box.Height < line * 2 + 2 || !TextInside(context, context.Chart.FormatLabel(series, i, double.NaN), series.Geometry.LabelFont, fill, new(box.X, box.Y + box.Height / 2, box.Width, line), series.LabelForeColor)) {
          TextInside(context, name, font, fill, box);
          continue;
        }

        TextInside(context, name, font, fill, new(box.X, box.Y + box.Height / 2 - line, box.Width, line));
      }
    }
  }

  private static (int Row, int Column) Place(ChartPoint point, int order, int across)
    => point is ChartCell cell ? (cell.Row, cell.Column) : (order / across, order % across);
}
