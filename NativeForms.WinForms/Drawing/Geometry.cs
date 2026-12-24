using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>Flattens GDI+'s curves (arcs, Bezier and cardinal splines) into points, for paths and for drawing under a transform.</summary>
internal static class Geometry {
  /// <summary>The most chords one arc or curve segment is flattened into.</summary>
  private const int _MaxSegments = 128;

  /// <summary>Appends the outline of a rectangle with rounded corners, clockwise from the top-left arc; a radius of zero gives the plain corners.</summary>
  internal static void AppendRoundedRectangle(List<PointF> into, RectangleF rect, SizeF radius) {
    var w = Math.Min(Math.Abs(radius.Width) * 2, rect.Width);
    var h = Math.Min(Math.Abs(radius.Height) * 2, rect.Height);
    if (w <= 0 || h <= 0) {
      into.Add(new(rect.Left, rect.Top));
      into.Add(new(rect.Right, rect.Top));
      into.Add(new(rect.Right, rect.Bottom));
      into.Add(new(rect.Left, rect.Bottom));
      return;
    }

    AppendArc(into, new(rect.Left, rect.Top, w, h), 180, 90);
    AppendArc(into, new(rect.Right - w, rect.Top, w, h), 270, 90);
    AppendArc(into, new(rect.Right - w, rect.Bottom - h, w, h), 0, 90);
    AppendArc(into, new(rect.Left, rect.Bottom - h, w, h), 90, 90);
  }

  /// <summary>
  /// Appends the points of an elliptical arc of <paramref name="box"/>, from <paramref name="startAngle"/>
  /// through <paramref name="sweepAngle"/> degrees clockwise. Angles are those of the ray from the centre,
  /// as GDI+ measures them, so an arc of a flat ellipse ends where GDI+'s does.
  /// </summary>
  internal static void AppendArc(List<PointF> into, RectangleF box, float startAngle, float sweepAngle) {
    float a = box.Width / 2, b = box.Height / 2;
    float cx = box.X + a, cy = box.Y + b;
    sweepAngle = Math.Clamp(sweepAngle, -360, 360);
    var from = Parameter(startAngle, a, b);
    var to = Parameter(startAngle + sweepAngle, a, b);
    // Keep the parametric sweep turning the same way, and as far round, as the requested one.
    var span = to - from;
    if (sweepAngle >= 0) {
      while (span < 0)
        span += 2 * MathF.PI;
      if (sweepAngle >= 360)
        span = 2 * MathF.PI;
    } else {
      while (span > 0)
        span -= 2 * MathF.PI;
      if (sweepAngle <= -360)
        span = -2 * MathF.PI;
    }

    var length = MathF.Abs(span) * (a + b) / 2;
    var segments = Math.Clamp((int)MathF.Ceiling(length / 2), 2, _MaxSegments);
    for (var i = 0; i <= segments; ++i) {
      var t = from + (span * i / segments);
      var (sin, cos) = MathF.SinCos(t);
      into.Add(new(cx + (a * cos), cy + (b * sin)));
    }
  }

  /// <summary>The parametric angle, in radians, of the point the ray at <paramref name="degrees"/> meets the ellipse.</summary>
  private static float Parameter(float degrees, float a, float b) {
    var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180);
    return a == 0 || b == 0 ? degrees * MathF.PI / 180 : MathF.Atan2(a * sin, b * cos);
  }

  /// <summary>Appends the points of the whole ellipse in <paramref name="box"/>, starting at its rightmost point.</summary>
  internal static void AppendEllipse(List<PointF> into, RectangleF box) {
    AppendArc(into, box, 0, 360);
    into.RemoveAt(into.Count - 1); // the closing point repeats the first
  }

  /// <summary>Appends the cubic Bezier curve after <paramref name="p0"/> (which is not added again).</summary>
  internal static void AppendBezier(List<PointF> into, PointF p0, PointF p1, PointF p2, PointF p3) {
    var hull = Distance(p0, p1) + Distance(p1, p2) + Distance(p2, p3);
    var segments = Math.Clamp((int)MathF.Ceiling(hull / 2), 1, _MaxSegments);
    for (var i = 1; i <= segments; ++i) {
      var t = (float)i / segments;
      var u = 1 - t;
      float w0 = u * u * u, w1 = 3 * u * u * t, w2 = 3 * u * t * t, w3 = t * t * t;
      into.Add(new((w0 * p0.X) + (w1 * p1.X) + (w2 * p2.X) + (w3 * p3.X), (w0 * p0.Y) + (w1 * p1.Y) + (w2 * p2.Y) + (w3 * p3.Y)));
    }
  }

  /// <summary>
  /// Appends a cardinal spline through <paramref name="points"/> with GDI+'s <paramref name="tension"/>
  /// (0.5 by default): each segment is a Bezier curve whose control points lie a third of the tension along
  /// the neighbours' chord. A closed spline joins the last point back to the first.
  /// </summary>
  internal static void AppendCardinal(List<PointF> into, ReadOnlySpan<PointF> points, float tension, bool closed) {
    var n = points.Length;
    if (n == 0)
      return;

    into.Add(points[0]);
    if (n == 1)
      return;

    var k = tension / 3;
    var segments = closed ? n : n - 1;
    for (var i = 0; i < segments; ++i) {
      var p0 = points[Index(i - 1, n, closed)];
      var p1 = points[Index(i, n, closed)];
      var p2 = points[Index(i + 1, n, closed)];
      var p3 = points[Index(i + 2, n, closed)];
      AppendBezier(into, p1, new(p1.X + (k * (p2.X - p0.X)), p1.Y + (k * (p2.Y - p0.Y))),
        new(p2.X - (k * (p3.X - p1.X)), p2.Y - (k * (p3.Y - p1.Y))), p2);
    }

    static int Index(int i, int n, bool closed) => closed ? ((i % n) + n) % n : Math.Clamp(i, 0, n - 1);
  }

  private static float Distance(PointF p, PointF q) {
    float dx = q.X - p.X, dy = q.Y - p.Y;
    return MathF.Sqrt((dx * dx) + (dy * dy));
  }
}
