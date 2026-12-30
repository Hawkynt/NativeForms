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
    if (points.Length > 0)
      AppendCardinal(into, points, tension, 0, closed ? points.Length : points.Length - 1, closed);
  }

  /// <summary>Appends <paramref name="segments"/> segments of the spline from the point at <paramref name="offset"/> on.</summary>
  internal static void AppendCardinal(List<PointF> into, ReadOnlySpan<PointF> points, float tension, int offset, int segments, bool closed = false) {
    var n = points.Length;
    into.Add(points[offset]);
    if (n == 1)
      return;

    var k = tension / 3;
    for (var i = offset; i < offset + segments; ++i) {
      var p0 = points[Index(i - 1, n, closed)];
      var p1 = points[Index(i, n, closed)];
      var p2 = points[Index(i + 1, n, closed)];
      var p3 = points[Index(i + 2, n, closed)];
      AppendBezier(into, p1, new(p1.X + (k * (p2.X - p0.X)), p1.Y + (k * (p2.Y - p0.Y))),
        new(p2.X - (k * (p3.X - p1.X)), p2.Y - (k * (p3.Y - p1.Y))), p2);
    }
  }

  private static float Distance(PointF p, PointF q) {
    float dx = q.X - p.X, dy = q.Y - p.Y;
    return MathF.Sqrt((dx * dx) + (dy * dy));
  }

  // ---- the curves a path keeps ----------------------------------------------------------------------

  /// <summary>The points of an ellipse or a whole turn: a start and four curves.</summary>
  internal const int MostArcPoints = 13;

  /// <summary>The largest single no larger than a number: how GDI+, which switches the processor over to it, rounds.</summary>
  internal static float Down(double value) {
    var single = (float)value;
    return single > value ? MathF.BitDecrement(single) : single;
  }

  /// <summary>The parametric angle, in radians from 0 to a full turn, of the point the ray at <paramref name="degrees"/> meets the ellipse, in GDI+'s precision.</summary>
  private static float Turned(float degrees, float width, float height) {
    degrees = Down(degrees - (360 * Math.Floor(degrees / 360.0)));
    if (width == height)
      return Down(degrees * Math.PI / 180);

    // folded into the first quarter, so that every multiple of a right angle stays one
    var (turned, mirrored, back) = degrees switch {
      > 270 => (360 - degrees, true, 2 * MathF.PI),
      > 180 => (degrees - 180, false, MathF.PI),
      > 90 => (180 - degrees, true, MathF.PI),
      _ => (degrees, false, 0f),
    };
    var (sin, cos) = Math.SinCos(Down(turned * Math.PI / 180));
    var angle = Down(Math.Atan2(sin * width, height * cos));
    return Down((double)back + (mirrored ? -angle : angle));
  }

  /// <summary>
  /// The curves of an arc as GDI+ makes them: quarter turns, then one for the rest. Returns how many of
  /// <paramref name="into"/> were written, none for no sweep.
  /// </summary>
  /// <remarks>
  /// Every step is rounded as GDI+ rounds it. That moves the points by a few millionths only, but it decides whether an
  /// arc that starts at 270 degrees gets a last sliver of a curve, and whether it starts exactly where a line ended.
  /// </remarks>
  internal static int ArcCurves(Span<PointF> into, RectangleF box, float startAngle, float sweepAngle) {
    if (sweepAngle == 0)
      return 0;

    double a = box.Width / 2, b = box.Height / 2;
    double cx = Down(a + box.X), cy = Down(b + box.Y);
    var turn = sweepAngle > 0 ? 1 : -1;
    double at = Turned(startAngle, box.Width, box.Height), left = 2 * MathF.PI;
    if (MathF.Abs(sweepAngle) < 360) {
      left = Down((Turned(Down((double)startAngle + sweepAngle), box.Width, box.Height) - at) * turn);
      if (left < 0)
        left = Down(left + (2 * MathF.PI));
    }

    var curves = Math.Clamp((int)Math.Ceiling(left / (Math.PI / 2)), 1, 4);
    double quarter = Down(Math.PI / 2);
    for (var i = 0; i < curves; ++i) {
      // the curve across the x axis, then turned to where it belongs
      var half = Math.Min(left, quarter) / 2;
      double cos = Down(Math.Cos(half)), sin = Down(Math.Sin(half));
      double reach = Down(Down(Down(3 - cos) * sin) / Down(Down(3 * cos) + 3)), middle = Down(Down(4 - cos) / 3);
      var (turnedSin, turnedCos) = Math.SinCos(Down(at + (turn * half)));
      (turnedSin, turnedCos) = (Down(turnedSin), Down(turnedCos));
      double xx = Down(turnedCos * a), xy = Down(turnedSin * b), yx = Down(-turnedSin * a), yy = Down(turnedCos * b);
      PointF At(double x, double y) => new(Down(Down(Down(y * yx) + Down(x * xx)) + cx), Down(Down(Down(y * yy) + Down(x * xy)) + cy));
      into[i * 3] = At(cos, -turn * sin);
      into[(i * 3) + 1] = At(middle, -turn * reach);
      into[(i * 3) + 2] = At(middle, turn * reach);
      if (i == curves - 1)
        into[(i * 3) + 3] = At(cos, turn * sin);
      at = Down(at + (turn * quarter));
      left = Down(left - quarter);
    }

    return (curves * 3) + 1;
  }

  /// <summary>The four curves of the ellipse in <paramref name="box"/>, clockwise from its rightmost point.</summary>
  internal static void EllipseCurves(Span<PointF> into, RectangleF box) {
    var reach = (MathF.Sqrt(2) - 1) * 4 / 3;
    ReadOnlySpan<(float X, float Y)> unit = [(1, 0), (1, reach), (reach, 1), (0, 1), (-reach, 1), (-1, reach), (-1, 0), (-1, -reach), (-reach, -1), (0, -1), (reach, -1), (1, -reach), (1, 0)];
    float a = box.Width / 2, b = box.Height / 2;
    for (var i = 0; i < unit.Length; ++i)
      into[i] = new((a * unit[i].X) + a + box.X, (b * unit[i].Y) + b + box.Y);
  }

  /// <summary>
  /// The curves of <paramref name="segments"/> segments of a cardinal spline from the point at <paramref name="offset"/>,
  /// as <see cref="AppendCardinal(List{PointF}, ReadOnlySpan{PointF}, float, bool)"/> bends them.
  /// </summary>
  internal static PointF[] CardinalCurves(ReadOnlySpan<PointF> points, int offset, int segments, float tension, bool closed) {
    var n = points.Length;
    var k = tension / 3;
    var curves = new PointF[(segments * 3) + 1];
    curves[0] = points[offset];
    for (var i = 0; i < segments; ++i) {
      var p0 = points[Index(offset + i - 1, n, closed)];
      var p1 = points[Index(offset + i, n, closed)];
      var p2 = points[Index(offset + i + 1, n, closed)];
      var p3 = points[Index(offset + i + 2, n, closed)];
      curves[(i * 3) + 1] = new(p1.X - (k * p0.X) + (k * p2.X), p1.Y - (k * p0.Y) + (k * p2.Y));
      curves[(i * 3) + 2] = new((k * p1.X) + p2.X - (k * p3.X), (k * p1.Y) + p2.Y - (k * p3.Y));
      curves[(i * 3) + 3] = p2;
    }

    return curves;
  }

  private static int Index(int i, int n, bool closed) => closed ? ((i % n) + n) % n : Math.Clamp(i, 0, n - 1);
}
