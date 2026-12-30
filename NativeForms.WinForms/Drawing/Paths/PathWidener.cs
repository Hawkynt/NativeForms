using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>Turns the figures of a path into the outline a <see cref="Pen"/> would stroke: dashes, caps and all.</summary>
internal static class PathWidener {
  /// <summary>
  /// The outline of <paramref name="path"/> stroked by <paramref name="pen"/> and then mapped through
  /// <paramref name="map"/>: every figure's body first, then the anchors and custom caps of each. Where the stroke would
  /// be thinner than a unit after the mapping, it is a unit wide there.
  /// </summary>
  internal static void Widen(GraphicsPath path, Pen pen, in Affine map, float flatness, List<PointF> points, List<byte> types) {
    var flat = new FlatPath(path.RawPoints, path.RawTypes, map, flatness);
    if (map.Inverse() is not { } inverse)
      return;

    var (width, back) = (pen.StrokeWidth, map);
    if (width * map.AxisScales.Minor < 1)
      (width, back) = (1, Affine.Identity);
    else
      for (var i = 0; !map.IsIdentity && i < flat.Points.Length; ++i)
        flat.Points[i] = inverse.Apply(flat.Points[i].X, flat.Points[i].Y);

    Widen(flat, pen, width, points, types);
    for (var i = 0; !back.IsIdentity && i < points.Count; ++i)
      points[i] = back.Apply(points[i].X, points[i].Y);
  }

  /// <summary>Adds the outlines of a stroke <paramref name="width"/> wide to the points and types.</summary>
  private static void Widen(FlatPath path, Pen pen, float width, List<PointF> points, List<byte> types) {
    var style = pen.Style(width);
    var stroke = new Stroke(style, points, types);
    List<PointF> capPoints = [], body = [];
    List<byte> capTypes = [];
    for (var i = 0; i < path.FigureCount; ++i) {
      var (start, count, closed) = path.Figure(i);
      body.Clear();
      body.AddRange(path.Points.Slice(start, count));
      if (!closed)
        TakeCaps(body, pen.StartShape, pen.EndShape, width, capPoints, capTypes);
      Add(stroke, body, closed, pen, style);
    }

    points.AddRange(capPoints);
    types.AddRange(capTypes);
  }

  /// <summary>Adds the outline of one figure, or of its dashes.</summary>
  internal static void Add(Stroke stroke, List<PointF> body, bool closed, Pen pen, in StrokeStyle style) {
    if (pen.DashStyle != DashStyle.Solid && pen.DashPattern is { Length: > 0 } pattern)
      Dash(stroke, body, closed, pattern, pen, style);
    else
      stroke.Add(CollectionsMarshal.AsSpan(body), closed);
  }

  /// <summary>Cuts an open figure short for its two caps and adds their outlines to the points and types.</summary>
  internal static void TakeCaps(List<PointF> body, CustomLineCap? start, CustomLineCap? end, float width, List<PointF> points, List<byte> types) {
    if ((start is null && end is null) || body.Count < 2)
      return;

    var whole = CollectionsMarshal.AsSpan(body);
    var (first, last) = (0, whole.Length - 1);
    var (origin, target) = (whole[0], whole[^1]);
    var (from, to) = (origin, target);
    if (start is not null) {
      (first, var direction, from) = Shorten(whole, start, width);
      start.AddTo(points, types, origin, new(-direction.X, -direction.Y), width);
    }

    if (end is not null) {
      whole.Reverse();
      (var passed, var direction, to) = Shorten(whole, end, width);
      whole.Reverse();
      last -= passed;
      end.AddTo(points, types, target, new(-direction.X, -direction.Y), width);
    }

    if (first >= last) {
      body.Clear(); // the caps leave nothing of the line
      return;
    }

    (whole[first], whole[last]) = (from, to);
    body.RemoveRange(last + 1, body.Count - last - 1);
    body.RemoveRange(0, first);
  }

  /// <summary>
  /// How many points at the start of a line a cap takes, which way the line leaves it, and where the line then starts:
  /// the cap's inset on the way from the first point to where the line leaves the circle that the cap reaches. A figure
  /// that does not cross the line reaches nowhere, and its inset runs along the line's first piece.
  /// </summary>
  private static (int Passed, PointF Direction, PointF At) Shorten(ReadOnlySpan<PointF> line, CustomLineCap cap, float width) {
    var radius = cap.Length * cap.Scale(width, 1);
    var origin = line[0];
    var i = 1;
    while (i < line.Length && Distance2(origin, line[i]) <= radius * radius)
      ++i;
    if (i == line.Length)
      return (line.Length, Stroke.Direction(origin, line[^1]), line[^1]);

    // Along the piece that leaves the circle, to the point where it does.
    var (a, b) = (line[i - 1], line[i]);
    var along = Stroke.Direction(a, b);
    var (x, y) = (origin.X - a.X, origin.Y - a.Y);
    var middle = (x * along.X) + (y * along.Y);
    var reach = middle + MathF.Sqrt(MathF.Max(0, (radius * radius) - ((x * x) + (y * y)) + (middle * middle)));
    if (radius <= 0) {
      var inset = cap.BaseInset * cap.Scale(width, 0);
      return (i - 1, along, new(origin.X + (along.X * inset), origin.Y + (along.Y * inset)));
    }

    PointF leaves = new(a.X + (along.X * reach), a.Y + (along.Y * reach));
    var part = cap.BaseInset / cap.Length;
    return (i - 1, Stroke.Direction(origin, leaves), new(origin.X + ((leaves.X - origin.X) * part), origin.Y + ((leaves.Y - origin.Y) * part)));
  }

  private static float Distance2(PointF a, PointF b) => ((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y));

  /// <summary>
  /// Strokes the dashes of a figure, each a line of its own. A closed figure's pattern starts at its last point. Round and
  /// pointed dash caps take their room from the dash, and the pen's own caps stand only where the line ends in a dash
  /// and no figure does.
  /// </summary>
  private static void Dash(Stroke stroke, List<PointF> line, bool closed, ReadOnlySpan<float> pattern, Pen pen, in StrokeStyle style) {
    if (line.Count < 2)
      return;
    if (closed && line[0] == line[^1])
      line.RemoveAt(line.Count - 1);
    if (closed)
      line.Insert(0, line[^1]);

    var width = style.Width;
    var cap = pen.DashCap switch { DashCap.Round => LineCap.Round, DashCap.Triangle => LineCap.Triangle, _ => LineCap.Flat };
    var (startCap, endCap) = (pen.StartShape is null ? stroke.Start : cap, pen.EndShape is null ? stroke.End : cap);
    var room = cap == LineCap.Flat ? 0 : width;
    Span<float> lengths = pattern.Length < 32 ? stackalloc float[pattern.Length + (pattern.Length & 1)] : new float[pattern.Length + (pattern.Length & 1)];
    var total = 0f;
    for (var i = 0; i < pattern.Length; ++i)
      total += lengths[i] = pattern[i] * width;
    if (!(total > 0))
      return;

    total = 0;
    for (var i = 0; i < lengths.Length; ++i)
      total += lengths[i] = (i & 1) == 0 ? MathF.Max(lengths[i] - room, room == 0 ? 0 : width * 0.001f) : lengths[i] + room;

    var into = ((pen.DashOffset * width) - (closed ? room : 0)) % total;
    if (into < 0)
      into += total;
    var index = 0;
    while (index < lengths.Length - 1 && into >= lengths[index])
      into -= lengths[index++];

    var left = lengths[index] - into;
    List<PointF> dash = [];
    if ((index & 1) == 0)
      dash.Add(line[0]);
    var (origin, end) = (line[0], line[^1]);
    var nearEnd = width * width / 4;
    for (var i = 1; i < line.Count; ++i) {
      var (at, to) = (line[i - 1], line[i]);
      var length = MathF.Sqrt(Distance2(at, to));
      if (length == 0)
        continue;

      while (length >= left) {
        at = new(at.X + ((to.X - at.X) * left / length), at.Y + ((to.Y - at.Y) * left / length));
        length -= left;
        var next = (index + 1) % lengths.Length;
        if ((index & 1) == 0 && lengths[next] > 0) {
          dash.Add(at);
          Flush();
        } else if ((index & 1) == 1 && lengths[index] > 0)
          dash.Add(at);

        index = next;
        left = lengths[index];
        if (length == 0)
          break;
      }

      left -= length;
      if ((index & 1) == 0 && length > 0)
        dash.Add(to);
    }

    Flush();

    void Flush() {
      if (dash.Count > 1)
        stroke.Add(CollectionsMarshal.AsSpan(dash), false, !closed && Distance2(dash[0], origin) < nearEnd ? startCap : cap, !closed && Distance2(dash[^1], end) < nearEnd ? endCap : cap);
      dash.Clear();
    }
  }
}
