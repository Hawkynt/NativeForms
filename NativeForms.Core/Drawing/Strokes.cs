using System.Buffers;
using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Polylines, polygons, Bezier curves and dash patterns composed from the lines and rectangles every
/// <see cref="IGraphics"/> already has — the default the interface falls back to on a surface that
/// has no native path support, so a third-party implementation draws them too. The backends with a
/// vector stack (GDI+, Cairo, Core Graphics) override them with native, anti-aliased paths and use
/// <see cref="Pattern"/> for the same dash lengths. Nothing here allocates on the managed heap.
/// </summary>
internal static class Strokes {
  /// <summary>Polygons with up to this many edges keep their scanline crossings on the stack.</summary>
  private const int _StackCrossings = 64;

  /// <summary>The most segments a curve is flattened into.</summary>
  internal const int MaxBezierSegments = 64;

  /// <summary>
  /// The dash pattern of <paramref name="style"/> as alternating on/off lengths in multiples of the
  /// stroke thickness, starting with "on"; empty for <see cref="DashStyle.Solid"/> and for any value
  /// outside the enum, which draw solid.
  /// </summary>
  internal static ReadOnlySpan<byte> Pattern(DashStyle style) => style switch {
    DashStyle.Dash => [3, 1],
    DashStyle.Dot => [1, 1],
    DashStyle.DashDot => [3, 1, 1, 1],
    DashStyle.DashDotDot => [3, 1, 1, 1, 1, 1],
    _ => [],
  };

  /// <summary>
  /// Strokes the segments between consecutive <paramref name="points"/> — and back to the first when
  /// <paramref name="closed"/> — as <see cref="IGraphics.DrawLine(Color,int,int,int,int,int)"/> calls,
  /// cutting them into dashes whose phase carries on from one segment into the next.
  /// </summary>
  internal static void Polyline(IGraphics g, Color color, ReadOnlySpan<Point> points, int thickness, DashStyle style, bool closed) {
    if (thickness <= 0 || points.Length < 2)
      return;

    var pattern = Pattern(style);
    var segments = closed ? points.Length : points.Length - 1;
    if (pattern.IsEmpty) {
      for (var i = 0; i < segments; ++i) {
        var a = points[i];
        var b = points[(i + 1) % points.Length];
        g.DrawLine(color, a.X, a.Y, b.X, b.Y, thickness);
      }

      return;
    }

    var index = 0;
    var left = (double)pattern[0] * thickness;
    for (var i = 0; i < segments; ++i) {
      var a = points[i];
      var b = points[(i + 1) % points.Length];
      double dx = b.X - a.X, dy = b.Y - a.Y;
      var length = Math.Sqrt((dx * dx) + (dy * dy));
      if (length <= 0)
        continue;

      dx /= length;
      dy /= length;
      for (var position = 0.0; position < length;) {
        var step = Math.Min(left, length - position);
        if ((index & 1) == 0)
          g.DrawLine(
              color,
              (int)Math.Round(a.X + (dx * position)),
              (int)Math.Round(a.Y + (dy * position)),
              (int)Math.Round(a.X + (dx * (position + step))),
              (int)Math.Round(a.Y + (dy * (position + step))),
              thickness);

        position += step;
        left -= step;
        if (left > 1e-9)
          continue;

        index = (index + 1) % pattern.Length;
        left = (double)pattern[index] * thickness;
      }
    }
  }

  /// <summary>
  /// Fills the polygon by the nonzero winding rule as one rectangle per run of pixels whose centres
  /// lie inside it; rows with the same single run are merged into one rectangle. A polygon with
  /// fewer than three points, or no area, paints nothing.
  /// </summary>
  internal static void FillPolygon(IGraphics g, Color color, ReadOnlySpan<Point> points) {
    ReadOnlySpan<int> figure = [points.Length];
    FillPath(g, color, points, figure, FillMode.Winding);
  }

  /// <summary>
  /// Fills the closed figures of a path — <paramref name="lengths"/> consecutive runs of
  /// <paramref name="points"/> — by <paramref name="mode"/>'s rule, as one rectangle per run of pixels
  /// whose centres lie inside; rows with the same single run are merged into one rectangle. Figures of
  /// fewer than three points add nothing; lengths beyond the points are cut short.
  /// </summary>
  internal static void FillPath(IGraphics g, Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> lengths, FillMode mode) {
    if (points.Length < 3 || color.A == 0)
      return;

    int top = int.MaxValue, bottom = int.MinValue;
    foreach (var p in points) {
      top = Math.Min(top, p.Y);
      bottom = Math.Max(bottom, p.Y);
    }

    Crossing[]? rented = null;
    var crossings = points.Length <= _StackCrossings
        ? stackalloc Crossing[points.Length]
        : rented = ArrayPool<Crossing>.Shared.Rent(points.Length);
    try {
      var pending = Rectangle.Empty;
      for (var y = top; y < bottom; ++y) {
        var count = 0;
        var offset = 0;
        foreach (var length in lengths) {
          var figure = Math.Min(Math.Max(length, 0), points.Length - offset);
          if (figure >= 3)
            count = RowCrossings(points.Slice(offset, figure), y + 0.5, crossings, count);
          offset += figure;
          if (offset >= points.Length)
            break;
        }

        var winding = 0;
        var start = 0.0;
        var runs = 0;
        var single = Rectangle.Empty;
        for (var k = 0; k < count; ++k) {
          var before = Inside(winding, mode);
          winding += mode == FillMode.Winding ? crossings[k].Direction : 1;
          var after = Inside(winding, mode);
          if (!before && after) {
            start = crossings[k].X;
            continue;
          }

          if (!before || after)
            continue;

          var left = (int)Math.Ceiling(start - 0.5);
          var right = (int)Math.Ceiling(crossings[k].X - 0.5);
          if (right <= left)
            continue;

          var run = new Rectangle(left, y, right - left, 1);
          if (++runs == 1) {
            single = run;
            continue;
          }

          if (runs == 2)
            Flush(g, color, ref pending, single);

          g.FillRectangle(color, run);
        }

        if (runs == 1 && pending.Height > 0 && pending.X == single.X && pending.Width == single.Width && pending.Bottom == y)
          pending.Height++;
        else if (runs == 1) {
          Flush(g, color, ref pending, Rectangle.Empty);
          pending = single;
        } else if (runs == 0)
          Flush(g, color, ref pending, Rectangle.Empty);
      }

      Flush(g, color, ref pending, Rectangle.Empty);
    } finally {
      if (rented is not null)
        ArrayPool<Crossing>.Shared.Return(rented);
    }

    static bool Inside(int winding, FillMode mode) => mode == FillMode.Winding ? winding != 0 : (winding & 1) != 0;

    static void Flush(IGraphics g, Color color, ref Rectangle pending, Rectangle extra) {
      if (pending.Height > 0)
        g.FillRectangle(color, pending);

      pending = Rectangle.Empty;
      if (extra.Height > 0)
        g.FillRectangle(color, extra);
    }
  }

  /// <summary>
  /// Adds where the edges of one closed figure cross the horizontal line at <paramref name="y"/> to the
  /// <paramref name="count"/> crossings already found, keeping them sorted left to right, each with +1
  /// for a downward edge and -1 for an upward one; returns the new count. An edge counts at its top end
  /// and not at its bottom end, so a vertex shared by two edges is never counted twice.
  /// </summary>
  internal static int RowCrossings(ReadOnlySpan<Point> points, double y, Span<Crossing> crossings, int count) {
    for (var i = 0; i < points.Length; ++i) {
      var a = points[i];
      var b = points[(i + 1) % points.Length];
      int direction;
      if (a.Y <= y && b.Y > y)
        direction = 1;
      else if (b.Y <= y && a.Y > y)
        direction = -1;
      else
        continue;

      var x = a.X + ((y - a.Y) * (b.X - a.X) / (b.Y - a.Y));

      // Insertion sort: a row of an ordinary polygon has a handful of crossings.
      var at = count++;
      while (at > 0 && crossings[at - 1].X > x) {
        crossings[at] = crossings[at - 1];
        --at;
      }

      crossings[at] = new(x, direction);
    }

    return count;
  }

  /// <summary>
  /// Flattens the cubic Bezier curve into a polyline — fine enough that no chord is more than about
  /// two pixels long, at most <see cref="MaxBezierSegments"/> chords — and strokes it.
  /// </summary>
  internal static void Bezier(IGraphics g, Color color, Point start, Point control1, Point control2, Point end, int thickness, DashStyle style) {
    if (thickness <= 0)
      return;

    Span<Point> points = stackalloc Point[MaxBezierSegments + 1];
    var count = Flatten(start, control1, control2, end, points);
    g.DrawPolyline(color, points[..count], thickness, style);
  }

  /// <summary>
  /// Writes points along the curve into <paramref name="into"/> (which holds at least
  /// <see cref="MaxBezierSegments"/> + 1) and returns how many: the first is exactly
  /// <paramref name="start"/>, the last exactly <paramref name="end"/>.
  /// </summary>
  internal static int Flatten(Point start, Point control1, Point control2, Point end, Span<Point> into) {
    var hull = Distance(start, control1) + Distance(control1, control2) + Distance(control2, end);
    var segments = Math.Clamp((int)Math.Ceiling(hull / 2), 1, MaxBezierSegments);
    for (var i = 0; i <= segments; ++i) {
      var t = (double)i / segments;
      var u = 1 - t;
      double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
      into[i] = new(
          (int)Math.Round((a * start.X) + (b * control1.X) + (c * control2.X) + (d * end.X)),
          (int)Math.Round((a * start.Y) + (b * control1.Y) + (c * control2.Y) + (d * end.Y)));
    }

    return segments + 1;

    static double Distance(Point p, Point q) {
      double dx = q.X - p.X, dy = q.Y - p.Y;
      return Math.Sqrt((dx * dx) + (dy * dy));
    }
  }

  /// <summary>One edge crossing of a scanline.</summary>
  internal readonly record struct Crossing(double X, int Direction);
}
