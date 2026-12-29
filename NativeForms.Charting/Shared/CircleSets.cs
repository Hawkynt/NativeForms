#if NATIVEFORMS_DIAGRAMS
namespace Hawkynt.NativeForms.Diagrams;
#else
namespace Hawkynt.NativeForms.Charting;
#endif

/// <summary>
/// Sets as circles that share areas. The diagram package compiles this file as its own source, so neither package
/// needs the other.
/// </summary>
internal static class CircleSets {
  internal struct Disc {
    public double X, Y, Radius;
  }

  /// <summary>Up to three circles of radius 1 whose middles are 1.1 apart, more of them on a ring on which all meet.</summary>
  public static void Arrange(Span<Disc> sets) {
    const double apart = 1.1;
    for (var i = 0; i < sets.Length; ++i) {
      sets[i].Radius = 1;
      var angle = (sets.Length == 2 ? 180 + 180 * i : -90 + 360.0 / sets.Length * i) * Math.PI / 180;
      var distance = sets.Length switch {
        1 => 0,
        2 => apart / 2,
        3 => apart / Math.Sqrt(3),
        _ => 0.75,
      };
      (sets[i].X, sets[i].Y) = (distance * Math.Cos(angle), distance * Math.Sin(angle));
    }
  }

  /// <summary>
  /// Makes circles as large as their values and moves them until the pairs are as far apart as their overlaps ask.
  /// </summary>
  /// <param name="sets">The circles.</param>
  /// <param name="values">How much is in each set.</param>
  /// <param name="shared">How much each pair shares, row by row.</param>
  public static void Relax(Span<Disc> sets, ReadOnlySpan<double> values, ReadOnlySpan<double> shared) {
    var count = sets.Length;
    var most = 0d;
    foreach (var value in values)
      most = Math.Max(most, value);
    for (var i = 0; i < count; ++i) {
      sets[i].Radius = Math.Sqrt(values[i] / most);
      var angle = (-90 + 360.0 * i / count) * Math.PI / 180;
      (sets[i].X, sets[i].Y) = (Math.Cos(angle), Math.Sin(angle));
    }

    var wanted = new double[count * count];
    for (var i = 0; i < count; ++i)
      for (var k = 0; k < count; ++k)
        if (i != k)
          wanted[i * count + k] = Distance(sets[i].Radius, sets[k].Radius, shared[i * count + k] / most * Math.PI);

    for (var step = 0; step < 600; ++step) {
      // Sets nothing holds together drift to the middle in the first half.
      if (step < 300)
        for (var i = 0; i < count; ++i)
          (sets[i].X, sets[i].Y) = (sets[i].X * 0.99, sets[i].Y * 0.99);
      for (var i = 0; i < count; ++i)
        for (var k = i + 1; k < count; ++k) {
          double dx = sets[k].X - sets[i].X, dy = sets[k].Y - sets[i].Y, now = Math.Sqrt(dx * dx + dy * dy);
          var target = wanted[i * count + k];
          if (shared[i * count + k] <= 0 && now >= target)
            continue;

          if (now < 1e-6)
            (dx, dy, now) = (1e-3 * (i + 1), 1e-3, 1e-3);
          var move = (target - now) / now * 0.25;
          (sets[i].X, sets[i].Y) = (sets[i].X - dx * move, sets[i].Y - dy * move);
          (sets[k].X, sets[k].Y) = (sets[k].X + dx * move, sets[k].Y + dy * move);
        }
    }
  }

  /// <summary>How far apart two circles are whose overlap has the area <paramref name="area"/>; a little apart for none.</summary>
  public static double Distance(double a, double b, double area) {
    if (area <= 0)
      return (a + b) * 1.04;

    var small = Math.Min(a, b);
    double low = Math.Abs(a - b), high = a + b;
    if (area >= Math.PI * small * small)
      return low * 0.94;

    for (var i = 0; i < 50; ++i) {
      var middle = (low + high) / 2;
      if (Lens(a, b, middle) > area)
        low = middle;
      else
        high = middle;
    }

    return low;
  }

  /// <summary>The area two circles share.</summary>
  public static double Lens(double a, double b, double distance) {
    if (distance >= a + b)
      return 0;
    if (distance <= Math.Abs(a - b))
      return Math.PI * Math.Min(a, b) * Math.Min(a, b);

    double x = (distance * distance + a * a - b * b) / (2 * distance), y = distance - x;
    return a * a * Math.Acos(Math.Clamp(x / a, -1, 1)) - x * Math.Sqrt(Math.Max(0, a * a - x * x))
      + b * b * Math.Acos(Math.Clamp(y / b, -1, 1)) - y * Math.Sqrt(Math.Max(0, b * b - y * y));
  }

  /// <summary>
  /// The middle of the largest circle that fits into all of the sets of <paramref name="inside"/> and none of the
  /// others, looked for on a grid over a box; its radius is 0 where there is no such place.
  /// </summary>
  public static Disc Deepest(ReadOnlySpan<Disc> sets, ReadOnlySpan<bool> inside, double left, double top, double width, double height) {
    var best = new Disc();
    const int steps = 48;
    for (var row = 0; row <= steps; ++row)
      for (var column = 0; column <= steps; ++column) {
        double x = left + width * column / steps, y = top + height * row / steps, room = double.MaxValue;
        for (var i = 0; i < sets.Length; ++i) {
          double dx = x - sets[i].X, dy = y - sets[i].Y;
          var depth = sets[i].Radius - Math.Sqrt(dx * dx + dy * dy);
          room = Math.Min(room, inside[i] ? depth : -depth);
        }

        // Of equal places the first.
        if (room > best.Radius + 1e-6)
          best = new() { X = x, Y = y, Radius = room };
      }

    return best;
  }
}
