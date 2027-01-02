using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>A surface on which markers keep their size and face the viewer, wherever their point lies.</summary>
internal interface IMarkerSurface {
  /// <summary>Whether the surface turns shapes at all.</summary>
  bool Turns { get; }

  /// <summary>What is drawn from now on belongs to this point.</summary>
  void Pin(Point point);

  /// <summary>Ends <see cref="Pin"/>.</summary>
  void Unpin();
}

/// <summary>
/// The surface a chart draws on where an area is 3-D (<see cref="ChartScene"/>): shapes of flat renderers become solids as deep
/// as their row, drawn from back to front, lines become ribbons, grids and texts move to the walls and edges they belong to. So
/// no renderer has to know about the depth. One instance serves every frame, and its buffers only grow, so that a frame
/// allocates nothing.
/// </summary>
internal sealed partial class ChartSceneGraphics(ChartScene scene) : IGraphics, IMarkerSurface {
  private enum Mode : byte { Solids, Wall, Beside, Front }

  private enum Kind : byte { Prism, Cylinder, Ribbon, Ellipse, Sphere, Cube, Polygon, Line, Text, Image }

  private struct Item {
    public Kind Kind;
    public int Start, Count, Thickness;
    public Color Fill, Stroke;
    public DashStyle Dash;
    public Rectangle Box;
    public object? Content;
    public Font Font;
    public ContentAlignment Alignment;
    public TextTrimming Trimming;
    public Matrix3x2 Transform;
  }

  private IGraphics _inner = null!;
  private Mode _mode;
  private double _back, _front;
  private bool _level, _pinned;
  private Size _pin;

  private Item[] _solids = [], _flats = [];
  private double[] _keys = [];
  private int[] _order = [], _owners = [];
  private int _solidCount, _flatCount;
  private Point[] _vertices = [], _clipped = [], _screen = [];
  private int _vertexCount;
  private readonly Rectangle[] _clips = new Rectangle[8];
  private int _clipCount;

  /// <summary>Whether rectangles become cylinders.</summary>
  public bool IsRound { get; set; }

  public bool Turns => true;

  private double Near => scene.FromBehind ? _back : _front;

  private double Far => scene.FromBehind ? _front : _back;

  private double Middle => (_back + _front) / 2;

  /// <summary>Shapes from now on are solids from one depth to another, until <see cref="Flush"/>; <paramref name="level"/> where bars lie.</summary>
  public ChartSceneGraphics Solids(IGraphics inner, double back, double front, bool level) {
    (_inner, _mode, _back, _front, _level) = (inner, Mode.Solids, back, front, level);
    _solidCount = _flatCount = _vertexCount = _clipCount = 0;
    this.IsRound = _pinned = false;
    return this;
  }

  /// <summary>Shapes from now on lie on the back wall and go on over the side wall and the floor.</summary>
  public ChartSceneGraphics Wall(IGraphics inner) {
    (_inner, _mode, _back, _front) = (inner, Mode.Wall, scene.FromBehind ? scene.Depth : 0, scene.FromBehind ? 0 : scene.Depth);
    _clipCount = 0;
    return this;
  }

  /// <summary>Shapes from now on stand beside the plot, at an edge of this depth.</summary>
  public ChartSceneGraphics Beside(IGraphics inner, double depth) {
    (_inner, _mode, _back, _front) = (inner, Mode.Beside, depth, depth);
    _clipCount = 0;
    return this;
  }

  /// <summary>Shapes from now on face the viewer; only their middle moves, to this depth.</summary>
  public ChartSceneGraphics Facing(IGraphics inner, double depth) {
    (_inner, _mode, _back, _front) = (inner, Mode.Front, depth, depth);
    _clipCount = 0;
    return this;
  }

  public void Pin(Point point) {
    var at = scene.Project(point.X, point.Y, this.Middle);
    (_pinned, _pin) = (true, new((int)Math.Round(at.X) - point.X, (int)Math.Round(at.Y) - point.Y));
  }

  public void Unpin() => _pinned = false;

  private static Point Whole(PointF point) => new((int)Math.Round(point.X), (int)Math.Round(point.Y));

  /// <summary>Where a flat place shows in the present mode.</summary>
  private Point At(int x, int y) => Whole(_mode == Mode.Beside ? scene.ProjectBeside(x, y, _back) : scene.Project(x, y, _back));

  /// <summary>How far a box that faces the viewer moves.</summary>
  private Rectangle Facing(Rectangle bounds) {
    var middle = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    var at = _mode is Mode.Beside or Mode.Wall ? this.At(middle.X, middle.Y) : Whole(scene.Project(middle.X, middle.Y, this.Middle));
    return new(bounds.X + at.X - middle.X, bounds.Y + at.Y - middle.Y, bounds.Width, bounds.Height);
  }

  private bool IsFacing => _pinned || _mode == Mode.Front;

  private Rectangle Moved(Rectangle bounds) => _pinned ? new(bounds.Location + _pin, bounds.Size) : this.Facing(bounds);

  /// <summary>As <see cref="Moved(Rectangle)"/> for a text, by the corner, side or middle of the box it stands at.</summary>
  private Rectangle Moved(Rectangle bounds, ContentAlignment alignment) {
    var place = new Rectangle(bounds.X + bounds.Width * ((int)alignment % 3) / 2, bounds.Y + bounds.Height * ((int)alignment / 3) / 2, 0, 0);
    var moved = this.Moved(place);
    return new(bounds.X + moved.X - place.X, bounds.Y + moved.Y - place.Y, bounds.Width, bounds.Height);
  }

  private static void Grow<T>(ref T[] buffer, int count) {
    if (buffer.Length < count)
      Array.Resize(ref buffer, Math.Max(count, Math.Max(16, buffer.Length * 2)));
  }

  private int Keep(ReadOnlySpan<Point> points) {
    Grow(ref _vertices, _vertexCount + points.Length);
    points.CopyTo(_vertices.AsSpan(_vertexCount));
    var start = _vertexCount;
    _vertexCount += points.Length;
    return start;
  }

  private void AddSolid(Kind kind, ReadOnlySpan<Point> points, Color fill, int thickness) {
    if (points.Length < 2 || fill.A == 0)
      return;

    Grow(ref _solids, _solidCount + 1);
    Grow(ref _keys, _solidCount + 1);
    Grow(ref _order, _solidCount + 1);
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points)
      (left, top, right, bottom) = (Math.Min(left, p.X), Math.Min(top, p.Y), Math.Max(right, p.X), Math.Max(bottom, p.Y));
    _solids[_solidCount] = new() { Kind = kind, Start = this.Keep(points), Count = points.Length, Fill = fill, Thickness = thickness, Box = Rectangle.FromLTRB(left, top, right, bottom) };
    _order[_solidCount] = _solidCount;
    _keys[_solidCount++] = this.KeyOf((left + right) / 2.0, (top + bottom) / 2.0);
  }

  /// <summary>
  /// The place of a solid in the drawing order of its row: what shows its right side stands before what lies to the right of
  /// it, and so on for the other sides. Bars that stand are told apart by their place across first, bars that lie by the one
  /// down.
  /// </summary>
  private double KeyOf(double x, double y) {
    var across = this.Towards(x, y, 1, 0) >= 0 ? x : 1e5 - x;
    var down = this.Towards(x, y, 0, 1) >= 0 ? y : 1e5 - y;
    return _level ? down * 1e6 + across : across * 1e6 + down;
  }

  /// <summary>Above 0 where a side that looks this way in the flat plot is seen.</summary>
  private double Towards(double x, double y, int nx, int ny) {
    PointF a = scene.Project(x, y, this.Near), b = scene.Project(x + ny * 8, y - nx * 8, this.Near), c = scene.Project(x, y, this.Far);
    // a to b runs along the side, clockwise around the shape as a plot from the front sees it.
    var turn = (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X);
    return scene.FromBehind ? -turn : turn;
  }

  /// <summary>Draws the solids of the row from back to front, then its markers and texts.</summary>
  public void Flush() {
    if (scene.IsLying) {
      // The tops of slices lie above every side.
      this.LyingSides();
      for (var i = 0; i < _solidCount; ++i)
        this.Cap(_solids[i]);
    } else {
      Array.Sort(_keys, _order, 0, _solidCount);
      for (var i = 0; i < _solidCount; ++i) {
        ref readonly var solid = ref _solids[_order[i]];
        switch (solid.Kind) {
          case Kind.Prism:
            this.Sides(solid, false);
            this.Sides(solid, true);
            this.Cap(solid);
            break;
          case Kind.Cylinder:
            this.Cylinder(solid);
            break;
          default:
            this.Ribbon(solid);
            break;
        }
      }
    }

    for (var i = 0; i < _flatCount; ++i)
      this.Flat(ref _flats[i]);
    _solidCount = _flatCount = _vertexCount = 0;
  }

  private ReadOnlySpan<Point> Points(in Item item) => _vertices.AsSpan(item.Start, item.Count);

  private static double Area(ReadOnlySpan<Point> points) {
    var sum = 0d;
    for (var i = 0; i < points.Length; ++i) {
      var (p, q) = (points[i], points[(i + 1) % points.Length]);
      sum += (double)p.X * q.Y - (double)q.X * p.Y;
    }

    return sum;
  }

  /// <summary>The sides of a prism that are seen: first those that look away from the lower edge of the picture, then the ones towards it.</summary>
  private void Sides(in Item solid, bool towards) {
    var points = this.Points(solid);
    var facing = Math.Sign(Area(points)) * (scene.FromBehind ? -1 : 1);
    var outward = Area(points) >= 0 ? 1 : -1;
    Span<Point> quad = stackalloc Point[4];
    for (var i = 0; i < points.Length; ++i) {
      var (p, q) = (points[i], points[(i + 1) % points.Length]);
      if (p == q)
        continue;

      quad[0] = Whole(scene.Project(q.X, q.Y, this.Near));
      quad[1] = Whole(scene.Project(p.X, p.Y, this.Near));
      quad[2] = Whole(scene.Project(p.X, p.Y, this.Far));
      quad[3] = Whole(scene.Project(q.X, q.Y, this.Far));
      double nx = (q.Y - p.Y) * outward, ny = (p.X - q.X) * outward;
      if (Math.Sign(Area(quad)) != facing || ny > 0 != towards)
        continue;

      var shade = scene.Shade(solid.Fill, nx, ny);
      _inner.FillPolygon(shade, quad);
      if (solid.Stroke.IsEmpty) {
        // No seam where the next piece of a curve begins.
        if (!IsCorner(points, (i + 1) % points.Length))
          _inner.DrawLine(shade, quad[0].X, quad[0].Y, quad[3].X, quad[3].Y, 2);
        continue;
      }

      bool begins = IsCorner(points, i), ends = IsCorner(points, (i + 1) % points.Length);
      if (begins && ends) {
        _inner.DrawPolygon(solid.Stroke, quad, solid.Thickness, solid.Dash);
        continue;
      }

      _inner.DrawLine(solid.Stroke, quad[0].X, quad[0].Y, quad[1].X, quad[1].Y, solid.Thickness, solid.Dash);
      _inner.DrawLine(solid.Stroke, quad[2].X, quad[2].Y, quad[3].X, quad[3].Y, solid.Thickness, solid.Dash);
      if (begins)
        _inner.DrawLine(solid.Stroke, quad[1].X, quad[1].Y, quad[2].X, quad[2].Y, solid.Thickness, solid.Dash);
      if (ends)
        _inner.DrawLine(solid.Stroke, quad[0].X, quad[0].Y, quad[3].X, quad[3].Y, solid.Thickness, solid.Dash);
    }
  }

  /// <summary>Whether two sides meet in an edge at a corner; the short pieces of a curve that hardly turn do not.</summary>
  private static bool IsCorner(ReadOnlySpan<Point> points, int index) {
    const int curve = 20;
    Point a = points[(index + points.Length - 1) % points.Length], b = points[index], c = points[(index + 1) % points.Length];
    double x1 = b.X - a.X, y1 = b.Y - a.Y, x2 = c.X - b.X, y2 = c.Y - b.Y, one = Math.Sqrt(x1 * x1 + y1 * y1), other = Math.Sqrt(x2 * x2 + y2 * y2);
    return one > curve || other > curve || x1 * x2 + y1 * y2 < 0.7 * one * other;
  }

  /// <summary>The sides of slices that are seen, from the far end of the picture to the near one: through a hole the wall beyond it shows.</summary>
  private void LyingSides() {
    Grow(ref _keys, _vertexCount);
    Grow(ref _order, _vertexCount);
    Grow(ref _owners, _vertexCount);
    var near = this.Towards(0, 0, 0, 1) >= 0 ? 1 : -1;
    var count = 0;
    for (var s = 0; s < _solidCount; ++s) {
      var points = this.Points(_solids[s]);
      var outward = Area(points) >= 0 ? near : -near;
      for (var i = 0; i < points.Length; ++i) {
        var (p, q) = (points[i], points[(i + 1) % points.Length]);
        if ((p.X - q.X) * outward <= 0)
          continue;

        _owners[_solids[s].Start + i] = s;
        _keys[count] = (p.Y + q.Y) * near;
        _order[count++] = _solids[s].Start + i;
      }
    }

    Array.Sort(_keys, _order, 0, count);
    Span<Point> quad = stackalloc Point[4];
    for (var i = 0; i < count; ++i) {
      ref readonly var solid = ref _solids[_owners[_order[i]]];
      var points = this.Points(solid);
      var index = _order[i] - solid.Start;
      var (p, q) = (points[index], points[(index + 1) % points.Length]);
      quad[0] = Whole(scene.Project(q.X, q.Y, this.Near));
      quad[1] = Whole(scene.Project(p.X, p.Y, this.Near));
      quad[2] = Whole(scene.Project(p.X, p.Y, this.Far));
      quad[3] = Whole(scene.Project(q.X, q.Y, this.Far));
      // The pieces of a curve are too short to tell which way each looks; the turn from the far side to the near one shades it.
      var outward = Area(points) >= 0 ? 1 : -1;
      _inner.FillPolygon(scene.Light == ChartLightStyle.Simplistic ? ChartRenderer.Darken(solid.Fill, 0.2f) : scene.Shade(solid.Fill, (q.Y - p.Y) * outward, (p.X - q.X) * outward), quad);
      if (!solid.Stroke.IsEmpty) {
        _inner.DrawLine(solid.Stroke, quad[2].X, quad[2].Y, quad[3].X, quad[3].Y, solid.Thickness, solid.Dash);
        if (index == 0 || index == points.Length - 1)
          _inner.DrawPolygon(solid.Stroke, quad, solid.Thickness, solid.Dash);
      }
    }
  }

  private void Cap(in Item solid) {
    var points = this.Points(solid);
    Grow(ref _screen, points.Length);
    for (var i = 0; i < points.Length; ++i)
      _screen[i] = Whole(scene.Project(points[i].X, points[i].Y, this.Near));
    var cap = _screen.AsSpan(0, points.Length);
    _inner.FillPolygon(scene.Shade(solid.Fill, 0, 0), cap);
    if (!solid.Stroke.IsEmpty)
      _inner.DrawPolygon(solid.Stroke, cap, solid.Thickness, solid.Dash);
  }

  private void Ribbon(in Item line) {
    var points = this.Points(line);
    Span<Point> quad = stackalloc Point[4];
    var (p, q) = (points[0], points[1]);
    quad[0] = Whole(scene.Project(p.X, p.Y, this.Near));
    quad[1] = Whole(scene.Project(q.X, q.Y, this.Near));
    quad[2] = Whole(scene.Project(q.X, q.Y, this.Far));
    quad[3] = Whole(scene.Project(p.X, p.Y, this.Far));
    double nx = q.Y - p.Y, ny = p.X - q.X;
    if (this.Towards(p.X, p.Y, Math.Sign(nx), Math.Sign(ny)) < 0)
      (nx, ny) = (-nx, -ny);
    var color = scene.Shade(line.Fill, nx, ny);
    _inner.FillPolygon(color, quad);
    // No seam where the next piece begins or the one before ends.
    _inner.DrawLine(color, quad[0].X, quad[0].Y, quad[3].X, quad[3].Y, 2);
    _inner.DrawLine(color, quad[1].X, quad[1].Y, quad[2].X, quad[2].Y, 2);
    var edge = ChartRenderer.Darken(line.Fill, 0.4f);
    _inner.DrawLine(edge, quad[0].X, quad[0].Y, quad[1].X, quad[1].Y);
    _inner.DrawLine(edge, quad[3].X, quad[3].Y, quad[2].X, quad[2].Y);
  }

  private const int _Facets = 32;

  /// <summary>A cylinder as wide as its box and as deep as the row.</summary>
  private void Cylinder(in Item solid) {
    var box = solid.Box;
    double radius = (_level ? box.Height : box.Width) / 2.0, deep = (_front - _back) / 2;
    Span<Point> one = stackalloc Point[_Facets], other = stackalloc Point[_Facets], quad = stackalloc Point[4];
    for (var i = 0; i < _Facets; ++i) {
      var (sin, cos) = Math.SinCos(2 * Math.PI * i / _Facets);
      var z = this.Middle + deep * sin;
      if (_level) {
        one[i] = Whole(scene.Project(box.Right, box.Top + radius + radius * cos, z));
        other[i] = Whole(scene.Project(box.Left, box.Top + radius + radius * cos, z));
      } else {
        one[i] = Whole(scene.Project(box.Left + radius + radius * cos, box.Top, z));
        other[i] = Whole(scene.Project(box.Left + radius + radius * cos, box.Bottom, z));
      }
    }

    // Everything turned to the viewer runs clockwise.
    var seen = (_level ? this.Towards(box.Right, box.Top, 1, 0) : this.Towards(box.Left, box.Top, 0, -1)) >= 0;
    for (var i = 0; i < _Facets; ++i) {
      var next = (i + 1) % _Facets;
      (quad[0], quad[1], quad[2], quad[3]) = (one[next], one[i], other[i], other[next]);
      if (Area(quad) <= 0)
        continue;

      // Each reaches under the next one, so that no seam shows.
      var further = (next + 1) % _Facets;
      (quad[0], quad[1], quad[2], quad[3]) = (one[further], one[next], other[next], other[further]);
      if (Area(quad) > 0)
        next = further;
      (quad[0], quad[1], quad[2], quad[3]) = (one[next], one[i], other[i], other[next]);

      // Lit a third of the way across, as flat cylinders are.
      var across = Math.Cos(2 * Math.PI * (i + 0.5) / _Facets);
      var light = scene.Light == ChartLightStyle.None ? 0 : (float)(0.3 - Math.Abs(across + 0.35) / (across < -0.35 ? 0.65 : 1.35) * 0.6);
      _inner.FillPolygon(light >= 0 ? ChartRenderer.Lighten(solid.Fill, light) : ChartRenderer.Darken(solid.Fill, -light), quad);
    }

    var end = seen ? one : other;
    _inner.FillPolygon(_level ? scene.Shade(solid.Fill, 1, 0) : scene.Shade(solid.Fill, 0, -1), end);
    if (!solid.Stroke.IsEmpty)
      _inner.DrawPolygon(solid.Stroke, end, solid.Thickness, solid.Dash);
  }

  #region Flat things

  private ref Item AddFlat(Kind kind) {
    Grow(ref _flats, _flatCount + 1);
    ref var item = ref _flats[_flatCount++];
    item = new() { Kind = kind };
    return ref item;
  }

  private void Flat(ref Item item) {
    switch (item.Kind) {
      case Kind.Ellipse:
        if (!item.Fill.IsEmpty)
          _inner.FillEllipse(item.Fill, item.Box);
        else
          _inner.DrawEllipse(item.Stroke, item.Box, item.Thickness);
        break;
      case Kind.Sphere:
        this.Sphere(item);
        break;
      case Kind.Cube:
        // As deep as it is wide, around the middle of the row.
        var (back, front, middle) = (_back, _front, this.Middle);
        var half = item.Box.Width * scene.FlatPerPixel / 2;
        (_back, _front) = (middle - half, middle + half);
        this.Sides(item, false);
        this.Sides(item, true);
        this.Cap(item);
        (_back, _front) = (back, front);
        break;
      case Kind.Polygon:
        if (!item.Fill.IsEmpty)
          _inner.FillPolygon(item.Fill, this.Points(item));
        else
          _inner.DrawPolygon(item.Stroke, this.Points(item), item.Thickness, item.Dash);
        break;
      case Kind.Line:
        _inner.DrawPolyline(item.Stroke, this.Points(item), item.Thickness, item.Dash);
        break;
      case Kind.Image:
        _inner.DrawImage((IImage)item.Content!, item.Box);
        break;
      default:
        if (item.Transform.IsIdentity)
          _inner.DrawText((string)item.Content!, item.Font, item.Stroke, item.Box, item.Alignment, item.Trimming);
        else
          _inner.DrawText((string)item.Content!, item.Font, item.Stroke, item.Box, item.Alignment, item.Trimming, item.Transform);
        break;
    }

    item.Content = null;
  }

  private const int _Rings = 12;

  /// <summary>A round marker as a ball: lighter from its rim to the point next to the viewer.</summary>
  private void Sphere(in Item item) {
    var box = item.Box;
    _inner.FillEllipse(item.Fill, box);
    double radius = box.Width / 2.0, x = box.X + radius, y = box.Y + radius;
    double nearX = scene.Project(item.Start, item.Count, this.Middle + radius * scene.FlatPerPixel).X - scene.Project(item.Start, item.Count, this.Middle).X;
    double nearY = scene.Project(item.Start, item.Count, this.Middle + radius * scene.FlatPerPixel).Y - scene.Project(item.Start, item.Count, this.Middle).Y;
    var rings = Math.Min(_Rings, (int)radius);
    var before = 0d;
    for (var i = 1; i <= rings; ++i) {
      // Every ring lies on the ones before it, so it adds only what is missing of its own white.
      var part = i / (double)(rings + 1);
      var white = 0.7 * part * part;
      var added = (white - before) / (1 - before);
      before = white;
      var r = radius * (1 - part);
      _inner.FillEllipse(Color.FromArgb((int)Math.Round(added * item.Fill.A), Color.White), Rectangle.FromLTRB(
        (int)Math.Round(x + nearX * part - r), (int)Math.Round(y + nearY * part - r), (int)Math.Round(x + nearX * part + r), (int)Math.Round(y + nearY * part + r)));
    }
  }

  /// <summary>Points that face the viewer, moved with their middle or their marker.</summary>
  private ReadOnlySpan<Point> Moved(ReadOnlySpan<Point> points) {
    var by = _pin;
    if (!_pinned) {
      int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
      foreach (var p in points)
        (left, top, right, bottom) = (Math.Min(left, p.X), Math.Min(top, p.Y), Math.Max(right, p.X), Math.Max(bottom, p.Y));
      var box = Rectangle.FromLTRB(left, top, right, bottom);
      var moved = this.Facing(box);
      by = new(moved.X - box.X, moved.Y - box.Y);
    }

    Grow(ref _screen, points.Length);
    for (var i = 0; i < points.Length; ++i)
      _screen[i] = points[i] + by;
    return _screen.AsSpan(0, points.Length);
  }

  private ReadOnlySpan<Point> Projected(ReadOnlySpan<Point> points) {
    Grow(ref _screen, points.Length);
    for (var i = 0; i < points.Length; ++i)
      _screen[i] = this.At(points[i].X, points[i].Y);
    return _screen.AsSpan(0, points.Length);
  }

  /// <summary>Whether a shape is kept for <see cref="Flush"/> or drawn at once.</summary>
  private bool Keeps => _mode == Mode.Solids;

  #endregion

  #region Clipping

  private Rectangle Clip {
    get {
      var clip = new Rectangle(-0x100000, -0x100000, 0x200000, 0x200000);
      for (var i = 0; i < Math.Min(_clipCount, _clips.Length); ++i)
        clip.Intersect(_clips[i]);
      return clip;
    }
  }

  /// <summary>The part of a polygon within the clip, by one edge of it after the other.</summary>
  private ReadOnlySpan<Point> Clipped(ReadOnlySpan<Point> points) {
    if (_clipCount == 0)
      return points;

    var clip = this.Clip;
    Grow(ref _clipped, points.Length * 2 + 16);
    Grow(ref _screen, points.Length * 2 + 16);
    var (from, to) = (_clipped, _screen);
    points.CopyTo(from);
    var count = points.Length;
    for (var side = 0; side < 4 && count > 0; ++side) {
      var kept = 0;
      for (var i = 0; i < count; ++i) {
        var (p, q) = (from[i], from[(i + 1) % count]);
        double a = Inside(p, side), b = Inside(q, side);
        if (a >= 0)
          to[kept++] = p;
        if (a >= 0 != b >= 0 && kept < to.Length)
          to[kept++] = new((int)Math.Round(p.X + (q.X - p.X) * (a / (a - b))), (int)Math.Round(p.Y + (q.Y - p.Y) * (a / (a - b))));
      }

      count = kept;
      (from, to) = (to, from);
    }

    // Two edges, so an even number of swaps: the result is where it began.
    return from.AsSpan(0, count);

    double Inside(Point p, int side) => side switch { 0 => p.X - clip.Left, 1 => clip.Right - p.X, 2 => p.Y - clip.Top, _ => clip.Bottom - p.Y };
  }

  private void AddRibbon(Color color, Point p, Point q) {
    if (_clipCount > 0) {
      var clip = this.Clip;
      double from = 0, to = 1;
      if (!Cut(p.X - clip.Left, q.X - p.X) || !Cut(clip.Right - p.X, p.X - q.X) || !Cut(p.Y - clip.Top, q.Y - p.Y) || !Cut(clip.Bottom - p.Y, p.Y - q.Y))
        return;

      (p, q) = (new((int)Math.Round(p.X + (q.X - p.X) * from), (int)Math.Round(p.Y + (q.Y - p.Y) * from)), new((int)Math.Round(p.X + (q.X - p.X) * to), (int)Math.Round(p.Y + (q.Y - p.Y) * to)));

      bool Cut(double room, double way) {
        if (way == 0)
          return room >= 0;
        var at = -room / way;
        if (way > 0)
          from = Math.Max(from, at);
        else
          to = Math.Min(to, at);
        return from <= to;
      }
    }

    if (p != q)
      this.AddSolid(Kind.Ribbon, [p, q], color, 1);
  }

  public void PushClip(Rectangle bounds) {
    if (_clipCount < _clips.Length)
      _clips[_clipCount] = bounds;
    ++_clipCount;
  }

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) => this.PushClip(Clips.Bounds(points));

  public void PopClip() => --_clipCount;

  #endregion

  #region Shapes

  public double DeviceScale => _inner.DeviceScale;

  public void FillRectangle(Color color, Rectangle bounds) {
    ReadOnlySpan<Point> corners = [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)];
    if (_pinned && this.Keeps) {
      // It keeps its size, however small the plot has become.
      var grown = Rectangle.Inflate(bounds, Grown(bounds.Width), Grown(bounds.Height));
      var start = this.Keep([grown.Location, new(grown.Right, grown.Top), new(grown.Right, grown.Bottom), new(grown.Left, grown.Bottom)]);
      ref var item = ref this.AddFlat(Kind.Cube);
      (item.Fill, item.Start, item.Count, item.Box) = (color, start, corners.Length, bounds);
      return;
    }

    if (this.IsFacing) {
      this.FillPolygon(color, corners);
      return;
    }

    if (_clipCount > 0)
      bounds.Intersect(this.Clip);
    if (bounds.Width < 0 || bounds.Height < 0 || bounds is { Width: 0, Height: 0 })
      return;

    corners = [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)];
    if (this.Keeps) {
      this.AddSolid(this.IsRound ? Kind.Cylinder : Kind.Prism, corners, color, 1);
      return;
    }

    _inner.FillPolygon(color, this.Projected(corners));
    if (_mode != Mode.Wall)
      return;

    // A band across the whole plot goes on over the side wall, one down to the bottom over the floor.
    var plot = scene.Plot;
    var side = scene.WallAtLeft ? plot.Left : plot.Right;
    if (bounds.Left <= side && side <= bounds.Right)
      this.Fold(color, new(side, bounds.Top), new(side, bounds.Bottom));
    if (scene.HasFloor && bounds.Bottom >= plot.Bottom)
      this.Fold(color, new(bounds.Left, plot.Bottom), new(bounds.Right, plot.Bottom));
  }

  private int Grown(int size) => (int)Math.Round(size * (scene.FlatPerPixel - 1) / 2);

  private void Fold(Color color, Point p, Point q) {
    if (color.A == 0 || p == q)
      return;

    ReadOnlySpan<Point> quad = [
      Whole(scene.Project(p.X, p.Y, _back)), Whole(scene.Project(q.X, q.Y, _back)),
      Whole(scene.Project(q.X, q.Y, _front)), Whole(scene.Project(p.X, p.Y, _front)),
    ];
    _inner.FillPolygon(color, quad);
  }

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) {
    // The line around a square marker runs along every edge of the cube.
    if (_pinned && this.Keeps && _flatCount > 0 && _flats[_flatCount - 1] is { Kind: Kind.Cube } cube && cube.Box == bounds) {
      (_flats[_flatCount - 1].Stroke, _flats[_flatCount - 1].Thickness) = (color, thickness);
      return;
    }

    this.DrawPolygon(color, [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)], thickness);
  }

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) {
    if (this.IsFacing) {
      if (this.Keeps) {
        var start = this.Keep(this.Moved(points));
        ref var item = ref this.AddFlat(Kind.Polygon);
        (item.Fill, item.Start, item.Count) = (color, start, points.Length);
      } else
        _inner.FillPolygon(color, this.Moved(points));
      return;
    }

    if (this.Keeps)
      this.AddSolid(Kind.Prism, this.Clipped(points), color, 1);
    else
      _inner.FillPolygon(color, this.Projected(points));
  }

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (this.IsFacing) {
      if (this.Keeps) {
        var start = this.Keep(this.Moved(points));
        ref var item = ref this.AddFlat(Kind.Polygon);
        (item.Stroke, item.Start, item.Count, item.Thickness, item.Dash) = (color, start, points.Length, thickness, dashStyle);
      } else
        _inner.DrawPolygon(color, this.Moved(points), thickness, dashStyle);
      return;
    }

    if (!this.Keeps) {
      _inner.DrawPolygon(color, this.Projected(points), thickness, dashStyle);
      return;
    }

    // The line around a shape is drawn after it: it runs along every edge of the solid.
    if (_solidCount > 0)
      (_solids[_solidCount - 1].Stroke, _solids[_solidCount - 1].Thickness, _solids[_solidCount - 1].Dash) = (color, thickness, dashStyle);
  }

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.DrawLine(color, x1, y1, x2, y2, thickness, DashStyle.Solid);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    if (this.IsFacing || this.Keeps) {
      this.DrawPolyline(color, ends, thickness, dashStyle);
      return;
    }

    Point a = this.At(x1, y1), b = this.At(x2, y2);
    _inner.DrawLine(color, a.X, a.Y, b.X, b.Y, thickness, dashStyle);
    if (_mode != Mode.Wall)
      return;

    var plot = scene.Plot;
    var side = scene.WallAtLeft ? plot.Left : plot.Right;
    if (y1 == y2 && Math.Min(x1, x2) <= side && side <= Math.Max(x1, x2) + 1)
      Along(side, y1);
    if (scene.HasFloor && x1 == x2 && Math.Max(y1, y2) >= plot.Bottom - 1)
      Along(x1, plot.Bottom);

    void Along(int x, int y) {
      Point back = Whole(scene.Project(x, y, _back)), front = Whole(scene.Project(x, y, _front));
      _inner.DrawLine(color, back.X, back.Y, front.X, front.Y, thickness, dashStyle);
    }
  }

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (this.IsFacing) {
      if (this.Keeps) {
        var start = this.Keep(this.Moved(points));
        ref var item = ref this.AddFlat(Kind.Line);
        (item.Stroke, item.Start, item.Count, item.Thickness, item.Dash) = (color, start, points.Length, thickness, dashStyle);
      } else
        _inner.DrawPolyline(color, this.Moved(points), thickness, dashStyle);
    } else if (!this.Keeps)
      _inner.DrawPolyline(color, this.Projected(points), thickness, dashStyle);
    else if (scene.IsLying) {
      // A line from a slice to its label lies on top.
      Grow(ref _screen, points.Length);
      for (var i = 0; i < points.Length; ++i)
        _screen[i] = Whole(scene.Project(points[i].X, points[i].Y, this.Near));
      var start = this.Keep(_screen.AsSpan(0, points.Length));
      ref var item = ref this.AddFlat(Kind.Line);
      (item.Stroke, item.Start, item.Count, item.Thickness, item.Dash) = (color, start, points.Length, thickness, dashStyle);
    } else
      for (var i = 1; i < points.Length; ++i)
        this.AddRibbon(color, points[i - 1], points[i]);
  }

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    const int steps = 12;
    Span<Point> points = stackalloc Point[steps + 1];
    for (var i = 0; i <= steps; ++i) {
      double t = i / (double)steps, u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
      points[i] = new((int)Math.Round(a * start.X + b * control1.X + c * control2.X + d * end.X), (int)Math.Round(a * start.Y + b * control1.Y + c * control2.Y + d * end.Y));
    }

    this.DrawPolyline(color, points, thickness, dashStyle);
  }

  public void FillEllipse(Color color, Rectangle bounds) {
    var middle = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    bounds = this.Moved(bounds);
    if (!this.Keeps) {
      _inner.FillEllipse(color, bounds);
      return;
    }

    ref var item = ref this.AddFlat(scene.IsLying || bounds.Width != bounds.Height ? Kind.Ellipse : Kind.Sphere);
    // Markers and bubbles are the circles of a row. A sphere keeps the flat place of its middle.
    (item.Fill, item.Box, item.Start, item.Count) = (color, bounds, middle.X, middle.Y);
  }

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    bounds = this.Moved(bounds);
    if (!this.Keeps) {
      _inner.DrawEllipse(color, bounds, thickness);
      return;
    }

    ref var item = ref this.AddFlat(Kind.Ellipse);
    (item.Stroke, item.Box, item.Thickness) = (color, bounds, thickness);
  }

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.FillRectangle(color, bounds);

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => this.DrawRectangle(color, bounds, thickness);

  /// <summary>A solid has one colour: the one in the middle.</summary>
  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
    => this.FillRectangle(Color.FromArgb((start.A + end.A) / 2, (start.R + end.R) / 2, (start.G + end.G) / 2, (start.B + end.B) / 2), bounds);

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    var start = 0;
    foreach (var length in figureLengths) {
      this.FillPolygon(color, points.Slice(start, length));
      start += length;
    }
  }

  /// <summary>A pattern in the colour of its middle; one that only shades what is there is left out, as sides are shaded anyway.</summary>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    var middle = Color.FromArgb(pattern.Argb[pattern.Height / 2 * pattern.Width + pattern.Width / 2]);
    if (middle.A >= 128)
      this.FillPath(middle, points, figureLengths, fillMode);
  }

  /// <summary>Solids throw no flat shadow.</summary>
  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color) { }

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
    => this.DrawText(text, font, color, bounds, alignment, TextTrimming.None);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
    => this.Text(text, font, color, this.Moved(bounds, alignment), alignment, trimming, Matrix3x2.Identity);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
    // Turned around its middle: the transform goes along.
    var middle = Vector2.Transform(new(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f), transform);
    var flat = new Rectangle((int)MathF.Round(middle.X), (int)MathF.Round(middle.Y), 0, 0);
    var moved = this.Moved(flat);
    this.Text(text, font, color, bounds, alignment, trimming, transform * Matrix3x2.CreateTranslation(moved.X - flat.X, moved.Y - flat.Y));
  }

  private void Text(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
    if (!this.Keeps) {
      if (transform.IsIdentity)
        _inner.DrawText(text, font, color, bounds, alignment, trimming);
      else
        _inner.DrawText(text, font, color, bounds, alignment, trimming, transform);
      return;
    }

    ref var item = ref this.AddFlat(Kind.Text);
    (item.Content, item.Font, item.Stroke, item.Box, item.Alignment, item.Trimming, item.Transform) = (text, font, color, bounds, alignment, trimming, transform);
  }

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) => _inner.DrawTextRotated(text, font, color, this.Moved(bounds), clockwise);

  public Size MeasureText(string text, Font font) => _inner.MeasureText(text, font);

  public string Ellipsize(string text, Font font, int maxWidth) => _inner.Ellipsize(text, font, maxWidth);

  public void DrawImage(IImage image, Rectangle bounds) {
    bounds = this.Moved(bounds);
    if (!this.Keeps) {
      _inner.DrawImage(image, bounds);
      return;
    }

    ref var item = ref this.AddFlat(Kind.Image);
    (item.Content, item.Box) = (image, bounds);
  }

  #endregion
}
