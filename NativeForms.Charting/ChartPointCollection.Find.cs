using System.Globalization;

namespace Hawkynt.NativeForms.Charting;

public partial class ChartPoint {
  /// <summary>A copy of the point with its values and its look, in no series.</summary>
  public ChartPoint Clone() {
    var copy = (ChartPoint)this.MemberwiseClone();
    copy.Parent = null;
    copy._yValues = [.. _yValues];
    copy._look = _look?.Clone();
    return copy;
  }

  /// <summary>A value of the point by its name: <c>X</c>, <c>Y</c> or <c>Y1</c>, <c>Y2</c> and so on; a value the point lacks is 0.</summary>
  /// <exception cref="ArgumentException">The name is none of these.</exception>
  public double GetValueByName(string valueName) {
    ArgumentNullException.ThrowIfNull(valueName);
    if (valueName.Equals("X", StringComparison.OrdinalIgnoreCase))
      return this.XValue;
    if (valueName.Equals("Y", StringComparison.OrdinalIgnoreCase))
      return _yValues[0];
    if (valueName.StartsWith("Y", StringComparison.OrdinalIgnoreCase) && int.TryParse(valueName.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0)
      return this.Value(number - 1, 0);

    throw new ArgumentException($"'{valueName}' is no value of a point; use X, Y, Y1, Y2 and so on.", nameof(valueName));
  }
}

public sealed partial class ChartPointCollection {
  /// <summary>The points with a value, from <paramref name="startIndex"/> on.</summary>
  /// <param name="valueToFind">The value to look for.</param>
  /// <param name="useValue">Which value of a point: <c>X</c>, <c>Y</c>, <c>Y2</c> and so on.</param>
  /// <param name="startIndex">The first point to look at.</param>
  public IEnumerable<ChartPoint> FindAllByValue(double valueToFind, string useValue = "Y", int startIndex = 0) {
    for (var i = startIndex; i < this.Count; ++i)
      if (this[i].GetValueByName(useValue) == valueToFind)
        yield return this[i];
  }

  /// <summary>The first point with a value, from <paramref name="startIndex"/> on, or <see langword="null"/>.</summary>
  /// <inheritdoc cref="FindAllByValue"/>
  public ChartPoint? FindByValue(double valueToFind, string useValue = "Y", int startIndex = 0) => this.FindAllByValue(valueToFind, useValue, startIndex).FirstOrDefault();

  /// <summary>The first point with the largest value, or <see langword="null"/>; empty points have no Y values.</summary>
  /// <param name="useValue">Which value of a point: <c>X</c>, <c>Y</c>, <c>Y2</c> and so on.</param>
  /// <param name="startIndex">The first point to look at.</param>
  public ChartPoint? FindMaxByValue(string useValue = "Y", int startIndex = 0) => this.FindMost(useValue, startIndex, 1);

  /// <summary>The first point with the smallest value, or <see langword="null"/>; empty points have no Y values.</summary>
  /// <inheritdoc cref="FindMaxByValue"/>
  public ChartPoint? FindMinByValue(string useValue = "Y", int startIndex = 0) => this.FindMost(useValue, startIndex, -1);

  private ChartPoint? FindMost(string useValue, int startIndex, int sign) {
    ArgumentNullException.ThrowIfNull(useValue);
    var isX = useValue.Equals("X", StringComparison.OrdinalIgnoreCase);
    ChartPoint? found = null;
    var most = double.NegativeInfinity;
    for (var i = startIndex; i < this.Count; ++i) {
      var point = this[i];
      if (point.IsEmpty && !isX)
        continue;

      var value = point.GetValueByName(useValue) * sign;
      if (value > most)
        (most, found) = (value, point);
    }

    return found;
  }
}
