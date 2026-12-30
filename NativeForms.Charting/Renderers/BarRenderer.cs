using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A rectangle per point in category slots: upright (<see cref="ChartType.Column"/>) or lying
/// (<see cref="ChartType.Bar"/>), side by side for several series or stacked (and to 100 %).
/// </summary>
public sealed class BarRenderer : ChartRenderer {
  /// <summary>Upright, side by side.</summary>
  public static BarRenderer Column { get; } = new(ChartType.Column);

  /// <summary>Lying, side by side.</summary>
  public static BarRenderer Bar { get; } = new(ChartType.Bar);

  /// <summary>Upright, stacked.</summary>
  public static BarRenderer StackedColumn { get; } = new(ChartType.StackedColumn);

  /// <summary>Lying, stacked.</summary>
  public static BarRenderer StackedBar { get; } = new(ChartType.StackedBar);

  /// <summary>Upright, stacked to 100 %.</summary>
  public static BarRenderer StackedColumn100 { get; } = new(ChartType.StackedColumn100);

  /// <summary>Lying, stacked to 100 %.</summary>
  public static BarRenderer StackedBar100 { get; } = new(ChartType.StackedBar100);

  private BarRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The share of a category slot the bars of one slot fill, as Windows Forms charts' <c>PointWidth</c> 0.8.</summary>
  public const double PointWidth = 0.8;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation
    => this.ChartType is ChartType.Bar or ChartType.StackedBar or ChartType.StackedBar100 ? ChartOrientation.Horizontal : ChartOrientation.Vertical;

  private bool IsStacked => this.ChartType is not (ChartType.Column or ChartType.Bar);

  private bool IsPercent => this.ChartType is ChartType.StackedColumn100 or ChartType.StackedBar100;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (this.IsStacked)
      Stacking.Measure(context.Series, axis, this.IsPercent, ref min, ref max);
    else
      base.MeasureValues(context, axis, ref min, ref max);
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var all = context.Series;
    if (all.Count == 0)
      return;

    // One series may set the width for all; bars drawn behind each other have the whole of it.
    var options = ChartSeriesOptions.Default;
    var beside = true;
    foreach (var series in all) {
      if (ReferenceEquals(options, ChartSeriesOptions.Default))
        options = series.OptionsOrDefault;
      beside &= series.OptionsOrDefault.DrawSideBySide;
    }

    var lanes = this.IsStacked ? Stacking.GroupOf(all, all.Count).Count : beside ? all.Count : 1;
    var width = context.SlotSize * options.PointWidth / lanes;
    if (options.PixelPointWidth > 0)
      width = context.Scale(options.PixelPointWidth);
    if (options.MinPixelPointWidth > 0)
      width = Math.Max(width, context.Scale(options.MinPixelPointWidth));
    if (options.MaxPixelPointWidth > 0)
      width = Math.Min(width, context.Scale(options.MaxPixelPointWidth));
    var group = width * lanes;
    var minimum = context.Scale(3);
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var geometry = series.Geometry;
      var lane = this.IsStacked ? Stacking.GroupOf(all, s).Index : beside ? s : 0;
      var points = series.Points.Items;
      for (var i = 0; i < points.Count; ++i) {
        var point = points[i];
        if (point.IsEmpty || !double.IsFinite(point.Y))
          continue;

        var (from, to) = this.IsStacked
          ? Stacking.Range(all, s, i, series.YAxisType, this.IsPercent)
          : (0d, point.Y);
        var center = context.XToPixel(context.CategoryOf(series, i));
        var start = context.YToPixel(from, series.YAxisType);
        if (!this.IsStacked)
          start = context.Baseline(series.YAxisType);
        var end = context.YToPixel(to, series.YAxisType);
        var offset = -group / 2 + lane * width;
        Rectangle box;
        Point tip;
        if (context.IsHorizontal) {
          // The first series on top: lanes run down the slot.
          var top = (int)Math.Round(center - offset - width);
          var bottom = (int)Math.Round(center - offset);
          box = new(Math.Min(start, end), top, Math.Abs(end - start), Math.Max(1, bottom - top));
          tip = new(to >= from ? box.Right : box.Left, box.Top + box.Height / 2);
        } else {
          var left = (int)Math.Round(center + offset);
          var right = (int)Math.Round(center + offset + width);
          box = new(left, Math.Min(start, end), Math.Max(1, right - left), Math.Abs(end - start));
          tip = new(box.Left + box.Width / 2, to >= from ? box.Top : box.Bottom);
        }

        geometry.AddMarker(tip, box, point.Color.IsEmpty ? series.EffectiveColor : point.Color, i);
        var hit = box;
        if (hit.Width < minimum)
          hit = new(hit.X - (minimum - hit.Width) / 2, hit.Y, minimum, hit.Height);
        if (hit.Height < minimum)
          hit = new(hit.X, hit.Y - (minimum - hit.Height) / 2, hit.Width, minimum);
        geometry.AddHit(hit, i);
        if (this.IsStacked)
          context.AddLabel(series, i, tip, box, this.IsPercent ? (to - from) / 100 : double.NaN);
        else if (context.IsHorizontal && point.LabelPlacement is ChartLabelPlacement.Left or ChartLabelPlacement.Right or ChartLabelPlacement.Center)
          context.AddLabel(series, i, tip, box);
        else
          context.AddLabel(series, i, tip);
      }
    }
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    var chart = context.Chart!;
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      var highlighted = chart.IsHighlighted(series);
      for (var i = 0; i < geometry.MarkerCount; ++i) {
        var box = geometry.Rects[i];
        var pointIndex = geometry.MarkerPoints[i];
        var color = geometry.Colors[i];
        if (highlighted || chart.IsHovered(series, pointIndex))
          color = Lighten(color, 0.25f);

        var point = series.Points.Items[pointIndex];
        PointPainter.Bar(graphics, context, box, color, series, point);
        if (chart.IsSelected(point))
          graphics.DrawRectangle(context.Theme.SelectionBackground, Rectangle.Inflate(box, 1, 1), 2);
      }
    }
  }
}
