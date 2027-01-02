using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Lying bars in the order of their values (<see cref="ChartType.OrderedBar"/>), the largest category on top; the
/// points keep the order they have.
/// </summary>
public sealed class OrderedBarRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static OrderedBarRenderer OrderedBar { get; } = new();

  private OrderedBarRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.OrderedBar;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    base.MeasureValues(context, axis, ref min, ref max);
    if (axis != ChartAxisType.Primary)
      return;

    // The categories are known and their names not yet asked for: the time to put them in order.
    var count = context.CategoryCount;
    var order = context.Shapes.Order;
    if (order.Length < count)
      context.Shapes.Order = order = new int[count];
    var totals = new double[count];
    foreach (var series in context.Series)
      for (var i = 0; i < series.Points.Count; ++i)
        if (IsShown(series.Points.Items[i]) && context.CategoryOf(series, i) is var category && category < count)
          totals[category] += series.Points.Items[i].Y;
    for (var i = 0; i < count; ++i)
      order[i] = i;
    Array.Sort(order, 0, count, Comparer<int>.Create((a, b) => totals[b].CompareTo(totals[a]) is var by and not 0 ? by : a.CompareTo(b)));
  }

  /// <inheritdoc/>
  public override string? GetCategoryLabel(ChartRenderContext context, int slot) {
    ArgumentNullException.ThrowIfNull(context);
    var order = context.Shapes.Order;
    if (slot >= order.Length)
      return null;

    foreach (var series in context.Series)
      for (var i = 0; i < series.Points.Count; ++i)
        if (context.CategoryOf(series, i) == order[slot])
          return NameOf(context, series, i);

    return null;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var slots = new int[context.CategoryCount];
    for (var slot = 0; slot < slots.Length; ++slot)
      slots[shapes.Order[slot]] = slot;
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var baseline = context.Baseline(series.YAxisType);
      var (offset, width) = Lane(context, s, 0.75);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var value = context.YToPixel(point.Y, series.YAxisType);
        var box = Box(context, baseline, value, context.XToPixel(slots[context.CategoryOf(series, i)]) + offset, width);
        shapes.Rectangle(s, i, box, this.ColorOf(series, i), series.BorderColor);
        if (!WantsLabel(context, series, point))
          continue;

        // The value beyond the end of its bar, or in the bar where the plot ends too soon.
        var text = context.Chart!.FormatLabel(series, i, double.NaN);
        var size = context.MeasureText(text, series.Geometry.LabelFont);
        var gap = context.Scale(4);
        var beyond = !context.IsHorizontal ? new Rectangle(box.X + (box.Width - size.Width) / 2, box.Y - size.Height - 1, size.Width, size.Height)
          : point.Y < 0 ? new(box.X - gap - size.Width, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height)
          : new(box.Right + gap, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height);
        if (context.PlotArea.Contains(beyond))
          shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), beyond);
        else
          TextInside(context, text, series.Geometry.LabelFont, this.ColorOf(series, i), box, series.LabelForeColor);
      }
    }
  }
}
