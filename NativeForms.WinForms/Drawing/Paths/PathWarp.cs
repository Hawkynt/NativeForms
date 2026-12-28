using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>Maps a rectangle onto a quadrilateral and a path with it, as GDI+'s <c>GraphicsPath.Warp</c>.</summary>
/// <remarks>
/// As in GDI+ a curve is cut so that no chord lies three quarters of a unit off the mapped curve, whatever flatness the
/// caller asks for; the perspective of a curve is the curve of its mapped control points, an approximation; and a figure
/// that comes back to its start is closed.
/// </remarks>
internal static class PathWarp {
  /// <summary>The degree of a cubic curve after the bilinear map.</summary>
  private const int _MostDegree = 6;

  internal static void Warp(GraphicsPath path, ReadOnlySpan<PointF> corners, RectangleF source, in Affine map, WarpMode mode, List<PointF> points, List<byte> types) {
    // GDI+ takes a number of corners that make no quadrilateral for one that has shrunk to the origin.
    var (a, b, c) = corners.Length is 3 or 4 ? (corners[0], corners[1], corners[2]) : default;
    var d = corners.Length == 4 ? corners[3] : new(b.X + c.X - a.X, b.Y + c.Y - a.Y);
    PointF Unit(PointF p) => new((p.X - source.X) / source.Width, (p.Y - source.Y) / source.Height);
    var bilinear = mode == WarpMode.Bilinear;
    var project = bilinear ? null : Projection(a, b, c, d);
    PointF Mix(float w, float u, float v, float uv) => new(
      (w * a.X) + (u * (b.X - a.X)) + (v * (c.X - a.X)) + (uv * (d.X - b.X - c.X + a.X)),
      (w * a.Y) + (u * (b.Y - a.Y)) + (v * (c.Y - a.Y)) + (uv * (d.Y - b.Y - c.Y + a.Y)));

    Span<PointF> from = stackalloc PointF[4];
    Span<PointF> to = stackalloc PointF[_MostDegree + 1];
    var raw = path.RawPoints;
    var rawTypes = path.RawTypes;
    var figure = 0;
    for (var i = 0; i < raw.Length; ++i) {
      var kind = GraphicsPath.Kind(rawTypes[i]);
      if (kind == PathPointType.Start || (kind == PathPointType.Line && !bilinear)) {
        var at = Unit(raw[i]);
        at = bilinear ? Mix(1, at.X, at.Y, at.X * at.Y) : project!(at);
        if (kind == PathPointType.Start)
          figure = i;
        points.Add(map.Apply(at.X, at.Y));
        types.Add((byte)kind);
      } else {
        var degree = kind == PathPointType.Bezier && i + 2 < raw.Length ? 3 : 1;
        for (var k = 0; k <= degree; ++k)
          from[k] = Unit(raw[i - 1 + k]);
        var mapped = to[..((bilinear ? 2 * degree : degree) + 1)];
        for (var k = 0; k < mapped.Length; ++k) {
          PointF at;
          if (bilinear) {
            // The product of the two coordinates' curves, itself a curve of twice the degree.
            float u = 0, v = 0, uv = 0;
            for (var j = Math.Max(0, k - degree); j <= Math.Min(k, degree); ++j) {
              var weight = (float)(Choose(degree, j) * Choose(degree, k - j)) / Choose(2 * degree, k);
              u += weight * from[j].X;
              v += weight * from[j].Y;
              uv += weight * from[j].X * from[k - j].Y;
            }

            at = Mix(1, u, v, uv);
          } else
            at = project!(from[k]);
          mapped[k] = map.Apply(at.X, at.Y);
        }

        Flatten(mapped, points);
        while (types.Count < points.Count)
          types.Add((byte)PathPointType.Line);
        i += degree - 1;
      }

      var ends = i + 1 == raw.Length || GraphicsPath.Kind(rawTypes[i + 1]) == PathPointType.Start;
      if (i > figure && ends && ((rawTypes[i] & (byte)PathPointType.CloseSubpath) != 0 || raw[i] == raw[figure]))
        types[^1] |= (byte)PathPointType.CloseSubpath;
    }
  }

  private static int Choose(int n, int k) {
    var result = 1;
    for (var i = 1; i <= k; ++i)
      result = result * (n - k + i) / i;
    return result;
  }

  // ---- curves of any degree ---------------------------------------------------------------------------

  /// <summary>
  /// Appends the ends of a curve's chords: the step halves while the piece ahead bends more than three quarters of a unit
  /// off its chord, and doubles while the piece bends less than a quarter of that, as far as the curve goes.
  /// </summary>
  private static void Flatten(ReadOnlySpan<PointF> curve, List<PointF> into) {
    const double Flatness = 0.75;
    Span<(double X, double Y)> piece = stackalloc (double X, double Y)[curve.Length];
    var (at, step, steps) = (0.0, 1.0, 1L);
    for (;;) {
      Piece(curve, at, step, piece);
      while (Bends(piece, Flatness)) {
        step /= 2;
        steps *= 2;
        Piece(curve, at, step, piece);
      }

      while ((steps & 1) == 0 && !Bends(piece, Flatness / 4)) {
        step *= 2;
        steps /= 2;
        Piece(curve, at, step, piece);
      }

      into.Add(new((float)piece[^1].X, (float)piece[^1].Y));
      if (--steps == 0)
        return;

      at += step;
    }
  }

  /// <summary>The control points of the part of a curve that starts at <paramref name="at"/> and is <paramref name="step"/> long, by de Casteljau's cuts.</summary>
  private static void Piece(ReadOnlySpan<PointF> curve, double at, double step, Span<(double X, double Y)> into) {
    for (var i = 0; i < curve.Length; ++i)
      into[i] = (curve[i].X, curve[i].Y);
    // what follows the start, then of that what lies before the end
    for (var end = into.Length - 1; end > 0; --end)
      for (var i = 0; i < end; ++i)
        into[i] = Between(into[i], into[i + 1], at);
    var t = step / (1 - at);
    for (var first = 1; first < into.Length; ++first)
      for (var i = into.Length - 1; i >= first; --i)
        into[i] = Between(into[i - 1], into[i], t);
  }

  private static (double X, double Y) Between((double X, double Y) a, (double X, double Y) b, double t) => (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

  /// <summary>Whether a piece longer than two units has a control point further off its chord than <paramref name="flatness"/>, lengths measured along the axes.</summary>
  private static bool Bends(ReadOnlySpan<(double X, double Y)> piece, double flatness) {
    var (x, y) = (piece[^1].X - piece[0].X, piece[^1].Y - piece[0].Y);
    var length = Math.Abs(x) + Math.Abs(y);
    if (!(length > 2))
      return false;

    foreach (var p in piece[1..^1])
      if (Math.Abs(((p.Y - piece[0].Y) * x) - ((p.X - piece[0].X) * y)) > length * flatness)
        return true;
    return false;
  }

  /// <summary>The projective map that takes the unit square's corners to the four points: Heckbert's square to quadrilateral.</summary>
  private static Func<PointF, PointF> Projection(PointF a, PointF b, PointF c, PointF d) {
    double sx = a.X - b.X + d.X - c.X, sy = a.Y - b.Y + d.Y - c.Y;
    double dx1 = b.X - d.X, dy1 = b.Y - d.Y, dx2 = c.X - d.X, dy2 = c.Y - d.Y;
    var (g, h) = (0.0, 0.0);
    var det = (dx1 * dy2) - (dx2 * dy1);
    if ((sx != 0 || sy != 0) && det != 0)
      (g, h) = (((sx * dy2) - (dx2 * sy)) / det, ((dx1 * sy) - (sx * dy1)) / det);
    var (xu, xv) = (b.X - a.X + (g * b.X), c.X - a.X + (h * c.X));
    var (yu, yv) = (b.Y - a.Y + (g * b.Y), c.Y - a.Y + (h * c.Y));
    return p => {
      var w = (g * p.X) + (h * p.Y) + 1;
      return w == 0 ? default : new((float)(((xu * p.X) + (xv * p.Y) + a.X) / w), (float)(((yu * p.X) + (yv * p.Y) + a.Y) / w));
    };
  }
}
