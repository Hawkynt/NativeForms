using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.GraphicsPath</c>: figures of lines and cubic Bezier curves, kept as the points
/// GDI+ keeps (an ellipse is four curves). <see cref="Graphics.FillPath"/> fills every figure as one shape by
/// <see cref="FillMode"/>
/// (<see cref="IGraphics.FillPath(Color, ReadOnlySpan{Point}, ReadOnlySpan{int}, Hawkynt.NativeForms.Drawing.FillMode)"/>), so an inner figure is a hole by default; <see cref="Graphics.DrawPath"/>
/// strokes each figure, closed or open as it was built. Both draw the curves as chords, cut once and kept.
/// </summary>
public sealed partial class GraphicsPath : IDisposable, ICloneable {
  private readonly List<PointF> _points = [];
  private readonly List<byte> _types = [];

  /// <summary>Whether the last figure can be continued.</summary>
  private bool _open;

  private FlatPath? _flat;

  /// <summary>An empty path filled by the alternate rule.</summary>
  public GraphicsPath() { }

  /// <summary>An empty path filled by <paramref name="fillMode"/>.</summary>
  public GraphicsPath(FillMode fillMode) => this.FillMode = fillMode;

  /// <summary>
  /// The figures that <paramref name="pts"/> and their <see cref="PathPointType"/>s describe: a
  /// <see cref="PathPointType.Start"/> begins a figure, a <see cref="PathPointType.Line"/> continues it, three
  /// <see cref="PathPointType.Bezier"/> points make a cubic curve from the point before, and
  /// <see cref="PathPointType.CloseSubpath"/> closes the figure.
  /// </summary>
  /// <remarks>Types that describe no path leave it empty, as in GDI+.</remarks>
  /// <exception cref="ArgumentException">The arrays differ in length or are empty.</exception>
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
  public GraphicsPath(ReadOnlySpan<Point> pts, ReadOnlySpan<byte> types, FillMode fillMode = FillMode.Alternate) : this(Floats(pts), types.ToArray(), fillMode) { }

  private void Build(ReadOnlySpan<PointF> pts, ReadOnlySpan<byte> types) {
    if (pts.Length != types.Length)
      throw new ArgumentException("A path needs one type for each point.", nameof(types));
    if (types.IsEmpty)
      throw new ArgumentException("Parameter is not valid.", nameof(types));
    if (!IsPath(types))
      return;

    _points.AddRange(pts);
    _types.AddRange(types);
    _types[0] = (byte)(_types[0] & ~(int)(PathPointType.PathTypeMask | PathPointType.CloseSubpath));
    _open = (types[^1] & (byte)PathPointType.CloseSubpath) == 0;
  }

  /// <summary>Whether the types make figures of two or more points and of whole curves, or are a point alone.</summary>
  private static bool IsPath(ReadOnlySpan<byte> types) {
    for (var i = 1; i < types.Length;) {
      if (Kind(types[i]) == PathPointType.Start)
        return false;

      do {
        if (Kind(types[i]) == PathPointType.Line)
          ++i;
        else if (i + 2 < types.Length && Kind(types[i]) == PathPointType.Bezier && Kind(types[i + 1]) == PathPointType.Bezier && Kind(types[i + 2]) == PathPointType.Bezier)
          i += 3;
        else
          return false;
      } while (i < types.Length && (types[i - 1] & (byte)PathPointType.CloseSubpath) == 0 && Kind(types[i]) != PathPointType.Start);

      if (i++ == types.Length - 1)
        return false; // the next figure would be a point alone
    }

    return true;
  }

  internal static PathPointType Kind(byte type) => (PathPointType)(type & (byte)PathPointType.PathTypeMask);

  /// <summary>Which points a fill counts as inside.</summary>
  public FillMode FillMode { get; set; }

  /// <summary>How many points the path has, a curve's control points among them.</summary>
  public int PointCount => _points.Count;

  /// <summary>The points, a curve's control points among them, every figure after the other.</summary>
  public PointF[] PathPoints => [.. _points];

  /// <summary>
  /// The type of each point: a figure's first one <see cref="PathPointType.Start"/>, the others
  /// <see cref="PathPointType.Line"/> or <see cref="PathPointType.Bezier"/>, a closed figure's last point marked
  /// <see cref="PathPointType.CloseSubpath"/> and one with a marker <see cref="PathPointType.PathMarker"/>.
  /// </summary>
  public byte[] PathTypes => [.. _types];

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
    var count = Math.Min(destination.Length, _types.Count);
    for (var i = 0; i < count; ++i)
      destination[i] = _types[i];
    return count;
  }

  internal ReadOnlySpan<PointF> RawPoints => CollectionsMarshal.AsSpan(_points);
  internal ReadOnlySpan<byte> RawTypes => CollectionsMarshal.AsSpan(_types);

  /// <summary>The figures with their curves cut into chords for a surface that enlarges them <paramref name="scale"/> times.</summary>
  internal FlatPath Flat(float scale = 1) {
    // Chords a little finer than asked for do as well, so a scale that changes slightly does not cut anew.
    var flatness = BezierFlattener.DefaultFlatness / MathF.Pow(2, MathF.Ceiling(MathF.Log2(Math.Clamp(scale, 1, 1024))));
    if (_flat is { } flat && flat.Flatness == flatness)
      return flat;

    return _flat = new(this.RawPoints, this.RawTypes, Affine.Identity, flatness);
  }

  /// <summary>Starts a new figure without closing the current one.</summary>
  public void StartFigure() => _open = false;

  /// <summary>Closes the current figure and starts a new one.</summary>
  public void CloseFigure() {
    if (_open && _types.Count > 0)
      this.Close(_types.Count - 1);
    _open = false;
  }

  private void Close(int index) {
    _types[index] |= (byte)PathPointType.CloseSubpath;
    _flat = null;
  }

  /// <summary>Closes every figure.</summary>
  public void CloseAllFigures() {
    for (var i = 1; i <= _types.Count; ++i)
      if (i == _types.Count || Kind(_types[i]) == PathPointType.Start)
        this.Close(i - 1);
    _open = false;
  }

  /// <summary>Marks the last point, so that a <see cref="GraphicsPathIterator"/> can stop there.</summary>
  public void SetMarkers() {
    if (_types.Count > 1)
      _types[^1] |= (byte)PathPointType.PathMarker;
  }

  /// <summary>Takes every marker away.</summary>
  public void ClearMarkers() {
    for (var i = 0; i < _types.Count; ++i)
      _types[i] = (byte)(_types[i] & ~(int)PathPointType.PathMarker);
  }

  /// <summary>Empties the path.</summary>
  public void Reset() {
    _points.Clear();
    _types.Clear();
    _flat = null;
    _open = false;
    this.FillMode = FillMode.Alternate;
  }

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(PointF pt1, PointF pt2) => this.Append([pt1, pt2], PathPointType.Line);

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(Point pt1, Point pt2) => this.AddLine((PointF)pt1, (PointF)pt2);

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(float x1, float y1, float x2, float y2) => this.AddLine(new PointF(x1, y1), new PointF(x2, y2));

  /// <summary>Appends a line to the current figure.</summary>
  public void AddLine(int x1, int y1, int x2, int y2) => this.AddLine(new PointF(x1, y1), new PointF(x2, y2));

  /// <summary>Appends connected lines to the current figure.</summary>
  /// <exception cref="ArgumentException">There are no points.</exception>
  public void AddLines(params PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.AddLines((ReadOnlySpan<PointF>)points);
  }

  /// <summary>Appends connected lines to the current figure.</summary>
  /// <exception cref="ArgumentException">There are no points.</exception>
  public void AddLines(params ReadOnlySpan<PointF> points) {
    Need(points.Length > 0, nameof(points));
    this.Append(points, PathPointType.Line);
  }

  /// <summary>Appends connected lines to the current figure.</summary>
  public void AddLines(params Point[] points) => this.AddLines(Floats(points));

  /// <summary>Appends connected lines to the current figure.</summary>
  public void AddLines(params ReadOnlySpan<Point> points) => this.AddLines(Floats(points));

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  /// <remarks>A whole turn closes the figure.</remarks>
  /// <exception cref="ArgumentException">The rectangle is empty.</exception>
  public void AddArc(RectangleF rect, float startAngle, float sweepAngle) {
    Need(rect is { Width: > 0, Height: > 0 }, nameof(rect));
    Span<PointF> points = stackalloc PointF[Geometry.MostArcPoints];
    var count = Geometry.ArcCurves(points, rect, startAngle, sweepAngle);
    if (count == 0)
      return;

    this.Append(points[..count], PathPointType.Bezier);
    if (MathF.Abs(sweepAngle) >= 360)
      this.CloseFigure();
  }

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(Rectangle rect, float startAngle, float sweepAngle) => this.AddArc((RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) => this.AddArc(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  public void AddArc(int x, int y, int width, int height, float startAngle, float sweepAngle) => this.AddArc(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(PointF pt1, PointF pt2, PointF pt3, PointF pt4) => this.Append([pt1, pt2, pt3, pt4], PathPointType.Bezier);

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(Point pt1, Point pt2, Point pt3, Point pt4) => this.AddBezier((PointF)pt1, pt2, pt3, pt4);

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
    => this.AddBezier(new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));

  /// <summary>Appends a cubic Bezier curve to the current figure.</summary>
  public void AddBezier(int x1, int y1, int x2, int y2, int x3, int y3, int x4, int y4)
    => this.AddBezier(new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3), new PointF(x4, y4));

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  /// <exception cref="ArgumentException">The points are not one more than a multiple of three.</exception>
  public void AddBeziers(params PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.AddBeziers((ReadOnlySpan<PointF>)points);
  }

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  /// <exception cref="ArgumentException">The points are not one more than a multiple of three.</exception>
  public void AddBeziers(params ReadOnlySpan<PointF> points) {
    Need(points.Length >= 4 && points.Length % 3 == 1, nameof(points));
    this.Append(points, PathPointType.Bezier);
  }

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  public void AddBeziers(params Point[] points) => this.AddBeziers(Floats(points));

  /// <summary>Appends connected Bezier curves: a start point, then three points per curve.</summary>
  public void AddBeziers(params ReadOnlySpan<Point> points) => this.AddBeziers(Floats(points));

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(PointF[] points) => this.AddCurve(points, 0.5f);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(PointF[] points, float tension) {
    ArgumentNullException.ThrowIfNull(points);
    this.AddCurve(points, 0, points.Length - 1, tension);
  }

  /// <summary>
  /// Appends <paramref name="numberOfSegments"/> segments of the cardinal spline through the points, from the point at
  /// <paramref name="offset"/> on; the points outside still bend it.
  /// </summary>
  /// <exception cref="ArgumentException">There are fewer than two points, or not that many segments.</exception>
  public void AddCurve(PointF[] points, int offset, int numberOfSegments, float tension) {
    ArgumentNullException.ThrowIfNull(points);
    Need(points.Length >= 2 && offset >= 0 && numberOfSegments >= 1 && offset + numberOfSegments < points.Length, nameof(points));
    this.Append(Geometry.CardinalCurves(points, offset, numberOfSegments, tension, closed: false), PathPointType.Bezier);
  }

  /// <inheritdoc cref="AddCurve(PointF[], int, int, float)"/>
  public void AddCurve(Point[] points, int offset, int numberOfSegments, float tension) => this.AddCurve(Floats(points), offset, numberOfSegments, tension);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(ReadOnlySpan<PointF> points, float tension = 0.5f) => this.AddCurve(points.ToArray(), tension);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(ReadOnlySpan<Point> points, float tension = 0.5f) => this.AddCurve(Floats(points), tension);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(Point[] points) => this.AddCurve(Floats(points), 0.5f);

  /// <summary>Appends a cardinal spline through the points to the current figure.</summary>
  public void AddCurve(Point[] points, float tension) => this.AddCurve(Floats(points), tension);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(PointF[] points) => this.AddClosedCurve(points, 0.5f);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  /// <exception cref="ArgumentException">There are fewer than three points.</exception>
  public void AddClosedCurve(PointF[] points, float tension) {
    ArgumentNullException.ThrowIfNull(points);
    Need(points.Length >= 3, nameof(points));
    this.StartFigure();
    this.Append(Geometry.CardinalCurves(points, 0, points.Length, tension, closed: true), PathPointType.Bezier);
    this.CloseFigure();
  }

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  /// <exception cref="ArgumentException">There are fewer than three points.</exception>
  public void AddClosedCurve(ReadOnlySpan<PointF> points, float tension = 0.5f) => this.AddClosedCurve(points.ToArray(), tension);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  /// <exception cref="ArgumentException">There are fewer than three points.</exception>
  public void AddClosedCurve(ReadOnlySpan<Point> points, float tension = 0.5f) => this.AddClosedCurve(Floats(points), tension);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(Point[] points) => this.AddClosedCurve(Floats(points), 0.5f);

  /// <summary>Adds a closed cardinal spline through the points as a figure of its own.</summary>
  public void AddClosedCurve(Point[] points, float tension) => this.AddClosedCurve(Floats(points), tension);

  /// <summary>Adds the rectangle as a closed figure of its own.</summary>
  /// <remarks>A rectangle without a width or height adds nothing, as in GDI+.</remarks>
  public void AddRectangle(RectangleF rect) {
    if (rect is { Width: > 0, Height: > 0 })
      this.AddFigure([new(rect.Left, rect.Top), new(rect.Right, rect.Top), new(rect.Right, rect.Bottom), new(rect.Left, rect.Bottom)], PathPointType.Line);
  }

  /// <summary>Adds the rectangle as a closed figure of its own.</summary>
  public void AddRectangle(Rectangle rect) => this.AddRectangle((RectangleF)rect);

  /// <summary>
  /// Adds a rectangle with rounded corners as a closed figure of its own. As in GDI+ <paramref name="radius"/> is the size
  /// of the ellipse each corner is a quarter of, so the corners are half as round as the name says.
  /// </summary>
  /// <exception cref="ArgumentException">The radius is empty.</exception>
  public void AddRoundedRectangle(RectangleF rect, SizeF radius) {
    var (w, h) = (radius.Width, radius.Height);
    this.StartFigure();
    this.AddArc(rect.Right - w, rect.Top, w, h, 270, 90);
    this.AddArc(rect.Right - w, rect.Bottom - h, w, h, 0, 90);
    this.AddArc(rect.Left, rect.Bottom - h, w, h, 90, 90);
    this.AddArc(rect.Left, rect.Top, w, h, 180, 90);
    this.CloseFigure();
  }

  /// <summary>Adds a rectangle with rounded corners as a closed figure of its own.</summary>
  public void AddRoundedRectangle(Rectangle rect, Size radius) => this.AddRoundedRectangle((RectangleF)rect, (SizeF)radius);

  /// <summary>The last point added; the origin while there is none.</summary>
  public PointF GetLastPoint() => _points.Count > 0 ? _points[^1] : PointF.Empty;

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(RectangleF[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    this.AddRectangles((ReadOnlySpan<RectangleF>)rects);
  }

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(params ReadOnlySpan<RectangleF> rects) {
    foreach (var rect in rects)
      this.AddRectangle(rect);
  }

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(Rectangle[] rects) {
    ArgumentNullException.ThrowIfNull(rects);
    this.AddRectangles((ReadOnlySpan<Rectangle>)rects);
  }

  /// <summary>Adds each rectangle as a closed figure of its own.</summary>
  public void AddRectangles(params ReadOnlySpan<Rectangle> rects) {
    foreach (var rect in rects)
      this.AddRectangle(rect);
  }

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(RectangleF rect) {
    Span<PointF> points = stackalloc PointF[Geometry.MostArcPoints];
    Geometry.EllipseCurves(points, rect);
    this.AddFigure(points, PathPointType.Bezier);
  }

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(Rectangle rect) => this.AddEllipse((RectangleF)rect);

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(float x, float y, float width, float height) => this.AddEllipse(new RectangleF(x, y, width, height));

  /// <summary>Adds the ellipse inscribed in the rectangle as a closed figure of its own.</summary>
  public void AddEllipse(int x, int y, int width, int height) => this.AddEllipse(new RectangleF(x, y, width, height));

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(RectangleF rect, float startAngle, float sweepAngle) {
    this.StartFigure();
    this.Append([new(rect.X + (rect.Width / 2), rect.Y + (rect.Height / 2))], PathPointType.Line);
    this.AddArc(rect, startAngle, sweepAngle);
    this.CloseFigure();
  }

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(Rectangle rect, float startAngle, float sweepAngle) => this.AddPie((RectangleF)rect, startAngle, sweepAngle);

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(float x, float y, float width, float height, float startAngle, float sweepAngle) => this.AddPie(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Adds a pie slice — the arc and the two radii — as a closed figure of its own.</summary>
  public void AddPie(int x, int y, int width, int height, float startAngle, float sweepAngle) => this.AddPie(new RectangleF(x, y, width, height), startAngle, sweepAngle);

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  /// <exception cref="ArgumentException">There are fewer than three points.</exception>
  public void AddPolygon(params PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.AddPolygon((ReadOnlySpan<PointF>)points);
  }

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  /// <exception cref="ArgumentException">There are fewer than three points.</exception>
  public void AddPolygon(params ReadOnlySpan<PointF> points) {
    Need(points.Length >= 3, nameof(points));
    this.AddFigure(points.Length > 3 && points[0] == points[^1] ? points[..^1] : points, PathPointType.Line);
  }

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  public void AddPolygon(params Point[] points) => this.AddPolygon(Floats(points));

  /// <summary>Adds the polygon as a closed figure of its own.</summary>
  public void AddPolygon(params ReadOnlySpan<Point> points) => this.AddPolygon(Floats(points));

  /// <summary>
  /// Adds the figures of another path; with <paramref name="connect"/> a line joins its first figure, unless that is
  /// closed, to the current one.
  /// </summary>
  /// <exception cref="ArgumentException">The other path is empty.</exception>
  public void AddPath(GraphicsPath addingPath, bool connect) {
    ArgumentNullException.ThrowIfNull(addingPath);
    Need(addingPath._points.Count > 0, nameof(addingPath));
    var joined = _types.Count;
    var last = connect && _open && joined > 0 && !addingPath.Flat().Figure(0).Closed ? _points[^1] : (PointF?)null;
    PointF[] points = [.. addingPath._points];
    byte[] types = [.. addingPath._types];
    var skip = last is { } end && Near(end, points[0]) ? 1 : 0;
    _points.AddRange(points.AsSpan(skip));
    _types.AddRange(types.AsSpan(skip));
    if (last is not null && skip == 0)
      _types[joined] |= (byte)PathPointType.Line;
    _open = _types.Count > 0 && (_types[^1] & (byte)PathPointType.CloseSubpath) == 0;
    _flat = null;
  }

  /// <summary>Replaces the curves by chords that lie at most a quarter of a unit off them.</summary>
  public void Flatten() => this.Flatten(null);

  /// <summary>Maps the path through <paramref name="matrix"/> and replaces its curves by chords.</summary>
  public void Flatten(Matrix? matrix) => this.Flatten(matrix, BezierFlattener.DefaultFlatness);

  /// <summary>
  /// Maps the path through <paramref name="matrix"/> and replaces its curves by chords that lie at most
  /// <paramref name="flatness"/> off them. The chords end where GDI+'s do.
  /// </summary>
  public void Flatten(Matrix? matrix, float flatness) => this.Become(new FlatPath(this.RawPoints, this.RawTypes, matrix?.Value ?? Affine.Identity, flatness));

  /// <summary>Takes over the points and types of <paramref name="path"/>, whose chords are its own.</summary>
  private void Become(FlatPath path) {
    var points = path.Points;
    var types = path.Types;
    _points.Clear();
    _types.Clear();
    _points.AddRange(points);
    _types.AddRange(types);
    _flat = null;
  }

  /// <summary>Reverses the points: the figures run in reverse order, each backwards, each still closed or open.</summary>
  public void Reverse() {
    var count = _types.Count;
    var types = new byte[count];
    var closed = false;
    for (var (i, into) = (count - 1, 0); i >= 0; --i, ++into) {
      // A type tells how its point is reached, so backwards it belongs to the point before.
      var isFigureEnd = i == count - 1 || Kind(_types[i + 1]) == PathPointType.Start;
      if (isFigureEnd)
        closed = (_types[i] & (byte)PathPointType.CloseSubpath) != 0;
      types[into] = (byte)(isFigureEnd ? PathPointType.Start : Kind(_types[i + 1]));
      if (Kind(_types[i]) == PathPointType.Start && closed && !isFigureEnd)
        types[into] |= (byte)PathPointType.CloseSubpath;
    }

    // A marker ends the points before it; those are now the ones behind it.
    for (var i = 0; i < count; ++i)
      if ((_types[i] & (byte)PathPointType.PathMarker) != 0)
        types[i == count - 1 ? count - 1 : count - 2 - i] |= (byte)PathPointType.PathMarker;

    _points.Reverse();
    _types.Clear();
    _types.AddRange(types);
    _flat = null;
  }

  /// <summary>
  /// Whether <paramref name="point"/> lies on the outline <paramref name="pen"/> would stroke: within half its width
  /// of a segment, a closed figure's closing segment included. The ends are round, whatever the pen's caps.
  /// </summary>
  public bool IsOutlineVisible(PointF point, Pen pen) {
    ArgumentNullException.ThrowIfNull(pen);
    var reach = pen.StrokeWidth / 2;
    var reach2 = reach * reach;
    var flat = this.Flat();
    var points = flat.Points;
    for (var f = 0; f < flat.FigureCount; ++f) {
      var (start, count, closed) = flat.Figure(f);
      if (count == 1 && Distance2(point, points[start], points[start]) <= reach2)
        return true;
      var segments = closed ? count : count - 1;
      for (var i = 0; i < segments; ++i)
        if (Distance2(point, points[start + i], points[start + ((i + 1) % count)]) <= reach2)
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
    _flat = null;
  }

  /// <summary>The box around every point, a curve's control points among them.</summary>
  public RectangleF GetBounds() => this.GetBounds(null, null);

  /// <summary>The box, mapped through <paramref name="matrix"/>, around every point.</summary>
  public RectangleF GetBounds(Matrix? matrix) => this.GetBounds(matrix, null);

  /// <summary>
  /// The box, mapped through <paramref name="matrix"/>, around every point, with the room <paramref name="pen"/> may take
  /// at most: as in GDI+ that of its caps and of the longest miter, wherever the figures bend.
  /// </summary>
  public RectangleF GetBounds(Matrix? matrix, Pen? pen) {
    const float Tiny = 0.00059604645f, ThinnestLine = 1.42f;
    if (_points.Count == 0)
      return RectangleF.Empty;

    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var p in _points) {
      left = MathF.Min(left, p.X);
      top = MathF.Min(top, p.Y);
      right = MathF.Max(right, p.X);
      bottom = MathF.Max(bottom, p.Y);
    }

    var box = right - left <= Tiny && bottom - top <= Tiny ? RectangleF.Empty : RectangleF.FromLTRB(left, top, right, bottom);
    var map = matrix?.Value ?? Affine.Identity;
    if (!map.IsIdentity)
      box = map.Bounds(box);
    if (box.Width <= Tiny)
      box.Width = 0;
    if (box.Height <= Tiny)
      box.Height = 0;
    if (pen is null || (box.Width == 0 && box.Height == 0))
      return box;

    var (major, minor) = map.AxisScales;
    var width = pen.StrokeWidth * minor < ThinnestLine ? ThinnestLine : pen.StrokeWidth * major;
    var room = MathF.Max(width, MathF.Max(pen.StartShape?.Extent(width) ?? 0, pen.EndShape?.Extent(width) ?? 0));
    if (_points.Count > 2) {
      var join = pen.LineJoin is LineJoin.Miter or LineJoin.MiterClipped ? pen.MiterLimit * width : width;
      room = MathF.Max(room, pen.Alignment == PenAlignment.Center ? join / 2 : join);
    }

    box.Inflate(room, room);
    return box;
  }

  /// <summary>Whether a fill would cover the point, by <see cref="FillMode"/>; every figure counts as closed.</summary>
  public bool IsVisible(PointF point) {
    var winding = 0;
    var crossings = 0;
    var flat = this.Flat();
    for (var f = 0; f < flat.FigureCount; ++f) {
      var (start, count, _) = flat.Figure(f);
      for (var i = 0; i < count; ++i) {
        var a = flat.Points[start + i];
        var b = flat.Points[start + ((i + 1) % count)];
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

  /// <summary>Whether the point lies inside the path; the graphics' transform is not looked at, as in GDI+.</summary>
  public bool IsVisible(PointF pt, Graphics? graphics) => this.IsVisible(pt);

  /// <summary>Whether the point lies inside the path; the graphics' transform is not looked at, as in GDI+.</summary>
  public bool IsVisible(Point pt, Graphics? graphics) => this.IsVisible((PointF)pt);

  /// <summary>Whether the point lies inside the path; the graphics' transform is not looked at, as in GDI+.</summary>
  public bool IsVisible(float x, float y, Graphics? graphics) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether the point lies inside the path; the graphics' transform is not looked at, as in GDI+.</summary>
  public bool IsVisible(int x, int y, Graphics? graphics) => this.IsVisible(new PointF(x, y));

  /// <inheritdoc/>
  public object Clone() {
    var copy = new GraphicsPath(this.FillMode) { _open = _open };
    copy._points.AddRange(_points);
    copy._types.AddRange(_types);
    return copy;
  }

  /// <summary>Does nothing: the path holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);

  /// <summary>Appends the points to the current figure, or as a new one; the first is left out where the figure already ends there.</summary>
  private void Append(ReadOnlySpan<PointF> points, PathPointType kind) {
    var first = _open && _points.Count > 0 ? PathPointType.Line : PathPointType.Start;
    if (first == PathPointType.Line && Near(_points[^1], points[0]))
      points = points[1..];
    else {
      _points.Add(points[0]);
      _types.Add((byte)first);
      points = points[1..];
    }

    foreach (var point in points) {
      _points.Add(point);
      _types.Add((byte)kind);
    }

    _open = true;
    _flat = null;
  }

  /// <summary>Adds the points as a closed figure of its own.</summary>
  private void AddFigure(ReadOnlySpan<PointF> points, PathPointType kind) {
    this.StartFigure();
    this.Append(points, kind);
    this.CloseFigure();
  }

  /// <summary>Whether GDI+ takes two points for one.</summary>
  private static bool Near(PointF a, PointF b) {
    const float Same = 1.1920929e-7f;
    return MathF.Abs(a.X - b.X) < Same && MathF.Abs(a.Y - b.Y) < Same;
  }

  private static void Need(bool condition, string parameter) {
    if (!condition)
      throw new ArgumentException("Parameter is not valid.", parameter);
  }

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    return Floats((ReadOnlySpan<Point>)points);
  }

  private static PointF[] Floats(ReadOnlySpan<Point> points) {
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
  /// <summary>A marker of <see cref="GraphicsPath.SetMarkers"/>.</summary>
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
