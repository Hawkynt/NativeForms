using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// One row per category with a dot per series, joined from the lowest to the highest value
/// (<see cref="ChartType.Dumbbell"/>): what changed between two dates, or how far apart groups are.
/// </summary>
public sealed class DumbbellRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static DumbbellRenderer Dumbbell { get; } = new();

  private DumbbellRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Dumbbell;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool FirstCategoryOnTop => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation => ChartOrientation.Horizontal;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var all = context.Series;
    for (var slot = 0; slot < context.CategoryCount; ++slot) {
      int low = int.MaxValue, high = int.MinValue;
      foreach (var series in all)
        for (var i = 0; i < series.Points.Count; ++i)
          if (IsShown(series.Points.Items[i]) && context.CategoryOf(series, i) == slot) {
            var value = context.YToPixel(series.Points.Items[i].Y, series.YAxisType);
            low = Math.Min(low, value);
            high = Math.Max(high, value);
          }

      if (low < high)
        shapes.Line(-1, -1, At(context, low, context.XToPixel(slot)), At(context, high, context.XToPixel(slot)), Mix(context.Chart!.BackColor, context.Theme.ControlText, 0.45), context.Scale(3));
    }

    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (IsShown(point))
          shapes.Marker(s, i, Tip(series, i), point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle), context.Scale(series.MarkerSize * 2), this.ColorOf(series, i), context.Chart!.BackColor);
      }
    }

    // Those beside their tips come first; one that would cover another is left out, as its tip tells the value too.
    Labels(beside: true);
    Labels(beside: false);

    Point Tip(ChartSeries series, int index) => At(context, context.YToPixel(series.Points.Items[index].Y, series.YAxisType), context.XToPixel(context.CategoryOf(series, index)));

    void Labels(bool beside) {
      foreach (var series in all)
        for (var i = 0; i < series.Points.Count; ++i) {
          var point = series.Points.Items[i];
          if (!IsShown(point) || !WantsLabel(context, series, point))
            continue;

          // The left end is labelled on its left, everything else on its right, so labels stay off the line;
          // where the plot ends there, above.
          var tip = Tip(series, i);
          var size = context.Scale(series.MarkerSize * 2);
          var text = context.Chart!.FormatLabel(series, i, double.NaN);
          var font = series.Geometry.LabelFont;
          var measured = context.MeasureText(text, font);
          var gap = size / 2 + context.Scale(4);
          var x = IsLowest(context, series, i) ? tip.X - gap - measured.Width : tip.X + gap;
          if (beside != (x >= context.PlotArea.Left && x + measured.Width <= context.PlotArea.Right))
            continue;

          var box = beside
            ? new Rectangle(x, tip.Y - measured.Height / 2, measured.Width, measured.Height)
            : new(tip.X - measured.Width / 2, tip.Y - size / 2 - measured.Height, measured.Width, measured.Height);
          if (!shapes.CoversText(box))
            shapes.Text(text, font, context.Theme.ControlText, box);
        }
    }
  }

  private static bool IsLowest(ChartRenderContext context, ChartSeries series, int index) {
    var slot = context.CategoryOf(series, index);
    var value = series.Points.Items[index].Y;
    var alone = true;
    foreach (var other in context.Series)
      for (var i = 0; i < other.Points.Count; ++i) {
        if (ReferenceEquals(other, series) && i == index || !IsShown(other.Points.Items[i]) || context.CategoryOf(other, i) != slot)
          continue;

        alone = false;
        if (other.Points.Items[i].Y < value)
          return false;
      }

    return !alone;
  }
}
