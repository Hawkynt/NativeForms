using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.CustomLineCap</c>: a figure at the end of a line, filled in the pen's colour or
/// stroked. Its y axis runs on in the line's direction from the line's end at the origin, and it grows with the pen's width.
/// </summary>
/// <remarks>As in GDI+ a cap with both figures shows only the stroked one.</remarks>
public class CustomLineCap : ICloneable, IDisposable {
  private PointF[] _points = [];
  private byte[] _types = [];
  private bool _fills;
  private LineCap _baseCap;
  private LineCap _strokeStart;
  private LineCap _strokeEnd;

  private protected CustomLineCap() { }

  /// <summary>A cap of a figure to fill or one to stroke.</summary>
  public CustomLineCap(GraphicsPath? fillPath, GraphicsPath? strokePath) : this(fillPath, strokePath, LineCap.Flat) { }

  /// <summary>A cap of a figure to fill or one to stroke; <paramref name="baseCap"/> is kept for imported code, the line ends flat.</summary>
  public CustomLineCap(GraphicsPath? fillPath, GraphicsPath? strokePath, LineCap baseCap) : this(fillPath, strokePath, baseCap, 0) { }

  /// <summary>A cap of a figure to fill or one to stroke, under which the line ends <paramref name="baseInset"/> pen widths early.</summary>
  /// <exception cref="ArgumentException">There is neither figure.</exception>
  /// <exception cref="NotImplementedException">The figure to fill is open or does not meet the line, the y axis below zero.</exception>
  public CustomLineCap(GraphicsPath? fillPath, GraphicsPath? strokePath, LineCap baseCap, float baseInset) {
    if (fillPath is null && strokePath is null)
      throw new ArgumentException("Parameter is not valid.");

    if (fillPath is not null)
      this.SetFigure(fillPath.RawPoints, fillPath.RawTypes, true);
    if (strokePath is not null)
      this.SetFigure(strokePath.RawPoints, strokePath.RawTypes, false);
    _baseCap = baseCap <= LineCap.Triangle ? baseCap : LineCap.Flat;
    this.BaseInset = baseInset;
  }

  /// <summary>How the line under the cap ends: kept for imported code, as GDI+ keeps it; the line ends flat.</summary>
  /// <exception cref="ArgumentException">It is an anchor.</exception>
  public LineCap BaseCap {
    get => _baseCap;
    set => _baseCap = Simple(value);
  }

  /// <summary>How far before its end, in pen widths, the line stops.</summary>
  public float BaseInset { get; set; }

  /// <summary>How the corners of a stroked figure join.</summary>
  public LineJoin StrokeJoin { get; set; }

  /// <summary>How much larger than the pen's width the cap's unit is.</summary>
  public float WidthScale { get; set; } = 1;

  /// <summary>Sets how a stroked figure's own ends look.</summary>
  /// <exception cref="ArgumentException">One is an anchor.</exception>
  public void SetStrokeCaps(LineCap startCap, LineCap endCap) => (_strokeStart, _strokeEnd) = (Simple(startCap), Simple(endCap));

  /// <summary>Gets how a stroked figure's own ends look.</summary>
  public void GetStrokeCaps(out LineCap startCap, out LineCap endCap) => (startCap, endCap) = (_strokeStart, _strokeEnd);

  private static LineCap Simple(LineCap cap) => cap is >= LineCap.Flat and <= LineCap.Triangle ? cap : throw new ArgumentException("Parameter is not valid.");

  /// <inheritdoc/>
  public object Clone() => this.Copy();

  // The points and types are never changed in place, so a copy shares them.
  internal CustomLineCap Copy() => (CustomLineCap)this.MemberwiseClone();

  /// <summary>Does nothing: the cap holds no native resource.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Does nothing: the cap holds no native resource.</summary>
  protected virtual void Dispose(bool disposing) { }

  // ---- the figure ---------------------------------------------------------------------------------

  /// <summary>How far below the line's end the figure crosses the line.</summary>
  internal float Length { get; private set; }

  private protected void SetFigure(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types, bool fills) {
    var length = Reach(points, types);
    if (fills && length <= 0)
      throw new NotImplementedException("Not implemented.");

    (_points, _types, _fills, this.Length) = (points.ToArray(), types.ToArray(), fills, length);
  }

  /// <summary>How deep the edges between the points cross the y axis below zero; 0 when none does.</summary>
  private static float Reach(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types) {
    if (points.Length < 2)
      return 0;

    var reach = 0f;
    var from = (types[^1] & (byte)PathPointType.CloseSubpath) != 0 ? points[^1] : points[0];
    foreach (var to in points) {
      if (from.X != to.X && MathF.Min(from.X, to.X) <= 0 && MathF.Max(from.X, to.X) >= 0)
        reach = MathF.Max(reach, -(from.Y - (from.X * (to.Y - from.Y) / (to.X - from.X))));
      else if (from.X == 0 && to.X == 0)
        reach = MathF.Max(reach, -MathF.Min(from.Y, to.Y));
      from = to;
    }

    return reach;
  }

  /// <summary>How large the cap's unit is under a pen <paramref name="width"/> wide, at least <paramref name="least"/>.</summary>
  internal float Scale(float width, float least) => MathF.Max(width * this.WidthScale, least);

  /// <summary>How far from the line's end the cap may reach.</summary>
  internal float Extent(float width) {
    var scale = this.Scale(width, _fills ? 1 : 0);
    if (_fills) {
      var reach2 = 0f;
      foreach (var p in _points)
        reach2 = MathF.Max(reach2, (p.X * p.X) + (p.Y * p.Y));
      return scale * MathF.Sqrt(reach2);
    }

    var (x, y) = (0f, 0f);
    foreach (var p in _points)
      (x, y) = (MathF.Max(x, MathF.Abs(p.X)), MathF.Max(y, MathF.Abs(p.Y)));
    var stroke = MathF.Max(1, scale) * (this.StrokeJoin is LineJoin.Miter or LineJoin.MiterClipped ? _MiterLimit : 0.5f);
    (x, y) = ((x * scale) + stroke, (y * scale) + stroke);
    return MathF.Sqrt((x * x) + (y * y));
  }

  private const float _MiterLimit = 10;

  /// <summary>Adds the cap's outline where a line ends at <paramref name="end"/>, running in <paramref name="direction"/>.</summary>
  internal void AddTo(List<PointF> points, List<byte> types, PointF end, PointF direction, float width) {
    // A filled figure's unit is never below two, a stroked one's line never thinner than one.
    var scale = this.Scale(width, _fills ? 2 : 0);
    PointF Place(PointF p) => new(end.X + (scale * ((direction.Y * p.X) + (direction.X * p.Y))), end.Y + (scale * ((direction.Y * p.Y) - (direction.X * p.X))));
    if (_fills) {
      foreach (var p in _points)
        points.Add(Place(p));
      types.AddRange(_types);
      return;
    }

    var placed = new PointF[_points.Length];
    for (var i = 0; i < placed.Length; ++i)
      placed[i] = Place(_points[i]);
    var flat = new FlatPath(placed, _types, Affine.Identity, BezierFlattener.DefaultFlatness);
    var stroke = new Stroke(new(MathF.Max(1, scale), _strokeStart, _strokeEnd, this.StrokeJoin, _MiterLimit), points, types);
    for (var i = 0; i < flat.FigureCount; ++i) {
      var (start, count, closed) = flat.Figure(i);
      stroke.Add(flat.Points.Slice(start, count), closed);
    }
  }

  // ---- the predefined anchors -----------------------------------------------------------------------

  private static CustomLineCap Anchor(float inset, params ReadOnlySpan<PointF> polygon) {
    using var path = new GraphicsPath();
    path.AddPolygon(polygon);
    return new(path, null, LineCap.Flat, inset);
  }

  private static CustomLineCap RoundOne() {
    using var path = new GraphicsPath();
    path.AddEllipse(-1, -1, 2, 2);
    return new(path, null);
  }

  private const float _HalfSquare = 0.70710678f;
  private const float _ArrowHeight = 1.7320508f;

  private static readonly CustomLineCap _Square = Anchor(0, new(-_HalfSquare, -_HalfSquare), new(_HalfSquare, -_HalfSquare), new(_HalfSquare, _HalfSquare), new(-_HalfSquare, _HalfSquare));
  private static readonly CustomLineCap _Round = RoundOne();
  private static readonly CustomLineCap _Diamond = Anchor(0, new(0, 1), new(-1, 0), new(0, -1), new(1, 0));
  private static readonly CustomLineCap _Arrow = Anchor(1, new(0, 0), new(-1, -_ArrowHeight), new(1, -_ArrowHeight));

  /// <summary>The figure of a predefined anchor, or <see langword="null"/> for a cap that is none.</summary>
  internal static CustomLineCap? Of(LineCap cap) => cap switch {
    LineCap.SquareAnchor => _Square,
    LineCap.RoundAnchor => _Round,
    LineCap.DiamondAnchor => _Diamond,
    LineCap.ArrowAnchor => _Arrow,
    _ => null,
  };
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.AdjustableArrowCap</c>: an arrow head, <see cref="Width"/> by <see cref="Height"/> pen widths large.</summary>
public sealed class AdjustableArrowCap : CustomLineCap {
  private float _width;
  private float _height;
  private float _middleInset;
  private bool _filled;

  /// <summary>A filled arrow head.</summary>
  public AdjustableArrowCap(float width, float height) : this(width, height, true) { }

  /// <summary>An arrow head, filled or of two lines.</summary>
  public AdjustableArrowCap(float width, float height, bool isFilled) {
    (_width, _height, _filled) = (width, height, isFilled);
    this.Update();
  }

  /// <summary>The height in pen widths.</summary>
  public float Height {
    get => _height;
    set {
      _height = value;
      this.Update();
    }
  }

  /// <summary>The width in pen widths.</summary>
  public float Width {
    get => _width;
    set {
      _width = value;
      this.Update();
    }
  }

  /// <summary>How far, in pen widths, the middle of the arrow's back lies inside it.</summary>
  public float MiddleInset {
    get => _middleInset;
    set {
      _middleInset = value;
      this.Update();
    }
  }

  /// <summary>Whether it is filled.</summary>
  public bool Filled {
    get => _filled;
    set {
      _filled = value;
      this.Update();
    }
  }

  private void Update() {
    this.BaseCap = LineCap.Triangle;
    this.BaseInset = _width == 0 ? 0 : _height / _width;
    const byte Line = (byte)PathPointType.Line, Close = (byte)PathPointType.CloseSubpath;
    ReadOnlySpan<PointF> points = [new(_width / 2, -_height), new(0, 0), new(-_width / 2, -_height), new(0, _middleInset - _height)];
    ReadOnlySpan<byte> types = !_filled ? [0, Line, Line] : _middleInset == 0 ? [0, Line, Line | Close] : [0, Line, Line, Line | Close];
    try {
      this.SetFigure(points[..types.Length], types, _filled);
    } catch (NotImplementedException) {
      // GDI+ too takes a height that is not positive, and draws no arrow of it.
      this.SetFigure([], [], false);
    }
  }
}
