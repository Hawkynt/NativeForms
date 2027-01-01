using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>Curves, and the members that take points and rectangles as a span.</summary>
public sealed partial class Graphics {
  /// <summary>Converts the points <paramref name="pts"/> looks at in place, as GDI+'s overload does.</summary>
  /// <exception cref="ArgumentException">The world transform cannot be inverted for a conversion into the world.</exception>
  public void TransformPoints(CoordinateSpace destSpace, CoordinateSpace srcSpace, params ReadOnlySpan<PointF> pts) {
    if (this.SpaceTransform(destSpace, srcSpace) is not { } map)
      return;
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Writable(in pts[i]);
      p = map.Apply(p.X, p.Y);
    }
  }

  /// <summary>Converts the points <paramref name="pts"/> looks at in place, rounded to whole pixels, as GDI+'s overload does.</summary>
  /// <exception cref="ArgumentException">The world transform cannot be inverted for a conversion into the world.</exception>
  public void TransformPoints(CoordinateSpace destSpace, CoordinateSpace srcSpace, params ReadOnlySpan<Point> pts) {
    if (this.SpaceTransform(destSpace, srcSpace) is not { } map)
      return;
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Writable(in pts[i]);
      p = Point.Round(map.Apply(p.X, p.Y));
    }
  }

  /// <summary>An element of a span GDI+ declares read-only and yet changes.</summary>
  internal static ref T Writable<T>(ref readonly T value) => ref Unsafe.AsRef(in value);

  /// <summary>Draws connected lines through the points.</summary>
  public void DrawLines(Pen pen, params ReadOnlySpan<PointF> points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws connected lines through the points.</summary>
  public void DrawLines(Pen pen, params ReadOnlySpan<Point> points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: false);
  }

  /// <summary>Strokes the closed polygon through the points.</summary>
  public void DrawPolygon(Pen pen, params ReadOnlySpan<PointF> points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Strokes the closed polygon through the points.</summary>
  public void DrawPolygon(Pen pen, params ReadOnlySpan<Point> points) {
    ArgumentNullException.ThrowIfNull(pen);
    this.StrokeLines(pen, this.DevicePoints(points), this.Stroke(pen), closed: true);
  }

  /// <summary>Fills the polygon through the points by <paramref name="fillMode"/>.</summary>
  public void FillPolygon(Brush brush, ReadOnlySpan<PointF> points, FillMode fillMode = FillMode.Alternate) {
    ArgumentNullException.ThrowIfNull(brush);
    this.FillFigure(brush, this.DevicePoints(points), fillMode);
  }

  /// <summary>Fills the polygon through the points by <paramref name="fillMode"/>.</summary>
  public void FillPolygon(Brush brush, ReadOnlySpan<Point> points, FillMode fillMode = FillMode.Alternate) {
    ArgumentNullException.ThrowIfNull(brush);
    this.FillFigure(brush, this.DevicePoints(points), fillMode);
  }

  /// <summary>Fills each rectangle.</summary>
  public void FillRectangles(Brush brush, params ReadOnlySpan<RectangleF> rects) {
    ArgumentNullException.ThrowIfNull(brush);
    foreach (var rect in rects)
      this.FillRectangle(brush, rect);
  }

  /// <summary>Fills each rectangle.</summary>
  public void FillRectangles(Brush brush, params ReadOnlySpan<Rectangle> rects) {
    ArgumentNullException.ThrowIfNull(brush);
    foreach (var rect in rects)
      this.FillRectangle(brush, rect);
  }

  /// <summary>Outlines each rectangle.</summary>
  public void DrawRectangles(Pen pen, params ReadOnlySpan<RectangleF> rects) {
    ArgumentNullException.ThrowIfNull(pen);
    foreach (var rect in rects)
      this.DrawRectangle(pen, rect);
  }

  /// <summary>Outlines each rectangle.</summary>
  public void DrawRectangles(Pen pen, params ReadOnlySpan<Rectangle> rects) {
    ArgumentNullException.ThrowIfNull(pen);
    foreach (var rect in rects)
      this.DrawRectangle(pen, rect);
  }

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawBeziers(pen, (ReadOnlySpan<PointF>)points);
  }

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawBeziers(pen, this.Floats(points));
  }

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params ReadOnlySpan<Point> points) => this.DrawBeziers(pen, this.Floats(points));

  /// <summary>Draws connected Bezier curves: a start point, then three points per curve.</summary>
  public void DrawBeziers(Pen pen, params ReadOnlySpan<PointF> points) {
    ArgumentNullException.ThrowIfNull(pen);
    var flat = this.Scratch();
    if (points.Length > 0)
      flat.Add(points[0]);
    for (var i = 1; i + 2 < points.Length; i += 3)
      Geometry.AppendBezier(flat, points[i - 1], points[i], points[i + 1], points[i + 2]);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
  }
  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, PointF[] points, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawCurve(pen, (ReadOnlySpan<PointF>)points, tension);
  }

  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, Point[] points, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawCurve(pen, (ReadOnlySpan<Point>)points, tension);
  }

  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, ReadOnlySpan<Point> points, float tension = 0.5f) => this.DrawCurve(pen, this.Floats(points), tension);

  /// <summary>Draws a cardinal spline through the points.</summary>
  public void DrawCurve(Pen pen, ReadOnlySpan<PointF> points, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(pen);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, closed: false);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws <paramref name="numberOfSegments"/> segments of the cardinal spline through the points, from the point at <paramref name="offset"/> on; the points outside still bend it.</summary>
  public void DrawCurve(Pen pen, PointF[] points, int offset, int numberOfSegments, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawCurve(pen, (ReadOnlySpan<PointF>)points, offset, numberOfSegments, tension);
  }

  /// <summary>Draws <paramref name="numberOfSegments"/> segments of the cardinal spline through the points, from the point at <paramref name="offset"/> on; the points outside still bend it.</summary>
  public void DrawCurve(Pen pen, Point[] points, int offset, int numberOfSegments, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawCurve(pen, (ReadOnlySpan<Point>)points, offset, numberOfSegments, tension);
  }

  /// <summary>Draws <paramref name="numberOfSegments"/> segments of the cardinal spline through the points, from the point at <paramref name="offset"/> on; the points outside still bend it.</summary>
  public void DrawCurve(Pen pen, ReadOnlySpan<Point> points, int offset, int numberOfSegments, float tension = 0.5f) => this.DrawCurve(pen, this.Floats(points), offset, numberOfSegments, tension);

  /// <summary>Draws <paramref name="numberOfSegments"/> segments of the cardinal spline through the points, from the point at <paramref name="offset"/> on; the points outside still bend it.</summary>
  /// <exception cref="ArgumentException">There are fewer than two points, or not that many segments.</exception>
  public void DrawCurve(Pen pen, ReadOnlySpan<PointF> points, int offset, int numberOfSegments, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(pen);
    if (points.Length < 2 || offset < 0 || numberOfSegments < 1 || offset + numberOfSegments >= points.Length)
      throw new ArgumentException("The points do not have that many segments.", nameof(numberOfSegments));

    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, offset, numberOfSegments);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: false);
  }

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, PointF[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)points);
  }

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawClosedCurve(pen, (ReadOnlySpan<Point>)points);
  }

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, ReadOnlySpan<Point> points) => this.DrawClosedCurve(pen, this.Floats(points));

  /// <summary>Draws a closed cardinal spline through the points.</summary>
  public void DrawClosedCurve(Pen pen, ReadOnlySpan<PointF> points) => this.DrawClosedCurve(pen, points, 0.5f, FillMode.Alternate);

  /// <summary>Draws a closed cardinal spline through the points; the fill mode is ignored, as in GDI+.</summary>
  public void DrawClosedCurve(Pen pen, PointF[] points, float tension, FillMode fillmode) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawClosedCurve(pen, (ReadOnlySpan<PointF>)points, tension, fillmode);
  }

  /// <summary>Draws a closed cardinal spline through the points; the fill mode is ignored, as in GDI+.</summary>
  public void DrawClosedCurve(Pen pen, Point[] points, float tension, FillMode fillmode) {
    ArgumentNullException.ThrowIfNull(points);
    this.DrawClosedCurve(pen, (ReadOnlySpan<Point>)points, tension, fillmode);
  }

  /// <summary>Draws a closed cardinal spline through the points; the fill mode is ignored, as in GDI+.</summary>
  public void DrawClosedCurve(Pen pen, ReadOnlySpan<Point> points, float tension, FillMode fillmode) => this.DrawClosedCurve(pen, this.Floats(points), tension, fillmode);

  /// <summary>Draws a closed cardinal spline through the points; the fill mode is ignored, as in GDI+.</summary>
  public void DrawClosedCurve(Pen pen, ReadOnlySpan<PointF> points, float tension, FillMode fillmode) {
    ArgumentNullException.ThrowIfNull(pen);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, closed: true);
    this.StrokeLines(pen, this.DevicePoints(flat), this.Stroke(pen), closed: true);
  }

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, PointF[] points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.FillClosedCurve(brush, (ReadOnlySpan<PointF>)points, fillmode, tension);
  }

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, Point[] points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(points);
    this.FillClosedCurve(brush, (ReadOnlySpan<Point>)points, fillmode, tension);
  }

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, ReadOnlySpan<Point> points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) => this.FillClosedCurve(brush, this.Floats(points), fillmode, tension);

  /// <summary>Fills a closed cardinal spline through the points.</summary>
  public void FillClosedCurve(Brush brush, ReadOnlySpan<PointF> points, FillMode fillmode = FillMode.Alternate, float tension = 0.5f) {
    ArgumentNullException.ThrowIfNull(brush);
    var flat = this.Scratch();
    Geometry.AppendCardinal(flat, points, tension, closed: true);
    this.FillFigure(brush, this.DevicePoints(flat), fillmode);
  }

  /// <summary>The points as fractions, in a buffer the next call reuses.</summary>
  private ReadOnlySpan<PointF> Floats(ReadOnlySpan<Point> points) {
    if (_floats.Length < points.Length)
      _floats = new PointF[Math.Max(points.Length, _floats.Length * 2)];
    for (var i = 0; i < points.Length; ++i)
      _floats[i] = points[i];
    return _floats.AsSpan(0, points.Length);
  }

  private PointF[] _floats = [];
}
