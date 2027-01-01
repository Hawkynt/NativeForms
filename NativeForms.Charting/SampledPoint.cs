namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A point that stands for many values: its <see cref="ChartPoint.YValues"/> are their summary
/// (<see cref="ChartStatistics.BoxPlot"/>), and a <see cref="ChartType.Violin"/> draws the values' own density.
/// </summary>
public class SampledPoint : ChartPoint {
  /// <summary>The category <paramref name="name"/> with its values.</summary>
  public SampledPoint(string name, IEnumerable<double> samples) : this(0, samples) => this.AxisLabel = name;

  /// <summary>The values measured at <paramref name="x"/>.</summary>
  public SampledPoint(double x, IEnumerable<double> samples) {
    this.XValue = x;
    this.Sorted = ChartStatistics.Sorted(samples);
    this.YValues = ChartStatistics.BoxPlot(this.Sorted);
  }

  /// <summary>The values, ascending.</summary>
  public IReadOnlyList<double> Samples => this.Sorted;

  internal double[] Sorted { get; set; }
}
