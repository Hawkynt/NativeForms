using Hawkynt.NativeForms.Drawing;
namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// What GDI+'s gradient brushes share: the colour at a position along the gradient, shaped by a <see cref="Blend"/>
/// or taken from a <see cref="ColorBlend"/>, and the triangle and bell shapes of <c>SetBlendTriangularShape</c> and
/// <c>SetSigmaBellShape</c>.
/// </summary>
internal static class GradientRamp {
  /// <summary>
  /// The colour <paramref name="t"/> of the way from <paramref name="start"/> (0) to <paramref name="end"/> (1):
  /// from <paramref name="colors"/> when it has two or more, else with <paramref name="blend"/>'s share of the end
  /// colour, else linear.
  /// </summary>
  public static int ColorAt(Blend? blend, ColorBlend? colors, float t, int start, int end) {
    if (colors is { Colors.Length: >= 2 }) {
      var positions = colors.Positions;
      var last = Math.Min(positions.Length, colors.Colors.Length) - 1;
      if (t <= positions[0])
        return colors.Colors[0].ToArgb();
      for (var k = 1; k <= last; ++k)
        if (t <= positions[k]) {
          var span = positions[k] - positions[k - 1];
          return ColorBlending.Blend(colors.Colors[k - 1], colors.Colors[k], span > 0 ? (t - positions[k - 1]) / span : 1);
        }

      return colors.Colors[last].ToArgb();
    }

    return ColorBlending.Blend(start, end, blend is null ? t : Lookup(blend, t));
  }

  /// <summary>The blend's factor at <paramref name="t"/>, linear between its positions.</summary>
  private static float Lookup(Blend blend, float t) {
    var (factors, positions) = (blend.Factors, blend.Positions);
    var last = Math.Min(factors.Length, positions.Length) - 1;
    if (last < 0)
      return t;
    if (t <= positions[0])
      return factors[0];
    for (var k = 1; k <= last; ++k)
      if (t <= positions[k]) {
        var span = positions[k] - positions[k - 1];
        return span > 0 ? factors[k - 1] + ((factors[k] - factors[k - 1]) * (t - positions[k - 1]) / span) : factors[k];
      }

    return factors[last];
  }

  /// <summary>A linear ramp: all of <paramref name="scale"/> of the end colour at <paramref name="focus"/>, none at either end.</summary>
  public static Blend Triangle(float focus, float scale) {
    var (factors, positions) = (new List<float>(3), new List<float>(3));
    if (focus != 0) {
      factors.Add(0);
      positions.Add(0);
    }

    factors.Add(scale);
    positions.Add(focus);
    if (focus != 1) {
      factors.Add(0);
      positions.Add(1);
    }

    return new() { Factors = [.. factors], Positions = [.. positions] };
  }

  /// <summary>A bell (two standard deviations of a normal distribution each side) peaking at <paramref name="focus"/> with <paramref name="scale"/>.</summary>
  public static Blend Bell(float focus, float scale) {
    const int precision = 16;
    var range = 2.0 / Math.Sqrt(2);
    var minimum = Erf(-range);
    var normal = scale / (-2.0 * minimum);
    var (factors, positions) = (new List<float>(33), new List<float>(33));
    if (focus != 0) {
      factors.Add(0);
      positions.Add(0);
      for (var i = 1; i < precision; ++i) {
        positions.Add(focus * i / precision);
        factors.Add((float)(normal * (Erf((2 * range * i / precision) - range) - minimum)));
      }
    }

    positions.Add(focus);
    factors.Add(scale);
    if (focus != 1) {
      for (var i = 1; i < precision; ++i) {
        positions.Add(focus + ((1 - focus) * i / precision));
        factors.Add((float)(normal * (Erf(range - (2 * range * i / precision)) - minimum)));
      }

      positions.Add(1);
      factors.Add(0);
    }

    return new() { Factors = [.. factors], Positions = [.. positions] };
  }

  /// <summary>The error function, to within 1.5e-7 (Abramowitz and Stegun, 7.1.26).</summary>
  private static double Erf(double x) {
    var t = 1 / (1 + (0.3275911 * Math.Abs(x)));
    var y = 1 - ((((((((1.061405429 * t) - 1.453152027) * t) + 1.421413741) * t) - 0.284496736) * t) + 0.254829592) * t * Math.Exp(-x * x);
    return x < 0 ? -y : y;
  }
}
