using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The same time of every year over each other (<see cref="ChartType.Seasonal"/>): a faint dot per point above its month,
/// quarter, week or day (<see cref="ChartSeriesOptions.Period"/> of the first series) and a line through their means.
/// </summary>
/// <remarks>X is a date on an axis of dates, otherwise a number of months (quarters, weeks, days) counted from 0.</remarks>
public sealed class SeasonalRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static SeasonalRenderer Seasonal { get; } = new();

  private SeasonalRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Seasonal;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  private static SeasonalPeriod PeriodOf(ChartRenderContext context) => context.Series[0].OptionsOrDefault.Period;

  /// <inheritdoc/>
  public override int GetCategoryCount(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return context.Series.Count == 0 ? 0 : PeriodOf(context) switch {
      SeasonalPeriod.Quarterly => 4,
      SeasonalPeriod.Weekly => 53,
      SeasonalPeriod.Daily => 366,
      _ => 12,
    };
  }

  /// <inheritdoc/>
  public override string? GetCategoryLabel(ChartRenderContext context, int slot) {
    ArgumentNullException.ThrowIfNull(context);
    return context.Series.Count == 0 ? null : PeriodOf(context) switch {
      SeasonalPeriod.Monthly => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(slot % 12 + 1),
      SeasonalPeriod.Quarterly => $"Q{slot + 1}",
      _ => (slot + 1).ToString(CultureInfo.CurrentCulture),
    };
  }

  /// <summary>The slot of a point, or -1 for one without a place in the year.</summary>
  private int SlotOf(ChartRenderContext context, ChartSeries series, int index) {
    var x = context.Chart!.IsIndexed(series) ? index : series.Points.Items[index].XValue;
    if (context.XAxis.ScaleType != ChartScaleType.DateTime) {
      var count = this.GetCategoryCount(context);
      return double.IsFinite(x) ? (int)(((Math.Floor(x) % count) + count) % count) : -1;
    }

    if (!DateScale.IsDate(x))
      return -1;

    var date = DateTime.FromOADate(x);
    return PeriodOf(context) switch {
      SeasonalPeriod.Quarterly => (date.Month - 1) / 3,
      SeasonalPeriod.Weekly => ISOWeek.GetWeekOfYear(date) - 1,
      SeasonalPeriod.Daily => date.DayOfYear - 1,
      _ => date.Month - 1,
    };
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var slots = this.GetCategoryCount(context);
    var sums = new double[slots];
    var counts = new int[slots];
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      Array.Clear(sums);
      Array.Clear(counts);
      var (offset, _) = Lane(context, s, 0.4);
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point) || this.SlotOf(context, series, i) is not (>= 0 and var slot) || slot >= slots)
          continue;

        sums[slot] += point.Y;
        ++counts[slot];
        shapes.Circle(s, i, At(context, context.YToPixel(point.Y, series.YAxisType), context.XToPixel(slot) + offset), context.Scale(2), WithAlpha(this.ColorOf(series, i), 120));
        context.AddLabel(series, i, At(context, context.YToPixel(point.Y, series.YAxisType), context.XToPixel(slot) + offset));
      }

      // The line breaks where a time of the year has no value.
      for (var slot = 0; slot <= slots; ++slot)
        if (slot < slots && counts[slot] > 0)
          shapes.Vertex(this.Mean(context, series, slot, sums[slot] / counts[slot]));
        else
          shapes.EndLine(s, -1, series.EffectiveColor, context.Scale(series.LineWidth), series.Dash);
      if (series.HasMarkers || slots <= 12)
        for (var slot = 0; slot < slots; ++slot)
          if (counts[slot] > 0)
            shapes.Marker(s, -1, this.Mean(context, series, slot, sums[slot] / counts[slot]), series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle, context.Scale(series.MarkerSize + 1), series.EffectiveColor, context.Chart!.BackColor);
    }
  }

  private Point Mean(ChartRenderContext context, ChartSeries series, int slot, double value) => At(context, context.YToPixel(value, series.YAxisType), context.XToPixel(slot));
}
