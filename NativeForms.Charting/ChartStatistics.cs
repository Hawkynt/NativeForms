namespace Hawkynt.NativeForms.Charting;

/// <summary>Turns raw values into the points of distribution charts: bins, five-number summaries and density curves.</summary>
public static class ChartStatistics {
  /// <summary>
  /// Counts <paramref name="values"/> in <paramref name="bins"/> ranges of equal width from the lowest to the
  /// highest: a point per range with its lower bound as X and the count and upper bound as values, for
  /// <see cref="ChartType.Histogram"/>. A value on a bound counts for the range above, the highest for the last.
  /// </summary>
  public static ChartPoint[] Histogram(IEnumerable<double> values, int bins = 10) {
    ArgumentOutOfRangeException.ThrowIfLessThan(bins, 1);
    var sorted = Sorted(values);
    if (sorted.Length == 0)
      return [];

    double low = sorted[0], width = (sorted[^1] - low) / bins;
    if (width <= 0) {
      // All values the same: one bin around them.
      bins = 1;
      width = 1;
      low -= 0.5;
    }

    var counts = new int[bins];
    foreach (var value in sorted)
      ++counts[Math.Min(bins - 1, (int)((value - low) / width))];
    var points = new ChartPoint[bins];
    for (var i = 0; i < bins; ++i)
      points[i] = new(low + i * width, counts[i], low + (i + 1) * width);
    return points;
  }

  /// <summary>
  /// The summary <see cref="ChartType.BoxPlot"/> draws, in the order of Windows Forms charts: lower whisker, upper
  /// whisker, lower quartile, upper quartile, mean, median, then the outliers. The whiskers end at the last values
  /// within 1.5 times the distance of the quartiles; what is beyond is an outlier.
  /// </summary>
  public static double[] BoxPlot(IEnumerable<double> values) {
    var sorted = Sorted(values);
    if (sorted.Length == 0)
      return [double.NaN];

    double lower = Percentile(sorted, 0.25), upper = Percentile(sorted, 0.75), reach = 1.5 * (upper - lower);
    int first = 0, last = sorted.Length - 1;
    while (first < last && sorted[first] < lower - reach)
      ++first;
    while (last > first && sorted[last] > upper + reach)
      --last;

    var summary = new double[6 + first + (sorted.Length - 1 - last)];
    summary[0] = sorted[first];
    summary[1] = sorted[last];
    summary[2] = lower;
    summary[3] = upper;
    summary[4] = Mean(sorted);
    summary[5] = Percentile(sorted, 0.5);
    sorted.AsSpan(0, first).CopyTo(summary.AsSpan(6));
    sorted.AsSpan(last + 1).CopyTo(summary.AsSpan(6 + first));
    return summary;
  }

  /// <summary>
  /// A smooth density of <paramref name="values"/> for <see cref="ChartType.Density"/> and
  /// <see cref="ChartType.Ridgeline"/>: <paramref name="steps"/> + 1 points whose area is 1, by a normal kernel
  /// (bandwidth after Silverman) that reaches past the lowest and highest value until it has died away.
  /// </summary>
  public static ChartPoint[] Density(IEnumerable<double> values, int steps = 64) {
    ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
    var sorted = Sorted(values);
    if (sorted.Length == 0)
      return [];

    var bandwidth = Bandwidth(sorted);
    double low = sorted[0] - 3 * bandwidth, high = sorted[^1] + 3 * bandwidth;
    var points = new ChartPoint[steps + 1];
    for (var i = 0; i <= steps; ++i) {
      var x = low + (high - low) * i / steps;
      points[i] = new(x, DensityAt(sorted, bandwidth, x));
    }

    return points;
  }

  /// <summary>The value below which <paramref name="share"/> (0 to 1) of the ascending <paramref name="sorted"/> values lie, interpolated between neighbours.</summary>
  public static double Percentile(ReadOnlySpan<double> sorted, double share) {
    if (sorted.Length == 0)
      return double.NaN;

    var place = (sorted.Length - 1) * Math.Clamp(share, 0, 1);
    var index = (int)place;
    return index + 1 < sorted.Length ? sorted[index] + (place - index) * (sorted[index + 1] - sorted[index]) : sorted[index];
  }

  /// <summary>The finite values, ascending.</summary>
  internal static double[] Sorted(IEnumerable<double> values) {
    ArgumentNullException.ThrowIfNull(values);
    var sorted = new List<double>();
    foreach (var value in values)
      if (double.IsFinite(value))
        sorted.Add(value);
    sorted.Sort();
    return [.. sorted];
  }

  private static double Mean(ReadOnlySpan<double> values) {
    var sum = 0d;
    foreach (var value in values)
      sum += value;
    return sum / values.Length;
  }

  /// <summary>Silverman's rule of thumb (Density Estimation, 1986, eq. 3.31).</summary>
  internal static double Bandwidth(ReadOnlySpan<double> sorted) {
    var mean = Mean(sorted);
    var squares = 0d;
    foreach (var value in sorted)
      squares += (value - mean) * (value - mean);
    var deviation = sorted.Length > 1 ? Math.Sqrt(squares / (sorted.Length - 1)) : 0;
    var quartiles = (Percentile(sorted, 0.75) - Percentile(sorted, 0.25)) / 1.34;
    var spread = quartiles > 0 ? Math.Min(deviation, quartiles) : deviation;
    return spread > 0 ? 0.9 * spread * Math.Pow(sorted.Length, -0.2) : 1;
  }

  internal static double DensityAt(ReadOnlySpan<double> sorted, double bandwidth, double x) {
    var sum = 0d;
    foreach (var value in sorted) {
      var distance = (x - value) / bandwidth;
      sum += Math.Exp(-distance * distance / 2);
    }

    return sum / (sorted.Length * bandwidth * Math.Sqrt(2 * Math.PI));
  }
}
