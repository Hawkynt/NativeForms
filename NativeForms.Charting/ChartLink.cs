namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A link between two points that it names by their <see cref="ChartPoint.AxisLabel"/> (or <see cref="ChartNode.Id"/>):
/// a route on a <see cref="ChartType.ConnectionMap"/>, wider the higher its value.
/// </summary>
public class ChartLink : ChartPoint {
  /// <summary>A link from one point to another.</summary>
  public ChartLink(string source, string target, double value = 1) : base(0, value) {
    this.Source = source;
    this.Target = target;
    this.AxisLabel = $"{source} → {target}";
  }

  /// <summary>The name of the point it starts at.</summary>
  public string Source {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The name of the point it ends at.</summary>
  public string Target {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;
}
