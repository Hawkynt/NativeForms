using System.Globalization;

namespace Hawkynt.NativeForms.Charting;

/// <summary>Which way points are sorted.</summary>
public enum ChartPointSortOrder {
  /// <summary>The smallest first.</summary>
  Ascending,

  /// <summary>The largest first.</summary>
  Descending,
}

/// <summary>The part of a date <see cref="ChartDataManipulator"/> filters by.</summary>
public enum ChartDateRange {
  /// <summary>The year.</summary>
  Year,

  /// <summary>The month, from 1.</summary>
  Month,

  /// <summary>The day of the week, from 0 for Sunday.</summary>
  DayOfWeek,

  /// <summary>The day of the month, from 1.</summary>
  DayOfMonth,

  /// <summary>The hour, from 0.</summary>
  Hour,

  /// <summary>The minute, from 0.</summary>
  Minute,
}

/// <summary>How <see cref="ChartDataManipulator"/> compares the value of a point with another.</summary>
public enum ChartCompareMethod {
  /// <summary>Greater.</summary>
  MoreThan,

  /// <summary>Less.</summary>
  LessThan,

  /// <summary>Equal.</summary>
  EqualTo,

  /// <summary>Greater or equal.</summary>
  MoreThanOrEqualTo,

  /// <summary>Less or equal.</summary>
  LessThanOrEqualTo,

  /// <summary>Not equal.</summary>
  NotEqualTo,
}

/// <summary>Decides for each point whether a filter of <see cref="ChartDataManipulator"/> fits it.</summary>
public interface IChartPointFilter {
  /// <summary>Whether the filter fits a point.</summary>
  /// <param name="point">The point.</param>
  /// <param name="series">Its series, the first of several.</param>
  /// <param name="pointIndex">Its place before anything was filtered.</param>
  bool FilterDataPoint(ChartPoint point, ChartSeries series, int pointIndex);
}

/// <summary>Compares points by one of their values or by their axis label.</summary>
public class ChartPointComparer : IComparer<ChartPoint> {
  private readonly string? _value;
  private readonly int _sign;

  /// <summary>Compares the points of a series.</summary>
  /// <param name="series">The series, whose points have to have the value.</param>
  /// <param name="sortOrder">Which way.</param>
  /// <param name="sortBy"><c>X</c>, <c>Y</c>, <c>Y2</c> and so on, or <c>AxisLabel</c>.</param>
  public ChartPointComparer(ChartSeries series, ChartPointSortOrder sortOrder, string sortBy) {
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(sortBy);
    _sign = sortOrder == ChartPointSortOrder.Descending ? -1 : 1;
    if (sortBy.Equals("AxisLabel", StringComparison.OrdinalIgnoreCase))
      return;

    new ChartPoint().GetValueByName(_value = sortBy); // says what is wrong with the name
    if (sortBy.Length > 1 && int.Parse(sortBy.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture) is var number && number > ChartDataManipulator.ValuesOf(series))
      throw new ArgumentException($"No point of '{series.Name}' has {number} values.", nameof(sortBy));
  }

  /// <inheritdoc/>
  public int Compare(ChartPoint? x, ChartPoint? y) {
    if (x is null || y is null)
      return (x is null ? 0 : 1) - (y is null ? 0 : 1);

    return _sign * (_value is null ? string.Compare(x.AxisLabel, y.AxisLabel, StringComparison.CurrentCulture) : x.GetValueByName(_value).CompareTo(y.GetValueByName(_value)));
  }
}

/// <summary>
/// Changes the points of series: sorts, fills, filters and groups them, in place or into other series. Series are given
/// themselves, or by their names: several with commas between them, or <c>*</c> for all. The output of a filter or a
/// grouping is made when no series has its name; without one the series themselves change.
/// </summary>
/// <remarks>What it does and its formulas are those of the MIT-licensed DataManipulator of DataVisualization (THIRD-PARTY-NOTICE.DataVisualization.txt).</remarks>
public sealed class ChartDataManipulator {
  private readonly Chart _chart;

  internal ChartDataManipulator(Chart chart) => _chart = chart;

  /// <summary>Whether a filtered point stays as an empty one instead of going.</summary>
  public bool FilterSetEmptyPoints { get; set; }

  /// <summary>Whether the points a filter fits go; otherwise the others do.</summary>
  public bool FilterMatchedPoints { get; set; } = true;

  /// <summary>Whether grouping passes over empty points.</summary>
  public bool IsEmptyPointIgnored { get; set; } = true;

  /// <summary>Mean, variance and the like of a series.</summary>
  public ChartStatisticFormula Statistics => field ??= new(this);

  #region Series

  /// <summary>The series of a list of names; a comma or an equals sign in a name has a backslash before it.</summary>
  internal ChartSeries[] Find(string? names, bool create = false) {
    if (string.IsNullOrWhiteSpace(names))
      return [];
    if (names == "*")
      return [.. _chart.Series];

    return [.. names.Replace("\\,", "\u0001", StringComparison.Ordinal).Replace("\\=", "=", StringComparison.Ordinal).Split(',').Select(name => {
      name = name.Trim().Replace('\u0001', ',');
      return _chart.Series.FindByName(name) ?? (create ? _chart.Series.Add(name) : throw new ArgumentException($"No series is named '{name}'.", nameof(names)));
    })];
  }

  /// <summary>How many values the points of a series have at most.</summary>
  internal static int ValuesOf(ChartSeries series) {
    var most = series.YValuesPerPoint;
    foreach (var point in series.Points.Items)
      most = Math.Max(most, point.YValues.Length);
    return most;
  }

  private static void CheckAligned(ReadOnlySpan<ChartSeries> series) {
    for (var s = 1; s < series.Length; ++s) {
      List<ChartPoint> first = series[0].Points.Items, other = series[s].Points.Items;
      var aligned = first.Count == other.Count;
      for (var i = 0; aligned && i < first.Count; ++i)
        aligned = first[i].XValue.Equals(other[i].XValue);
      if (!aligned)
        throw new ArgumentException($"The points of '{series[0].Name}' and '{series[s].Name}' do not have the same X values.");
    }
  }

  private static void CheckOutputs(ChartSeries[] inputs, ChartSeries[] outputs) {
    if (inputs.Length == 0)
      throw new ArgumentException("There is no series to take the points from.");
    if (outputs.Length > 0 && outputs.Length != inputs.Length)
      throw new ArgumentException("There have to be as many series for the result as there are to take the points from.");
  }

  /// <summary>Where the points of a series go: into itself, or into another one that shows the same kinds of values.</summary>
  private static void Put(ChartSeries input, ChartSeries output, IEnumerable<ChartPoint> points) {
    ChartPoint[] all = [.. points];
    if (output != input) {
      if (output.XValueType == ChartValueType.Auto)
        output.XValueType = input.XValueType;
      if (output.YValueType == ChartValueType.Auto)
        output.YValueType = input.YValueType;
    }

    output.Points.Clear();
    output.Points.AddRange(all);
  }

  private static ChartSeries[] One(ChartSeries? series) => series is null ? [] : [series];

  private static ChartSeries[] Need(ChartSeries series) {
    ArgumentNullException.ThrowIfNull(series);
    return [series];
  }

  #endregion

  #region Sort

  /// <summary>Sorts series by the Y values of the first; the others follow it.</summary>
  public void Sort(ChartPointSortOrder pointSortOrder, string seriesNames) => this.Sort(pointSortOrder, "Y", seriesNames);

  /// <summary>Sorts a series by its Y values.</summary>
  public void Sort(ChartPointSortOrder pointSortOrder, ChartSeries series) => this.Sort(pointSortOrder, "Y", series);

  /// <summary>Sorts series by <c>X</c>, <c>Y</c>, <c>Y2</c> and so on or <c>AxisLabel</c> of the first; the others follow it.</summary>
  /// <exception cref="ArgumentException">The series do not have the same X values.</exception>
  public void Sort(ChartPointSortOrder pointSortOrder, string sortBy, string seriesNames) {
    ArgumentNullException.ThrowIfNull(seriesNames);
    if (this.Find(seriesNames) is { Length: > 0 } series)
      Sort(new ChartPointComparer(series[0], pointSortOrder, sortBy), series);
  }

  /// <summary>Sorts a series by <c>X</c>, <c>Y</c>, <c>Y2</c> and so on or <c>AxisLabel</c>.</summary>
  public void Sort(ChartPointSortOrder pointSortOrder, string sortBy, ChartSeries series) => Sort(new ChartPointComparer(series, pointSortOrder, sortBy), Need(series));

  /// <summary>Sorts series by a comparison of the points of the first; the others follow it.</summary>
  /// <exception cref="ArgumentException">The series do not have the same X values.</exception>
  public void Sort(IComparer<ChartPoint> comparer, string seriesNames) {
    ArgumentNullException.ThrowIfNull(seriesNames);
    Sort(comparer, this.Find(seriesNames));
  }

  /// <summary>Sorts a series by a comparison of its points.</summary>
  public void Sort(IComparer<ChartPoint> comparer, ChartSeries series) => Sort(comparer, Need(series));

  internal static void Sort(IComparer<ChartPoint> comparer, ChartSeries[] series) {
    ArgumentNullException.ThrowIfNull(comparer);
    CheckAligned(series);
    if (series.Length == 0)
      return;

    // In a stable order, which List.Sort does not keep.
    int[] order = [.. Enumerable.Range(0, series[0].Points.Count).OrderBy(i => series[0].Points[i], comparer)];
    foreach (var one in series) {
      ChartPoint[] sorted = [.. order.Select(i => one.Points[i])];
      Put(one, one, sorted);
    }
  }

  #endregion

  #region Empty points

  /// <summary>Puts an empty point wherever series have none in a step of the X values.</summary>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, string seriesNames)
    => this.InsertEmptyPoints(interval, intervalType, 0, ChartIntervalType.Number, double.NaN, double.NaN, seriesNames);

  /// <summary>Puts an empty point wherever a series has none in a step of the X values.</summary>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, ChartSeries series)
    => this.InsertEmptyPoints(interval, intervalType, 0, ChartIntervalType.Number, double.NaN, double.NaN, series);

  /// <inheritdoc cref="InsertEmptyPoints(double, ChartIntervalType, string)"/>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, string seriesNames)
    => this.InsertEmptyPoints(interval, intervalType, intervalOffset, intervalOffsetType, double.NaN, double.NaN, seriesNames);

  /// <inheritdoc cref="InsertEmptyPoints(double, ChartIntervalType, ChartSeries)"/>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, ChartSeries series)
    => this.InsertEmptyPoints(interval, intervalType, intervalOffset, intervalOffsetType, double.NaN, double.NaN, series);

  /// <summary>Puts an empty point wherever series have none in a step of the X values.</summary>
  /// <param name="interval">The length of a step.</param>
  /// <param name="intervalType">The unit of a step.</param>
  /// <param name="intervalOffset">How far the first step is moved.</param>
  /// <param name="intervalOffsetType">The unit of that.</param>
  /// <param name="fromXValue">The first X value, or <see cref="double.NaN"/> for that of the points.</param>
  /// <param name="toXValue">The last X value, or <see cref="double.NaN"/> for that of the points.</param>
  /// <param name="seriesNames">The series, whose points are sorted by X.</param>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, double fromXValue, double toXValue, string seriesNames) {
    ArgumentNullException.ThrowIfNull(seriesNames);
    Fill(interval, intervalType, intervalOffset, intervalOffsetType, fromXValue, toXValue, this.Find(seriesNames));
  }

  /// <inheritdoc cref="InsertEmptyPoints(double, ChartIntervalType, double, ChartIntervalType, double, double, string)"/>
  public void InsertEmptyPoints(double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, double fromXValue, double toXValue, ChartSeries series)
    => Fill(interval, intervalType, intervalOffset, intervalOffsetType, fromXValue, toXValue, Need(series));

  private static void Fill(double interval, ChartIntervalType type, double offset, ChartIntervalType offsetType, double from, double to, ChartSeries[] all) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
    double first = double.IsNaN(from) ? double.PositiveInfinity : from, last = double.IsNaN(to) ? double.NegativeInfinity : to;
    foreach (var series in all)
      if (series.Points.Items is [var start, ..] points) {
        first = double.IsNaN(from) ? Math.Min(first, start.XValue) : first;
        last = double.IsNaN(to) ? Math.Max(last, points[^1].XValue) : last;
      }

    if (!double.IsFinite(first) || !double.IsFinite(last))
      return;
    if (first > last)
      (first, last) = (last, first);

    foreach (var series in all) {
      var points = series.Points.Items;
      var filled = new List<ChartPoint>(points.Count);
      var next = 0;
      var at = ChartIntervals.Align(first, interval, type);
      at += offset == 0 ? 0 : ChartIntervals.Step(at, offset, offsetType);
      for (var added = 0; at <= last && added <= ChartIntervals.Limit; at += ChartIntervals.Step(at, interval, type)) {
        if (at < first)
          continue;

        while (next < points.Count && points[next].XValue < at)
          filled.Add(points[next++]);
        if (next < points.Count && points[next].XValue.Equals(at))
          continue;

        filled.Add(new(at, 0) { IsEmpty = true });
        ++added;
      }

      filled.AddRange(points[next..]);
      if (filled.Count > points.Count)
        Put(series, series, filled);
    }
  }

  #endregion

  #region Filter

  /// <summary>Filters by the date of the points.</summary>
  /// <param name="dateRange">The part of the date.</param>
  /// <param name="rangeElements">The numbers it may be, as <c>1,3,5-8</c>.</param>
  /// <param name="inputSeriesNames">The series; all are filtered as the first.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  public void Filter(ChartDateRange dateRange, string rangeElements, string inputSeriesNames, string outputSeriesNames = "")
    => this.Filter(new DateFilter(dateRange, rangeElements), inputSeriesNames, outputSeriesNames);

  /// <inheritdoc cref="Filter(ChartDateRange, string, string, string)"/>
  public void Filter(ChartDateRange dateRange, string rangeElements, ChartSeries inputSeries, ChartSeries? outputSeries = null)
    => this.Filter(new DateFilter(dateRange, rangeElements), inputSeries, outputSeries);

  /// <summary>Filters by a value of the points.</summary>
  /// <param name="compareMethod">How the value is compared.</param>
  /// <param name="compareValue">What it is compared with.</param>
  /// <param name="inputSeriesNames">The series; all are filtered as the first.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  /// <param name="usingValue">Which value: <c>X</c>, <c>Y</c>, <c>Y2</c> and so on.</param>
  public void Filter(ChartCompareMethod compareMethod, double compareValue, string inputSeriesNames, string outputSeriesNames = "", string usingValue = "Y")
    => this.Filter(new ValueFilter(compareMethod, compareValue, usingValue), inputSeriesNames, outputSeriesNames);

  /// <inheritdoc cref="Filter(ChartCompareMethod, double, string, string, string)"/>
  public void Filter(ChartCompareMethod compareMethod, double compareValue, ChartSeries inputSeries, ChartSeries? outputSeries = null, string usingValue = "Y")
    => this.Filter(new ValueFilter(compareMethod, compareValue, usingValue), inputSeries, outputSeries);

  /// <summary>Filters as the application says.</summary>
  /// <param name="filterInterface">What says it.</param>
  /// <param name="inputSeriesNames">The series; all are filtered as the first.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  public void Filter(IChartPointFilter filterInterface, string inputSeriesNames, string outputSeriesNames = "") {
    ArgumentNullException.ThrowIfNull(inputSeriesNames);
    this.Filter(filterInterface, this.Find(inputSeriesNames), this.Find(outputSeriesNames, true));
  }

  /// <inheritdoc cref="Filter(IChartPointFilter, string, string)"/>
  public void Filter(IChartPointFilter filterInterface, ChartSeries inputSeries, ChartSeries? outputSeries = null) => this.Filter(filterInterface, Need(inputSeries), One(outputSeries));

  private void Filter(IChartPointFilter filter, ChartSeries[] inputs, ChartSeries[] outputs) {
    ArgumentNullException.ThrowIfNull(filter);
    CheckOutputs(inputs, outputs);
    CheckAligned(inputs);
    bool[] goes = [.. inputs[0].Points.Select((point, i) => filter.FilterDataPoint(point, inputs[0], i) == this.FilterMatchedPoints)];
    this.Take(inputs, outputs, static points => points, goes);
  }

  /// <summary>Keeps the points with the largest or smallest values, sorted by them.</summary>
  /// <param name="pointCount">How many to keep.</param>
  /// <param name="inputSeriesNames">The series; all are filtered as the first.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  /// <param name="usingValue">Which value: <c>X</c>, <c>Y</c>, <c>Y2</c> and so on.</param>
  /// <param name="getTopValues">Whether the largest stay, not the smallest.</param>
  public void FilterTopN(int pointCount, string inputSeriesNames, string outputSeriesNames = "", string usingValue = "Y", bool getTopValues = true) {
    ArgumentNullException.ThrowIfNull(inputSeriesNames);
    this.FilterTopN(pointCount, this.Find(inputSeriesNames), this.Find(outputSeriesNames, true), usingValue, getTopValues);
  }

  /// <inheritdoc cref="FilterTopN(int, string, string, string, bool)"/>
  public void FilterTopN(int pointCount, ChartSeries inputSeries, ChartSeries? outputSeries = null, string usingValue = "Y", bool getTopValues = true)
    => this.FilterTopN(pointCount, Need(inputSeries), One(outputSeries), usingValue, getTopValues);

  private void FilterTopN(int pointCount, ChartSeries[] inputs, ChartSeries[] outputs, string usingValue, bool largest) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pointCount);
    CheckOutputs(inputs, outputs);
    CheckAligned(inputs);
    var comparer = new ChartPointComparer(inputs[0], largest ? ChartPointSortOrder.Descending : ChartPointSortOrder.Ascending, usingValue);
    int[] order = [.. Enumerable.Range(0, inputs[0].Points.Count).OrderBy(i => inputs[0].Points[i], comparer)];
    this.Take(inputs, outputs, points => order.Select(i => points[i]), [.. order.Select((_, i) => i >= pointCount)]);
  }

  /// <summary>Hands the points on without those that go, or with empty ones for them.</summary>
  private void Take(ChartSeries[] inputs, ChartSeries[] outputs, Func<ChartPointCollection, IEnumerable<ChartPoint>> arrange, bool[] goes) {
    for (var s = 0; s < inputs.Length; ++s) {
      var output = outputs.Length > 0 ? outputs[s] : inputs[s];
      var kept = new List<ChartPoint>();
      var index = 0;
      foreach (var point in arrange(inputs[s].Points)) {
        var isGone = goes[index++];
        if (isGone && !this.FilterSetEmptyPoints)
          continue;

        var own = output == inputs[s] ? point : point.Clone();
        if (isGone) {
          own.IsEmpty = true;
          own.YValues = new double[own.YValues.Length];
        }

        kept.Add(own);
      }

      Put(inputs[s], output, kept);
    }
  }

  private sealed class ValueFilter(ChartCompareMethod method, double value, string usingValue) : IChartPointFilter {
    public bool FilterDataPoint(ChartPoint point, ChartSeries series, int pointIndex) {
      var own = point.GetValueByName(usingValue);
      return method switch {
        ChartCompareMethod.MoreThan => own > value,
        ChartCompareMethod.LessThan => own < value,
        ChartCompareMethod.EqualTo => own == value,
        ChartCompareMethod.MoreThanOrEqualTo => own >= value,
        ChartCompareMethod.LessThanOrEqualTo => own <= value,
        ChartCompareMethod.NotEqualTo => own != value,
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
      };
    }
  }

  private sealed class DateFilter : IChartPointFilter {
    private readonly ChartDateRange _part;
    private readonly (int From, int To)[] _ranges;

    public DateFilter(ChartDateRange part, string elements) {
      ArgumentNullException.ThrowIfNull(elements);
      _part = part;
      _ranges = [.. elements.Split(',').Select(element => {
        var ends = element.Split('-');
        if (ends.Length > 2 || !int.TryParse(ends[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var from) || !int.TryParse(ends[^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var to))
          throw new ArgumentException($"'{element}' is neither a number nor a range such as 1-5.", nameof(elements));

        return (Math.Min(from, to), Math.Max(from, to));
      })];
    }

    public bool FilterDataPoint(ChartPoint point, ChartSeries series, int pointIndex) {
      if (!ChartIntervals.Holds(point.XValue))
        return false;

      var date = DateTime.FromOADate(point.XValue);
      var part = _part switch {
        ChartDateRange.Year => date.Year,
        ChartDateRange.Month => date.Month,
        ChartDateRange.DayOfWeek => (int)date.DayOfWeek,
        ChartDateRange.DayOfMonth => date.Day,
        ChartDateRange.Hour => date.Hour,
        _ => date.Minute,
      };
      return Array.Exists(_ranges, r => part >= r.From && part <= r.To);
    }
  }

  #endregion

  #region Group

  /// <summary>Makes one point of all in a step of the X values.</summary>
  /// <param name="formula">
  /// How: <c>MIN</c>, <c>MAX</c>, <c>AVE</c>, <c>SUM</c>, <c>FIRST</c>, <c>LAST</c>, <c>COUNT</c>, <c>DISTINCTCOUNT</c>,
  /// <c>VARIANCE</c>, <c>DEVIATION</c>, <c>HILO</c> or <c>HILOOPCL</c>, for one value as <c>Y2:MAX</c>, several with commas; the
  /// first counts for all others. <c>X:FIRST</c> (the default), <c>X:CENTER</c> or <c>X:LAST</c> places the point in its step.
  /// </param>
  /// <param name="interval">The length of a step.</param>
  /// <param name="intervalType">The unit of a step.</param>
  /// <param name="inputSeriesNames">The series, whose points are sorted by X.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  public void Group(string formula, double interval, ChartIntervalType intervalType, string inputSeriesNames, string outputSeriesNames = "")
    => this.Group(formula, interval, intervalType, 0, ChartIntervalType.Number, inputSeriesNames, outputSeriesNames);

  /// <inheritdoc cref="Group(string, double, ChartIntervalType, string, string)"/>
  public void Group(string formula, double interval, ChartIntervalType intervalType, ChartSeries inputSeries, ChartSeries? outputSeries = null)
    => this.Group(formula, interval, intervalType, 0, ChartIntervalType.Number, inputSeries, outputSeries);

  /// <inheritdoc cref="Group(string, double, ChartIntervalType, string, string)"/>
  public void Group(string formula, double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, string inputSeriesNames, string outputSeriesNames = "") {
    ArgumentNullException.ThrowIfNull(inputSeriesNames);
    this.Group(formula, this.Find(inputSeriesNames), this.Find(outputSeriesNames, true), points => Steps(points, interval, intervalType, intervalOffset, intervalOffsetType));
  }

  /// <inheritdoc cref="Group(string, double, ChartIntervalType, double, ChartIntervalType, string, string)"/>
  public void Group(string formula, double interval, ChartIntervalType intervalType, double intervalOffset, ChartIntervalType intervalOffsetType, ChartSeries inputSeries, ChartSeries? outputSeries = null)
    => this.Group(formula, Need(inputSeries), One(outputSeries), points => Steps(points, interval, intervalType, intervalOffset, intervalOffsetType));

  /// <summary>Makes one point of all with the same axis label.</summary>
  /// <param name="formula">How, as for <see cref="Group(string, double, ChartIntervalType, string, string)"/>.</param>
  /// <param name="inputSeriesNames">The series.</param>
  /// <param name="outputSeriesNames">The series for the result; empty changes the series themselves.</param>
  public void GroupByAxisLabel(string formula, string inputSeriesNames, string outputSeriesNames = "") {
    ArgumentNullException.ThrowIfNull(inputSeriesNames);
    this.Group(formula, this.Find(inputSeriesNames), this.Find(outputSeriesNames, true), Labels);
  }

  /// <inheritdoc cref="GroupByAxisLabel(string, string, string)"/>
  public void GroupByAxisLabel(string formula, ChartSeries inputSeries, ChartSeries? outputSeries = null) => this.Group(formula, Need(inputSeries), One(outputSeries), Labels);

  /// <summary>Points that become one, and the range of X values that one stands for.</summary>
  private readonly record struct Bunch(List<ChartPoint> Points, double From, double To, string? Label);

  private static IEnumerable<Bunch> Labels(List<ChartPoint> points) => points
    .OrderBy(static p => p.AxisLabel, StringComparer.CurrentCulture).GroupBy(static p => p.AxisLabel ?? string.Empty)
    .Select(static g => (List<ChartPoint>)[.. g]).Select(static g => new Bunch(g, g[0].XValue, g[^1].XValue, g[0].AxisLabel));

  private static IEnumerable<Bunch> Steps(List<ChartPoint> points, double interval, ChartIntervalType type, double offset, ChartIntervalType offsetType) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
    if (points.Count == 0)
      yield break;

    var from = ChartIntervals.Align(points[0].XValue, interval, type);
    if (offset != 0) {
      var moved = from + ChartIntervals.Step(from, offset, offsetType);
      from = points[0].XValue < moved ? moved + ChartIntervals.Step(moved, -interval, type) : moved;
    }

    var to = from + ChartIntervals.Step(from, interval, type);
    var bunch = new List<ChartPoint>();
    for (var i = 0; i < points.Count; ++i) {
      if (i > 0 && points[i].XValue < points[i - 1].XValue)
        throw new InvalidOperationException("The points have to be sorted by their X values to be grouped.");

      if (points[i].XValue >= to) {
        if (bunch.Count > 0)
          yield return new(bunch, from, to, null);
        bunch = [];
        while (points[i].XValue >= to) {
          from = to;
          to = from + ChartIntervals.Step(from, interval, type);
          if (to <= from)
            throw new ArgumentOutOfRangeException(nameof(interval));
        }
      }

      bunch.Add(points[i]);
    }

    yield return new(bunch, from, to, null);
  }

  private void Group(string formula, ChartSeries[] inputs, ChartSeries[] outputs, Func<List<ChartPoint>, IEnumerable<Bunch>> bunches) {
    ArgumentNullException.ThrowIfNull(formula);
    CheckOutputs(inputs, outputs);
    var (place, functions) = Parse(formula, inputs.Max(ValuesOf));
    for (var s = 0; s < inputs.Length; ++s) {
      var grouped = new List<ChartPoint>();
      foreach (var bunch in bunches(inputs[s].Points.Items)) {
        ChartPoint[] points = [.. bunch.Points.Where(p => !p.IsEmpty || !this.IsEmptyPointIgnored)];
        if (points.Length == 0)
          continue;

        var values = new List<double>();
        for (var y = 0; y < functions.Length; ++y)
          Combine(functions[y], [.. points.Select(p => p.Value(y, 0))], values);
        grouped.Add(new(place switch { "CENTER" => (bunch.From + bunch.To) / 2, "LAST" => bunch.To, _ => bunch.From }, [.. values]) { AxisLabel = bunch.Label });
      }

      Put(inputs[s], outputs.Length > 0 ? outputs[s] : inputs[s], grouped);
    }
  }

  private static (string Place, string[] Functions) Parse(string formula, int count) {
    var found = new string?[count + 1];
    string? common = null;
    foreach (var entry in Array.ConvertAll(formula.ToUpperInvariant().Split(','), static part => part.Trim())) {
      var parts = Array.ConvertAll(entry.Split(':'), static part => part.Trim());
      var value = parts switch {
        [_] or ["Y", _] => 1,
        ["X", _] => 0,
        [['Y', .. var number], _] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index > 0 => index,
        _ => throw new ArgumentException($"'{entry}' is no formula to group by.", nameof(formula)),
      };
      if (value > count)
        throw new ArgumentException($"No point has a value for '{entry}'.", nameof(formula));
      if (found[value] is not null)
        throw new ArgumentException($"'{entry}' is the second formula for one value.", nameof(formula));

      var function = parts[^1];
      if (value == 0 ? function is not ("FIRST" or "LAST" or "CENTER") : function is not ("MIN" or "MAX" or "AVE" or "SUM" or "FIRST" or "LAST" or "COUNT" or "DISTINCTCOUNT" or "VARIANCE" or "DEVIATION" or "HILO" or "HILOOPCL"))
        throw new ArgumentException($"'{function}' is no function for '{entry}'.", nameof(formula));

      found[value] = function;
      if (value > 0)
        common ??= function;
    }

    return (found[0] ?? "FIRST", [.. found.Skip(1).Select(f => f ?? common ?? "FIRST")]);
  }

  private static void Combine(string function, double[] of, List<double> into) {
    switch (function) {
      case "HILO":
        into.AddRange([of.Max(), of.Min()]);
        return;
      case "HILOOPCL":
        into.AddRange([of.Max(), of.Min(), of[0], of[^1]]);
        return;
    }

    into.Add(function switch {
      "MIN" => of.Min(),
      "MAX" => of.Max(),
      "AVE" => of.Average(),
      "SUM" => of.Sum(),
      "LAST" => of[^1],
      "COUNT" => of.Length,
      "DISTINCTCOUNT" => of.Distinct().Count(),
      "VARIANCE" => ChartStatisticFormula.Variance(of, false),
      "DEVIATION" => Math.Sqrt(ChartStatisticFormula.Variance(of, false)),
      _ => of[0],
    });
  }

  #endregion

  /// <summary>Copies values of points to those of other series, which get points when they have none.</summary>
  /// <param name="inputSeries">The series, each with the value to take, as <c>Stock:Y2, Volume</c>.</param>
  /// <param name="outputSeries">As many series, each with the value to set.</param>
  public void CopySeriesValues(string inputSeries, string outputSeries) {
    ArgumentNullException.ThrowIfNull(inputSeries);
    ArgumentNullException.ThrowIfNull(outputSeries);
    var (from, to) = (this.FindValues(inputSeries, false), this.FindValues(outputSeries, true));
    if (from.Length != to.Length)
      throw new ArgumentException("There have to be as many series to copy to as to copy from.", nameof(outputSeries));

    for (var s = 0; s < from.Length; ++s) {
      var (input, take) = from[s];
      var (output, set) = to[s];
      if (output.Points.Count == 0)
        Put(input, output, input.Points.Select(static p => new ChartPoint(p.XValue, 0) { AxisLabel = p.AxisLabel }));
      CheckAligned([input, output]);
      for (var i = 0; i < input.Points.Count; ++i) {
        var values = output.Points[i].YValues;
        if (values.Length <= set)
          Array.Resize(ref values, set + 1);
        values[set] = input.Points[i].Value(take, 0);
        output.Points[i].YValues = values;
        output.Points[i].IsEmpty = input.Points[i].IsEmpty;
      }
    }
  }

  private (ChartSeries Series, int Value)[] FindValues(string names, bool create) => [.. names.Split(',').Select(entry => {
    var at = entry.LastIndexOf(":Y", StringComparison.OrdinalIgnoreCase);
    var index = 1;
    if (at >= 0 && at + 2 < entry.TrimEnd().Length && (!int.TryParse(entry.AsSpan(at + 2), NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out index) || index < 1))
      throw new ArgumentException($"'{entry}' names no value of a series.", nameof(names));

    return (this.Find(at < 0 ? entry : entry[..at], create)[0], index - 1);
  })];
}

/// <summary>Statistics of the first Y values of series, without their empty points.</summary>
public sealed class ChartStatisticFormula {
  private readonly ChartDataManipulator _data;

  internal ChartStatisticFormula(ChartDataManipulator data) => _data = data;

  /// <summary>The mean.</summary>
  /// <exception cref="ArgumentException">There is no such series, or it has no values.</exception>
  public double Mean(string inputSeriesName) => this.Values(inputSeriesName).Average();

  /// <summary>The middle of the sorted values, or the mean of the two in the middle.</summary>
  /// <inheritdoc cref="Mean"/>
  public double Median(string inputSeriesName) {
    var values = this.Values(inputSeriesName);
    Array.Sort(values);
    return values.Length % 2 == 1 ? values[values.Length / 2] : (values[values.Length / 2 - 1] + values[values.Length / 2]) / 2;
  }

  /// <summary>The variance.</summary>
  /// <param name="inputSeriesName">The series.</param>
  /// <param name="sampleVariance">Whether the values are only a sample, so that one less than their number divides.</param>
  /// <inheritdoc cref="Mean"/>
  public double Variance(string inputSeriesName, bool sampleVariance) => Variance(this.Values(inputSeriesName), sampleVariance);

  /// <summary>The covariance of two series.</summary>
  /// <exception cref="ArgumentException">There is no such series, or the two do not have the same number of points.</exception>
  public double Covariance(string firstInputSeriesName, string secondInputSeriesName) {
    var (first, second) = this.Pairs(firstInputSeriesName, secondInputSeriesName);
    return Covariance(first, second);
  }

  /// <summary>The correlation of two series, -1 to 1.</summary>
  /// <inheritdoc cref="Covariance(string, string)"/>
  public double Correlation(string firstInputSeriesName, string secondInputSeriesName) {
    var (first, second) = this.Pairs(firstInputSeriesName, secondInputSeriesName);
    return Covariance(first, second) / Math.Sqrt(Variance(first, false) * Variance(second, false));
  }

  internal static double Variance(double[] values, bool sample) {
    var mean = values.Average();
    return values.Sum(v => (v - mean) * (v - mean)) / (values.Length - (sample ? 1 : 0));
  }

  private static double Covariance(double[] first, double[] second) {
    double meanOfFirst = first.Average(), meanOfSecond = second.Average();
    return first.Zip(second, (a, b) => (a - meanOfFirst) * (b - meanOfSecond)).Sum() / first.Length;
  }

  private ChartSeries One(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return _data.Find(name) is [var series] ? series : throw new ArgumentException($"'{name}' is not one series.", nameof(name));
  }

  private double[] Values(string name) {
    double[] values = [.. this.One(name).Points.Where(static p => !p.IsEmpty).Select(static p => p.Y)];
    return values.Length > 0 ? values : throw new ArgumentException($"'{name}' has no values.", nameof(name));
  }

  /// <summary>The values of two series at the places where both have one.</summary>
  private (double[] First, double[] Second) Pairs(string firstName, string secondName) {
    ChartSeries first = this.One(firstName), second = this.One(secondName);
    if (first.Points.Count != second.Points.Count)
      throw new ArgumentException($"'{firstName}' and '{secondName}' do not have the same number of points.");

    var pairs = first.Points.Zip(second.Points, static (a, b) => (First: a, Second: b)).Where(static p => !p.First.IsEmpty && !p.Second.IsEmpty).ToArray();
    return pairs.Length > 0 ? ([.. pairs.Select(static p => p.First.Y)], [.. pairs.Select(static p => p.Second.Y)]) : throw new ArgumentException($"'{firstName}' and '{secondName}' have no values in common.");
  }
}
