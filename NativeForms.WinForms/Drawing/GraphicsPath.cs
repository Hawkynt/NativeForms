using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.GraphicsPath</c>: figures of lines and curves, flattened into points as
/// they are added. <see cref="Graphics.FillPath"/> fills every figure as one shape by <see cref="FillMode"/>
/// (<see cref="IGraphics.FillPath(Color, ReadOnlySpan{Point}, ReadOnlySpan{int}, Hawkynt.NativeForms.Drawing.FillMode)"/>), so an inner figure is a hole by default; <see cref="Graphics.DrawPath"/>
/// strokes each figure, closed or open as it was built.
/// </summary>
public sealed class GraphicsPath : IDisposable, ICloneable {
  private readonly List<PointF> _points = [];
  private readonly List<int> _starts = [];
  private readonly List<bool> _closed = [];
  private bool _open;

  /// <summary>An empty path filled by the alternate rule.</summary>
  public GraphicsPath() { }

  /// <summary>An empty path filled by <paramref name="fillMode"/>.</summary>
  public GraphicsPath(FillMode fillMode) => this.FillMode = fillMode;

  /// <summary>
  /// The figures that <paramref name="pts"/> and their <see cref="PathPointType"/>s describe, as GDI+ builds them: a
  /// <see cref="PathPointType.Start"/> begins a figure, a <see cref="PathPointType.Line"/> continues it, three
  /// <see cref="PathPointType.Bezier"/> points make a cubic curve from the point before, flattened, and
  /// <see cref="PathPointType.CloseSubpath"/> closes the figure.
  /// </summary>
  /// <exception cref="ArgumentException">The arrays differ in length.</exception>
  public GraphicsPath(PointF[] pts, byte[] types, FillMode fillMode = FillMode.Alternate) : this(fillMode) {
    ArgumentNullException.ThrowIfNull(pts);
    ArgumentNullException.ThrowIfNull(types);
    this.Build(pts, types);
  }

  /// <inheritdoc cref="GraphicsPath(PointF[], byte[], FillMode)"/>
  public GraphicsPath(Point[] pts, byte[] types, FillMode fillMode = FillMode.Alternate) : this(Floats(pts), types, fillMode) { }

  /// <inheritdoc cref="GraphicsPath(PointF[], byte[], FillMode)"/>
  public GraphicsPath(ReadOnlySpan<PointF> pts, ReadOnlySpan<byte> types, FillMode fillMode = FillMode.Alternate) : this(fillMode) => this.Build(pts, types);

  /// <inheritdoc cref="GraphicsPath(PointF[], byte[], FillMode)"/>
  public GraphicsPath(ReadOnlySpan<Point> pts, ReadOnlySpan<byte> types, FillMode fillMode = FillMode.Alternate) : this(Floats(pts.ToArray()), types.ToArray(), fillMode) { }

  private void Build(ReadOnlySpan<PointF> pts, ReadOnlySpan<byte> types) {
    if (pts.Length != types.Length)
      throw new ArgumentException("A path needs one type for each point.", nameof(types));

    for (var i = 0; i < pts.Length; ++i) {
      var kind = (PathPointType)(types[i] & (byte)PathPointType.PathTypeMask);
      if (kind == PathPointType.Start || _points.Count == 0)
        this.StartFigure();
      if (kind == PathPointType.Bezier && i + 2 < pts.Length && _open) {
        this.AddBezier(_points[^1], pts[i], pts[i + 1], pts[i + 2]);
        i += 2;
      } else
        this.Continue(pts[i]);

      if ((types[i] & (byte)PathPointType.CloseSubpath) != 0)
        this.CloseFigure();
    }
  }

  /// <summary>Which points a fill counts as inside.</summary>
  public FillMode FillMode { get; set; }

  /// <summary>How many points the flattened figures have.</summary>
  public int PointCount => _points.Count;

  /// <summary>The flattened points, every figure after the other.</summary>
  public PointF[] PathPoints => [.. _points];

  /// <summary>
  /// The type of each point, as GDI+'s <c>PathTypes</c> gives it for a flattened path: a figure's first point
  /// <see cref="PathPointType.Start"/>, the others <see cref="PathPointType.Line"/>, a closed figure's last point
  /// marked <see cref="PathPointType.CloseSubpath"/>.
  /// </summary>
  public byte[] PathTypes {
    get {
      var types = new byte[_points.Count];
      this.GetPathTypes(types);
      return types;
    }
  }

  /// <summary>The points and their types together, as GDI+'s <c>PathData</c>.</summary>
  public PathData PathData => new() { Points = this.PathPoints, Types = this.PathTypes };

  /// <summary>Copies as many points as <paramref name="destination"/> holds; returns how many it copied.</summary>
  public int GetPathPoints(Span<PointF> destination) {
    var count = Math.Min(destination.Length, _points.Count);
    for (var i = 0; i < count; ++i)
      destination[i] = _points[i];
    return count;
  }

  /// <summary>Copies as many point types as <paramref name="destination"/> holds; returns how many it copied.</summary>
  public int GetPathTypes(Span<byte> destination) {
    var count = Math.Min(destination.Length, _points.Count);
    for (var f = 0; f < this.FigureCount; ++f) {
      var (start, length, closed) = this.Figure(f);
      for (var i = start; i < start + length && i < count; ++i)
        destination[i] = (byte)(i == start ? PathPointType.Start
          : i == start + length - 1 && closed ? PathPointType.Line | PathPointType.CloseSubpath
          : PathPointType.Line);
    }

    return count;
  }

  internal int FigureCount => _starts.Count;

  internal (int Start, int Count, bool Closed) Figure(int index) {
    var start = _starts[index];
    var end = index + 1 < _starts.Count ? _starts[index + 1] : _points.Count;
    return (start, end - start, _closed[index]);
  }

  internal List<PointF> Points => _points;

  /// <summary>Starts a new figure without closing the current one.</summary>
  public void StartFigure() => _open = false;

  /// <summary>Closes the current figure and starts a new one.</summary>
  public void CloseFigure() {
    if (_open && _closed.Count > 0)
      _closed[^1] = true;
    _open = false;
  }

  /// <summary>Closes every figure.</summary>
  public void CloseAllFigures() {
    for (var i = 0; i < _closed.Count; ++i)
      _closed[i] = true;
    _open = false;
  }

  /// <summary>Empties the path.</summary>
  public void Reset() {
    _points.Clear();
    _starts.Clear();
    _closed.Clear();
    _open = false;
    this.FillMode = FillMode.Alternate;
  }

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(PointF pt1, PointF pt2) {
    this.Continue(pt1);
    _points.Add(pt2);
  }

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(Point pt1, Point pt2) => this.AddLine((PointF)pt1, (PointF)pt2);

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(float x1, float y1, float x2, float y2) => this.AddLine(new PointF(x1, y1), new PointF(x2, y2));

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(int x1, int y1, int x2, int y2) => this.AddLine(new PointF(x1, y1), new PointF(x2, y2));

  /// <summary>Appends connected lines to the current figure.</summary>
  public void AddLines(PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    if (points.Length == 0)
      return;
    this.Continue(points[0]);
    for (var i = 1; i < points.Length; ++i)
      _points.Add(points[i]);
  }

  /// <summary>Appends connected lines to the current figure.</summary>
  public void AddLines(Point[] points) => this.AddLines(Floats(points));

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(RectangleF rect, float startAngle, float sweepAngle) {
    var start = _points.Count;
    var first = this.Begin();
    Geometry.AppendArc(_points, rect, startAngle, sweepAngle);
    if (!first && start > 0 && _points[start] == _points[start - 1])
      _points.RemoveAt(start);
  }

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(Rectangle rect, float startAngle, float sweepAngle) => this.AddArc((RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) => this.AddArc(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(int x, int y, int width, int height, float startAngle, float sweepAngle) => this.AddArc(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(PointF pt1, PointF pt2, PointF pt3, PointF pt4) {
    this.Continue(pt1);
    Geometry.AppendBezier(_points, pt1, pt2, pt3, pt4);
  }

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(Point pt1, Point pt2, Point pt3, Point pt4) => this.AddBezier((PointF)pt1, pt2, pt3, pt4);

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
    => this.AddBezier(new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(int x1, int y1, int x2, int y2, int x3, int y3, int x4, int y4)
    => this.AddBezier(new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  public void AddBeziers(params PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    if (points.Length == 0)
      return;
    this.Continue(points[0]);
    for (var i = 1; i + 2 < points.Length; i += 3)
      Geometry.AppendBezier(_points, points[i - 1], points[i], points[i + 1], points[i + 2]);
  }

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  public void AddBeziers(params Point[] points) => this.AddBeziers(Floats(points));

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(PointF[] points) => this.AddCurve(points, 0.5f);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(PointF[] points, float tension) {
    ArgumentNullException.ThrowIfNull(points);
    if (points.Length == 0)
      return;
    this.Continue(points[0]);
    var start = _points.Count;
    Geometry.AppendCardinal(_points, points, tension, closed: false);
    _points.RemoveAt(start); // Continue already added the first point
  }

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(Point[] points) => this.AddCurve(Floats(points), 0.5f);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(Point[] points, float tension) => this.AddCurve(Floats(points), tension);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(PointF[] points) => this.AddClosedCurve(points, 0.5f);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(PointF[] points, float tension) {
    ArgumentNullException.ThrowIfNull(points);
    this.NewFigure();
    Geometry.AppendCardinal(_points, points, tension, closed: true);
    this.CloseFigure();
  }

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(Point[] points) => this.AddClosedCurve(Floats(points), 0.5f);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(Point[] points, float tension) => this.AddClosedCurve(Floats(points), tension);

  /// <summary>Adds the rectangle as a closed figure of its own.</summary>
  public void AddRectangle(RectangleF rect) {
    this.NewFigure();
    _points.Add(new(rect.Left, rect.Top));
    _points.Add(new(rect.Right, rect.Top));
    _points.Add(new(rect.Right, rect.Bottom));
    _points.Add(new(rect.Left, rect.Bottom));
    this.CloseFigure();
  }

  /// <summary>Adds the rectangle as a closed figure of its own.</summary>
  public void AddRectangle(Rectangle rect) => this.AddRectangle((RectangleF)rect);

  /// <summary>Adds a rectangle with rounded corners as a closed figure of its own; <paramref name="radius"/> is each corner's ellipse radius.</summary>
  public void AddRoundedRectangle(RectangleF rect, SizeF radius) {
    this.NewFigure();
    Geometry.AppendRoundedRectangle(_points, rect, radius);
    this.CloseFigure();
  }

  /// <summary>Adds a rectangle with rounded corners as a closed figure of its own.</summary>
  public void AddRoundedRectangle(Rectangle rect, Size radius) => this.AddRoundedRectangle((RectangleF)rect, (SizeF)radius);

  /// <summary>The last point added.</summary>
  /// <exception cref="ArgumentException">The path is empty.</exception>
  public PointF GetLastPoint() => _points.Count > 0 ? _points[^1] : throw new ArgumentException("The path has no points.");

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(RectangleF[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.AddRectangle(rect);
  }

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(Rectangle[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    foreach (var rect in rects)
      this.AddRectangle(rect);
  }

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(RectangleF rect) {
    this.NewFigure();
    Geometry.AppendEllipse(_points, rect);
    this.CloseFigure();
  }

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(Rectangle rect) => this.AddEllipse((RectangleF)rect);

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(float x, float y, float width, float height) => this.AddEllipse(new RectangleF(x, y, width, height));

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(int x, int y, int width, int height) => this.AddEllipse(new RectangleF(x, y, width, height));

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(RectangleF rect, float startAngle, float sweepAngle) {
    this.NewFigure();
    _points.Add(new(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2)));
    Geometry.AppendArc(_points, rect, startAngle, sweepAngle);
    this.CloseFigure();
  }

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(Rectangle rect, float startAngle, float sweepAngle) => this.AddPie((RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(float x, float y, float width, float height, float startAngle, float sweepAngle) => this.AddPie(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(int x, int y, int width, int height, float startAngle, float sweepAngle) => this.AddPie(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  public void AddPolygon(PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.NewFigure();
    _points.AddRange(points);
    this.CloseFigure();
  }

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  public void AddPolygon(Point[] points) => this.AddPolygon(Floats(points));

  /// <summary>Adds the figures of another path; with <paramref name="connect"/> its first figure continues the current one.</summary>
  public void AddPath(GraphicsPath addingPath, bool connect) {
    ArgumentNullException.ThrowIfNull(addingPath);
    for (var i = 0; i < addingPath.FigureCount; ++i) {
      var (start, count, closed) = addingPath.Figure(i);
      if (i == 0 && connect && _open && count > 0)
        this.Continue(addingPath._points[start]);
      else
        this.NewFigure();
      for (var p = start + (i == 0 && connect && _points.Count > 0 && _points[^1] == addingPath._points[start] ? 1 : 0); p < start + count; ++p)
        _points.Add(addingPath._points[p]);
      if (closed)
        this.CloseFigure();
    }
  }

  /// <summary>Does nothing: curves are flattened as they are added.</summary>
  public void Flatten() { }

  /// <summary>Reverses the points: the figures run in reverse order, each backwards, each still closed or open.</summary>
  public void Reverse() {
    var count = this.FigureCount;
    var figures = new (int Count, bool Closed)[count];
    for (var f = 0; f < count; ++f) {
      var (_, length, closed) = this.Figure(count - 1 - f);
      figures[f] = (length, closed);
    }

    _points.Reverse();
    var start = 0;
    for (var f = 0; f < count; ++f) {
      _starts[f] = start;
      _closed[f] = figures[f].Closed;
      start += figures[f].Count;
    }
  }

  /// <summary>
  /// Whether <paramref name="point"/> lies on the outline <paramref name="pen"/> would stroke: within half its width
  /// of a segment, a closed figure's closing segment included. The ends are round, whatever the pen's caps.
  /// </summary>
  public bool IsOutlineVisible(PointF point, Pen pen) {
    ArgumentNullException.ThrowIfNull(pen);
    var reach = pen.StrokeWidth / 2;
    var reach2 = reach * reach;
    for (var f = 0; f < this.FigureCount; ++f) {
      var (start, count, closed) = this.Figure(f);
      if (count == 1 && Distance2(point, _points[start], _points[start]) <= reach2)
        return true;
      var segments = closed ? count : count - 1;
      for (var i = 0; i < segments; ++i)
        if (Distance2(point, _points[start + i], _points[start + ((i + 1) % count)]) <= reach2)
          return true;
    }

    return false;
  }

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen)"/>
  /// <remarks>The graphics' transform is left out: the pen's width counts in the path's units.</remarks>
  public bool IsOutlineVisible(PointF pt, Pen pen, Graphics? graphics) => this.IsOutlineVisible(pt, pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen)"/>
  public bool IsOutlineVisible(Point point, Pen pen) => this.IsOutlineVisible((PointF)point, pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen, Graphics)"/>
  public bool IsOutlineVisible(Point pt, Pen pen, Graphics? graphics) => this.IsOutlineVisible((PointF)pt, pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen)"/>
  public bool IsOutlineVisible(float x, float y, Pen pen) => this.IsOutlineVisible(new PointF(x, y), pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen, Graphics)"/>
  public bool IsOutlineVisible(float x, float y, Pen pen, Graphics? graphics) => this.IsOutlineVisible(new PointF(x, y), pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen)"/>
  public bool IsOutlineVisible(int x, int y, Pen pen) => this.IsOutlineVisible(new PointF(x, y), pen);

  /// <inheritdoc cref="IsOutlineVisible(PointF, Pen, Graphics)"/>
  public bool IsOutlineVisible(int x, int y, Pen pen, Graphics? graphics) => this.IsOutlineVisible(new PointF(x, y), pen);

  /// <summary>The squared distance from <paramref name="p"/> to the segment from <paramref name="a"/> to <paramref name="b"/>.</summary>
  private static float Distance2(PointF p, PointF a, PointF b) {
    var (dx, dy) = (b.X - a.X, b.Y - a.Y);
    var length2 = (dx * dx) + (dy * dy);
    var t = length2 == 0 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / length2, 0, 1);
    var (ex, ey) = (a.X + (t * dx) - p.X, a.Y + (t * dy) - p.Y);
    return (ex * ex) + (ey * ey);
  }

  /// <summary>Transforms every point.</summary>
  public void Transform(Matrix matrix) {
    ArgumentNullException.ThrowIfNull(matrix);
    for (var i = 0; i < _points.Count; ++i)
      _points[i] = matrix.Value.Apply(_points[i].X, _points[i].Y);
  }

  /// <summary>The box around every point.</summary>
  public RectangleF GetBounds() {
    if (_points.Count == 0)
      return RectangleF.Empty;
    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var p in _points) {
      left = MathF.Min(left, p.X);
      top = MathF.Min(top, p.Y);
      right = MathF.Max(right, p.X);
      bottom = MathF.Max(bottom, p.Y);
    }

    return RectangleF.FromLTRB(left, top, right, bottom);
  }

  /// <summary>Whether a fill would cover the point, by <see cref="FillMode"/>; every figure counts as closed.</summary>
  public bool IsVisible(PointF point) {
    var winding = 0;
    var crossings = 0;
    for (var f = 0; f < this.FigureCount; ++f) {
      var (start, count, _) = this.Figure(f);
      for (var i = 0; i < count; ++i) {
        var a = _points[start + i];
        var b = _points[start + ((i + 1) % count)];
        if ((a.Y <= point.Y) == (b.Y <= point.Y))
          continue;
        var x = a.X + ((point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
        if (x <= point.X)
          continue;
        ++crossings;
        winding += b.Y > a.Y ? 1 : -1;
      }
    }

    return this.FillMode == FillMode.Winding ? winding != 0 : (crossings & 1) != 0;
  }

  /// <summary>Whether a fill would cover the point.</summary>
  public bool IsVisible(Point point) => this.IsVisible((PointF)point);

  /// <summary>Whether a fill would cover the point.</summary>
  public bool IsVisible(float x, float y) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether a fill would cover the point.</summary>
  public bool IsVisible(int x, int y) => this.IsVisible(new PointF(x, y));

  /// <inheritdoc/>
  public object Clone() {
    var copy = new GraphicsPath(this.FillMode);
    copy.AddPath(this, connect: false);
    copy._open = _open;
    return copy;
  }

  /// <summary>Does nothing: the path holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);

  /// <summary>Starts a figure unless one is open; returns whether a new one was started.</summary>
  private bool Begin() {
    if (_open)
      return false;
    this.NewFigure();
    _open = true;
    return true;
  }

  /// <summary>Makes <paramref name="point"/> the next point of the current figure, unless it already ends there.</summary>
  private void Continue(PointF point) {
    if (this.Begin() || _points.Count == 0 || _points[^1] != point)
      _points.Add(point);
  }

  private void NewFigure() {
    _starts.Add(_points.Count);
    _closed.Add(false);
    _open = true;
  }

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    var floats = new PointF[points.Length];
    for (var i = 0; i < points.Length; ++i)
      floats[i] = points[i];
    return floats;
  }
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.PathPointType</c>: what a point of a <see cref="GraphicsPath"/> is, with GDI+'s values.</summary>
[Flags]
public enum PathPointType {
  /// <summary>The first point of a figure.</summary>
  Start = 0,
  /// <summary>The end of a line from the point before.</summary>
  Line = 1,
  /// <summary>A cubic Bezier point: two control points, then the end.</summary>
  Bezier = 3,
  /// <summary>The bits that hold the kind of point.</summary>
  PathTypeMask = 0x7,
  /// <summary>Unused by GDI+.</summary>
  DashMode = 0x10,
  /// <summary>A marker; kept out, as the path holds none.</summary>
  PathMarker = 0x20,
  /// <summary>The last point of a closed figure.</summary>
  CloseSubpath = 0x80,
  /// <summary>A cubic Bezier point.</summary>
  Bezier3 = 3,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.PathData</c>: a path's points and their <see cref="PathPointType"/>s.</summary>
public sealed class PathData {
  /// <summary>The points.</summary>
  public PointF[]? Points { get; set; }

  /// <summary>The type of each point.</summary>
  public byte[]? Types { get; set; }
}
