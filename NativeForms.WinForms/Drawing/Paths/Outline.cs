using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>One side of a stroke, or one figure of its outline, while it is built.</summary>
internal sealed class Outline {
  /// <summary>How near an end must lie to the next start to be the same point: GDI+'s 5.96e-4.</summary>
  private const float _Same = 0.00059604645f;

  private readonly List<PointF> _points = [];
  private readonly List<byte> _types = [];

  internal int Count => _points.Count;
  internal Span<PointF> Points => CollectionsMarshal.AsSpan(_points);
  internal Span<byte> Types => CollectionsMarshal.AsSpan(_types);

  internal static bool AreOne(PointF a, PointF b) => MathF.Abs(a.X - b.X) + MathF.Abs(a.Y - b.Y) < _Same;

  internal void Clear() {
    _points.Clear();
    _types.Clear();
  }

  internal void Line(PointF to) => this.Add(to, PathPointType.Line);

  /// <summary>Goes on to <paramref name="from"/>, then along the curve.</summary>
  internal void Curve(PointF from, PointF control1, PointF control2, PointF to) {
    if (_points.Count == 0 || _points[^1] != from)
      this.Line(from);
    this.Add(control1, PathPointType.Bezier);
    this.Add(control2, PathPointType.Bezier);
    this.Add(to, PathPointType.Bezier);
  }

  private void Add(PointF point, PathPointType kind) {
    _points.Add(point);
    _types.Add((byte)(_types.Count == 0 ? PathPointType.Start : kind));
  }

  /// <summary>Runs the points backwards; a curve's points stay a curve's.</summary>
  internal void Reverse() {
    _points.Reverse();
    for (var i = 1; i < _types.Count; ++i)
      _types[i - 1] = _types[i];
    _types.Reverse();
    if (_types.Count == 0)
      return;

    // The types moved one down before turning round, so the first now is the old last one's own, a spare.
    _types.RemoveAt(0);
    _types.Insert(0, (byte)PathPointType.Start);
  }

  /// <summary>Goes on along <paramref name="next"/>, whose start is left out where this one already ends there.</summary>
  internal void Append(Outline next) {
    var skip = _points.Count > 0 && next.Count > 0 && AreOne(_points[^1], next._points[0]) ? 1 : 0;
    for (var i = skip; i < next.Count; ++i)
      this.Add(next._points[i], i == 0 ? PathPointType.Line : (PathPointType)next._types[i]);
  }

  /// <summary>
  /// Takes the first or last piece out where shortening the stroke for its cap has turned it round: its end moves onto
  /// the point next to it.
  /// </summary>
  internal void Untangle(PointF firstDirection, PointF lastDirection) {
    if (_points.Count <= 2)
      return;

    static bool Runs(PointF from, PointF to, PointF against) => ((to.X - from.X) * against.X) + ((to.Y - from.Y) * against.Y) < 0;
    if (Runs(_points[0], _points[1], firstDirection))
      _points[0] = _points[1];
    if (Runs(_points[^2], _points[^1], lastDirection))
      _points[^1] = _points[^2];
  }

  /// <summary>Adds it as a closed figure to a path's points.</summary>
  internal void CloseInto(List<PointF> points, List<byte> types) {
    if (_points.Count == 0)
      return;

    points.AddRange(_points);
    types.AddRange(_types);
    types[^1] |= (byte)PathPointType.CloseSubpath;
  }
}
