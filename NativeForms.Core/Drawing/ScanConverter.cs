namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Measures how much of each pixel a set of <see cref="Contours"/> covers, row by row: sixteen lines across a row, each with the exact
/// place where it enters and leaves. Reused, so it allocates only until its lists are large enough.
/// </summary>
internal sealed class ScanConverter {
  private const int _Lines = 16;

  private readonly record struct Edge(double Top, double Bottom, double X, double Slope, int Direction);

  private static readonly Comparison<Edge> _byTop = static (a, b) => a.Top.CompareTo(b.Top);

  private readonly List<Edge> _edges = [];
  private readonly List<int> _active = [];
  private readonly List<(double X, int Direction)> _crossings = [];
  private float[] _partly = [];
  private float[] _wholly = [];
  private int _next;
  private bool _nonZero;

  /// <summary>Takes new contours; the rows then come from the top to the bottom.</summary>
  /// <param name="contours">The contours; open ones are closed.</param>
  /// <param name="nonZero">Whether everything they wind around is inside, else every second area.</param>
  /// <param name="scale">Pixels for each unit of them.</param>
  /// <param name="width">The pixels of a row.</param>
  internal void Begin(Contours contours, bool nonZero, double scale, int width) {
    _edges.Clear();
    _active.Clear();
    (_next, _nonZero) = (0, nonZero);
    for (var i = 0; i < contours.Count; ++i) {
      var (start, count, _) = contours[i];
      for (var k = 0; k < count; ++k) {
        var (a, b) = (contours.Point(start + k), contours.Point(start + ((k + 1) % count)));
        if (a.Y == b.Y)
          continue;

        var direction = a.Y < b.Y ? 1 : -1;
        if (direction < 0)
          (a, b) = (b, a);
        var slope = ((double)b.X - a.X) / ((double)b.Y - a.Y);
        _edges.Add(new(a.Y * scale, b.Y * scale, a.X * scale, slope, direction));
      }
    }

    _edges.Sort(_byTop);
    if (_partly.Length < width + 2)
      (_partly, _wholly) = (new float[width + 2], new float[width + 2]);
  }

  /// <summary>Writes how much of each pixel of a row is covered, from 0 to 1; false when none is.</summary>
  internal bool Row(int y, Span<float> into) {
    var width = into.Length;
    var isCovered = false;
    for (var line = 0; line < _Lines; ++line) {
      var at = y + ((line + 0.5) / _Lines);
      while (_next < _edges.Count && _edges[_next].Top <= at)
        _active.Add(_next++);

      _crossings.Clear();
      for (var i = _active.Count; --i >= 0;) {
        var edge = _edges[_active[i]];
        if (edge.Bottom <= at) {
          _active[i] = _active[_active.Count - 1];
          _active.RemoveAt(_active.Count - 1);
          continue;
        }

        var x = edge.X + ((at - edge.Top) * edge.Slope);
        var place = _crossings.Count;
        _crossings.Add(default);
        for (; place > 0 && _crossings[place - 1].X > x; --place)
          _crossings[place] = _crossings[place - 1];
        _crossings[place] = (x, edge.Direction);
      }

      var winding = 0;
      for (var i = 0; i + 1 < _crossings.Count; ++i) {
        winding += _crossings[i].Direction;
        if (_nonZero ? winding != 0 : (i & 1) == 0)
          isCovered |= this.Cover(Math.Max(0, _crossings[i].X), Math.Min(width, _crossings[i + 1].X));
      }
    }

    if (!isCovered)
      return false;

    var running = 0f;
    for (var x = 0; x < width; ++x) {
      running += _wholly[x];
      into[x] = Math.Min(1, Math.Max(0, (running + _partly[x]) / _Lines));
    }

    Array.Clear(_partly, 0, width + 2);
    Array.Clear(_wholly, 0, width + 2);
    return true;
  }

  private bool Cover(double from, double to) {
    if (to <= from)
      return false;

    int first = (int)from, last = (int)to;
    if (first == last) {
      _partly[first] += (float)(to - from);
      return true;
    }

    _partly[first] += (float)(first + 1 - from);
    _partly[last] += (float)(to - last);
    _wholly[first + 1] += 1;
    _wholly[last] -= 1;
    return true;
  }
}
