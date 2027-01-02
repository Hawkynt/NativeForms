using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// What a <see cref="ShapeRenderer"/> draws: rectangles, ellipses, polygons, lines and texts in drawing
/// order, each belonging to a series, a point or neither. The layout pass fills it, painting replays it and
/// hit testing walks it from the top, so a renderer describes its geometry once. The buffers only grow; a
/// replay allocates nothing.
/// </summary>
public sealed class ChartShapes {
  private enum Kind : byte { Rectangle, Rounded, Ellipse, Polygon, Line, Hit }

  private struct Shape {
    public Kind Kind;
    public DashStyle Dash;
    public int Series, Point, Start, Count, Width;
    public Color Fill, Stroke;
    public Rectangle Box, Clip;
  }

  private struct Label {
    public string Text;
    public Font Font;
    public Color Color;
    public Rectangle Box;
    public ContentAlignment Alignment;
    public int Angle;
  }

  /// <summary>The longest arc one polygon edge spans, in degrees.</summary>
  private const double _ArcStep = 3;

  private Shape[] _shapes = [];
  private Label[] _labels = [];
  private Point[] _vertices = [];
  private int _shapeCount, _labelCount, _vertexCount, _open;

  internal ChartShapes() { }

  /// <summary>How many shapes there are.</summary>
  public int Count => _shapeCount;

  /// <summary>How many texts there are.</summary>
  public int TextCount => _labelCount;

  /// <summary>Slot orders and other whole numbers a renderer works out before the axes are laid out and needs again after.</summary>
  public int[] Order { get; set; } = [];

  /// <summary>Numbers a renderer works out before the axes are laid out and needs again after.</summary>
  public double[] Values { get; set; } = [];

  /// <summary>What the shapes added from now on are cut to; <see cref="Rectangle.Empty"/> leaves them whole.</summary>
  public Rectangle Clip { get; set; }

  internal void Reset() {
    _shapeCount = _labelCount = _vertexCount = _open = 0;
    this.Clip = default;
  }

  /// <summary>Adds a rectangle; an empty <paramref name="stroke"/> leaves the outline out.</summary>
  public void Rectangle(int series, int point, Rectangle box, Color fill, Color stroke = default, int width = 1)
    => this.Add(new() { Kind = Kind.Rectangle, Series = series, Point = point, Box = box, Fill = fill, Stroke = stroke, Width = width });

  /// <summary>Adds a rectangle with corners rounded by <paramref name="radius"/>.</summary>
  public void Rounded(int series, int point, Rectangle box, int radius, Color fill, Color stroke = default, int width = 1)
    => this.Add(new() { Kind = Kind.Rounded, Series = series, Point = point, Box = box, Count = radius, Fill = fill, Stroke = stroke, Width = width });

  /// <summary>Adds an ellipse filling <paramref name="box"/>.</summary>
  public void Ellipse(int series, int point, Rectangle box, Color fill, Color stroke = default, int width = 1)
    => this.Add(new() { Kind = Kind.Ellipse, Series = series, Point = point, Box = box, Fill = fill, Stroke = stroke, Width = width });

  /// <summary>Adds a circle.</summary>
  public void Circle(int series, int point, Point center, int radius, Color fill, Color stroke = default, int width = 1)
    => this.Ellipse(series, point, new(center.X - radius, center.Y - radius, radius * 2, radius * 2), fill, stroke, width);

  /// <summary>Adds a straight line.</summary>
  public void Line(int series, int point, Point from, Point to, Color color, int width = 1, DashStyle dash = DashStyle.Solid) {
    this.Vertex(from);
    this.Vertex(to);
    this.EndLine(series, point, color, width, dash);
  }

  /// <summary>Adds a corner to the polygon or line the next <see cref="EndPolygon"/> or <see cref="EndLine"/> closes.</summary>
  public void Vertex(Point vertex) {
    Grow(ref _vertices, _vertexCount + 1);
    _vertices[_vertexCount++] = vertex;
  }

  /// <summary>Adds the vertices of an arc, <paramref name="start"/> and <paramref name="sweep"/> in degrees clockwise from the top.</summary>
  public void ArcVertices(Point center, double radius, double start, double sweep) {
    var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / _ArcStep));
    for (var i = 0; i <= steps; ++i)
      this.Vertex(OnCircle(center, radius, start + sweep * i / steps));
  }

  /// <summary>
  /// Adds the vertices of a smooth curve through <paramref name="points"/>. The tangents are limited so the
  /// curve never leaves the range of the two points it joins: a density does not dip below zero.
  /// </summary>
  /// <param name="points">The points the curve passes.</param>
  /// <param name="level">Whether the curve is level at every point, an S between any two: the line of a rank.</param>
  public void CurveVertices(ReadOnlySpan<Point> points, bool level = false) {
    if (points.Length < (level ? 2 : 3)) {
      foreach (var point in points)
        this.Vertex(point);
      return;
    }

    this.Vertex(points[0]);
    for (var i = 0; i < points.Length - 1; ++i) {
      Point p0 = points[Math.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Math.Min(points.Length - 1, i + 2)];
      var steps = Math.Clamp((Math.Abs(p2.X - p1.X) + Math.Abs(p2.Y - p1.Y)) / 6, 1, 24);
      for (var k = 1; k <= steps; ++k) {
        var t = k / (double)steps;
        if (level) {
          this.Vertex(new((int)Math.Round(p1.X + (p2.X - p1.X) * t), (int)Math.Round(p1.Y + (p2.Y - p1.Y) * t * t * (3 - 2 * t))));
          continue;
        }

        this.Vertex(new(Between(p0.X, p1.X, p2.X, p3.X, t), Between(p0.Y, p1.Y, p2.Y, p3.Y, t)));
      }
    }
  }

  private static int Between(double a, double b, double c, double d, double t) {
    double t2 = t * t, t3 = t2 * t;
    var value = 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3);
    return (int)Math.Round(Math.Clamp(value, Math.Min(b, c), Math.Max(b, c)));
  }

  /// <summary>Forgets the vertices added since the last shape.</summary>
  public void DropVertices() => _vertexCount = _open;

  /// <summary>Closes the vertices added since the last shape into a polygon.</summary>
  public void EndPolygon(int series, int point, Color fill, Color stroke = default, int width = 1)
    => this.End(Kind.Polygon, 3, series, point, fill, stroke, width, DashStyle.Solid);

  /// <summary>Joins the vertices added since the last shape by a line.</summary>
  public void EndLine(int series, int point, Color color, int width = 1, DashStyle dash = DashStyle.Solid)
    => this.End(Kind.Line, 2, series, point, default, color, width, dash);

  private void End(Kind kind, int least, int series, int point, Color fill, Color stroke, int width, DashStyle dash) {
    var count = _vertexCount - _open;
    if (count < least) {
      _vertexCount = _open;
      return;
    }

    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    for (var i = _open; i < _vertexCount; ++i) {
      left = Math.Min(left, _vertices[i].X);
      right = Math.Max(right, _vertices[i].X);
      top = Math.Min(top, _vertices[i].Y);
      bottom = Math.Max(bottom, _vertices[i].Y);
    }

    this.Add(new() {
      Kind = kind, Series = series, Point = point, Start = _open, Count = count, Fill = fill, Stroke = stroke, Width = width, Dash = dash,
      Box = new(left, top, right - left, bottom - top),
    });
    _open = _vertexCount;
  }

  /// <summary>
  /// Adds a slice of a ring (of a disc with an <paramref name="inner"/> radius of 0), <paramref name="start"/>
  /// and <paramref name="sweep"/> in degrees clockwise from the top.
  /// </summary>
  public void Sector(int series, int point, Point center, double inner, double outer, double start, double sweep, Color fill, Color stroke = default, int width = 1) {
    if (outer < 0.5 || sweep <= 0)
      return;

    sweep = Math.Min(360, sweep);
    this.ArcVertices(center, outer, start, sweep);
    if (inner > 0)
      this.ArcVertices(center, inner, start + sweep, -sweep);
    else if (sweep < 360)
      this.Vertex(center);
    this.EndPolygon(series, point, fill, stroke, width);
  }

  /// <summary>Adds a marker centred on <paramref name="center"/>.</summary>
  public void Marker(int series, int point, Point center, ChartMarkerStyle style, int size, Color fill, Color stroke = default) {
    var half = Math.Max(1, size / 2);
    var box = new Rectangle(center.X - half, center.Y - half, half * 2, half * 2);
    switch (style) {
      case ChartMarkerStyle.None:
        this.Hit(series, point, box);
        return;
      case ChartMarkerStyle.Circle:
        this.Ellipse(series, point, box, fill, stroke);
        return;
      case ChartMarkerStyle.Square:
        this.Rectangle(series, point, box, fill, stroke);
        return;
      case ChartMarkerStyle.Cross:
        this.Line(series, -1, new(box.Left, box.Top), new(box.Right, box.Bottom), fill, 2);
        this.Line(series, -1, new(box.Left, box.Bottom), new(box.Right, box.Top), fill, 2);
        this.Hit(series, point, box);
        return;
      case ChartMarkerStyle.Plus:
        this.Line(series, -1, new(box.Left, center.Y), new(box.Right, center.Y), fill, 2);
        this.Line(series, -1, new(center.X, box.Top), new(center.X, box.Bottom), fill, 2);
        this.Hit(series, point, box);
        return;
      default: {
        Span<Point> corners = stackalloc Point[10];
        foreach (var corner in corners[..ChartRenderer.MarkerCorners(corners, center, style, half)])
          this.Vertex(corner);
        this.EndPolygon(series, point, fill, stroke);
        return;
      }
    }
  }

  /// <summary>
  /// Adds a place that answers hit tests but draws nothing until its point is hovered or selected; then a
  /// ring shows around <paramref name="mark"/>, or around the middle of <paramref name="box"/>.
  /// </summary>
  public void Hit(int series, int point, Rectangle box, Point? mark = null) {
    var at = mark ?? new(box.X + box.Width / 2, box.Y + box.Height / 2);
    this.Add(new() { Kind = Kind.Hit, Series = series, Point = point, Box = box, Start = at.X, Count = at.Y, Width = Math.Clamp(Math.Min(box.Width, box.Height) / 2, 3, 6) });
  }

  /// <summary>Adds a text; texts are drawn over every shape, cut with an ellipsis where they do not fit.</summary>
  public void Text(string text, Font font, Color color, Rectangle box, ContentAlignment alignment = ContentAlignment.MiddleCenter) {
    if (string.IsNullOrEmpty(text) || box.Width <= 0 || box.Height <= 0)
      return;

    Grow(ref _labels, _labelCount + 1);
    _labels[_labelCount++] = new() { Text = text, Font = font, Color = color, Box = box, Alignment = alignment };
  }

  /// <summary>Adds a text turned by <paramref name="angle"/> degrees clockwise about the middle of the box around it.</summary>
  internal void TurnedText(string text, Font font, Color color, Rectangle box, int angle) {
    var before = _labelCount;
    this.Text(text, font, color, box);
    if (_labelCount > before)
      _labels[before].Angle = angle;
  }

  private void Add(in Shape shape) {
    Grow(ref _shapes, _shapeCount + 1);
    ref var added = ref _shapes[_shapeCount++];
    added = shape;
    added.Clip = this.Clip;
  }

  private static void Grow<T>(ref T[] buffer, int count) {
    if (buffer.Length < count)
      Array.Resize(ref buffer, Math.Max(count, Math.Max(16, buffer.Length * 2)));
  }

  /// <summary>A point on a circle, <paramref name="degrees"/> clockwise from the top.</summary>
  public static Point OnCircle(Point center, double radius, double degrees) {
    var (sin, cos) = Math.SinCos((degrees - 90) * Math.PI / 180);
    return new(center.X + (int)Math.Round(radius * cos), center.Y + (int)Math.Round(radius * sin));
  }

  /// <summary>The place of a point's topmost shape, or an empty rectangle.</summary>
  internal Rectangle BoundsOf(int series, int point) {
    for (var i = _shapeCount - 1; i >= 0; --i)
      if (_shapes[i].Series == series && _shapes[i].Point == point)
        return _shapes[i].Box;

    return default;
  }

  internal void Draw(ChartRenderContext context, IGraphics graphics) {
    var chart = context.Chart!;
    var series = context.GroupSeries;
    var selection = context.Theme.SelectionBackground;
    for (var i = 0; i < _shapeCount; ++i) {
      ref readonly var shape = ref _shapes[i];
      if (!context.Draws(shape.Series))
        continue;

      var owner = shape.Series >= 0 ? series[shape.Series] : null;
      var hovered = owner is not null && (shape.Point >= 0 && chart.IsHovered(owner, shape.Point) || chart.IsHighlighted(owner));
      var selected = owner is not null && shape.Point >= 0 && chart.IsSelected(owner.Points.Items[shape.Point]);
      var fill = hovered && !shape.Fill.IsEmpty ? ChartRenderer.Lighten(shape.Fill, 0.25f) : shape.Fill;
      var stroke = selected ? selection : shape.Stroke;
      var width = selected ? Math.Max(2, shape.Width) : hovered && shape.Kind == Kind.Line ? shape.Width + 1 : shape.Width;
      if (!shape.Clip.IsEmpty)
        graphics.PushClip(shape.Clip);
      switch (shape.Kind) {
        case Kind.Rectangle:
          if (!fill.IsEmpty)
            graphics.FillRectangle(fill, shape.Box);
          if (!stroke.IsEmpty)
            graphics.DrawRectangle(stroke, shape.Box, width);
          break;
        case Kind.Rounded:
          if (!fill.IsEmpty)
            graphics.FillRoundedRectangle(fill, shape.Box, shape.Count);
          if (!stroke.IsEmpty)
            graphics.DrawRoundedRectangle(stroke, shape.Box, shape.Count, width);
          break;
        case Kind.Ellipse:
          if (!fill.IsEmpty)
            graphics.FillEllipse(fill, shape.Box);
          if (!stroke.IsEmpty)
            graphics.DrawEllipse(stroke, shape.Box, width);
          break;
        case Kind.Polygon: {
          var corners = _vertices.AsSpan(shape.Start, shape.Count);
          if (!fill.IsEmpty)
            graphics.FillPolygon(fill, corners);
          if (!stroke.IsEmpty)
            graphics.DrawPolygon(stroke, corners, width);
          break;
        }
        case Kind.Line:
          graphics.DrawPolyline(stroke, _vertices.AsSpan(shape.Start, shape.Count), width, shape.Dash);
          break;
        default: {
          if (!selected && !(shape.Point >= 0 && owner is not null && chart.IsHovered(owner, shape.Point)))
            break;

          var ring = new Rectangle(shape.Start - shape.Width, shape.Count - shape.Width, shape.Width * 2, shape.Width * 2);
          graphics.FillEllipse(owner!.EffectiveColor, ring);
          graphics.DrawEllipse(selected ? selection : chart.BackColor, ring, 2);
          break;
        }
      }

      if (!shape.Clip.IsEmpty)
        graphics.PopClip();
    }

    if (!context.Draws(-1))
      return;

    for (var i = 0; i < _labelCount; ++i) {
      ref readonly var label = ref _labels[i];
      if (label.Angle != 0)
        Chart.PaintTurned(graphics, label.Text, label.Font, label.Color, label.Box, label.Angle);
      else
        graphics.DrawText(label.Text, label.Font, label.Color, label.Box, label.Alignment, TextTrimming.Ellipsis);
    }
  }

  /// <summary>Whether a text added so far would be covered by <paramref name="box"/>.</summary>
  internal bool CoversText(Rectangle box) {
    foreach (ref readonly var label in _labels.AsSpan(0, _labelCount))
      if (label.Box.IntersectsWith(box))
        return true;

    return false;
  }

  /// <summary>The topmost shape of a point under <paramref name="location"/>.</summary>
  internal bool HitTest(ChartRenderContext context, Point location, int slack, out int series, out int point) {
    for (var i = _shapeCount - 1; i >= 0; --i) {
      ref readonly var shape = ref _shapes[i];
      if (shape.Series < 0 || shape.Point < 0 || !context.Draws(shape.Series))
        continue;

      var box = shape.Box;
      // Small and thin marks stay reachable: the target is larger than the mark.
      if (box.Width < slack * 2)
        box.Inflate((slack * 2 - box.Width + 1) / 2, 0);
      if (box.Height < slack * 2)
        box.Inflate(0, (slack * 2 - box.Height + 1) / 2);
      if (!box.Contains(location))
        continue;

      var small = shape.Box.Width < slack * 2 || shape.Box.Height < slack * 2;
      var inside = shape.Kind switch {
        _ when small && shape.Kind != Kind.Line => true,
        Kind.Ellipse => InEllipse(shape.Box, location),
        Kind.Polygon => InPolygon(_vertices.AsSpan(shape.Start, shape.Count), location),
        Kind.Line => OnLine(_vertices.AsSpan(shape.Start, shape.Count), location, slack + shape.Width / 2),
        _ => true,
      };
      if (!inside)
        continue;

      series = shape.Series;
      point = shape.Point;
      return true;
    }

    series = point = -1;
    return false;
  }

  private static bool InEllipse(Rectangle box, Point at) {
    double rx = box.Width / 2.0, ry = box.Height / 2.0;
    double dx = (at.X - box.X - rx) / rx, dy = (at.Y - box.Y - ry) / ry;
    return dx * dx + dy * dy <= 1;
  }

  private static bool InPolygon(ReadOnlySpan<Point> corners, Point at) {
    var inside = false;
    for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++) {
      Point a = corners[i], b = corners[j];
      if (a.Y > at.Y != b.Y > at.Y && at.X < (double)(b.X - a.X) * (at.Y - a.Y) / (b.Y - a.Y) + a.X)
        inside = !inside;
    }

    return inside;
  }

  private static bool OnLine(ReadOnlySpan<Point> vertices, Point at, int distance) {
    for (var i = 1; i < vertices.Length; ++i) {
      Point a = vertices[i - 1], b = vertices[i];
      double dx = b.X - a.X, dy = b.Y - a.Y;
      var length = dx * dx + dy * dy;
      var t = length == 0 ? 0 : Math.Clamp(((at.X - a.X) * dx + (at.Y - a.Y) * dy) / length, 0, 1);
      double ex = a.X + t * dx - at.X, ey = a.Y + t * dy - at.Y;
      if (ex * ex + ey * ey <= distance * distance)
        return true;
    }

    return false;
  }
}
