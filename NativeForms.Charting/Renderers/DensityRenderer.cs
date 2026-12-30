using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The series as smooth curves filled down to the axis: over each other (<see cref="ChartType.Density"/>) or each in
/// a row of its own, the first on top, on one scale and overlapping a little (<see cref="ChartType.Ridgeline"/>).
/// <see cref="ChartStatistics.Density"/> makes such a curve of raw values.
/// </summary>
public sealed class DensityRenderer : ShapeRenderer {
  /// <summary>Over each other.</summary>
  public static DensityRenderer Density { get; } = new(ChartType.Density);

  /// <summary>In rows.</summary>
  public static DensityRenderer Ridgeline { get; } = new(ChartType.Ridgeline);

  private DensityRenderer(ChartType type) => this.ChartType = type;

  /// <summary>How high the highest ridge is, in rows.</summary>
  private const double _Ridge = 1.7;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  private bool IsRows => this.ChartType == ChartType.Ridgeline;

  /// <inheritdoc/>
  public override bool InvertsValues => this.IsRows;

  /// <inheritdoc/>
  public override (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return this.IsRows ? (-_Ridge, context.Series.Count - 1 + 0.1, 1) : null;
  }

  /// <inheritdoc/>
  public override string? FormatAxisValue(ChartRenderContext context, double value) => this.IsRows ? RowName(context, value) : null;

  /// <summary>The name of the series whose row a value of the row axis is.</summary>
  internal static string RowName(ChartRenderContext context, double value) {
    ArgumentNullException.ThrowIfNull(context);
    var row = (int)Math.Round(value);
    return row >= 0 && row < context.Series.Count ? context.Series[row].LegendText ?? context.Series[row].Name : string.Empty;
  }

  /// <summary>No legend for rows: the value axis names them.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    if (!this.IsRows)
      base.GetLegendItems(series, items);
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var highest = 0d;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point))
          highest = Math.Max(highest, Math.Abs(point.Y));
    if (highest <= 0)
      highest = 1;

    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var order = ShownByX(context, series);
      if (order.Length == 0)
        continue;

      var curve = new Point[order.Length];
      for (var k = 0; k < order.Length; ++k) {
        var value = series.Points.Items[order[k]].Y;
        curve[k] = context.ToPixel(context.PlotX(series, order[k]), this.IsRows ? s - value / highest * _Ridge : value, series.YAxisType);
      }

      var baseline = this.IsRows ? context.YToPixel(s) : context.Baseline(series.YAxisType);
      var color = series.EffectiveColor;
      shapes.Vertex(new(curve[0].X, baseline));
      shapes.CurveVertices(curve);
      shapes.Vertex(new(curve[^1].X, baseline));
      shapes.EndPolygon(s, -1, WithAlpha(color, this.IsRows ? 210 : 90));
      shapes.CurveVertices(curve);
      shapes.EndLine(s, -1, this.IsRows ? context.Chart!.BackColor : color, context.Scale(this.IsRows ? 1 : series.LineWidth), series.Dash);
      if (this.IsRows)
        shapes.Line(s, -1, new(curve[0].X, baseline), new(curve[^1].X, baseline), color);
      for (var k = 0; k < order.Length; ++k) {
        var reach = Reach(curve, k);
        shapes.Hit(s, order[k], new(curve[k].X - reach, Math.Min(curve[k].Y, baseline), reach * 2, Math.Max(context.Scale(4), Math.Abs(baseline - curve[k].Y))), curve[k]);
        if (series.Points.Items[order[k]] is { } point && (point.IsValueShownAsLabel || point.ShownLabel is not null || series.IsValueShownAsLabel))
          context.AddLabel(series, order[k], curve[k]);
      }
    }
  }
}
