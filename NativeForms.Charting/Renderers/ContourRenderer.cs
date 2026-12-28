using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The heights of a grid of values (<see cref="ChartType.Contour"/>): between the middles of the cells they change
/// evenly, are shaded in <see cref="ChartSeriesOptions.Levels"/> steps, and lines follow where one step meets the next.
/// </summary>
public sealed class ContourRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ContourRenderer Contour { get; } = new();

  private ContourRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Contour;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <summary>No legend: the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  public override string? DescribeValues(ChartSeries series, int index) => HeatmapRenderer.DescribeCell(series, index);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    var grid = CellGrid.Read(context);
    var levels = context.Series[0].OptionsOrDefault.Levels;
    double Step(double share) => Math.Min(levels - 1, Math.Floor(share * levels)) / (levels - 1);
    var plot = MatrixLayout.Frame(context, shapes, grid.Columns, grid.Rows, c => grid.ColumnNames[c], r => grid.RowNames[r],
      share => scale.At(Step(share)), ValueText(context.Series[0], scale.Min), ValueText(context.Series[0], scale.Max));
    var field = new Field(context, grid, plot, scale);

    // The steps, as runs of pixels of one shade.
    var pixel = Math.Max(2, context.Scale(2));
    for (var y = plot.Top; y < plot.Bottom; y += pixel) {
      var height = Math.Min(pixel, plot.Bottom - y);
      int start = plot.Left, step = int.MinValue;
      for (var x = plot.Left; x < plot.Right; x += pixel) {
        var share = field.At(x + pixel / 2.0, y + height / 2.0);
        var at = double.IsNaN(share) ? -1 : Math.Min(levels - 1, (int)(share * levels));
        if (at == step)
          continue;

        if (step >= 0)
          shapes.Rectangle(-1, -1, new(start, y, x - start, height), scale.At(step / (levels - 1.0)));
        (start, step) = (x, at);
      }

      if (step >= 0)
        shapes.Rectangle(-1, -1, new(start, y, plot.Right - start, height), scale.At(step / (levels - 1.0)));
    }

    var ink = WithAlpha(context.Theme.ControlText, 120);
    var lines = new MarchingSquares(field, plot, Math.Max(3, context.Scale(5)));
    for (var level = 1; level < levels; ++level)
      lines.Trace(level / (double)levels, shapes, ink);

    for (var row = 0; row < grid.Rows; ++row)
      for (var column = 0; column < grid.Columns; ++column) {
        var (s, i) = grid[row, column];
        if (s >= 0 && IsShown(context.Series[s].Points.Items[i]))
          shapes.Hit(s, i, MatrixLayout.Cell(plot, grid.Columns, grid.Rows, column, row, 0));
      }
  }

  /// <summary>The grid as an even surface, as shares of its scale.</summary>
  private sealed class Field {
    private readonly double[] _shares;
    private readonly int _columns, _rows;
    private readonly Rectangle _plot;

    public Field(ChartRenderContext context, CellGrid grid, Rectangle plot, HeatScale scale) {
      (_columns, _rows, _plot) = (grid.Columns, grid.Rows, plot);
      _shares = new double[_columns * _rows];
      for (var row = 0; row < _rows; ++row)
        for (var column = 0; column < _columns; ++column) {
          var (s, i) = grid[row, column];
          _shares[row * _columns + column] = s < 0 || !IsShown(context.Series[s].Points.Items[i]) ? double.NaN
            : scale.Max > scale.Min ? (context.Series[s].Points.Items[i].Y - scale.Min) / (scale.Max - scale.Min) : 1;
        }
    }

    /// <summary>The share at a pixel: evenly between the middles of the four cells around it; NaN beside a missing one.</summary>
    public double At(double x, double y) {
      double u = Math.Clamp((x - _plot.X) * _columns / _plot.Width - 0.5, 0, _columns - 1), v = Math.Clamp((y - _plot.Y) * _rows / _plot.Height - 0.5, 0, _rows - 1);
      int left = Math.Min((int)u, Math.Max(0, _columns - 2)), top = Math.Min((int)v, Math.Max(0, _rows - 2));
      int right = Math.Min(left + 1, _columns - 1), bottom = Math.Min(top + 1, _rows - 1);
      double fx = u - left, fy = v - top;
      return (_shares[top * _columns + left] * (1 - fx) + _shares[top * _columns + right] * fx) * (1 - fy)
        + (_shares[bottom * _columns + left] * (1 - fx) + _shares[bottom * _columns + right] * fx) * fy;
    }
  }

  /// <summary>Finds the lines of equal height on a fine grid of samples, square by square, and joins them to long ones.</summary>
  private sealed class MarchingSquares {
    private readonly double[] _samples;
    private readonly int _columns, _rows;
    private readonly Rectangle _plot;

    public MarchingSquares(Field field, Rectangle plot, int step) {
      _plot = plot;
      _columns = Math.Max(1, plot.Width / step);
      _rows = Math.Max(1, plot.Height / step);
      _samples = new double[(_columns + 1) * (_rows + 1)];
      for (var row = 0; row <= _rows; ++row)
        for (var column = 0; column <= _columns; ++column)
          _samples[row * (_columns + 1) + column] = field.At(this.X(column), this.Y(row));
    }

    private double X(double column) => _plot.X + column * _plot.Width / _columns;

    private double Y(double row) => _plot.Y + row * _plot.Height / _rows;

    private double Sample(int column, int row) => _samples[row * (_columns + 1) + column];

    /// <summary>The number of the edge to the right of a corner, or (<paramref name="down"/>) below it.</summary>
    private int Edge(int column, int row, bool down) => (row * (_columns + 1) + column) * 2 + (down ? 1 : 0);

    public void Trace(double level, ChartShapes shapes, Color color) {
      // Each edge is crossed at most once per level and joins at most two pieces of line.
      var links = new Dictionary<int, (int First, int Second)>();
      for (var row = 0; row < _rows; ++row)
        for (var column = 0; column < _columns; ++column) {
          double a = this.Sample(column, row), b = this.Sample(column + 1, row), c = this.Sample(column + 1, row + 1), d = this.Sample(column, row + 1);
          if (double.IsNaN(a + b + c + d))
            continue;

          int top = this.Edge(column, row, false), bottom = this.Edge(column, row + 1, false), left = this.Edge(column, row, true), right = this.Edge(column + 1, row, true);
          switch ((a >= level ? 8 : 0) | (b >= level ? 4 : 0) | (c >= level ? 2 : 0) | (d >= level ? 1 : 0)) {
            case 1 or 14: Link(left, bottom); break;
            case 2 or 13: Link(bottom, right); break;
            case 3 or 12: Link(left, right); break;
            case 4 or 11: Link(top, right); break;
            case 6 or 9: Link(top, bottom); break;
            case 7 or 8: Link(left, top); break;
            case 5: // b and d are high: the middle decides whether they are joined
              if ((a + b + c + d) / 4 >= level) {
                Link(left, top);
                Link(bottom, right);
              } else {
                Link(top, right);
                Link(left, bottom);
              }

              break;
            case 10:
              if ((a + b + c + d) / 4 >= level) {
                Link(top, right);
                Link(left, bottom);
              } else {
                Link(left, top);
                Link(bottom, right);
              }

              break;
          }
        }

      // Open lines from their ends first, then the closed ones.
      var edges = new List<int>(links.Keys);
      for (var pass = 0; pass < 2; ++pass)
        foreach (var start in edges) {
          if (!links.TryGetValue(start, out var ends) || pass == 0 && ends.Second >= 0)
            continue;

          int at = start, from = -1;
          while (links.Remove(at, out var next)) {
            shapes.Vertex(this.Crossing(at, level));
            var to = next.First != from ? next.First : next.Second;
            (from, at) = (at, to);
          }

          if (at == start)
            shapes.Vertex(this.Crossing(at, level));
          shapes.EndLine(-1, -1, color);
        }

      void Link(int first, int second) {
        links[first] = links.TryGetValue(first, out var one) ? (one.First, second) : (second, -1);
        links[second] = links.TryGetValue(second, out var other) ? (other.First, first) : (first, -1);
      }
    }

    private Point Crossing(int edge, double level) {
      int corner = edge / 2, column = corner % (_columns + 1), row = corner / (_columns + 1);
      var down = (edge & 1) != 0;
      double from = this.Sample(column, row), to = down ? this.Sample(column, row + 1) : this.Sample(column + 1, row);
      var share = to == from ? 0.5 : (level - from) / (to - from);
      return new((int)Math.Round(this.X(column + (down ? 0 : share))), (int)Math.Round(this.Y(row + (down ? share : 0))));
    }
  }
}
