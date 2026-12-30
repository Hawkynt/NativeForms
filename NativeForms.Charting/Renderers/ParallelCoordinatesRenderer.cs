using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// An upright axis per category, each from its lowest to its highest value, and a line across them per series
/// (<see cref="ChartType.ParallelCoordinates"/>): measures of different units side by side.
/// </summary>
public sealed class ParallelCoordinatesRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ParallelCoordinatesRenderer ParallelCoordinates { get; } = new();

  private ParallelCoordinatesRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.ParallelCoordinates;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var columns = context.CategoryCount;
    var ranges = new (double Min, double Max)[columns];
    Array.Fill(ranges, (double.PositiveInfinity, double.NegativeInfinity));
    foreach (var series in context.Series)
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i])) {
          ref var range = ref ranges[context.CategoryOf(series, i)];
          range = (Math.Min(range.Min, series.Points.Items[i].Y), Math.Max(range.Max, series.Points.Items[i].Y));
        }

    var bounds = context.Bounds;
    var line = context.MeasureText("0", font).Height;
    var gap = context.Scale(4);
    var side = Math.Min(bounds.Width / 6, Math.Max(TextWidth(0), TextWidth(columns - 1)) / 2);
    var plot = context.PlotArea = new(bounds.X + side, bounds.Y + line + gap, Math.Max(1, bounds.Width - side * 2), Math.Max(1, bounds.Height - line * 3 - gap * 3));
    var end = int.MinValue;
    for (var column = 0; column < columns; ++column) {
      if (ranges[column].Min > ranges[column].Max)
        continue;

      var x = X(column);
      shapes.Line(-1, -1, new(x, plot.Top), new(x, plot.Bottom), Mix(context.Chart.BackColor, ink, context.Theme.IsHighContrast ? 1 : 0.5));
      var width = TextWidth(column);
      var left = Math.Clamp(x - width / 2, bounds.Left, Math.Max(bounds.Left, bounds.Right - width));
      if (left < end)
        continue;

      var format = context.Series[0];
      shapes.Text(ValueText(format, ranges[column].Max), font, ink, new(left, bounds.Y, width, line));
      shapes.Text(ValueText(format, ranges[column].Min), font, ink, new(left, plot.Bottom + gap, width, line));
      shapes.Text(context.CategoryText(column), font, ink, new(left, plot.Bottom + line + gap * 2, width, line));
      end = left + width + gap;
    }

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      foreach (var index in ShownByX(context, series))
        shapes.Vertex(Place(series, index));
      shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var place = Place(series, i);
        shapes.Marker(s, i, place, point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle), context.Scale(series.MarkerSize), this.ColorOf(series, i), context.Chart.BackColor);
        context.AddLabel(series, i, place);
      }
    }

    int X(int column) => columns < 2 ? plot.X + plot.Width / 2 : plot.X + (int)((long)column * plot.Width / (columns - 1));

    Point Place(ChartSeries series, int index) {
      var column = context.CategoryOf(series, index);
      var (min, max) = ranges[column];
      return new(X(column), plot.Bottom - (int)Math.Round((max > min ? (series.Points.Items[index].Y - min) / (max - min) : 0.5) * plot.Height));
    }

    int TextWidth(int column) {
      if (column < 0 || ranges[column].Min > ranges[column].Max)
        return 0;

      var format = context.Series[0];
      return Math.Max(context.MeasureText(context.CategoryText(column), font).Width,
        Math.Max(context.MeasureText(ValueText(format, ranges[column].Min), font).Width, context.MeasureText(ValueText(format, ranges[column].Max), font).Width));
    }
  }
}
