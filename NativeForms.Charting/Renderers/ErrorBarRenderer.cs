using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// How far each value may be off (<see cref="ChartType.ErrorBar"/>): a line from its lower to its upper bound
/// (<c>YValues</c>: value, lower, upper) with a cap or a marker at both. <see cref="ChartSeriesOptions.ErrorBarSeries"/> takes
/// the values from another series, <see cref="ChartSeriesOptions.ErrorBarType"/> works out the bounds. The amounts are those
/// of ErrorBarChart of winforms-datavisualization (MIT, see THIRD-PARTY-NOTICE.DataVisualization.txt).
/// </summary>
public sealed class ErrorBarRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static ErrorBarRenderer ErrorBar { get; } = new();

  private ErrorBarRenderer() { }

  /// <summary>The share of a slot between the caps, unless the series sets its <see cref="ChartSeriesOptions.PointWidth"/>.</summary>
  private const double _Width = 0.4;

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.ErrorBar;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <summary>The series whose values the bars stand on, or <see langword="null"/>, and which of its values.</summary>
  private static ChartSeries? SourceOf(ChartSeries series, out int value) {
    value = 0;
    var name = series.OptionsOrDefault.ErrorBarSeries;
    if (name.Length == 0 || series.Chart is not { } chart)
      return null;

    // "Series:Y2" names one of its values.
    var colon = name.LastIndexOf(":Y", StringComparison.OrdinalIgnoreCase);
    if (colon > 0) {
      value = int.TryParse(name.AsSpan(colon + 2), out var digit) ? Math.Max(0, digit - 1) : 0;
      name = name[..colon];
    }

    return chart.Series.FindByName(name) is { } source && !ReferenceEquals(source, series) ? source : null;
  }

  /// <inheritdoc/>
  internal override void Prepare(ChartSeries series) {
    var points = series.Points.Items;
    var type = series.OptionsOrDefault.ErrorBarType;
    if (SourceOf(series, out var part) is { } source) {
      (series.XAxisType, series.YAxisType) = (source.XAxisType, source.YAxisType);
      var from = source.Points.Items;
      if (points.Count > from.Count)
        points.RemoveRange(from.Count, points.Count - from.Count);
      for (var i = 0; i < from.Count; ++i) {
        if (i == points.Count)
          series.Points.Fill(new());
        var (point, model) = (points[i], from[i]);
        (point.XValue, point.IsEmpty, point.AxisLabel) = (model.XValue, model.IsEmpty, model.AxisLabel);
        var value = model.Value(part, double.NaN);
        if (point.YValues is not [var known, _, _] || !known.Equals(value))
          point.SetValues([value, value, value]);
      }

      series.Indexed = source.IsXValueIndexed || Chart.AllAtZero(series);
      type ??= ChartErrorBarType.StandardError;
    }

    if (type is not { } amount || amount == ChartErrorBarType.None)
      return;

    var error = Amount(series, amount);
    foreach (var point in points) {
      var off = amount == ChartErrorBarType.Percentage ? point.Y * error / 100 : error;
      var (low, high) = (point.Y - off, point.Y + off);
      if (point.YValues is not [_, var before, var after] || !before.Equals(low) || !after.Equals(high))
        point.SetValues([point.Y, low, high]);
    }
  }

  private static double Amount(ChartSeries series, ChartErrorBarType type) {
    var given = series.OptionsOrDefault.ErrorBarAmount;
    if (type is ChartErrorBarType.FixedValue or ChartErrorBarType.Percentage)
      return double.IsNaN(given) ? 10 : given;

    double sum = 0, squares = 0;
    var count = 0;
    foreach (var point in series.Points.Items)
      if (!point.IsEmpty && double.IsFinite(point.Y)) {
        sum += point.Y;
        squares += point.Y * point.Y;
        ++count;
      }

    if (count < 2)
      return 0;

    var factor = double.IsNaN(given) ? 1 : given;
    if (type == ChartErrorBarType.StandardError)
      return factor * Math.Sqrt(squares / (count * (count - 1.0))) / 2;

    var mean = sum / count;
    squares = 0;
    foreach (var point in series.Points.Items)
      if (!point.IsEmpty && double.IsFinite(point.Y))
        squares += (point.Y - mean) * (point.Y - mean);
    return factor * Math.Sqrt(squares / (count - 1));
  }

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max)
    => MeasureAllValues(context, axis, ref min, ref max);

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var options = series.OptionsOrDefault;
      var offset = SourceOf(series, out _) is { } source ? BarRenderer.OffsetOf(context, source) : 0;
      var width = WidthOf(context, series);
      var line = context.Scale(series.LineWidth);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        double low = point.Value(1, point.Y), high = point.Value(2, point.Y);
        if (options.ErrorBarStyle == ChartErrorBarStyle.UpperError)
          low = point.Y;
        else if (options.ErrorBarStyle == ChartErrorBarStyle.LowerError)
          high = point.Y;
        if (!double.IsFinite(low) || !double.IsFinite(high))
          continue;

        var color = this.ColorOf(series, i);
        var across = context.XToPixel(context.PlotX(series, i)) + offset;
        int from = context.YToPixel(low, series.YAxisType), to = context.YToPixel(high, series.YAxisType);
        shapes.Line(s, -1, At(context, from, across), At(context, to, across), color, line, series.Dash);
        if (options.ErrorBarStyle != ChartErrorBarStyle.UpperError)
          End(from);
        if (options.ErrorBarStyle != ChartErrorBarStyle.LowerError)
          End(to);

        var value = context.YToPixel(point.Y, series.YAxisType);
        if (options.ErrorBarCenterLine)
          Cap(value);
        if (options.ErrorBarCenterMarkerStyle != ChartMarkerStyle.None)
          Mark(value, options.ErrorBarCenterMarkerStyle);
        shapes.Hit(s, i, Box(context, from, to, across, Math.Max(width, context.Scale(6))), At(context, value, across));
        context.AddLabel(series, i, At(context, context.IsHorizontal ? Math.Max(from, to) : Math.Min(from, to), across));

        void End(int place) {
          var style = point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.None);
          if (style == ChartMarkerStyle.None)
            Cap(place);
          else
            Mark(place, style);
        }

        void Cap(int place) => shapes.Line(s, -1, At(context, place, across - width / 2), At(context, place, across + width / 2), color, line);

        void Mark(int place, ChartMarkerStyle style)
          => shapes.Marker(s, -1, At(context, place, across), style, context.Scale(point.MarkerSize), point.MarkerColor.IsEmpty ? color : point.MarkerColor, point.MarkerBorderColor);
      }
    }
  }

  /// <summary>The width between the caps: a share of the slot, or of the way to the nearest neighbour where there are no slots.</summary>
  private static double WidthOf(ChartRenderContext context, ChartSeries series) {
    var options = series.OptionsOrDefault;
    if (options.PixelPointWidth > 0)
      return context.Scale(options.PixelPointWidth);

    var slot = context.SlotSize;
    if (!context.IsCategorical) {
      var gap = double.PositiveInfinity;
      for (var i = 1; i < series.Points.Count; ++i)
        if (Math.Abs(context.PlotX(series, i) - context.PlotX(series, i - 1)) is > 0 and var way)
          gap = Math.Min(gap, way);
      var start = series.Points.Count == 0 ? 0 : context.PlotX(series, 0);
      slot = double.IsInfinity(gap) ? context.Scale(40) : Math.Abs(context.XToPixel(start + gap) - context.XToPixel(start));
    }

    var share = options.PointWidth.Equals(ChartSeriesOptions.Default.PointWidth) && !series.IsCustomPropertySet("PointWidth") ? _Width : options.PointWidth;
    return Math.Min(slot * share, context.Scale(options.MaxPixelPointWidth > 0 ? options.MaxPixelPointWidth : 10_000));
  }
}
