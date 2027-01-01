namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>The value ranges an <c>AdvancedChart</c> measures: of points placed by their X, around the values and not from zero.</summary>
internal static class OriginalRanges {
  private struct Range() {
    public double Min = double.PositiveInfinity, Max = double.NegativeInfinity;

    public void Include(double value) {
      if (!double.IsFinite(value))
        return;

      this.Min = Math.Min(this.Min, value);
      this.Max = Math.Max(this.Max, value);
    }

    /// <summary>Round bounds, each replaced by the axis' own where it has one, and the interval the original draws.</summary>
    public readonly (double Min, double Max) Bounds(ChartAxis axis) {
      var (min, max) = (this.Min, this.Max);
      if (min > max)
        (min, max) = (0, 1);
      if (axis.AutoMinimum || axis.AutoMaximum)
        (min, max, _) = ChartAxis.CalculateNiceBounds(min, max);
      if (!axis.AutoMinimum)
        min = axis.Minimum;
      if (!axis.AutoMaximum)
        max = axis.Maximum;
      if (min >= max)
        max = min + 1;
      if (axis.Interval <= 0)
        axis.Layout.Interval = (max - min) / 5;
      return (min, max);
    }
  }

  public static void Apply(ChartRenderContext context) {
    var chart = context.Chart!;
    var type = chart.ChartType;
    Range x = new(), y = new(), y2 = new();
    foreach (var series in context.Series)
      foreach (var point in series.Points) {
        x.Include(point.X);
        if (series.YAxisType == ChartAxisType.Primary)
          y.Include(point.Y);
        else
          y2.Include(point.Y);
      }

    if (type is ChartType.StackedArea or ChartType.StackedArea100 or ChartType.StackedBar or ChartType.StackedColumn or ChartType.StackedBar100
        or ChartType.StackedColumn100 or ChartType.DivergingStackedBar or ChartType.StreamGraph)
      Stack(context, type, ref y);
    else if (type == ChartType.Waterfall)
      AddUp(context, ref y);

    if (chart.Companion is ChartCompanion companion) {
      for (var i = 0; i < companion.OHLCData.Count; ++i) {
        x.Include(i);
        y.Include(companion.OHLCData[i].Low);
        y.Include(companion.OHLCData[i].High);
      }

      for (var i = 0; i < companion.BoxPlotData.Count; ++i) {
        x.Include(i);
        x.Include(i + 1);
        y.Include(companion.BoxPlotData[i].Minimum);
        y.Include(companion.BoxPlotData[i].Maximum);
      }

      foreach (var cell in companion.HeatmapData) {
        x.Include(cell.Column);
        x.Include(cell.Column + 1);
        y.Include(cell.Row);
        y.Include(cell.Row + 1);
      }
    }

    (context.XMin, context.XMax) = x.Bounds(context.XAxis);
    (context.YMin, context.YMax) = y.Bounds(context.YAxis);
    (context.Y2Min, context.Y2Max) = y2.Bounds(context.Y2Axis);
  }

  /// <summary>The highest sums of the values at the same X, those below zero on their own.</summary>
  private static void Stack(ChartRenderContext context, ChartType type, ref Range y) {
    var sums = new Dictionary<double, (double Above, double Below)>();
    foreach (var series in context.Series)
      foreach (var point in series.Points) {
        var (above, below) = sums.GetValueOrDefault(point.X);
        sums[point.X] = point.Y >= 0 ? (above + point.Y, below) : (above, below - point.Y);
      }

    if (sums.Count == 0)
      return;

    double highest = 0, lowest = 0;
    foreach (var (above, below) in sums.Values) {
      highest = Math.Max(highest, above);
      lowest = Math.Max(lowest, below);
    }

    y = new();
    if (type is ChartType.StackedArea100 or ChartType.StackedBar100 or ChartType.StackedColumn100)
      (y.Min, y.Max) = (0, 100);
    else if (type == ChartType.DivergingStackedBar)
      (y.Min, y.Max) = (-Math.Max(highest, lowest), Math.Max(highest, lowest));
    else
      (y.Min, y.Max) = (-lowest, highest);
  }

  /// <summary>The running sums; a point named Start, End or Total begins anew.</summary>
  private static void AddUp(ChartRenderContext context, ref Range y) {
    var sums = new Range();
    foreach (var series in context.Series) {
      var sum = 0d;
      foreach (var point in series.Points) {
        var total = string.Equals(point.AxisLabel, "Start", StringComparison.OrdinalIgnoreCase)
          || string.Equals(point.AxisLabel, "End", StringComparison.OrdinalIgnoreCase)
          || string.Equals(point.AxisLabel, "Total", StringComparison.OrdinalIgnoreCase);
        if (!total)
          sums.Include(sum);
        sum = total ? point.Y : sum + point.Y;
        sums.Include(sum);
      }
    }

    if (sums.Min <= sums.Max)
      y = sums;
  }
}
