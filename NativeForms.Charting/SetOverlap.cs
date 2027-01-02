namespace Hawkynt.NativeForms.Charting;

/// <summary>What sets of a <see cref="ChartType.Venn"/> or <see cref="ChartType.EulerDiagram"/> have in common.</summary>
public class SetOverlap : ChartPoint {
  /// <summary><paramref name="value"/> elements that are in all of <paramref name="sets"/>, named as their points or series are.</summary>
  public SetOverlap(double value, params string[] sets) {
    ArgumentNullException.ThrowIfNull(sets);
    this.Sets = sets;
    this.Y = value;
    this.AxisLabel = string.Join(" ∩ ", sets);
  }

  /// <summary>The names of the sets that overlap.</summary>
  public IReadOnlyList<string> Sets { get; internal set; }
}
