namespace Hawkynt.NativeForms.Charting;

/// <summary>A sum in a <see cref="ChartType.Waterfall"/>: it has no value of its own but stands from zero to the sum of the points before it.</summary>
public class ChartTotal : ChartPoint {
  /// <summary>A sum named <paramref name="name"/>.</summary>
  public ChartTotal(string name) => this.AxisLabel = name;
}
