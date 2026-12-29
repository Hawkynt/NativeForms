using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>The points of an area as a grid: <see cref="ChartCell"/>s by their row and column, other points a row per series.</summary>
internal sealed class CellGrid {
  /// <summary>No grid has more rows or columns: a stray index must not reserve the memory.</summary>
  private const int _Limit = 2048;

  public int Columns { get; private init; }

  public int Rows { get; private init; }

  public string[] ColumnNames { get; private init; } = [];

  public string[] RowNames { get; private init; } = [];

  private (int Series, int Point)[] Cells { get; init; } = [];

  /// <summary>The series and point in a cell, or -1.</summary>
  public (int Series, int Point) this[int row, int column] => this.Cells[row * this.Columns + column];

  public static CellGrid Read(ChartRenderContext context) {
    int columns = 0, rows = 0;
    for (var s = 0; s < context.Series.Count; ++s)
      for (var i = 0; i < context.Series[s].Points.Count; ++i) {
        var (row, column) = Place(context, s, i);
        if (row is < 0 or >= _Limit || column is < 0 or >= _Limit)
          continue;

        rows = Math.Max(rows, row + 1);
        columns = Math.Max(columns, column + 1);
      }

    var cells = new (int, int)[rows * columns];
    Array.Fill(cells, (-1, -1));
    string[] rowNames = new string[rows], columnNames = new string[columns];
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var (row, column) = Place(context, s, i);
        if (row < 0 || row >= rows || column < 0 || column >= columns)
          continue;

        var point = series.Points.Items[i];
        cells[row * columns + column] = (s, i);
        if (point is ChartCell cell) {
          rowNames[row] ??= cell.RowLabel!;
          columnNames[column] ??= cell.ShownAxisLabel!;
        } else {
          rowNames[row] ??= series.LegendText ?? series.Name;
          columnNames[column] ??= ShapeRenderer.PointName(context, series, i);
        }
      }
    }

    for (var row = 0; row < rows; ++row)
      rowNames[row] ??= (row + 1).ToString(CultureInfo.CurrentCulture);
    for (var column = 0; column < columns; ++column)
      columnNames[column] ??= (column + 1).ToString(CultureInfo.CurrentCulture);
    return new() { Columns = columns, Rows = rows, Cells = cells, RowNames = rowNames, ColumnNames = columnNames };
  }

  private static (int Row, int Column) Place(ChartRenderContext context, int s, int i)
    => context.Series[s].Points.Items[i] is ChartCell cell ? (cell.Row, cell.Column) : (s, context.CategoryOf(context.Series[s], i));
}

/// <summary>
/// The colours of a range of values: one hue from faint to full, or, where values lie on both sides of zero, two hues
/// that fade towards it.
/// </summary>
internal readonly struct HeatScale {
  private readonly ChartRenderContext _context;
  private readonly Color _low, _high;
  private readonly bool _diverging;

  public HeatScale(ChartRenderContext context, double min, double max) {
    var first = context.Series[0];
    _context = context;
    _high = first.EffectiveColor;
    _diverging = min < 0 && max > 0;
    _low = !_diverging ? default : first.OptionsOrDefault.LowColor is { IsEmpty: false } own ? own : context.Chart!.PaletteColor(1);
    if (_diverging)
      (min, max) = (-Math.Max(-min, max), Math.Max(-min, max));
    this.Min = min;
    this.Max = max;
  }

  public double Min { get; }

  public double Max { get; }

  /// <summary>The colour <paramref name="share"/> of the way from the lowest to the highest value.</summary>
  public Color At(double share) {
    if (!_diverging)
      return ShapeRenderer.ShadeOf(_context, _high, share);

    return ShapeRenderer.Mix(ShapeRenderer.SurfaceOf(_context), share < 0.5 ? _low : _high, Math.Abs(share - 0.5) * 2);
  }

  public Color Of(double value) => this.At(this.Max > this.Min ? (value - this.Min) / (this.Max - this.Min) : 1);

  /// <summary>The scale over every shown value of the area's series; <see langword="null"/> without one.</summary>
  public static HeatScale? Over(ChartRenderContext context) {
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (ShapeRenderer.Shown(point)) {
          min = Math.Min(min, point.Y);
          max = Math.Max(max, point.Y);
        }

    return min > max ? null : new(context, min, max);
  }
}
