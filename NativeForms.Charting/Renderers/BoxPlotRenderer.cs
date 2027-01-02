using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// How values spread per category, from the summary Windows Forms charts use (<c>YValues</c>: lower whisker, upper
/// whisker, lower quartile, upper quartile, mean, median, outliers): as a box (<see cref="ChartType.BoxPlot"/>) or as a
/// shape as wide as the values are dense (<see cref="ChartType.Violin"/>). A <see cref="SampledPoint"/> gives the
/// violin the values themselves; from a summary it shows how dense each quarter is, and no more.
/// </summary>
public sealed class BoxPlotRenderer : ShapeRenderer {
  /// <summary>Boxes.</summary>
  public static BoxPlotRenderer BoxPlot { get; } = new(ChartType.BoxPlot);

  /// <summary>Violins.</summary>
  public static BoxPlotRenderer Violin { get; } = new(ChartType.Violin);

  private BoxPlotRenderer(ChartType type) => this.ChartType = type;

  private const int _Steps = 48;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  internal override bool StandsAtXValues => this.ChartType == ChartType.BoxPlot;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series)
      SumUp(series);
    MeasureAllValues(context, axis, ref min, ref max);
  }

  /// <summary>Gives a series of <see cref="ChartSeriesOptions.BoxPlotSeries"/> its boxes: one per series named there.</summary>
  private static void SumUp(ChartSeries series) {
    var options = series.OptionsOrDefault;
    if (options.BoxPlotSeries.Length == 0 || series.Chart is not { } chart)
      return;

    var names = TrimmedSplit.Split(options.BoxPlotSeries, ';');
    for (var i = 0; i < names.Length; ++i) {
      // "Series:Y2" names one of its values.
      var colon = names[i].LastIndexOf(":Y", StringComparison.OrdinalIgnoreCase);
      var part = colon > 0 && int.TryParse(names[i].AsSpan(colon + 2), out var digit) ? Math.Max(0, digit - 1) : 0;
      if (chart.Series.FindByName(colon > 0 ? names[i][..colon] : names[i]) is not { } source || source == series)
        continue;

      var sorted = source.Points.Items.Where(static p => !p.IsEmpty).Select(p => p.Value(part, double.NaN)).Where(double.IsFinite).Order().ToArray();
      if (sorted.Length == 0)
        continue;

      double box = options.BoxPlotPercentile, whisker = options.BoxPlotWhiskerPercentile;
      double low = At(whisker), high = At(100 - whisker);
      double[] values = [low, high, At(box), At(100 - box), sorted.Average(), At(50), .. options.ShowUnusualValues ? sorted.Where(v => v < low || v > high) : []];
      if (i < series.Points.Count)
        series.Points.Items[i].SetValues(values);
      else
        series.Points.Fill(new ChartPoint(0, values) { AxisLabel = names[i] });

      double At(double percent) {
        var place = (sorted.Length - 1) * percent / 100;
        var below = (int)place;
        return below + 1 < sorted.Length ? sorted[below] + (sorted[below + 1] - sorted[below]) * (place - below) : sorted[^1];
      }
    }
  }

  /// <summary>Lower whisker, quartile, median, quartile and upper whisker.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var values = series.Points[index].YValues;
    return values.Length < 6 ? null : $"{ValueText(series, values[0])} | {ValueText(series, values[2])} | {ValueText(series, values[5])} | {ValueText(series, values[3])} | {ValueText(series, values[1])}";
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var (offset, lane) = Lane(context, s, this.ChartType == ChartType.Violin ? 0.9 : 0.6);
      var width = context.Series.Count > 1 ? lane * 0.85 : lane;
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point) || context.IsBeyond(series, i))
          continue;

        var across = context.XToPixel(context.PlotX(series, i)) + offset;
        if (this.ChartType == ChartType.Violin)
          this.Body(context, shapes, s, i, across, width);
        else
          this.BoxAndWhiskers(context, shapes, s, i, across, width);

        // Outliers belong to the shape: the same dot, smaller.
        for (var o = 6; o < point.YValues.Length && this.ChartType == ChartType.BoxPlot && series.OptionsOrDefault.ShowUnusualValues; ++o)
          if (double.IsFinite(point.YValues[o]))
            shapes.Circle(s, i, At(context, context.YToPixel(point.YValues[o], series.YAxisType), across), context.Scale(3), WithAlpha(this.ColorOf(series, i), 160), this.ColorOf(series, i));

        if (WantsLabel(context, series, point) && double.IsFinite(point.Value(5, double.NaN))) {
          // The median, beside the shape.
          var text = point.ShownLabel is null ? ValueText(series, point.YValues[5]) : context.Chart!.FormatLabel(series, i, double.NaN);
          var size = context.MeasureText(text, series.Geometry.LabelFont);
          var y = context.YToPixel(point.YValues[5], series.YAxisType);
          var x = (int)(across + width / 2) + context.Scale(4);
          if (x + size.Width <= context.PlotArea.Right + context.Scale(8))
            shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), new(x, y - size.Height / 2, size.Width, size.Height));
        }
      }
    }
  }

  private void BoxAndWhiskers(ChartRenderContext context, ChartShapes shapes, int s, int index, double across, double width) {
    var series = context.Series[s];
    var point = series.Points.Items[index];
    var color = this.ColorOf(series, index);
    var line = context.Scale(Math.Max(1, series.LineWidth));
    int Pixel(int value, int fallback) => context.YToPixel(point.Value(value, point.Value(fallback, point.Y)), series.YAxisType);
    int low = Pixel(0, 0), high = Pixel(1, 0), lower = Pixel(2, 0), upper = Pixel(3, 1);
    var cap = width / 4;
    shapes.Line(s, -1, At(context, lower, across), At(context, low, across), color, line);
    shapes.Line(s, -1, At(context, upper, across), At(context, high, across), color, line);
    shapes.Line(s, -1, At(context, low, across - cap), At(context, low, across + cap), color, line);
    shapes.Line(s, -1, At(context, high, across - cap), At(context, high, across + cap), color, line);
    var fill = Mix(context.Chart!.BackColor, color, 0.45);
    shapes.Rectangle(s, index, Box(context, lower, upper, across, width), fill, series.BorderColor.IsEmpty ? color : series.BorderColor, line);
    if (series.OptionsOrDefault.ShowMedian && double.IsFinite(point.Value(5, double.NaN))) {
      var median = context.YToPixel(point.YValues[5], series.YAxisType);
      shapes.Line(s, -1, At(context, median, across - width / 2), At(context, median, across + width / 2), context.Theme.ControlText, context.Scale(2));
    }

    if (series.OptionsOrDefault.ShowAverage && double.IsFinite(point.Value(4, double.NaN)))
      shapes.Marker(s, -1, At(context, context.YToPixel(point.YValues[4], series.YAxisType), across), ChartMarkerStyle.Diamond, context.Scale(8), context.Chart.BackColor, context.Theme.ControlText);
  }

  private void Body(ChartRenderContext context, ChartShapes shapes, int s, int index, double across, double width) {
    var series = context.Series[s];
    var point = series.Points.Items[index];
    var color = this.ColorOf(series, index);
    Span<double> places = stackalloc double[_Steps + 1];
    Span<double> densities = stackalloc double[_Steps + 1];
    int count;
    if (point is SampledPoint { Sorted.Length: > 1 } sampled) {
      var sorted = sampled.Sorted;
      var bandwidth = ChartStatistics.Bandwidth(sorted);
      count = _Steps + 1;
      for (var k = 0; k < count; ++k) {
        places[k] = sorted[0] + (sorted[^1] - sorted[0]) * k / _Steps;
        densities[k] = ChartStatistics.DensityAt(sorted, bandwidth, places[k]);
      }
    } else
      count = Quarters(point, places, densities);

    var largest = 0d;
    foreach (var density in densities[..count])
      largest = Math.Max(largest, density);
    if (count < 2 || largest <= 0)
      return;

    Span<Point> left = stackalloc Point[count];
    Span<Point> right = stackalloc Point[count];
    for (var k = 0; k < count; ++k) {
      var value = context.YToPixel(places[k], series.YAxisType);
      var half = densities[k] / largest * width / 2;
      left[k] = At(context, value, across - half);
      right[k] = At(context, value, across + half);
    }

    Ribbon(shapes, left, right, true);
    shapes.EndPolygon(s, index, Mix(context.Chart!.BackColor, color, 0.55), series.BorderColor.IsEmpty ? color : series.BorderColor, context.Scale(Math.Max(1, series.LineWidth)));

    // The box plot inside: quartiles as a bar, the median as a dot.
    var median = point.Value(5, double.NaN);
    if (!double.IsFinite(median))
      return;

    var ink = context.Theme.ControlText;
    shapes.Line(s, -1, At(context, context.YToPixel(point.YValues[0], series.YAxisType), across), At(context, context.YToPixel(point.YValues[1], series.YAxisType), across), ink);
    shapes.Rectangle(s, -1, Box(context, context.YToPixel(point.YValues[2], series.YAxisType), context.YToPixel(point.YValues[3], series.YAxisType), across, Math.Max(3, Math.Min(width * 0.12, context.Scale(9)))), ink);
    shapes.Circle(s, -1, At(context, context.YToPixel(median, series.YAxisType), across), context.Scale(3), context.Chart.BackColor, ink);
  }

  /// <summary>A quarter of the values lies between any two neighbours of the five numbers: the shorter the stretch, the denser.</summary>
  private static int Quarters(ChartPoint point, Span<double> places, Span<double> densities) {
    if (point.YValues.Length < 6)
      return 0;

    ReadOnlySpan<double> bounds = [point.YValues[0], point.YValues[2], point.YValues[5], point.YValues[3], point.YValues[1]];
    var count = 0;
    places[count] = bounds[0];
    densities[count++] = 0;
    for (var q = 0; q < 4; ++q) {
      var length = bounds[q + 1] - bounds[q];
      if (!(length > 0))
        continue;

      places[count] = (bounds[q] + bounds[q + 1]) / 2;
      densities[count++] = 0.25 / length;
    }

    places[count] = bounds[4];
    densities[count++] = 0;
    return count;
  }
}
