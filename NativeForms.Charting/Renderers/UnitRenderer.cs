using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Values as countable symbols: a hundred squares by percent (<see cref="ChartType.Waffle"/>), a dot per unit
/// (<see cref="ChartType.Unit"/>), or seats in a half circle where each party is a wedge (<see cref="ChartType.Parliament"/>).
/// </summary>
public sealed class UnitRenderer : ShapeRenderer {
  /// <summary>A hundred squares.</summary>
  public static UnitRenderer Waffle { get; } = new(ChartType.Waffle);

  /// <summary>A dot per unit.</summary>
  public static UnitRenderer Unit { get; } = new(ChartType.Unit);

  /// <summary>Seats in a half circle.</summary>
  public static UnitRenderer Parliament { get; } = new(ChartType.Parliament);

  private UnitRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The most symbols a chart shows before one starts to stand for more than one unit.</summary>
  private const int _MostSymbols = 1000;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var points = series.Points.Items;
    var total = 0d;
    foreach (var point in points)
      if (IsShown(point))
        total += Math.Max(0, point.Y);
    if (total <= 0)
      return;

    var options = series.OptionsOrDefault;
    var bounds = context.Bounds;
    var counts = new int[points.Count];
    if (this.ChartType == ChartType.Waffle) {
      Apportion(points, total, 100, counts);
      var side = options.Columns > 0 ? options.Columns : 10;
      this.Grid(context, shapes, counts, 100, side, (100 + side - 1) / side, bounds);
      return;
    }

    var unit = options.UnitValue > 0 ? options.UnitValue : UnitFor(total);
    if (total / unit > _MostSymbols * 10)
      unit = UnitFor(total);
    var units = 0;
    for (var i = 0; i < counts.Length; ++i)
      units += counts[i] = IsShown(points[i]) ? (int)Math.Round(Math.Max(0, points[i].Y) / unit) : 0;
    if (units == 0)
      return;

    if (unit != 1) {
      // Counting only works when the reader knows what is counted.
      var text = $"● = {ValueText(series, unit)}";
      var size = context.MeasureText(text, context.Chart!.Font);
      shapes.Text(text, context.Chart.Font, context.Theme.ControlText, new(bounds.X, bounds.Bottom - size.Height, bounds.Width, size.Height));
      bounds = new(bounds.X, bounds.Y, bounds.Width, Math.Max(1, bounds.Height - size.Height - context.Scale(4)));
    }

    if (this.ChartType == ChartType.Unit) {
      var columns = options.Columns > 0 ? options.Columns : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(units * (double)bounds.Width / Math.Max(1, bounds.Height))));
      this.Grid(context, shapes, counts, units, columns, (units + columns - 1) / columns, bounds);
    } else
      this.Seats(context, shapes, counts, units, bounds);
  }

  private static double UnitFor(double total) {
    var unit = 1d;
    while (total / unit > _MostSymbols)
      unit = total / (unit * 2) <= _MostSymbols ? unit * 2 : total / (unit * 5) <= _MostSymbols ? unit * 5 : unit * 10;
    return unit;
  }

  /// <summary>Shares <paramref name="places"/> out by value, the places left over to the largest remainders, so they always add up.</summary>
  internal static void Apportion(List<ChartPoint> points, double total, int places, int[] counts) {
    var rest = new double[points.Count];
    var left = places;
    for (var i = 0; i < counts.Length; ++i) {
      if (!IsShown(points[i]) || points[i].Y <= 0)
        continue;

      var exact = points[i].Y / total * places;
      counts[i] = (int)Math.Floor(exact);
      rest[i] = exact - counts[i];
      left -= counts[i];
    }

    for (; left > 0; --left) {
      var most = 0;
      for (var i = 1; i < rest.Length; ++i)
        if (rest[i] > rest[most])
          most = i;
      ++counts[most];
      rest[most] = -1;
    }
  }

  private void Grid(ChartRenderContext context, ChartShapes shapes, int[] counts, int total, int columns, int rows, Rectangle bounds) {
    var cell = Math.Min((double)bounds.Width / columns, (double)bounds.Height / rows);
    var size = Math.Max(1, (int)Math.Floor(cell * 0.86));
    double x = bounds.X + (bounds.Width - cell * columns) / 2, y = bounds.Y + (bounds.Height - cell * rows) / 2;
    context.PlotArea = new((int)x, (int)y, (int)(cell * columns), (int)(cell * rows));
    var series = context.Series[0];
    int point = 0, used = 0;
    for (var i = 0; i < total; ++i) {
      while (used >= counts[point]) {
        ++point;
        used = 0;
      }

      ++used;
      var box = new Rectangle((int)Math.Round(x + i % columns * cell + (cell - size) / 2), (int)Math.Round(y + i / columns * cell + (cell - size) / 2), size, size);
      var color = this.ColorOf(series, point);
      if (this.ChartType == ChartType.Waffle)
        shapes.Rounded(0, point, box, Math.Min(size / 4, context.Scale(2)), color);
      else
        shapes.Ellipse(0, point, box, color);
    }
  }

  /// <summary>
  /// Rows from an inner to an outer half circle with the same distance between seats everywhere, filled by
  /// angle: every party takes the same wedge of each row.
  /// </summary>
  private void Seats(ChartRenderContext context, ChartShapes shapes, int[] counts, int total, Rectangle bounds) {
    var radius = Math.Max(1, Math.Min(bounds.Width / 2, bounds.Height) - context.Scale(6));
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + (bounds.Height + radius) / 2 - context.Scale(4));
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius);
    var inner = radius * 0.4;

    // As many rows as make the distance along a row the distance between rows.
    var rows = 1;
    while (rows < 60 && Room(rows) < total)
      ++rows;
    var gap = (radius - inner) / rows;
    var lengths = 0d;
    for (var r = 0; r < rows; ++r)
      lengths += Radius(r);

    var seats = new (double Angle, double Radius)[total];
    var placed = 0;
    var along = 0d;
    for (var r = 0; r < rows; ++r) {
      along += Radius(r);
      var count = r == rows - 1 ? total - placed : (int)Math.Round(total * along / lengths) - placed;
      for (var i = 0; i < count; ++i)
        seats[placed++] = (count == 1 ? 0 : -90 + 180.0 * i / (count - 1), Radius(r));
    }

    Array.Sort(seats, static (a, b) => a.Angle != b.Angle ? a.Angle.CompareTo(b.Angle) : b.Radius.CompareTo(a.Radius));
    var size = Math.Max(1, (int)Math.Round(gap * 0.4));
    int point = 0, used = 0;
    foreach (var seat in seats) {
      while (used >= counts[point]) {
        ++point;
        used = 0;
      }

      ++used;
      shapes.Circle(0, point, ChartShapes.OnCircle(center, seat.Radius, seat.Angle), size, this.ColorOf(context.Series[0], point));
    }

    double Radius(int row) => radius - (radius - inner) / rows * (row + 0.5);

    static int Seats(double length, double gap) => (int)(length / gap) + 1;

    int Room(int count) {
      var step = (radius - inner) / count;
      var room = 0;
      for (var r = 0; r < count; ++r)
        room += Seats(Math.PI * (radius - step * (r + 0.5)), step);
      return room;
    }
  }
}
