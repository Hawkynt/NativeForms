using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// Cubic Bezier curves cut into chords as GDI+ cuts them, on the same points: forward differencing whose step doubles
/// and halves with the curve's bend, in fixed point (S.-L. Lien, M. Shantz, V. Pratt, "Adaptive Forward Differencing for
/// Rendering Curves and Surfaces", SIGGRAPH 1987, with differences scaled so that halving a step is a shift).
/// </summary>
internal static class BezierFlattener {
  /// <summary>How far a chord may lie off its curve unless a caller says otherwise, GDI+'s <c>FlatnessDefault</c>.</summary>
  internal const float DefaultFlatness = 0.25f;

  /// <summary>Positions are kept in sixteenths of the flatness' unit.</summary>
  private const float _Grid = 16;

  /// <summary>One coordinate of the curve: its value and first difference, and the bends at the step's two ends.</summary>
  private struct Axis(long p0, long p1, long p2, long p3, int bits) {
    private long _value = p0 << bits;
    private long _step = (p3 - p0) << bits;
    private long _endBend = 6 * (p1 - (2 * p2) + p3) << bits;
    private long _startBend = 6 * (p0 - (2 * p1) + p2) << bits;

    internal readonly long Bend => Math.Max(Math.Abs(_endBend), Math.Abs(_startBend));

    /// <summary>The bend the step would have were it twice as long.</summary>
    internal readonly long DoubledBend => 4 * Math.Max(Math.Abs(_startBend), Math.Abs((2 * _endBend) - _startBend));

    /// <summary>Halves the first steps; the bends stay in the units of the undivided curve, <paramref name="shift"/> bits up.</summary>
    internal void Prepare(int shift) {
      _endBend = (_endBend + _startBend) >> 1;
      _step = (_step - (_endBend >> shift)) >> 1;
    }

    /// <summary>Brings value and bends to the precision of the walk.</summary>
    internal void Settle(int shift, int more) {
      _value <<= more;
      _step <<= more;
      shift -= more;
      (_startBend, _endBend) = shift < 0 ? (_startBend << -shift, _endBend << -shift) : (_startBend >> shift, _endBend >> shift);
    }

    internal void Halve() {
      _endBend = (_endBend + _startBend) >> 3;
      _step = (_step - _endBend) >> 1;
      _startBend >>= 2;
    }

    internal void Double() {
      _step = (2 * _step) + _endBend;
      _endBend = (8 * _endBend) - (4 * _startBend);
      _startBend *= 4;
    }

    internal void Advance() {
      _value += _step;
      _step += _endBend;
      (_startBend, _endBend) = (_endBend, (2 * _endBend) - _startBend);
    }

    internal readonly long Rounded(int bits) => (_value + (1L << (bits - 1))) >> bits;

    /// <summary>The curve of the step ahead, its control points back on the grid.</summary>
    internal readonly Axis Piece(int bits) {
      var start = _value + (1L << (bits - 1));
      var bend = (6 * _step) - _endBend;
      return new(start >> bits, (start + ((bend - (2 * _startBend)) / 18)) >> bits, (start + (((2 * bend) - _startBend) / 18)) >> bits, (start + _step) >> bits, bits);
    }
  }

  /// <summary>Doubles both coordinates' steps while the longer one bends no more than <paramref name="least"/>.</summary>
  private static void Lengthen(ref Axis x, ref Axis y, ref long steps, long least) {
    while ((steps & 1) == 0 && x.DoubledBend <= least && y.DoubledBend <= least) {
      x.Double();
      y.Double();
      steps >>= 1;
    }
  }

  /// <summary>Halves both coordinates' steps once if they bend more than <paramref name="most"/>.</summary>
  private static bool Shorten(ref Axis x, ref Axis y, ref long steps, long most) {
    if (Math.Max(x.Bend, y.Bend) <= most)
      return false;

    x.Halve();
    y.Halve();
    steps <<= 1;
    return true;
  }

  /// <summary>Appends the chords' ends of the curve after <paramref name="p0"/>, whose points are already on the grid.</summary>
  private static void Append(List<PointF> into, (long X, long Y) p0, (long X, long Y) p1, (long X, long Y) p2, (long X, long Y) p3, float unit) {
    const int InitialBits = 10, Bits = 13;
    const long InitialBend = 0x6000, MostBend = 0x30000, LeastBend = 0x30000;
    if (IsLong(p0.X, p1.X, p2.X, p3.X) || IsLong(p0.Y, p1.Y, p2.Y, p3.Y)) {
      AppendLong(into, new(p0.X, p1.X, p2.X, p3.X, _LongBits), new(p0.Y, p1.Y, p2.Y, p3.Y, _LongBits), unit);
      return;
    }

    var x = new Axis(p0.X, p1.X, p2.X, p3.X, InitialBits);
    var y = new Axis(p0.Y, p1.Y, p2.Y, p3.Y, InitialBits);
    var steps = 1L;
    var shift = 0;
    while (Math.Max(x.Bend, y.Bend) > InitialBend << shift) {
      shift += 2;
      x.Prepare(shift);
      y.Prepare(shift);
      steps <<= 1;
    }

    x.Settle(shift, Bits - InitialBits);
    y.Settle(shift, Bits - InitialBits);
    for (;;) {
      x.Advance();
      y.Advance();
      into.Add(new(x.Rounded(Bits) * unit, y.Rounded(Bits) * unit));
      if (--steps == 0)
        return;

      Shorten(ref x, ref y, ref steps, MostBend);
      Lengthen(ref x, ref y, ref steps, LeastBend);
    }
  }

  /// <summary>Whether a curve spans more of the grid than the narrow arithmetic takes, less the unit left free around it.</summary>
  private static bool IsLong(long p0, long p1, long p2, long p3)
    => Math.Max(Math.Max(p0, p1), Math.Max(p2, p3)) - Math.Min(Math.Min(p0, p1), Math.Min(p2, p3)) + 16 >= 0x4000;

  private const int _LongBits = 28;

  /// <summary>
  /// The chords of a long curve, which GDI+ first cuts into pieces that bend less and then each piece as a curve of its
  /// own, more coarsely than it does short ones.
  /// </summary>
  private static void AppendLong(List<PointF> into, Axis x, Axis y, float unit) {
    const long PieceBend = 0x30000L << _LongBits, MostBend = 64L << _LongBits;
    var pieces = 1L;
    while (Shorten(ref x, ref y, ref pieces, PieceBend)) { }

    for (;;) {
      var (px, py, steps) = (x.Piece(_LongBits), y.Piece(_LongBits), 1L);
      while (Shorten(ref px, ref py, ref steps, MostBend)) { }

      for (;;) {
        px.Advance();
        py.Advance();
        into.Add(new(px.Rounded(_LongBits) * unit, py.Rounded(_LongBits) * unit));
        if (--steps == 0)
          break;

        Shorten(ref px, ref py, ref steps, MostBend);
        Lengthen(ref px, ref py, ref steps, MostBend);
      }

      if (--pieces == 0)
        return;

      x.Advance();
      y.Advance();
      Shorten(ref x, ref y, ref pieces, PieceBend);
      Lengthen(ref x, ref y, ref pieces, PieceBend);
    }
  }

  /// <summary>
  /// Replaces every curve of a path by chords, after mapping it through <paramref name="map"/>. Like GDI+, a path that has
  /// a curve gets all its points onto the grid of the flattening, a sixteenth of four times the flatness, rounded
  /// up from a thirty-second of its unit on; one without is only mapped.
  /// </summary>
  internal static void Flatten(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types, in Affine map, float flatness, List<PointF> flatPoints, List<byte> flatTypes) {
    var hasCurve = false;
    foreach (var type in types)
      hasCurve |= (type & (byte)PathPointType.PathTypeMask) == (byte)PathPointType.Bezier;
    if (!hasCurve) {
      foreach (var point in points)
        flatPoints.Add(map.IsIdentity ? point : map.Apply(point.X, point.Y));
      flatTypes.AddRange(types);
      return;
    }

    var unit = 4 * flatness / _Grid;
    var toDevice = map;
    long Snap(double value) => (long)Math.Floor(Geometry.Down(value / unit) + (31.0 / 32));
    (long X, long Y) At(PointF p) => (
      Snap(((double)p.X * toDevice.M11) + ((double)p.Y * toDevice.M21) + toDevice.Dx),
      Snap(((double)p.X * toDevice.M12) + ((double)p.Y * toDevice.M22) + toDevice.Dy));

    var last = (X: 0L, Y: 0L);
    for (var i = 0; i < points.Length; ++i) {
      const byte Close = (byte)PathPointType.CloseSubpath;
      if ((types[i] & (byte)PathPointType.PathTypeMask) == (byte)PathPointType.Bezier && i + 2 < points.Length) {
        var end = At(points[i + 2]);
        Append(flatPoints, last, At(points[i]), At(points[i + 1]), end, unit);
        while (flatTypes.Count < flatPoints.Count)
          flatTypes.Add((byte)PathPointType.Line);
        i += 2;
        last = end;
      } else {
        last = At(points[i]);
        flatPoints.Add(new(last.X * unit, last.Y * unit));
        flatTypes.Add((byte)(types[i] & (byte)PathPointType.PathTypeMask));
      }

      flatTypes[^1] |= (byte)(types[i] & Close);
    }
  }
}
