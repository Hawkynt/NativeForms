using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A line per series named at its ends: straight from its first to its last value (<see cref="ChartType.Slope"/>), or
/// through its rank among the series at every category, the highest value on top (<see cref="ChartType.Bump"/>).
/// </summary>
public sealed class SlopeRenderer : ShapeRenderer {
  /// <summary>First and last value.</summary>
  public static SlopeRenderer Slope { get; } = new(ChartType.Slope);

  /// <summary>Ranks.</summary>
  public static SlopeRenderer Bump { get; } = new(ChartType.Bump);

  private SlopeRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <summary>No legend: the lines are named at their ends.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (this.ChartType == ChartType.Slope)
      this.Ends(context, shapes);
    else
      this.Ranks(context, shapes);
  }

  private void Ends(ChartRenderContext context, ChartShapes shapes) {
    var all = context.Series;
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var ends = new (int First, int Last)[all.Count];
    string[] left = new string[all.Count], right = new string[all.Count];
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    int widestLeft = 0, widestRight = 0, named = -1, line = context.MeasureText("0", font).Height;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      ends[s] = (-1, -1);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]))
          ends[s] = (ends[s].First < 0 ? i : ends[s].First, i);
      if (ends[s].First < 0)
        continue;

      if (named < 0)
        named = s;
      double first = series.Points.Items[ends[s].First].Y, last = series.Points.Items[ends[s].Last].Y;
      min = Math.Min(min, Math.Min(first, last));
      max = Math.Max(max, Math.Max(first, last));
      left[s] = $"{series.LegendText ?? series.Name} {ValueText(series, first)}";
      right[s] = $"{ValueText(series, last)} {series.LegendText ?? series.Name}";
      widestLeft = Math.Max(widestLeft, context.MeasureText(left[s], font).Width);
      widestRight = Math.Max(widestRight, context.MeasureText(right[s], font).Width);
    }

    if (named < 0)
      return;
    if (max <= min)
      (min, max) = (min - 1, max + 1);

    var gap = context.Scale(8);
    var bounds = context.Bounds;
    widestLeft = Math.Min(widestLeft, bounds.Width / 3);
    widestRight = Math.Min(widestRight, bounds.Width / 3);
    var plot = context.PlotArea = Rectangle.FromLTRB(bounds.Left + widestLeft + gap, bounds.Top + line / 2, Math.Max(bounds.Left + widestLeft + gap + 1, bounds.Right - widestRight - gap), Math.Max(bounds.Top + line / 2 + 1, bounds.Bottom - line - gap));
    int[] leftAt = new int[all.Count], rightAt = new int[all.Count];
    shapes.Line(-1, -1, new(plot.Left, plot.Top - line / 2), new(plot.Left, plot.Bottom + line / 2), context.Theme.GridLine);
    shapes.Line(-1, -1, new(plot.Right, plot.Top - line / 2), new(plot.Right, plot.Bottom + line / 2), context.Theme.GridLine);
    Foot(NameOf(context, all[named], ends[named].First), plot.Left);
    Foot(NameOf(context, all[named], ends[named].Last), plot.Right);
    for (var s = 0; s < all.Count; ++s) {
      if (ends[s].First < 0) {
        // Out of the way of the names that are there.
        leftAt[s] = rightAt[s] = bounds.Bottom * 2;
        continue;
      }

      var series = all[s];
      Point from = new(plot.Left, Y(series.Points.Items[ends[s].First].Y)), to = new(plot.Right, Y(series.Points.Items[ends[s].Last].Y));
      (leftAt[s], rightAt[s]) = (from.Y, to.Y);
      shapes.Line(s, -1, from, to, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      this.Dot(context, shapes, s, ends[s].First, from);
      this.Dot(context, shapes, s, ends[s].Last, to);
    }

    Spread(leftAt, line, plot.Top - line / 2, plot.Bottom + line / 2);
    Spread(rightAt, line, plot.Top - line / 2, plot.Bottom + line / 2);
    for (var s = 0; s < all.Count; ++s)
      if (ends[s].First >= 0) {
        shapes.Text(left[s], font, ink, new(plot.Left - gap - widestLeft, leftAt[s] - line / 2, widestLeft, line), Drawing.ContentAlignment.MiddleRight);
        shapes.Text(right[s], font, ink, new(plot.Right + gap, rightAt[s] - line / 2, widestRight, line), Drawing.ContentAlignment.MiddleLeft);
      }

    int Y(double value) => plot.Bottom - (int)Math.Round((value - min) / (max - min) * plot.Height);

    void Foot(string name, int x) {
      var width = context.MeasureText(name, font).Width;
      shapes.Text(name, font, ink, new(Math.Clamp(x - width / 2, bounds.Left, Math.Max(bounds.Left, bounds.Right - width)), bounds.Bottom - line, width, line));
    }
  }

  private void Dot(ChartRenderContext context, ChartShapes shapes, int s, int index, Point place) {
    var series = context.Series[s];
    var style = series.Points.Items[index].MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle);
    shapes.Marker(s, index, place, style, context.Scale(series.MarkerSize + 2), this.ColorOf(series, index), context.Chart!.BackColor);
  }

  private void Ranks(ChartRenderContext context, ChartShapes shapes) {
    var all = context.Series;
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var columns = context.CategoryCount;
    var points = new int[all.Count * columns];
    var ranks = new int[all.Count * columns];
    Array.Fill(points, -1);
    var widest = 0;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]))
          points[s * columns + context.CategoryOf(series, i)] = i;
      widest = Math.Max(widest, context.MeasureText(series.LegendText ?? series.Name, font).Width);
    }

    // The rank: one more than there are higher values; of equal ones the first series is ahead.
    var last = 1;
    for (var column = 0; column < columns; ++column)
      for (var s = 0; s < all.Count; ++s) {
        if (points[s * columns + column] is not (>= 0 and var own))
          continue;

        var rank = 1;
        for (var o = 0; o < all.Count; ++o)
          if (o != s && points[o * columns + column] is >= 0 and var other
              && all[o].Points.Items[other].Y.CompareTo(all[s].Points.Items[own].Y) is var by && (by > 0 || by == 0 && o < s))
            ++rank;
        ranks[s * columns + column] = rank;
        last = Math.Max(last, rank);
      }

    var bounds = context.Bounds;
    var line = context.MeasureText("0", font).Height;
    var radius = Math.Max(context.Scale(4), Math.Min(context.Scale(11), (bounds.Height - line) / last / 2 - 1));
    var gap = context.Scale(6);
    widest = Math.Min(widest, bounds.Width / 3);
    var plot = context.PlotArea = Rectangle.FromLTRB(bounds.Left + radius, bounds.Top + radius, Math.Max(bounds.Left + radius + 1, bounds.Right - widest - gap - radius), Math.Max(bounds.Top + radius + 1, bounds.Bottom - line - gap - radius));
    var end = int.MinValue;
    for (var column = 0; column < columns; ++column) {
      var x = X(column);
      var name = context.CategoryText(column);
      var width = context.MeasureText(name, font).Width;
      var at = Math.Max(bounds.Left, x - width / 2);
      if (at < end)
        continue;

      shapes.Text(name, font, ink, new(at, bounds.Bottom - line, width, line));
      end = at + width + gap;
    }

    var path = new Point[columns];
    for (var s = 0; s < all.Count; ++s) {
      var count = 0;
      for (var column = 0; column < columns; ++column)
        if (ranks[s * columns + column] is > 0 and var rank)
          path[count++] = new(X(column), Y(rank));
      shapes.CurveVertices(path.AsSpan(0, count), true);
      shapes.EndLine(s, -1, all[s].EffectiveColor, context.Scale(all[s].LineWidth + 1), all[s].Dash);
      if (count > 0)
        shapes.Text(all[s].LegendText ?? all[s].Name, font, ink, new(path[count - 1].X + radius + gap, path[count - 1].Y - line / 2, widest, line), Drawing.ContentAlignment.MiddleLeft);
    }

    for (var s = 0; s < all.Count; ++s)
      for (var column = 0; column < columns; ++column)
        if (ranks[s * columns + column] is > 0 and var rank) {
          var color = this.ColorOf(all[s], points[s * columns + column]);
          var center = new Point(X(column), Y(rank));
          shapes.Circle(s, points[s * columns + column], center, radius, color, context.Chart.BackColor);
          TextInside(context, rank.ToString(CultureInfo.CurrentCulture), font, color, new(center.X - radius, center.Y - radius, radius * 2, radius * 2));
        }

    int X(int column) => columns < 2 ? plot.X + plot.Width / 2 : plot.X + column * plot.Width / (columns - 1);

    int Y(int rank) => last < 2 ? plot.Y + plot.Height / 2 : plot.Y + (rank - 1) * plot.Height / (last - 1);
  }
}
