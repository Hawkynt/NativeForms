using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The region under the points filled: down to zero (<see cref="ChartType.Area"/>, <see cref="ChartType.SplineArea"/>, <see cref="ChartType.StepArea"/>)
/// or stacked on the series before (<see cref="ChartType.StackedArea"/>, and to 100 % with <see cref="ChartType.StackedArea100"/>).
/// Stacked series add up point by point, by index.
/// </summary>
public sealed class AreaRenderer : ChartRenderer {
  /// <summary>Filled down to zero.</summary>
  public static AreaRenderer Area { get; } = new(ChartType.Area);

  /// <summary>Filled down to zero under a smooth curve.</summary>
  public static AreaRenderer SplineArea { get; } = new(ChartType.SplineArea);

  /// <summary>Filled down to zero, in steps.</summary>
  public static AreaRenderer StepArea { get; } = new(ChartType.StepArea);

  /// <summary>Stacked on the series before.</summary>
  public static AreaRenderer Stacked { get; } = new(ChartType.StackedArea);

  /// <summary>Stacked and scaled so every index adds up to 100 %.</summary>
  public static AreaRenderer Stacked100 { get; } = new(ChartType.StackedArea100);

  private AreaRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  private bool IsStacked => this.ChartType is ChartType.StackedArea or ChartType.StackedArea100;

  private bool IsCurved => this.ChartType == ChartType.SplineArea;

  private bool IsPercent => this.ChartType == ChartType.StackedArea100;

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (!this.IsStacked) {
      base.MeasureValues(context, axis, ref min, ref max);
      return;
    }

    Stacking.Measure(context.Series, axis, this.IsPercent, ref min, ref max);
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (!this.IsStacked) {
      foreach (var series in context.Series) {
        LineRenderer.LayoutPoints(context, series, this.ChartType == ChartType.StepArea);
        FillDown(context, series, this.IsCurved);
      }

      return;
    }

    var all = context.Series;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var geometry = series.Geometry;
      var points = series.Points.Items;
      var fill = Filled(series, series.EffectiveColor, 220);
      geometry.BeginRun();
      geometry.BeginFill(fill);
      var hit = context.Scale(6);
      for (var i = 0; i < points.Count; ++i) {
        var (below, above) = Stacking.Range(all, s, i, series.YAxisType, this.IsPercent);
        var pixel = context.ToPixel(context.PlotX(series, i), above, series.YAxisType);
        geometry.AddPath(pixel);
        geometry.AddFill(pixel);
        geometry.AddMarker(pixel, Rectangle.Empty, series.ColorOf(i), i);
        geometry.AddHit(new(pixel.X - hit, pixel.Y - hit, hit * 2, hit * 2), i);
        var middle = context.ToPixel(context.PlotX(series, i), (below + above) / 2, series.YAxisType);
        if (Math.Abs(above - below) > 0)
          context.AddLabel(series, i, middle, new(middle.X - 1, middle.Y - 1, 2, 2), this.IsPercent ? (above - below) / 100 : double.NaN);
      }

      // Back along the top of the series below.
      for (var i = points.Count - 1; i >= 0; --i) {
        var (below, _) = Stacking.Range(all, s, i, series.YAxisType, this.IsPercent);
        geometry.AddFill(context.ToPixel(context.PlotX(series, i), below, series.YAxisType));
      }
    }
  }

  internal override bool SharesDepth(ChartRenderContext context) => this.IsStacked;

  /// <summary>One fill polygon per path run, closed along the baseline.</summary>
  private static void FillDown(ChartRenderContext context, ChartSeries series, bool curved) {
    var geometry = series.Geometry;
    var baseline = context.Baseline(series.YAxisType);
    var fill = Filled(series, series.EffectiveColor, 200);
    for (var r = 0; r < geometry.RunCount; ++r) {
      var run = geometry.Run(r);
      if (run.Length == 0)
        continue;

      geometry.BeginFill(fill);
      geometry.AddFill(context.IsHorizontal ? new(baseline, run[0].Y) : new(run[0].X, baseline));
      foreach (var pixel in curved ? LineRenderer.Smooth(run, series.OptionsOrDefault.LineTension) : run)
        geometry.AddFill(pixel);
      geometry.AddFill(context.IsHorizontal ? new(baseline, run[^1].Y) : new(run[^1].X, baseline));
    }
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      // A solid hides what is behind it, and has its edges.
      var deep = context.Scene is not null;
      var fill = Filled(series, series.EffectiveColor, deep ? 255 : this.IsStacked ? 220 : 200);
      if (context.Chart!.IsHighlighted(series))
        fill = Lighten(fill, 0.25f);

      for (var r = 0; r < geometry.FillRunCount; ++r) {
        var polygon = geometry.FillRun(r);
        PointPainter.Shadow(graphics, context, polygon, series, true);
        PointPainter.Polygon(graphics, polygon, fill, series);
        if (deep && !series.BorderColor.IsEmpty)
          graphics.DrawPolygon(series.BorderColor, polygon, context.Scale(Math.Max(1, series.LineWidth)), series.Dash);
      }

      if (series.OptionsOrDefault.ShowMarkerLines && !this.IsStacked && !deep) {
        var baseline = context.Baseline(series.YAxisType);
        var ink = series.BorderColor.IsEmpty ? Darken(series.EffectiveColor, 0.4f) : series.BorderColor;
        for (var i = 0; i < geometry.MarkerCount; ++i) {
          var at = geometry.Markers[i];
          if (context.IsHorizontal)
            graphics.DrawLine(ink, baseline, at.Y, at.X, at.Y, context.Scale(1), series.Dash);
          else
            graphics.DrawLine(ink, at.X, baseline, at.X, at.Y, context.Scale(1), series.Dash);
        }
      }

      if (!deep)
        LineRenderer.DrawLines(context, graphics, series, series.BorderColor.IsEmpty ? series.EffectiveColor : series.BorderColor, this.IsCurved);
      if (!this.IsStacked)
        series.Look?.Empty?.Render(context, graphics, series, this.IsCurved, context.Baseline(series.YAxisType));
      DrawMarkers(context, graphics, series);
    }
  }
}

/// <summary>Sums for stacked series: each index stacks positives up from zero and negatives down from it.</summary>
internal static class Stacking {
  /// <summary>The value range the stacks of <paramref name="series"/> cover.</summary>
  public static void Measure(ChartSeriesView series, ChartAxisType axis, bool percent, ref double min, ref double max) {
    var count = 0;
    foreach (var s in series)
      if (s.YAxisType == axis)
        count = Math.Max(count, s.Points.Count);

    for (var first = 0; first < series.Count; ++first) {
      if (GroupOf(series, first) is var (_, _, leader) && leader != first)
        continue; // the group was measured with its first series

      MeasureGroup(series, series[first].OptionsOrDefault.StackedGroupName, count, axis, percent, ref min, ref max);
    }
  }

  private static void MeasureGroup(ChartSeriesView series, string group, int count, ChartAxisType axis, bool percent, ref double min, ref double max) {
    for (var i = 0; i < count; ++i) {
      double positive = 0, negative = 0;
      foreach (var s in series)
        if (s.YAxisType == axis && i < s.Points.Count && s.OptionsOrDefault.StackedGroupName == group) {
          var value = ValueOf(s.Points.Items[i]);
          if (value >= 0)
            positive += value;
          else
            negative += value;
        }

      if (percent) {
        var total = positive - negative;
        if (total > 0) {
          positive = positive / total * 100;
          negative = negative / total * 100;
        }
      }

      min = Math.Min(min, negative);
      max = Math.Max(max, positive);
    }
  }

  /// <summary>
  /// The place of a series' group among the <see cref="ChartSeriesOptions.StackedGroupName"/>s before it, how many there
  /// are up to it, and the first series of its own.
  /// </summary>
  public static (int Index, int Count, int Leader) GroupOf(ChartSeriesView series, int position) {
    int groups = 0, index = 0, leader = 0;
    for (var s = 0; s < series.Count && s <= position; ++s) {
      var first = 0;
      while (series[first].OptionsOrDefault.StackedGroupName != series[s].OptionsOrDefault.StackedGroupName)
        ++first;
      if (first == s)
        ++groups;
      if (s != position)
        continue;

      leader = first;
      for (var before = 0; before < first; ++before)
        if (GroupLeader(series, before))
          ++index;
    }

    return (index, groups, leader);
  }

  /// <summary>Whether no series before this one is of its group.</summary>
  private static bool GroupLeader(ChartSeriesView series, int position) {
    for (var s = 0; s < position; ++s)
      if (series[s].OptionsOrDefault.StackedGroupName == series[position].OptionsOrDefault.StackedGroupName)
        return false;
    return true;
  }

  /// <summary>Where the <paramref name="index"/>th point of the <paramref name="position"/>th series starts and ends in its stack.</summary>
  public static (double Below, double Above) Range(ChartSeriesView series, int position, int index, ChartAxisType axis, bool percent) {
    var own = index < series[position].Points.Count ? ValueOf(series[position].Points.Items[index]) : 0;
    double below = 0, total = 0;
    for (var s = 0; s < series.Count; ++s) {
      if (series[s].YAxisType != axis || index >= series[s].Points.Count || series[s].OptionsOrDefault.StackedGroupName != series[position].OptionsOrDefault.StackedGroupName)
        continue;

      var value = ValueOf(series[s].Points.Items[index]);
      total += Math.Abs(value);
      if (s < position && Math.Sign(value) == Math.Sign(own == 0 ? 1 : own) && value != 0)
        below += value;
    }

    var above = below + own;
    if (percent && total > 0) {
      below = below / total * 100;
      above = above / total * 100;
    }

    return (below, above);
  }

  private static double ValueOf(ChartPoint point) => point.IsEmpty || !double.IsFinite(point.Y) ? 0 : point.Y;
}
