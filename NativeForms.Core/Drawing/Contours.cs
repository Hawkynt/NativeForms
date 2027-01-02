using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The lines a shape is drawn from: curves as short chords, between the pixels. One set of lists is filled anew for each
/// shape, so drawing allocates only until they are large enough.
/// </summary>
internal sealed class Contours {
  /// <summary>A tip further out than this many times half the thickness is cut off, as in WPF.</summary>
  private const double _MiterLimit = 10;

  private readonly List<PointF> _points = [];
  private readonly List<(int Start, int Count, bool Closed)> _runs = [];

  internal int Count => _runs.Count;

  internal (int Start, int Count, bool Closed) this[int index] => _runs[index];

  internal PointF Point(int index) => _points[index];

  internal void Clear() {
    _points.Clear();
    _runs.Clear();
  }

  /// <summary>The bounds of all points; empty without any.</summary>
  internal RectangleF Bounds {
    get {
      if (_points.Count == 0)
        return RectangleF.Empty;

      float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
      foreach (var p in _points)
        (left, top, right, bottom) = (Math.Min(left, p.X), Math.Min(top, p.Y), Math.Max(right, p.X), Math.Max(bottom, p.Y));
      return RectangleF.FromLTRB(left, top, right, bottom);
    }
  }

  private void Add(double x, double y) => _points.Add(new((float)x, (float)y));

  private void End(int start, bool closed) {
    if (_points.Count > start)
      _runs.Add((start, _points.Count - start, closed));
  }

  /// <summary>Scales and moves every point.</summary>
  internal void Map(double scaleX, double scaleY, double x, double y) {
    for (var i = 0; i < _points.Count; ++i)
      _points[i] = new((float)((_points[i].X * scaleX) + x), (float)((_points[i].Y * scaleY) + y));
  }

  /// <summary>The chords for a curve of about a length, so that none is more than a tenth of a pixel off.</summary>
  private static int Chords(double length, double scale) => (int)Math.Ceiling(Math.Min(400, Math.Max(2, Math.Sqrt(length * scale) * 1.5)));

  internal void AddRectangle(RectangleF bounds, double radiusX, double radiusY, double scale) {
    var start = _points.Count;
    (radiusX, radiusY) = (Math.Min(radiusX, bounds.Width / 2), Math.Min(radiusY, bounds.Height / 2));
    if (radiusX <= 0 || radiusY <= 0) {
      this.Add(bounds.Left, bounds.Top);
      this.Add(bounds.Right, bounds.Top);
      this.Add(bounds.Right, bounds.Bottom);
      this.Add(bounds.Left, bounds.Bottom);
    } else {
      this.AddQuarter(bounds.Right - radiusX, bounds.Top + radiusY, radiusX, radiusY, -1, scale);
      this.AddQuarter(bounds.Right - radiusX, bounds.Bottom - radiusY, radiusX, radiusY, 0, scale);
      this.AddQuarter(bounds.Left + radiusX, bounds.Bottom - radiusY, radiusX, radiusY, 1, scale);
      this.AddQuarter(bounds.Left + radiusX, bounds.Top + radiusY, radiusX, radiusY, 2, scale);
    }

    this.End(start, true);
  }

  internal void AddEllipse(RectangleF bounds, double scale) => this.AddRectangle(bounds, bounds.Width / 2, bounds.Height / 2, scale);

  private void AddQuarter(double x, double y, double radiusX, double radiusY, int quarter, double scale) {
    var chords = Chords((radiusX + radiusY) * 0.8, scale);
    for (var i = 0; i <= chords; ++i) {
      var angle = (quarter + ((double)i / chords)) * Math.PI / 2;
      this.Add(x + (radiusX * Math.Cos(angle)), y + (radiusY * Math.Sin(angle)));
    }
  }

  /// <summary>Adds a path as it is written.</summary>
  /// <param name="path">The path.</param>
  /// <param name="scale">How much larger it will be drawn, which the curves follow.</param>
  internal void AddPath(PathGeometry path, double scale) {
    foreach (var figure in path.Figures) {
      var start = _points.Count;
      var at = figure.Start;
      this.Add(at.X, at.Y);
      foreach (var segment in figure.Segments) {
        switch (segment) {
          case PathCubic c:
            this.AddCubic(at, c.Control1, c.Control2, c.End, scale);
            break;
          case PathQuadratic q:
            this.AddCubic(at, Toward(at, q.Control), Toward(q.End, q.Control), q.End, scale);
            break;
          case PathArc a:
            this.AddArc(at, a, scale);
            break;
          default:
            this.Add(segment.End.X, segment.End.Y);
            break;
        }

        at = segment.End;
      }

      this.End(start, figure.Closed);
    }

    static PathPoint Toward(PathPoint from, PathPoint control) => new(from.X + ((control.X - from.X) * 2 / 3), from.Y + ((control.Y - from.Y) * 2 / 3));
  }

  private void AddCubic(PathPoint a, PathPoint b, PathPoint c, PathPoint d, double scale) {
    var chords = Chords(Distance(a, b) + Distance(b, c) + Distance(c, d), scale);
    for (var i = 1; i < chords; ++i) {
      var t = (double)i / chords;
      var u = 1 - t;
      var (p, q, r, s) = (u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t);
      this.Add((p * a.X) + (q * b.X) + (r * c.X) + (s * d.X), (p * a.Y) + (q * b.Y) + (r * c.Y) + (s * d.Y));
    }

    this.Add(d.X, d.Y);

    static double Distance(PathPoint from, PathPoint to) => Math.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));
  }

  /// <summary>An arc between two points: SVG 1.1, F.6.5 and F.6.6, which WPF follows.</summary>
  private void AddArc(PathPoint from, PathArc arc, double scale) {
    var (radiusX, radiusY) = (Math.Abs(arc.RadiusX), Math.Abs(arc.RadiusY));
    if (radiusX <= 0 || radiusY <= 0 || from == arc.End) {
      this.Add(arc.End.X, arc.End.Y);
      return;
    }

    var (sin, cos) = (Math.Sin(arc.Rotation * Math.PI / 180), Math.Cos(arc.Rotation * Math.PI / 180));
    double halfX = (from.X - arc.End.X) / 2, halfY = (from.Y - arc.End.Y) / 2;
    double x = (cos * halfX) + (sin * halfY), y = (cos * halfY) - (sin * halfX);
    // Radii too small for the distance grow until they reach.
    var reach = (x * x / (radiusX * radiusX)) + (y * y / (radiusY * radiusY));
    if (reach > 1)
      (radiusX, radiusY) = (radiusX * Math.Sqrt(reach), radiusY * Math.Sqrt(reach));

    var (xx, yy) = (x * x * radiusY * radiusY, y * y * radiusX * radiusX);
    var factor = Math.Sqrt(Math.Max(0, ((radiusX * radiusX * radiusY * radiusY) - xx - yy) / (xx + yy))) * (arc.Large == arc.Clockwise ? -1 : 1);
    double ownX = factor * radiusX * y / radiusY, ownY = -factor * radiusY * x / radiusX;
    double centerX = (cos * ownX) - (sin * ownY) + ((from.X + arc.End.X) / 2), centerY = (sin * ownX) + (cos * ownY) + ((from.Y + arc.End.Y) / 2);
    var first = Math.Atan2((y - ownY) / radiusY, (x - ownX) / radiusX);
    var sweep = Math.Atan2((-y - ownY) / radiusY, (-x - ownX) / radiusX) - first;
    if (arc.Clockwise && sweep < 0)
      sweep += 2 * Math.PI;
    else if (!arc.Clockwise && sweep > 0)
      sweep -= 2 * Math.PI;

    var chords = Chords(Math.Abs(sweep) * (radiusX + radiusY) / 2, scale);
    for (var i = 1; i < chords; ++i) {
      var angle = first + (sweep * i / chords);
      var (alongX, alongY) = (radiusX * Math.Cos(angle), radiusY * Math.Sin(angle));
      this.Add(centerX + (cos * alongX) - (sin * alongY), centerY + (sin * alongX) + (cos * alongY));
    }

    this.Add(arc.End.X, arc.End.Y);
  }

  /// <summary>
  /// Adds the area the outline of other contours covers, as pieces that overlap and all run the same way round, so that
  /// <see cref="FillMode.Winding"/> fills them as one.
  /// </summary>
  /// <param name="lines">What is outlined.</param>
  /// <param name="thickness">How thick.</param>
  /// <param name="cap">The ends of open lines.</param>
  /// <param name="join">The corners.</param>
  /// <param name="dashes">Dashes and gaps in multiples of the thickness; empty for a solid line.</param>
  /// <param name="pieces">Takes the dashes on the way.</param>
  /// <param name="scale">How much larger it will be drawn.</param>
  internal void AddOutline(Contours lines, float thickness, StrokeCap cap, StrokeJoin join, ReadOnlySpan<float> dashes, Contours pieces, double scale) {
    if (!dashes.IsEmpty) {
      pieces.Clear();
      if (pieces.AddDashes(lines, thickness, dashes))
        (lines, cap) = (pieces, StrokeCap.Flat);
    }

    for (var i = 0; i < lines.Count; ++i)
      this.AddOutline(lines, lines[i], thickness / 2.0, cap, join, scale);
  }

  private void AddOutline(Contours lines, (int Start, int Count, bool Closed) run, double half, StrokeCap cap, StrokeJoin join, double scale) {
    PointF? first = null;
    PointF start = default, last = default;
    var direction = (X: 0.0, Y: 0.0);
    var opening = direction;
    for (var i = 0; i <= run.Count; ++i) {
      if (i == run.Count && !run.Closed)
        break;

      var point = lines.Point(run.Start + (i % run.Count));
      if (i == 0) {
        start = last = point;
        continue;
      }

      double dx = point.X - last.X, dy = point.Y - last.Y;
      var length = Math.Sqrt((dx * dx) + (dy * dy));
      if (length < 1e-4)
        continue;

      var along = (X: dx / length, Y: dy / length);
      var (acrossX, acrossY) = (-along.Y * half, along.X * half);
      this.AddPiece([new((float)(last.X + acrossX), (float)(last.Y + acrossY)), new((float)(last.X - acrossX), (float)(last.Y - acrossY)),
        new((float)(point.X - acrossX), (float)(point.Y - acrossY)), new((float)(point.X + acrossX), (float)(point.Y + acrossY))]);
      if (first is null)
        (first, opening) = (last, along);
      else
        this.AddJoin(last, direction, along, half, join, scale);
      (last, direction) = (point, along);
    }

    if (first is null) {
      // A point has no direction; only its ends show.
      if (cap == StrokeCap.Round)
        this.AddDisc(start, half, scale);
      else if (cap == StrokeCap.Square)
        this.AddPiece([new((float)(start.X - half), (float)(start.Y - half)), new((float)(start.X + half), (float)(start.Y - half)),
          new((float)(start.X + half), (float)(start.Y + half)), new((float)(start.X - half), (float)(start.Y + half))]);
      return;
    }

    if (run.Closed) {
      this.AddJoin(start, direction, opening, half, join, scale);
      return;
    }

    this.AddCap(start, (-opening.X, -opening.Y), half, cap, scale);
    this.AddCap(last, direction, half, cap, scale);
  }

  private void AddCap(PointF at, (double X, double Y) outward, double half, StrokeCap cap, double scale) {
    var (x, y) = (outward.X * half, outward.Y * half);
    PointF left = new((float)(at.X - y), (float)(at.Y + x)), right = new((float)(at.X + y), (float)(at.Y - x));
    switch (cap) {
      case StrokeCap.Round:
        this.AddDisc(at, half, scale);
        break;
      case StrokeCap.Square:
        this.AddPiece([left, right, new((float)(right.X + x), (float)(right.Y + y)), new((float)(left.X + x), (float)(left.Y + y))]);
        break;
      case StrokeCap.Triangle:
        this.AddPiece([left, right, new((float)(at.X + x), (float)(at.Y + y))]);
        break;
    }
  }

  private void AddJoin(PointF at, (double X, double Y) from, (double X, double Y) to, double half, StrokeJoin join, double scale) {
    var turn = (from.X * to.Y) - (from.Y * to.X);
    var straight = (from.X * to.X) + (from.Y * to.Y);
    if (Math.Abs(turn) < 1e-6 && straight > 0)
      return;

    // The chords of a curve meet at small angles, where no corner shows.
    if (join == StrokeJoin.Round && straight < 0.97) {
      this.AddDisc(at, half, scale);
      return;
    }

    // The gap is on the outer side of the turn.
    var side = turn > 0 ? -half : half;
    PointF a = new((float)(at.X - (from.Y * side)), (float)(at.Y + (from.X * side))), b = new((float)(at.X - (to.Y * side)), (float)(at.Y + (to.X * side)));
    // The tip is 1 / sin(half the angle between the lines) times as far out as the edge is.
    var ratio = Math.Sqrt(2 / Math.Max(1e-9, 1 + straight));
    if (join == StrokeJoin.Miter && ratio <= _MiterLimit) {
      double outX = a.X + b.X - (2 * at.X), outY = a.Y + b.Y - (2 * at.Y);
      var length = Math.Sqrt((outX * outX) + (outY * outY));
      if (length > 1e-6) {
        this.AddPiece([at, a, new((float)(at.X + (outX / length * half * ratio)), (float)(at.Y + (outY / length * half * ratio))), b]);
        return;
      }
    }

    this.AddPiece([at, a, b]);
  }

  private void AddDisc(PointF center, double radius, double scale) {
    var start = _points.Count;
    var chords = 4 * Chords(radius * 1.6, scale);
    for (var i = 0; i < chords; ++i)
      this.Add(center.X + (radius * Math.Cos(i * 2 * Math.PI / chords)), center.Y + (radius * Math.Sin(i * 2 * Math.PI / chords)));
    this.End(start, true);
  }

  /// <summary>Adds a convex piece so that it runs clockwise.</summary>
  private void AddPiece(ReadOnlySpan<PointF> corners) {
    var area = 0.0;
    for (var i = 0; i < corners.Length; ++i) {
      var (a, b) = (corners[i], corners[(i + 1) % corners.Length]);
      area += ((double)a.X * b.Y) - ((double)b.X * a.Y);
    }

    var start = _points.Count;
    for (var i = 0; i < corners.Length; ++i)
      _points.Add(corners[area < 0 ? corners.Length - 1 - i : i]);
    this.End(start, true);
  }

  /// <summary>Cuts lines into dashes, each line from its start; false when the pattern has no length.</summary>
  private bool AddDashes(Contours lines, float thickness, ReadOnlySpan<float> pattern) {
    var total = 0.0;
    foreach (var part in pattern)
      total += part;
    if (!(total * thickness > 0.01))
      return false;

    for (var i = 0; i < lines.Count; ++i) {
      var (start, count, closed) = lines[i];
      var index = 0;
      var left = (double)pattern[0] * thickness;
      var piece = _points.Count;
      var from = lines.Point(start);
      _points.Add(from);
      for (var k = 1; k < (closed ? count + 1 : count); ++k) {
        var to = lines.Point(start + (k % count));
        double dx = to.X - from.X, dy = to.Y - from.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        var done = 0.0;
        while (length - done > left) {
          done += left;
          var at = new PointF((float)(from.X + (dx * done / length)), (float)(from.Y + (dy * done / length)));
          // An odd pattern swaps dashes and gaps each time round.
          if ((index & 1) == 0) {
            _points.Add(at);
            this.End(piece, false);
          }

          ++index;
          left = (double)pattern[index % pattern.Length] * thickness;
          piece = _points.Count;
          if ((index & 1) == 0)
            _points.Add(at);
        }

        left -= length - done;
        if ((index & 1) == 0)
          _points.Add(to);
        from = to;
      }

      if ((index & 1) == 0)
        this.End(piece, false);
    }

    return true;
  }
}
