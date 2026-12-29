using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Changes that add up (<see cref="ChartType.Waterfall"/>): each bar starts where the one before ended, in the rising or
/// falling colour of price charts; a <see cref="ChartTotal"/> stands from zero to the sum in the series' colour.
/// </summary>
public sealed class WaterfallRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static WaterfallRenderer Waterfall { get; } = new();

  private WaterfallRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Waterfall;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <summary>Where the bar of a point starts and ends.</summary>
  internal static (double From, double To) Range(ChartSeries series, int index) {
    var sum = 0d;
    for (var i = 0; i < index; ++i)
      if (series.Points.Items[i] is not ChartTotal && IsShown(series.Points.Items[i]))
        sum += series.Points.Items[i].Y;
    return series.Points.Items[index] is ChartTotal ? (0, sum) : (sum, sum + series.Points.Items[index].Y);
  }

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0 || context.Series[0].YAxisType != axis)
      return;

    var sum = 0d;
    min = Math.Min(min, 0);
    max = Math.Max(max, 0);
    foreach (var point in context.Series[0].Points.Items)
      if (point is not ChartTotal && IsShown(point)) {
        sum += point.Y;
        min = Math.Min(min, sum);
        max = Math.Max(max, sum);
      }
  }

  /// <summary>The sum of a total.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    return series.Points[index] is ChartTotal ? ValueText(series, Range(series, index).To) : null;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var thickness = context.SlotSize * 0.68;
    var sum = 0d;
    double last = double.NaN;
    for (var i = 0; i < series.Points.Count; ++i) {
      var point = series.Points.Items[i];
      if (!IsShown(point))
        continue;

      var isTotal = point is ChartTotal;
      double from = isTotal ? 0 : sum, to = isTotal ? sum : sum + point.Y;
      sum = to;
      var color = !point.Color.IsEmpty ? point.Color : isTotal ? series.EffectiveColor : point.Y >= 0 ? FinancialRenderer.RisingColor : FinancialRenderer.FallingColor;
      var across = context.XToPixel(context.CategoryOf(series, i));
      int start = context.YToPixel(from, series.YAxisType), end = context.YToPixel(to, series.YAxisType);
      if (double.IsFinite(last))
        shapes.Line(-1, -1, At(context, isTotal ? end : start, last + thickness / 2), At(context, isTotal ? end : start, across - thickness / 2), Mix(context.Chart!.BackColor, context.Theme.ControlText, 0.5));
      last = across;
      var box = Box(context, start, end, across, thickness);
      shapes.Rectangle(0, i, box, color, series.BorderColor);
      if (!WantsLabel(context, series, point))
        continue;

      // The change over a rise and under a fall, with its sign; the sum over a total.
      var text = point.ShownLabel is not null ? context.Chart!.FormatLabel(series, i, double.NaN) : isTotal ? ValueText(series, to) : (point.Y > 0 ? "+" : "") + ValueText(series, point.Y);
      var size = context.MeasureText(text, series.Geometry.LabelFont);
      var gap = context.Scale(2);
      var up = to >= from;
      var place = context.IsHorizontal
        ? new Rectangle(up ? box.Right + gap * 2 : box.Left - gap * 2 - size.Width, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height)
        : new Rectangle(box.X + (box.Width - size.Width) / 2, up ? box.Top - gap - size.Height : box.Bottom + gap, size.Width, size.Height);
      if (context.PlotArea.Contains(place))
        shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), place);
      else
        TextInside(context, text, series.Geometry.LabelFont, color, box, series.LabelForeColor);
    }
  }
}
