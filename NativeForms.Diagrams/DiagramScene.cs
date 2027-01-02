using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>How a line ends.</summary>
public enum DiagramArrow : byte {
  /// <summary>Plainly.</summary>
  None,

  /// <summary>In a solid head.</summary>
  Filled,

  /// <summary>In two strokes.</summary>
  Open,

  /// <summary>In a hollow triangle: UML's generalization.</summary>
  Triangle,

  /// <summary>In a hollow diamond: UML's aggregation.</summary>
  Diamond,

  /// <summary>In a solid diamond: UML's composition.</summary>
  FilledDiamond,
}

/// <summary>
/// What a <see cref="DiagramRenderer"/> draws: rectangles, ellipses, polygons, lines and texts, each belonging to
/// <see cref="Element"/>. Coordinates are units of 1/96 inch before zoom, with y growing downwards. The layout fills
/// the scene once; painting replays it at any zoom and hit testing walks it from the top. Texts lie above all shapes.
/// The buffers only grow, so a replay allocates nothing.
/// </summary>
public sealed class DiagramScene {
  private enum Kind : byte { Rectangle, Rounded, Ellipse, Polygon, Line, Bezier, Hit }

  private struct Shape {
    public DiagramElement? Element;
    public RectangleF Box;
    public Color Fill, Stroke;
    public float Width, Radius;
    public int Start, Count;
    public Kind Kind;
    public DashStyle Dash;
  }

  private struct Label {
    public DiagramElement? Element;
    public string Text;
    public Font Font;
    public Color Color;
    public RectangleF Box;
    public ContentAlignment Alignment;
    public Fit Fit;
  }

  /// <summary>Whether a text is as wide as its box allows; found out when it is first drawn.</summary>
  private enum Fit : byte { Unknown, Whole, Cut }

  /// <summary>Where a replay puts the scene on the surface.</summary>
  internal struct View {
    /// <summary>Device pixels per scene unit.</summary>
    public float Scale;

    /// <summary>Device pixels per scene unit at which fonts have their own size.</summary>
    public float Dpi;

    /// <summary>The device position of the scene's origin.</summary>
    public PointF Origin;

    /// <summary>What is visible.</summary>
    public Rectangle Clip;

    /// <summary>The opacity of shapes and texts, 0 to 1.</summary>
    public double Shapes, Texts;

    public readonly PointF ToDevice(PointF p) => new(this.Origin.X + p.X * this.Scale, this.Origin.Y + p.Y * this.Scale);

    public readonly PointF ToScene(PointF p) => new((p.X - this.Origin.X) / this.Scale, (p.Y - this.Origin.Y) / this.Scale);

    public readonly Rectangle ToDevice(RectangleF box) {
      var left = Round(this.Origin.X + box.X * this.Scale);
      var top = Round(this.Origin.Y + box.Y * this.Scale);
      return new(left, top, Round(this.Origin.X + box.Right * this.Scale) - left, Round(this.Origin.Y + box.Bottom * this.Scale) - top);
    }
  }

  /// <summary>Lines stand for a curve this many times.</summary>
  private const int _CurveSteps = 24;

  /// <summary>Texts lower than this many device pixels are left out.</summary>
  private const float _SmallestText = 3;

  private Shape[] _shapes = [];
  private Label[] _labels = [];
  private PointF[] _vertices = [];
  private Point[] _mapped = [];
  private int _shapeCount, _labelCount, _vertexCount, _open;
  private float _left, _top, _right, _bottom;

  internal DiagramScene() { }

  /// <summary>The element everything added from now on belongs to; <see langword="null"/> for decoration.</summary>
  public DiagramElement? Element { get; set; }

  /// <summary>How many shapes there are.</summary>
  public int Count => _shapeCount;

  /// <summary>How many texts there are.</summary>
  public int TextCount => _labelCount;

  /// <summary>What the shapes and texts cover.</summary>
  public RectangleF Bounds => _shapeCount + _labelCount == 0 ? RectangleF.Empty : RectangleF.FromLTRB(_left, _top, _right, _bottom);

  internal void Reset() {
    Array.Clear(_shapes, 0, _shapeCount);
    Array.Clear(_labels, 0, _labelCount);
    _shapeCount = _labelCount = _vertexCount = _open = 0;
    _left = _top = float.MaxValue;
    _right = _bottom = float.MinValue;
    this.Element = null;
  }

  #region Building

  /// <summary>Adds a rectangle; an empty <paramref name="stroke"/> leaves the outline out.</summary>
  public void Rectangle(RectangleF box, Color fill, Color stroke = default, float width = 1, DashStyle dash = DashStyle.Solid)
    => this.Add(new() { Kind = Kind.Rectangle, Box = box, Fill = fill, Stroke = stroke, Width = width, Dash = dash });

  /// <summary>Adds a rectangle with corners rounded by <paramref name="radius"/>.</summary>
  public void Rounded(RectangleF box, float radius, Color fill, Color stroke = default, float width = 1)
    => this.Add(new() { Kind = Kind.Rounded, Box = box, Radius = radius, Fill = fill, Stroke = stroke, Width = width });

  /// <summary>Adds an ellipse that fills <paramref name="box"/>.</summary>
  public void Ellipse(RectangleF box, Color fill, Color stroke = default, float width = 1)
    => this.Add(new() { Kind = Kind.Ellipse, Box = box, Fill = fill, Stroke = stroke, Width = width });

  /// <summary>Adds a circle.</summary>
  public void Circle(PointF center, float radius, Color fill, Color stroke = default, float width = 1)
    => this.Ellipse(new(center.X - radius, center.Y - radius, radius * 2, radius * 2), fill, stroke, width);

  /// <summary>Adds an area that is not drawn but belongs to <see cref="Element"/>.</summary>
  public void HitArea(RectangleF box) => this.Add(new() { Kind = Kind.Hit, Box = box });

  /// <summary>Adds a polygon.</summary>
  public void Polygon(ReadOnlySpan<PointF> corners, Color fill, Color stroke = default, float width = 1) {
    this.Vertices(corners);
    this.EndPolygon(fill, stroke, width);
  }

  /// <summary>Adds a straight line.</summary>
  public void Line(PointF from, PointF to, Color color, float width = 1, DashStyle dash = DashStyle.Solid) => this.Line([from, to], color, width, dash);

  /// <summary>Adds a line through several points, with a head at either end.</summary>
  public void Line(ReadOnlySpan<PointF> points, Color color, float width = 1, DashStyle dash = DashStyle.Solid, DiagramArrow start = DiagramArrow.None, DiagramArrow end = DiagramArrow.None) {
    if (points.Length < 2)
      return;

    var tail = points[0];
    var head = points[^1];
    var beforeHead = Before(points, head, fromStart: false);
    var afterTail = Before(points, tail, fromStart: true);
    // A line of some width would stick out beside the tip of its head, so it ends inside.
    this.Vertex(Toward(tail, afterTail, Hidden(start, width)));
    for (var i = 1; i < points.Length - 1; ++i)
      this.Vertex(points[i]);
    this.Vertex(Toward(head, beforeHead, Hidden(end, width)));
    this.EndLine(color, width, dash);
    this.Head(end, head, beforeHead, color, width);
    this.Head(start, tail, afterTail, color, width);
  }

  /// <summary>Adds a corner to the polygon or line the next <see cref="EndPolygon"/> or <see cref="EndLine"/> finishes.</summary>
  public void Vertex(PointF vertex) {
    Grow(ref _vertices, _vertexCount + 1);
    _vertices[_vertexCount++] = vertex;
  }

  /// <summary>Adds several corners.</summary>
  public void Vertices(ReadOnlySpan<PointF> vertices) {
    foreach (var vertex in vertices)
      this.Vertex(vertex);
  }

  /// <summary>Adds a cubic curve as one stroke, smoother than a line through its points.</summary>
  public void Bezier(PointF from, PointF control1, PointF control2, PointF to, Color color, float width = 1, DashStyle dash = DashStyle.Solid) {
    this.Vertices([from, control1, control2, to]);
    this.End(Kind.Bezier, Color.Empty, color, width, dash);
  }

  /// <summary>Adds the corners of a cubic curve, both ends included.</summary>
  public void Curve(PointF from, PointF control1, PointF control2, PointF to) {
    for (var i = 0; i <= _CurveSteps; ++i)
      this.Vertex(Bezier(from, control1, control2, to, i / (float)_CurveSteps));
  }

  /// <summary>Adds the corners of an arc; angles are degrees clockwise from the right.</summary>
  public void Arc(PointF center, float radiusX, float radiusY, double start, double sweep) {
    var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / 4));
    for (var i = 0; i <= steps; ++i) {
      var (sin, cos) = Math.SinCos((start + sweep * i / steps) * Math.PI / 180);
      this.Vertex(new(center.X + (float)(radiusX * cos), center.Y + (float)(radiusY * sin)));
    }
  }

  /// <summary>Closes the corners added since the last figure into a polygon.</summary>
  public void EndPolygon(Color fill, Color stroke = default, float width = 1) => this.End(Kind.Polygon, fill, stroke, width, DashStyle.Solid);

  /// <summary>Strokes a line through the corners added since the last figure.</summary>
  public void EndLine(Color color, float width = 1, DashStyle dash = DashStyle.Solid) => this.End(Kind.Line, Color.Empty, color, width, dash);

  /// <summary>Adds a text, cut with an ellipsis where it is wider than <paramref name="box"/>.</summary>
  public void Text(string? text, Font font, Color color, RectangleF box, ContentAlignment alignment = ContentAlignment.MiddleCenter) {
    if (string.IsNullOrEmpty(text) || !(box.Width > 0) || !(box.Height > 0) || !IsFinite(box))
      return;

    Grow(ref _labels, _labelCount + 1);
    _labels[_labelCount++] = new() { Element = this.Element, Text = text, Font = font, Color = color, Box = box, Alignment = alignment };
    this.Include(box);
  }

  private void Head(DiagramArrow arrow, PointF tip, PointF from, Color color, float width) {
    if (arrow == DiagramArrow.None || tip == from)
      return;

    var length = HeadLength(arrow, width);
    var back = Toward(tip, from, length);
    var across = new PointF((tip.Y - back.Y) * 0.45f, (back.X - tip.X) * 0.45f);
    if (arrow is DiagramArrow.Diamond or DiagramArrow.FilledDiamond) {
      PointF middle = new((tip.X + back.X) / 2, (tip.Y + back.Y) / 2);
      across = new(across.X * 0.7f, across.Y * 0.7f);
      ReadOnlySpan<PointF> diamond = [tip, new(middle.X + across.X, middle.Y + across.Y), back, new(middle.X - across.X, middle.Y - across.Y)];
      this.Polygon(diamond, arrow == DiagramArrow.FilledDiamond ? color : Color.Empty, color, width);
      return;
    }

    ReadOnlySpan<PointF> head = [new(back.X + across.X, back.Y + across.Y), tip, new(back.X - across.X, back.Y - across.Y)];
    if (arrow == DiagramArrow.Filled)
      this.Polygon(head, color);
    else if (arrow == DiagramArrow.Triangle)
      this.Polygon(head, Color.Empty, color, width);
    else {
      this.Vertices(head);
      this.EndLine(color, width);
    }
  }

  /// <summary>How long a head is.</summary>
  internal static float HeadLength(DiagramArrow arrow, float width) => arrow switch {
    DiagramArrow.None => 0,
    DiagramArrow.Triangle => 11 + width * 2,
    DiagramArrow.Diamond or DiagramArrow.FilledDiamond => 14 + width * 2,
    _ => 7 + width * 2,
  };

  /// <summary>How far before its end a line stops, so that it neither sticks out beside a head nor shows inside a hollow one.</summary>
  private static float Hidden(DiagramArrow arrow, float width) => arrow switch {
    DiagramArrow.None or DiagramArrow.Open => 0,
    DiagramArrow.Filled => HeadLength(arrow, width) * 0.6f,
    _ => HeadLength(arrow, width),
  };

  private static PointF Before(ReadOnlySpan<PointF> points, PointF end, bool fromStart) {
    for (var i = 1; i < points.Length; ++i) {
      var p = fromStart ? points[i] : points[points.Length - 1 - i];
      if (Distance(p, end) > 0.5f)
        return p;
    }

    return end;
  }

  private void End(Kind kind, Color fill, Color stroke, float width, DashStyle dash) {
    var vertices = _vertices.AsSpan(_open, _vertexCount - _open);
    var start = _open;
    var fits = vertices.Length >= (kind == Kind.Polygon ? 3 : 2);
    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var p in vertices) {
      fits &= float.IsFinite(p.X) && float.IsFinite(p.Y);
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
    }

    if (!fits) {
      _vertexCount = _open;
      return;
    }

    _open = _vertexCount;
    this.Add(new() { Kind = kind, Box = RectangleF.FromLTRB(left, top, right, bottom), Start = start, Count = vertices.Length, Fill = fill, Stroke = stroke, Width = width, Dash = dash });
  }

  private void Add(Shape shape) {
    if (!IsFinite(shape.Box) || shape.Box.Width < 0 || shape.Box.Height < 0)
      return;

    shape.Element = this.Element;
    Grow(ref _shapes, _shapeCount + 1);
    _shapes[_shapeCount++] = shape;
    this.Include(shape.Box);
  }

  private void Include(RectangleF box) {
    _left = Math.Min(_left, box.Left);
    _top = Math.Min(_top, box.Top);
    _right = Math.Max(_right, box.Right);
    _bottom = Math.Max(_bottom, box.Bottom);
  }

  #endregion

  #region Replay

  /// <summary>Draws the scene; allocates only while the buffer of device points still grows.</summary>
  internal void Paint(IGraphics g, in View view, Color marked, DiagramElement? hovered, HashSet<DiagramElement>? selected) {
    Grow(ref _mapped, _vertexCount);
    if (view.Shapes > 0)
      for (var i = 0; i < _shapeCount; ++i) {
        ref readonly var shape = ref _shapes[i];
        if (shape.Kind == Kind.Hit)
          continue;

        var width = Math.Max(1, Round(shape.Width * view.Scale));
        var box = view.ToDevice(shape.Box);
        if (!System.Drawing.Rectangle.Inflate(box, width + 1, width + 1).IntersectsWith(view.Clip))
          continue;

        var stroke = shape.Stroke;
        if (shape.Element is { } element && !stroke.IsEmpty) {
          if (selected is { Count: > 0 } && selected.Contains(element)) {
            stroke = marked;
            width += Math.Max(1, Round(view.Scale));
          } else if (ReferenceEquals(element, hovered))
            stroke = marked;
        }

        this.Paint(g, view, shape, box, Fade(shape.Fill, view.Shapes), Fade(stroke, view.Shapes), width);
      }

    if (!(view.Texts > 0))
      return;

    var grown = view.Scale / view.Dpi;
    for (var i = 0; i < _labelCount; ++i) {
      ref var label = ref _labels[i];
      var box = view.ToDevice(label.Box);
      if (label.Font.SizeInPoints * 96 / 72 * view.Scale < _SmallestText || !box.IntersectsWith(view.Clip))
        continue;

      var color = Fade(label.Color, view.Texts);
      // Rounding may take a pixel off a box that was measured for its text.
      if (Math.Abs(grown - 1) < 0.001f) {
        g.DrawText(label.Text, label.Font, color, new(box.X, box.Y, box.Width + 1, box.Height + 1), label.Alignment, TextTrimming.Ellipsis);
        continue;
      }

      int width = (int)Math.Ceiling(label.Box.Width * view.Dpi) + 1, height = (int)Math.Ceiling(label.Box.Height * view.Dpi) + 1;
      if (label.Fit == Fit.Unknown)
        label.Fit = g.MeasureText(label.Text, label.Font).Width <= width ? Fit.Whole : Fit.Cut;

      // Glyphs do not grow evenly: at another size a text that fits its box may be somewhat wider than it, which is
      // no reason to shorten it.
      var slack = label.Fit == Fit.Whole ? width / 4 + 4 : 0;
      var left = label.Alignment switch {
        ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => 0,
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => -slack,
        _ => -slack / 2,
      };
      var origin = view.ToDevice(label.Box.Location);
      g.DrawText(
          label.Text, label.Font, color, new(left, 0, width + slack, height), label.Alignment, label.Fit == Fit.Whole ? TextTrimming.None : TextTrimming.Ellipsis,
          Matrix3x2.CreateScale(grown) * Matrix3x2.CreateTranslation(origin.X, origin.Y));
    }
  }

  private void Paint(IGraphics g, in View view, in Shape shape, Rectangle box, Color fill, Color stroke, int width) {
    switch (shape.Kind) {
      case Kind.Rectangle:
        if (box.Width < 1 || box.Height < 1)
          return;
        if (!fill.IsEmpty)
          g.FillRectangle(fill, box);
        if (stroke.IsEmpty)
          return;
        if (shape.Dash == DashStyle.Solid)
          g.DrawRectangle(stroke, box, width);
        else {
          ReadOnlySpan<Point> corners = [box.Location, new(box.Right - 1, box.Y), new(box.Right - 1, box.Bottom - 1), new(box.X, box.Bottom - 1)];
          g.DrawPolygon(stroke, corners, width, shape.Dash);
        }

        return;
      case Kind.Rounded:
        if (box.Width < 1 || box.Height < 1)
          return;
        var radius = Round(shape.Radius * view.Scale);
        if (!fill.IsEmpty)
          g.FillRoundedRectangle(fill, box, radius);
        if (!stroke.IsEmpty)
          g.DrawRoundedRectangle(stroke, box, radius, width);
        return;
      case Kind.Ellipse:
        if (box.Width < 1 || box.Height < 1)
          return;
        if (!fill.IsEmpty)
          g.FillEllipse(fill, box);
        if (!stroke.IsEmpty)
          g.DrawEllipse(stroke, box, width);
        return;
      default:
        var points = _mapped.AsSpan(0, shape.Count);
        for (var i = 0; i < points.Length; ++i) {
          var p = view.ToDevice(_vertices[shape.Start + i]);
          points[i] = new(Round(p.X), Round(p.Y));
        }

        if (shape.Kind == Kind.Bezier) {
          if (!stroke.IsEmpty)
            g.DrawBezier(stroke, points[0], points[1], points[2], points[3], width, shape.Dash);
          return;
        }

        if (shape.Kind == Kind.Line) {
          if (!stroke.IsEmpty)
            g.DrawPolyline(stroke, points, width, shape.Dash);
          return;
        }

        if (!fill.IsEmpty)
          g.FillPolygon(fill, points);
        if (!stroke.IsEmpty)
          g.DrawPolygon(stroke, points, width);
        return;
    }
  }

  /// <summary>The element on top at a point, or <see langword="null"/>; lines count within <paramref name="tolerance"/>.</summary>
  internal DiagramElement? HitTest(PointF at, float tolerance) {
    for (var i = _labelCount - 1; i >= 0; --i)
      if (_labels[i].Element is { } element && _labels[i].Box.Contains(at))
        return element;

    for (var i = _shapeCount - 1; i >= 0; --i) {
      ref readonly var shape = ref _shapes[i];
      if (shape.Element is { } element && this.Covers(shape, at, tolerance))
        return element;
    }

    return null;
  }

  private bool Covers(in Shape shape, PointF at, float tolerance) {
    var reach = tolerance + shape.Width / 2;
    if (!RectangleF.Inflate(shape.Box, reach, reach).Contains(at))
      return false;

    switch (shape.Kind) {
      case Kind.Ellipse: {
        if (shape.Box.Width <= 0 || shape.Box.Height <= 0)
          return false;
        var x = (at.X - shape.Box.X) / shape.Box.Width * 2 - 1;
        var y = (at.Y - shape.Box.Y) / shape.Box.Height * 2 - 1;
        return x * x + y * y <= 1;
      }
      case Kind.Line: {
        var points = _vertices.AsSpan(shape.Start, shape.Count);
        for (var i = 1; i < points.Length; ++i)
          if (Distance(at, points[i - 1], points[i]) <= reach)
            return true;
        return false;
      }
      case Kind.Bezier: {
        var points = _vertices.AsSpan(shape.Start, shape.Count);
        var last = points[0];
        for (var i = 1; i <= _CurveSteps; ++i) {
          var next = Bezier(points[0], points[1], points[2], points[3], i / (float)_CurveSteps);
          if (Distance(at, last, next) <= reach)
            return true;
          last = next;
        }

        return false;
      }
      case Kind.Polygon: {
        var points = _vertices.AsSpan(shape.Start, shape.Count);
        var inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
          if (points[i].Y > at.Y != points[j].Y > at.Y && at.X < (points[j].X - points[i].X) * (at.Y - points[i].Y) / (points[j].Y - points[i].Y) + points[i].X)
            inside = !inside;
        return inside;
      }
      default:
        return shape.Box.Contains(at);
    }
  }

  /// <summary>What the shapes of an element cover, its texts left out; empty when it has none.</summary>
  internal RectangleF BoundsOf(DiagramElement element) {
    var bounds = RectangleF.Empty;
    var any = false;
    for (var i = 0; i < _shapeCount; ++i)
      if (ReferenceEquals(_shapes[i].Element, element)) {
        bounds = any ? RectangleF.Union(bounds, _shapes[i].Box) : _shapes[i].Box;
        any = true;
      }

    return bounds;
  }

  /// <summary>The elements that have shapes, each once.</summary>
  internal IEnumerable<DiagramElement> Elements() {
    var seen = new HashSet<DiagramElement>();
    for (var i = 0; i < _shapeCount; ++i)
      if (_shapes[i].Element is { } element && seen.Add(element))
        yield return element;
  }

  /// <summary>Where the texts of an element, or of the decoration, stand.</summary>
  internal IEnumerable<(string Text, RectangleF Box)> TextsOf(DiagramElement? element) {
    for (var i = 0; i < _labelCount; ++i)
      if (ReferenceEquals(_labels[i].Element, element))
        yield return (_labels[i].Text, _labels[i].Box);
  }

  #endregion

  #region Geometry

  internal static PointF Bezier(PointF a, PointF b, PointF c, PointF d, float t) {
    var u = 1 - t;
    float f = u * u * u, g = 3 * u * u * t, h = 3 * u * t * t, i = t * t * t;
    return new(a.X * f + b.X * g + c.X * h + d.X * i, a.Y * f + b.Y * g + c.Y * h + d.Y * i);
  }

  internal static float Distance(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

  /// <summary>The point <paramref name="length"/> away from <paramref name="from"/> in the direction of <paramref name="to"/>, no farther than halfway.</summary>
  internal static PointF Toward(PointF from, PointF to, float length) {
    var distance = Distance(from, to);
    if (distance <= 0)
      return from;

    var t = Math.Min(0.5f, length / distance);
    return new(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
  }

  private static float Distance(PointF p, PointF a, PointF b) {
    float dx = b.X - a.X, dy = b.Y - a.Y;
    var length = dx * dx + dy * dy;
    var t = length <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / length, 0, 1);
    return Distance(p, new PointF(a.X + dx * t, a.Y + dy * t));
  }

  private static bool IsFinite(RectangleF box) => float.IsFinite(box.X) && float.IsFinite(box.Y) && float.IsFinite(box.Width) && float.IsFinite(box.Height);

  // A long way outside the surface is as good as anywhere; beyond that the backends' integers end.
  private static int Round(float value) => (int)MathF.Round(Math.Clamp(value, -30000, 30000));

  private static Color Fade(Color color, double opacity)
    => opacity >= 1 || color.IsEmpty ? color : Color.FromArgb((int)(color.A * Math.Max(0, opacity)), color);

  private static void Grow<T>(ref T[] array, int count) {
    if (array.Length < count)
      Array.Resize(ref array, Math.Max(count, Math.Max(16, array.Length * 2)));
  }

  #endregion
}
