using Hawkynt.NativeForms.Charting.Renderers;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>
/// A renderer the original ships, drawn by the toolkit's renderer of the same chart type: so that code that makes one,
/// or derives from one to draw over it, keeps working. An override of
/// <see cref="GraphicsChartRenderer.Render(GraphicsChartRenderContext)"/> calls the base first, then draws on top.
/// </summary>
public abstract class BuiltInRenderer : GraphicsChartRenderer {
  private readonly ChartRenderer _inner;

  private WeakReference<Chart>? _drawn;

  private protected BuiltInRenderer(ChartType type) => _inner = ChartRenderers.BuiltInOrLine(type);

  internal sealed override bool PaintsByItself => false;

  /// <inheritdoc/>
  public override ChartType ChartType => _inner.ChartType;

  /// <inheritdoc/>
  public override bool UsesAxes => _inner.UsesAxes;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => _inner.SupportsMultipleSeries;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => _inner.DefaultOrientation;

  /// <inheritdoc/>
  public sealed override bool IsCategorical => _inner.IsCategorical;

  /// <inheritdoc/>
  public sealed override bool FirstCategoryOnTop => _inner.FirstCategoryOnTop;

  /// <inheritdoc/>
  public sealed override bool StartsFromZero => _inner.StartsFromZero;

  /// <inheritdoc/>
  public sealed override bool ShowsValueAxis => _inner.ShowsValueAxis;

  /// <inheritdoc/>
  public sealed override bool InvertsValues => _inner.InvertsValues;

  /// <inheritdoc/>
  public sealed override int GetCategoryCount(ChartRenderContext context) => _inner.GetCategoryCount(context);

  /// <inheritdoc/>
  public sealed override string? GetCategoryLabel(ChartRenderContext context, int slot) => _inner.GetCategoryLabel(context, slot);

  /// <inheritdoc/>
  public sealed override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) => _inner.GetValueRange(context);

  /// <inheritdoc/>
  public sealed override string? FormatAxisValue(ChartRenderContext context, double value) => _inner.FormatAxisValue(context, value);

  /// <inheritdoc/>
  public sealed override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) => _inner.MeasureValues(context, axis, ref min, ref max);

  /// <inheritdoc/>
  public sealed override void MeasureX(ChartRenderContext context, ref double min, ref double max) => _inner.MeasureX(context, ref min, ref max);

  /// <inheritdoc/>
  public sealed override string? DescribeValues(ChartSeries series, int index) => _inner.DescribeValues(series, index);

  /// <inheritdoc/>
  public sealed override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Chart is { } chart && !(_drawn?.TryGetTarget(out var last) == true && ReferenceEquals(last, chart)))
      _drawn = new(chart);
    _inner.Layout(context);
  }

  /// <summary>Takes a setting over; the chart drawn last shows it.</summary>
  private protected void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    if (_drawn?.TryGetTarget(out var chart) == true)
      chart.ModelChanged();
  }

  /// <inheritdoc/>
  public override void Render(GraphicsChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var toolkit = context.Toolkit;
    _inner.Render(toolkit, context.Graphics.Surface);
    var known = context.Known = [];
    for (var i = 0; i < toolkit.Series.Count; ++i) {
      var series = toolkit.Series[i];
      var geometry = series.Geometry;
      if (_inner is ShapeRenderer)
        for (var p = 0; p < series.Points.Count; ++p)
          Know(series.Points[p], toolkit.Shapes.BoundsOf(i, p));
      else if (geometry.HitCount > 0)
        for (var h = 0; h < geometry.HitCount; ++h)
          Know(series.Points[geometry.HitPoints[h]], geometry.Hits[h]);
      else if (_inner is ScatterRenderer)
        for (var m = 0; m < geometry.MarkerCount; ++m)
          Know(series.Points[geometry.MarkerPoints[m]], geometry.Rects[m]);
    }

    void Know(ChartPoint point, System.Drawing.Rectangle box) {
      if (!box.IsEmpty)
        context.HitTestRects[point] = known[point] = box;
    }
  }

  /// <inheritdoc/>
  public override IList<LegendItem> GetLegendItems(Chart chart) {
    ArgumentNullException.ThrowIfNull(chart);
    var items = new List<LegendItem>();
    foreach (var series in chart.Series)
      if (series.IsVisibleInLegend)
        _inner.GetLegendItems(series, items);
    return items;
  }

  /// <inheritdoc/>
  public sealed override ChartHitTestResult? HitTest(ChartRenderContext context, System.Drawing.Point location)
    => _inner.HitTest(context, location) ?? base.HitTest(context, location);
}
