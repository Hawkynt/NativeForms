namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Reads the values of the charting enumerations by name: their own names, and those DataVisualization has for them
/// (<c>Point</c> is <see cref="ChartType.Scatter"/>, <c>Doughnut</c> is <see cref="ChartType.Donut"/>). The two orders of
/// <see cref="LegendItemOrder"/> are read as DataVisualization means them, which is the other way round.
/// </summary>
public static class ChartNames {
  private static readonly (string Name, string Own)[]
    _types = [("Point", "Scatter"), ("FastPoint", "Scatter"), ("StepLine", "Step"), ("FastLine", "Line"), ("Doughnut", "Donut"), ("Stock", "OHLC"), ("Range", "RangeArea"), ("PointAndFigure", "PointFigure")],
    _markers = [("Star4", "Star"), ("Star5", "Star"), ("Star6", "Star"), ("Star10", "Star")],
    _lines = [("NotSet", "Solid")],
    _formats = [("EmfDual", "Emf"), ("EmfPlus", "Emf")],
    _palettes = [("None", "Custom")],
    _orders = [("SameAsSeriesOrder", "ReversedSeriesOrder"), ("ReversedSeriesOrder", "SameAsSeriesOrder")];

  /// <summary>The value of a name.</summary>
  /// <exception cref="ArgumentException">There is no value of that name.</exception>
  public static T Parse<T>(string name, bool ignoreCase = false) where T : struct, Enum {
    ArgumentNullException.ThrowIfNull(name);
    return Enum.Parse<T>(Own<T>(name, ignoreCase), ignoreCase);
  }

  /// <summary>The value of a name, or <see langword="false"/> when there is none.</summary>
  public static bool TryParse<T>(string? name, bool ignoreCase, out T value) where T : struct, Enum
    => Enum.TryParse(name is null ? null : Own<T>(name, ignoreCase), ignoreCase, out value);

  /// <inheritdoc cref="TryParse{T}(string?, bool, out T)"/>
  public static bool TryParse<T>(string? name, out T value) where T : struct, Enum => TryParse(name, false, out value);

  private static string Own<T>(string name, bool ignoreCase) {
    var names = typeof(T) == typeof(ChartType) ? _types
      : typeof(T) == typeof(ChartMarkerStyle) ? _markers
      : typeof(T) == typeof(ChartLineStyle) ? _lines
      : typeof(T) == typeof(ChartImageFormat) ? _formats
      : typeof(T) == typeof(ChartColorPalette) ? _palettes
      : typeof(T) == typeof(LegendItemOrder) ? _orders
      : [];
    var given = name.AsSpan().Trim();
    foreach (var (other, own) in names)
      if (given.Equals(other, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        return own;
    return name;
  }
}
