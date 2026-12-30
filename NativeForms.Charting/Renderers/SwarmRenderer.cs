using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Every value of a series a dot in the column of the series: moved aside just enough not to cover another
/// (<see cref="ChartType.Beeswarm"/>), on one line (<see cref="ChartType.StripPlot"/>), or scattered across the column
/// (<see cref="ChartType.JitterPlot"/>; by the point's index, so a repaint shows the same picture).
/// </summary>
public sealed class SwarmRenderer : ShapeRenderer {
  /// <summary>Moved aside.</summary>
  public static SwarmRenderer Beeswarm { get; } = new(ChartType.Beeswarm);

  /// <summary>On one line.</summary>
  public static SwarmRenderer StripPlot { get; } = new(ChartType.StripPlot);

  /// <summary>Scattered.</summary>
  public static SwarmRenderer JitterPlot { get; } = new(ChartType.JitterPlot);

  private SwarmRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  public override int GetCategoryCount(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return context.Series.Count;
  }

  /// <inheritdoc/>
  public override string? GetCategoryLabel(ChartRenderContext context, int slot) => DensityRenderer.RowName(context, slot);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var room = context.SlotSize * 0.42;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var middle = context.XToPixel(s);
      var size = context.Scale(series.MarkerSize);
      var style = series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle;
      var order = new List<int>(series.Points.Count);
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]))
          order.Add(i);
      if (this.ChartType == ChartType.Beeswarm)
        order.Sort((a, b) => series.Points.Items[a].Y.CompareTo(series.Points.Items[b].Y) is var by and not 0 ? by : a.CompareTo(b));

      var placed = new Point[order.Count];
      for (var k = 0; k < order.Count; ++k) {
        var index = order[k];
        var y = context.YToPixel(series.Points.Items[index].Y, series.YAxisType);
        var aside = this.ChartType switch {
          ChartType.Beeswarm => Aside(placed.AsSpan(0, k), middle, y, size + 1, room),
          ChartType.JitterPlot => (Scatter(index) - 0.5) * 2 * room,
          _ => 0,
        };
        placed[k] = new(middle + (int)Math.Round(aside), y);
        var color = this.ColorOf(series, index);
        var solid = this.ChartType == ChartType.Beeswarm;
        shapes.Marker(s, index, placed[k], series.Points.Items[index].MarkerStyle ?? style, size, solid ? color : WithAlpha(color, 130), solid ? default : color);
        context.AddLabel(series, index, placed[k]);
      }
    }
  }

  /// <summary>The smallest step aside at which a dot touches none placed before; ones beyond the column's edge pile up there.</summary>
  private static double Aside(ReadOnlySpan<Point> placed, int middle, int y, int distance, double room) {
    var best = Free(placed, 0) ? 0 : double.PositiveInfinity;
    for (var i = placed.Length - 1; i >= 0 && best != 0; --i) {
      var dy = placed[i].Y - y;
      if (Math.Abs(dy) >= distance)
        continue;

      var dx = Math.Ceiling(Math.Sqrt(distance * distance - dy * dy));
      foreach (var candidate in (ReadOnlySpan<double>)[placed[i].X - middle + dx, placed[i].X - middle - dx])
        if (Math.Abs(candidate) < Math.Abs(best) && Free(placed, candidate))
          best = candidate;
    }

    return double.IsFinite(best) ? Math.Clamp(best, -room, room) : 0;

    bool Free(ReadOnlySpan<Point> placed, double aside) {
      foreach (var other in placed) {
        double dx = other.X - middle - aside, dy = other.Y - y;
        if (dx * dx + dy * dy < (distance - 1) * (distance - 1))
          return false;
      }

      return true;
    }
  }

  /// <summary>A number from 0 to 1 that looks random but follows from the index: the golden ratio's multiples spread evenly.</summary>
  private static double Scatter(int index) => (index + 1) * 0.6180339887498949 % 1;
}
