using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>The figures of a path with their curves cut into chords.</summary>
internal sealed class FlatPath {
  private readonly List<PointF> _points = [];
  private readonly List<byte> _types = [];
  private readonly List<int> _starts = [];

  internal FlatPath(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types, in Affine map, float flatness) {
    this.Flatness = flatness;
    BezierFlattener.Flatten(points, types, map, flatness, _points, _types);
    for (var i = 0; i < _types.Count; ++i)
      if (GraphicsPath.Kind(_types[i]) == PathPointType.Start)
        _starts.Add(i);
  }

  /// <summary>How far the chords may lie off the curves.</summary>
  internal float Flatness { get; }

  internal Span<PointF> Points => CollectionsMarshal.AsSpan(_points);
  internal ReadOnlySpan<byte> Types => CollectionsMarshal.AsSpan(_types);
  /// <summary>The box around the chords.</summary>
  internal RectangleF Bounds {
    get {
      if (_points.Count == 0)
        return RectangleF.Empty;

      float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
      foreach (var p in _points)
        (left, top, right, bottom) = (MathF.Min(left, p.X), MathF.Min(top, p.Y), MathF.Max(right, p.X), MathF.Max(bottom, p.Y));
      return RectangleF.FromLTRB(left, top, right, bottom);
    }
  }

  internal int FigureCount => _starts.Count;

  internal (int Start, int Count, bool Closed) Figure(int index) {
    var start = _starts[index];
    var end = index + 1 < _starts.Count ? _starts[index + 1] : _points.Count;
    return (start, end - start, (_types[end - 1] & (byte)PathPointType.CloseSubpath) != 0);
  }
}
