using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.GraphicsPathIterator</c>: goes through a path's figures, the runs between its markers,
/// or, inside a figure, the runs of lines and of curves. It keeps a copy of the path as it was.
/// </summary>
public sealed class GraphicsPathIterator : IDisposable {
  private readonly GraphicsPath? _path;
  private (int Start, int End) _figure = (0, -1);
  private (int Start, int End) _marker = (0, -1);
  private (int Start, int End) _run = (0, -1);

  /// <summary>An iterator over <paramref name="path"/>, or over nothing.</summary>
  public GraphicsPathIterator(GraphicsPath? path) => _path = (GraphicsPath?)path?.Clone();

  private ReadOnlySpan<byte> Types => _path is null ? default : _path.RawTypes;

  /// <summary>How many points the path has.</summary>
  public int Count => this.Types.Length;

  /// <summary>How many figures the path has.</summary>
  public int SubpathCount {
    get {
      var count = 0;
      foreach (var type in this.Types)
        count += GraphicsPath.Kind(type) == PathPointType.Start ? 1 : 0;
      return count;
    }
  }

  /// <summary>Whether the path has a curve.</summary>
  public bool HasCurve() {
    foreach (var type in this.Types)
      if (GraphicsPath.Kind(type) == PathPointType.Bezier)
        return true;
    return false;
  }

  /// <summary>Starts over.</summary>
  public void Rewind() => _figure = _marker = _run = (0, -1);

  /// <summary>Goes to the next figure and tells its first and last point; returns how many it has, 0 after the last figure.</summary>
  public int NextSubpath(out int startIndex, out int endIndex, out bool isClosed) {
    var types = this.Types;
    var start = _figure.End + 1;
    if (start >= types.Length) {
      (startIndex, endIndex, isClosed) = (0, 0, types.Length > 0);
      return 0;
    }

    var end = start;
    while (end + 1 < types.Length && GraphicsPath.Kind(types[end + 1]) != PathPointType.Start)
      ++end;
    (startIndex, endIndex) = _figure = (start, end);
    _run = (start, start);
    isClosed = (types[end] & (byte)PathPointType.CloseSubpath) != 0;
    return end - start + 1;
  }

  /// <summary>Goes to the next figure and makes <paramref name="path"/> it; returns how many points it has.</summary>
  public int NextSubpath(GraphicsPath path, out bool isClosed) {
    ArgumentNullException.ThrowIfNull(path);
    var count = this.NextSubpath(out var start, out _, out isClosed);
    this.CopyTo(path, start, count);
    return count;
  }

  /// <summary>
  /// Goes to the next run of points of one kind in the current figure. A run starts at the point the one before ended at;
  /// returns how many points it has, 0 after the last one and before the first figure.
  /// </summary>
  public int NextPathType(out byte pathType, out int startIndex, out int endIndex) {
    var types = this.Types;
    if (_figure.End < 0) {
      (pathType, startIndex, endIndex) = (0, 0, 0);
      return 0;
    }

    var start = _run.End;
    if (start < _figure.End) {
      var end = start + 1;
      while (end < _figure.End && GraphicsPath.Kind(types[end + 1]) == GraphicsPath.Kind(types[start + 1]))
        ++end;
      _run = (start, end);
      (pathType, startIndex, endIndex) = ((byte)GraphicsPath.Kind(types[end]), start, end);
      return end - start + 1;
    }

    (pathType, startIndex, endIndex) = ((byte)GraphicsPath.Kind(types[_figure.End]), _run.Start, _run.End);
    return 0;
  }

  /// <summary>Goes to the points up to the next marker and tells the first and last; returns how many there are, 0 after the last.</summary>
  public int NextMarker(out int startIndex, out int endIndex) {
    var types = this.Types;
    var start = _marker.End + 1;
    if (start >= types.Length) {
      (startIndex, endIndex) = _marker.End < 0 ? (0, 0) : _marker;
      return 0;
    }

    var end = start;
    while (end < types.Length - 1 && (types[end] & (byte)PathPointType.PathMarker) == 0)
      ++end;
    (startIndex, endIndex) = _marker = (start, end);
    return end - start + 1;
  }

  /// <summary>Goes to the points up to the next marker and makes <paramref name="path"/> them; returns how many there are.</summary>
  public int NextMarker(GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(path);
    var count = this.NextMarker(out var start, out _);
    this.CopyTo(path, start, count);
    return count;
  }

  private void CopyTo(GraphicsPath path, int start, int count) {
    if (_path is not null && count > 0)
      path.Take(_path, start, count);
  }

  /// <summary>Copies every point and type; returns how many there are.</summary>
  /// <exception cref="ArgumentException">The arrays differ in length or are too short.</exception>
  public int Enumerate(ref PointF[] points, ref byte[] types) {
    ArgumentNullException.ThrowIfNull(points);
    ArgumentNullException.ThrowIfNull(types);
    return this.Enumerate(points.AsSpan(), types.AsSpan());
  }

  /// <summary>Copies every point and type; returns how many there are.</summary>
  /// <exception cref="ArgumentException">The spans differ in length or are too short.</exception>
  public int Enumerate(Span<PointF> points, Span<byte> types) {
    if (points.Length != types.Length || points.Length < this.Count)
      throw new ArgumentException("Parameter is not valid.");

    return this.Count == 0 ? 0 : this.CopyData(points, types, 0, this.Count - 1);
  }

  /// <summary>Copies the points and types from <paramref name="startIndex"/> to <paramref name="endIndex"/>; returns how many.</summary>
  /// <exception cref="ArgumentException">There are no such points, or the arrays differ in length or are too short.</exception>
  public int CopyData(ref PointF[] points, ref byte[] types, int startIndex, int endIndex) {
    ArgumentNullException.ThrowIfNull(points);
    ArgumentNullException.ThrowIfNull(types);
    return this.CopyData(points.AsSpan(), types.AsSpan(), startIndex, endIndex);
  }

  /// <summary>Copies the points and types from <paramref name="startIndex"/> to <paramref name="endIndex"/>; returns how many.</summary>
  /// <exception cref="ArgumentException">There are no such points, or the spans differ in length or are too short.</exception>
  public int CopyData(Span<PointF> points, Span<byte> types, int startIndex, int endIndex) {
    var count = endIndex - startIndex + 1;
    if (points.Length != types.Length || startIndex < 0 || endIndex < startIndex || count > points.Length || endIndex >= this.Count)
      throw new ArgumentException("Parameter is not valid.");

    _path!.RawPoints.Slice(startIndex, count).CopyTo(points);
    _path.RawTypes.Slice(startIndex, count).CopyTo(types);
    return count;
  }

  /// <summary>Does nothing: the iterator holds no native resource.</summary>
  public void Dispose() { }
}
