using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A rectangle per point in category slots: upright (<see cref="ChartType.Column"/>) or lying
/// (<see cref="ChartType.Bar"/>), side by side for several series or stacked (and to 100 %), from zero or from one
/// value of the point to the next (<see cref="ChartType.RangeColumn"/>, <see cref="ChartType.RangeBar"/>).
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

  /// <summary>Upright, from the first to the second value.</summary>
  public static BarRenderer RangeColumn { get; } = new(ChartType.RangeColumn);

  /// <summary>Lying, from the first to the second value.</summary>
  public static BarRenderer RangeBar { get; } = new(ChartType.RangeBar);

  private BarRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The share of a category slot the bars of one slot fill, as Windows Forms charts' <c>PointWidth</c> 0.8.</summary>
  public const double PointWidth = 0.8;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  internal override bool StandsAtXValues => true;

  /// <inheritdoc/>
  public override ChartOrientation DefaultOrientation
    => this.ChartType is ChartType.Bar or ChartType.StackedBar or ChartType.StackedBar100 or ChartType.RangeBar ? ChartOrientation.Horizontal : ChartOrientation.Vertical;

  /// <inheritdoc/>
  public override bool StartsFromZero => !this.IsRange;

  private bool IsRange => this.ChartType is ChartType.RangeColumn or ChartType.RangeBar;

  private bool IsStacked => this.ChartType is not (ChartType.Column or ChartType.Bar) && !this.IsRange;

  private bool IsPercent => this.ChartType is ChartType.StackedColumn100 or ChartType.StackedBar100;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (this.IsStacked)
      Stacking.Measure(context.Series, axis, this.IsPercent, ref min, ref max);
    else
      base.MeasureValues(context, axis, ref min, ref max);

    if (this.IsRange)
      foreach (var series in context.Series)
        if (series.YAxisType == axis)
          foreach (var point in series.Points.Items)
            if (!point.IsEmpty && point.Value(1, point.Y) is var to && double.IsFinite(to))
              (min, max) = (Math.Min(min, to), Math.Max(max, to));
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var all = context.Series;
    if (all.Count == 0)
      return;

    // One series may set the width for all; bars drawn behind each other have the whole of it, or a width of their own.
    var (options, beside) = this.Shared(context, all);
    // In a 3-D area the groups of a stack stand behind each other as well.
    var stands = context.Scene is not null && context.Area!.Style3D is { IsClustered: false };
    var lanes = this.IsStacked && !stands ? LanesOf(context) : beside && !this.IsStacked ? all.Count : 1;
    var shared = WidthOf(context, options, lanes);
    var minimum = context.Scale(3);
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var geometry = series.Geometry;
      var lane = this.IsStacked && stands ? 0 : this.IsStacked ? Stacking.GroupOf(all, s).Index : beside ? s : 0;
      var points = series.Points.Items;
      var width = beside || this.IsStacked || ReferenceEquals(series.OptionsOrDefault, ChartSeriesOptions.Default) ? shared : WidthOf(context, series.OptionsOrDefault, 1);
      var group = width * lanes;
      for (var i = 0; i < points.Count; ++i) {
        var point = points[i];
        if (point.IsEmpty || !double.IsFinite(point.Y) || context.IsBeyond(series, i))
          continue;

        var (from, to) = this.IsStacked
          ? Stacking.Range(all, s, i, series.YAxisType, this.IsPercent)
          : this.IsRange ? (point.Y, point.Value(1, point.Y)) : (0d, point.Y);
        if (!double.IsFinite(to))
          continue;

        var center = context.XToPixel(context.PlotX(series, i));
        var start = this.IsStacked || this.IsRange ? context.YToPixel(from, series.YAxisType) : context.Baseline(series.YAxisType);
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

        geometry.AddMarker(tip, box, series.ColorOf(i), i);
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

  /// <summary>In a 3-D area bars stand behind each other unless it is clustered.</summary>
  internal override bool SharesDepth(ChartRenderContext context) => this.IsStacked || context.Area!.Style3D is { IsClustered: true };

  private (ChartSeriesOptions Options, bool Beside) Shared(ChartRenderContext context, ChartSeriesView all) {
    var options = ChartSeriesOptions.Default;
    var beside = context.Scene is null || this.SharesDepth(context);
    foreach (var series in all) {
      if (ReferenceEquals(options, ChartSeriesOptions.Default))
        options = series.OptionsOrDefault;
      beside &= series.OptionsOrDefault.DrawSideBySide;
    }

    return (options, beside);
  }

  /// <summary>How many bars stand side by side in a slot: one per series, or per group of a stack.</summary>
  internal static int LanesOf(ChartRenderContext context)
    => context.Groups[context.GroupIndex].Renderer is BarRenderer { IsStacked: true } ? Stacking.GroupOf(context.Series, context.Series.Count).Count : context.Series.Count;

  /// <summary>How far the bars of a series stand from the middle of their slots, for what belongs to them; 0 for a series of another kind.</summary>
  internal static double OffsetOf(ChartRenderContext context, ChartSeries series) {
    for (var g = 0; g < context.GroupCount; ++g)
      if (context.Groups[g] is { Renderer: BarRenderer { IsStacked: false } bars } group && group.Series.IndexOf(series) is >= 0 and var lane) {
        var (options, beside) = bars.Shared(context, new(group.Series));
        if (!beside)
          return 0;

        var offset = (lane - (group.Series.Count - 1) / 2.0) * WidthOf(context, options, group.Series.Count);
        return context.IsHorizontal ? -offset : offset;
      }

    return 0;
  }

  internal static double WidthOf(ChartRenderContext context, ChartSeriesOptions options, int lanes) {
    var width = context.SlotSize * options.PointWidth / lanes;
    if (options.PixelPointWidth > 0)
      width = context.Scale(options.PixelPointWidth);
    if (options.MinPixelPointWidth > 0)
      width = Math.Max(width, context.Scale(options.MinPixelPointWidth));
    if (options.MaxPixelPointWidth > 0)
      width = Math.Min(width, context.Scale(options.MaxPixelPointWidth));
    return width;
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
