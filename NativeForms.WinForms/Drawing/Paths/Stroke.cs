using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>What a stroke's outline depends on, taken from a <see cref="Pen"/> or a <see cref="CustomLineCap"/>.</summary>
internal readonly record struct StrokeStyle(float Width, LineCap Start, LineCap End, LineJoin Join, float MiterLimit) {
  /// <summary>Whether a closed figure is stroked inside its points.</summary>
  internal bool Inset { get; init; }

  /// <summary>Where the lines of a compound pen begin and end across its width, or empty for a single line.</summary>
  internal ReadOnlyMemory<float> Compound { get; init; }
}

/// <summary>
/// The outline of a stroke as GDI+'s <c>GraphicsPath.Widen</c> makes it, point for point: along the left of each figure
/// with its corners joined, round the end and back along the right; a closed figure becomes its outer and its inner
/// boundary. A clean implementation of the behaviour captured from GDI+ 10.0.26100 on Windows.
/// </summary>
internal sealed class Stroke {
  /// <summary>The control points of a quarter circle lie this far along its tangents.</summary>
  private const float _Quarter = 0.5522848f;

  private StrokeStyle _style;
  private readonly List<PointF> _points;
  private readonly List<byte> _types;
  private readonly Outline _left = new();
  private readonly Outline _right = new();
  private readonly Outline _cap = new();
  private readonly List<PointF> _figure = [];
  private readonly List<PointF> _directions = [];

  internal LineCap Start => _style.Start;
  internal LineCap End => _style.End;

  internal Stroke(in StrokeStyle style, List<PointF> points, List<byte> types) => (_style, _points, _types) = (style, points, types);

  /// <summary>Makes it ready for another stroke into the same lists.</summary>
  internal void Begin(in StrokeStyle style) => _style = style;

  /// <summary>The normal to the left of a direction on a surface whose y runs down.</summary>
  private static PointF Normal(PointF d) => new(d.Y, -d.X);

  private static PointF At(PointF p, PointF along, float distance) => new(p.X + (along.X * distance), p.Y + (along.Y * distance));

  internal static PointF Direction(PointF from, PointF to) {
    var (x, y) = (to.X - from.X, to.Y - from.Y);
    var length = MathF.Sqrt((x * x) + (y * y));
    return length == 0 ? default : new(x / length, y / length);
  }

  /// <summary>Adds the outline of one figure of straight lines. A figure without length has none.</summary>
  internal void Add(ReadOnlySpan<PointF> points, bool closed) => this.Add(points, closed, _style.Start, _style.End);

  /// <summary>Adds the outline of one figure with these caps in place of the style's.</summary>
  internal void Add(ReadOnlySpan<PointF> points, bool closed, LineCap start, LineCap end) {
    _figure.Clear();
    foreach (var point in points)
      if (_figure.Count == 0 || _figure[^1] != point)
        _figure.Add(point);
    if (closed && _figure.Count > 1 && _figure[^1] == _figure[0])
      _figure.RemoveAt(_figure.Count - 1);
    if (_figure.Count < 2)
      return;

    var inset = closed && _style.Inset;
    if (inset && Area(_figure) > 0)
      _figure.Reverse(1, _figure.Count - 1);

    _directions.Clear();
    for (var i = 0; i < _figure.Count; ++i)
      _directions.Add(Direction(_figure[i], _figure[(i + 1) % _figure.Count]));

    // Half the width lies to the left, or, inside a figure that now runs with its inside on the left, all of it.
    var (width, half) = (_style.Width, _style.Width / 2);
    if (_style.Compound.IsEmpty)
      this.AddLine(closed, inset ? 0 : half, inset ? width : -half, start, end, inset);
    else
      for (var i = 0; i + 1 < _style.Compound.Length; i += 2) {
        var (from, to) = (_style.Compound.Span[i] * width, _style.Compound.Span[i + 1] * width);
        this.AddLine(closed, inset ? from : half - from, inset ? to : half - to, start, end, true);
      }
  }

  /// <summary>Twice the area the points enclose, positive when they run clockwise on a surface whose y runs down.</summary>
  private static float Area(List<PointF> points) {
    var area = 0f;
    for (var i = 0; i < points.Count; ++i) {
      var (a, b) = (points[i], points[(i + 1) % points.Count]);
      area += (a.X * b.Y) - (a.Y * b.X);
    }

    return area;
  }

  /// <summary>Adds the outline of the line between two offsets to the left of the figure.</summary>
  private void AddLine(bool closed, float left, float right, LineCap start, LineCap end, bool sharp) {
    var points = CollectionsMarshal.AsSpan(_figure);
    var directions = CollectionsMarshal.AsSpan(_directions);
    _left.Clear();
    _right.Clear();
    if (closed) {
      for (var i = 0; i < points.Length; ++i)
        this.Join(points[i], directions[(i + points.Length - 1) % points.Length], directions[i], left, right, sharp);
      _left.CloseInto(_points, _types);
      _right.Reverse();
      _right.CloseInto(_points, _types);
      return;
    }

    var (first, last) = (directions[0], directions[^2]);
    this.Finish(points[0], first, start == LineCap.Square ? -_style.Width / 2 : 0, left, right);
    for (var i = 1; i < points.Length - 1; ++i)
      this.Join(points[i], directions[i - 1], directions[i], left, right, sharp);
    this.Finish(points[^1], last, end == LineCap.Square ? _style.Width / 2 : 0, left, right);
    if (points.Length > 2) {
      _left.Untangle(first, last);
      _right.Untangle(first, last);
    }

    _right.Reverse();
    this.Cap(end, points[^1], last, left, right);
    _left.Append(_right);
    this.Cap(start, points[0], new(-first.X, -first.Y), -right, -left);
    _left.CloseInto(_points, _types);
  }

  private void Finish(PointF at, PointF direction, float further, float left, float right) {
    var (normal, end) = (Normal(direction), At(at, direction, further));
    _left.Line(At(end, normal, left));
    _right.Line(At(end, normal, right));
  }

  /// <summary>Goes round an end that lies in <paramref name="direction"/>, from the left to the right of it.</summary>
  private void Cap(LineCap cap, PointF at, PointF direction, float left, float right) {
    if (cap is not (LineCap.Round or LineCap.Triangle))
      return;

    var normal = Normal(direction);
    var (from, to) = (At(at, normal, left), At(at, normal, right));
    var radius = (left - right) / 2;
    var tip = At(At(at, normal, (left + right) / 2), direction, radius);
    _cap.Clear();
    if (cap == LineCap.Triangle) {
      _cap.Line(from);
      _cap.Line(tip);
      _cap.Line(to);
    } else {
      var reach = radius * _Quarter;
      _cap.Curve(from, At(from, direction, reach), At(tip, normal, reach), tip);
      _cap.Curve(tip, At(tip, normal, -reach), At(to, direction, reach), to);
    }

    _left.Append(_cap);
  }

  // ---- corners --------------------------------------------------------------------------------------

  /// <summary>Joins two segments that meet at <paramref name="at"/>, on both sides. <paramref name="sharp"/> meets the edges on the inner side too.</summary>
  private void Join(PointF at, PointF before, PointF after, float left, float right, bool sharp) {
    const float Tiny = 1.1920929e-7f, Straight = 1e-5f;
    var difference = new PointF(before.X - after.X, before.Y - after.Y);
    var distance2 = (difference.X * difference.X) + (difference.Y * difference.Y);
    if (_style.Join == LineJoin.Round) {
      this.RoundJoin(at, before, after, left, right, sharp);
      return;
    }

    if (distance2 < Straight) {
      _left.Line(At(at, Normal(before), left));
      _right.Line(At(at, Normal(before), right));
      return;
    }

    var cross = (before.X * after.Y) - (before.Y * after.X);
    if (MathF.Abs(cross) <= Tiny)
      cross = 0;
    var limit2 = _style.MiterLimit * _style.MiterLimit;
    var isWithin = limit2 > 1 && cross != 0 && distance2 <= cross * cross * limit2;
    if (_style.Join != LineJoin.Bevel && isWithin) {
      var miter = new PointF(difference.X / cross, difference.Y / cross);
      this.MiterSide(_left, at, before, after, left, miter, sharp || left * cross > 0);
      this.MiterSide(_right, at, before, after, right, miter, sharp || right * cross > 0);
      return;
    }

    // Beyond the limit a miter is cut off at that distance; a clipped one is bevelled.
    var cut = _style.Join == LineJoin.Miter && limit2 > 1 && cross != 0 ? MathF.Sqrt(limit2 - 1) : 0;
    BevelSide(_left, at, before, after, left, left * cross > 0 ? cut : 0);
    BevelSide(_right, at, before, after, right, right * cross > 0 ? cut : 0);
  }

  private void MiterSide(Outline side, PointF at, PointF before, PointF after, float offset, PointF miter, bool meets) {
    if (meets)
      side.Line(At(at, miter, offset));
    else
      BevelSide(side, at, before, after, offset, 0);
  }

  private static void BevelSide(Outline side, PointF at, PointF before, PointF after, float offset, float further) {
    var reach = further * MathF.Abs(offset);
    var a = At(At(at, Normal(before), offset), before, reach);
    var b = At(At(at, Normal(after), offset), after, -reach);
    side.Line(a);
    if (!Outline.AreOne(a, b))
      side.Line(b);
  }

  private void RoundJoin(PointF at, PointF before, PointF after, float left, float right, bool sharp) {
    const float NearlyStraight = 0.99f, QuarterTurn = -0.001f, Tiny = 1.1920929e-7f;
    var dot = (before.X * after.X) + (before.Y * after.Y);
    var cross = (before.X * after.Y) - (before.Y * after.X);
    if (MathF.Abs(cross) <= Tiny)
      cross = 0;
    if (dot >= NearlyStraight) {
      _left.Line(At(at, Normal(before), left));
      _right.Line(At(at, Normal(before), right));
      return;
    }

    var turn = cross >= 0 ? 1 : -1;
    Side(_left, left);
    Side(_right, right);

    void Side(Outline side, float offset) {
      if (offset == 0) {
        side.Line(at);
        return;
      }

      if (offset * turn < 0) {
        var difference = new PointF(before.X - after.X, before.Y - after.Y);
        if (sharp && cross != 0 && (difference.X * difference.X) + (difference.Y * difference.Y) <= 9 * cross * cross) {
          side.Line(At(at, new(difference.X / cross, difference.Y / cross), offset));
          return;
        }

        side.Line(At(at, Normal(before), offset));
        side.Line(At(at, Normal(after), offset));
        return;
      }

      if (dot > QuarterTurn) {
        Arc(side, at, before, after, offset);
        return;
      }

      // More than a quarter turn takes two curves that meet halfway.
      var middle = Direction(default, new(before.X + after.X, before.Y + after.Y));
      if (MathF.Abs(before.X + after.X) < Tiny && MathF.Abs(before.Y + after.Y) < Tiny)
        middle = new(-before.Y * turn, before.X * turn);
      Arc(side, at, before, middle, offset);
      Arc(side, at, middle, after, offset);
    }
  }

  /// <summary>The curve round a corner between two directions, <paramref name="offset"/> to the left of it.</summary>
  private static void Arc(Outline side, PointF at, PointF before, PointF after, float offset) {
    var rest = 1 - ((before.X * after.X) + (before.Y * after.Y));
    var cross = MathF.Abs((before.X * after.Y) - (before.Y * after.X));
    var reach = MathF.Abs(offset) * (MathF.Sqrt(2 * rest) - cross) * 4 / (3 * rest);
    var (from, to) = (At(at, Normal(before), offset), At(at, Normal(after), offset));
    side.Curve(from, At(from, before, reach), At(to, after, -reach), to);
  }
}
