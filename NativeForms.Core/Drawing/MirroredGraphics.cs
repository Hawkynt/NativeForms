using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The surface a control with <c>RightToLeftLayout</c> paints through while it is mirrored: every
/// coordinate is reflected across the control's width before it reaches the backend's surface, so
/// geometry computed left to right lands right to left. Text stays readable — its box is reflected and
/// its alignment swaps sides, the glyphs are not flipped — and images keep their orientation. One
/// instance shared by every control (painting runs on the UI thread), rebound to each paint's surface,
/// so a mirrored repaint allocates nothing once the point buffer has grown.
/// </summary>
internal sealed partial class MirroredGraphics : IGraphics {
  /// <summary>The one wrapper every mirrored paint rebinds; nested paints hand it back as they found it.</summary>
  internal static MirroredGraphics Shared => field ??= new();

  private IGraphics _inner = null!;
  private int _axis;
  private Point[] _points = new Point[16];

  /// <summary>Rebinds the wrapper to the next paint's surface, mirroring across a control's whole width.</summary>
  internal MirroredGraphics Bind(IGraphics inner, int width) => this.Bind(inner, 0, width);

  /// <summary>Rebinds the wrapper to mirror across the box from <paramref name="left"/> that is <paramref name="width"/> wide.</summary>
  internal MirroredGraphics Bind(IGraphics inner, int left, int width) {
    _inner = inner;
    _axis = left + left + width;
    return this;
  }

  /// <summary>Hands the wrapper back to the binding <see cref="Inner"/> and <see cref="Axis"/> describe.</summary>
  internal void Restore(IGraphics inner, int axis) {
    _inner = inner;
    _axis = axis;
  }

  /// <summary>The surface the wrapper forwards to.</summary>
  internal IGraphics Inner => _inner;

  /// <summary>Twice the mirror line's position: a pixel edge <c>x</c> maps to <c>Axis - x</c>.</summary>
  internal int Axis => _axis;

  private Rectangle M(Rectangle r) => new(_axis - r.Right, r.Y, r.Width, r.Height);

  /// <summary>
  /// A point of a stroke, which (as <see cref="DrawLine(Color,int,int,int,int,int)"/>) names a pixel
  /// column: column <c>x</c> becomes column <c>Axis - 1 - x</c>.
  /// </summary>
  private int Column(int x) => _axis - 1 - x;

  /// <summary>A polygon corner, which lies on a pixel edge: edge <c>x</c> becomes edge <c>Axis - x</c>.</summary>
  private int Edge(int x) => _axis - x;

  private ReadOnlySpan<Point> M(ReadOnlySpan<Point> points, bool edges) {
    if (_points.Length < points.Length)
      _points = new Point[Math.Max(points.Length, _points.Length * 2)];

    for (var i = 0; i < points.Length; ++i)
      _points[i] = new(edges ? this.Edge(points[i].X) : this.Column(points[i].X), points[i].Y);

    return _points.AsSpan(0, points.Length);
  }

  public void FillRectangle(Color color, Rectangle bounds) => _inner.FillRectangle(color, this.M(bounds));

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawRectangle(color, this.M(bounds), thickness);

  public void FillEllipse(Color color, Rectangle bounds) => _inner.FillEllipse(color, this.M(bounds));

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawEllipse(color, this.M(bounds), thickness);

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => _inner.FillRoundedRectangle(color, this.M(bounds), radius);

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => _inner.DrawRoundedRectangle(color, this.M(bounds), radius, thickness);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1)
      => _inner.DrawLine(color, this.Column(x1), y1, this.Column(x2), y2, thickness);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle)
      => _inner.DrawLine(color, this.Column(x1), y1, this.Column(x2), y2, thickness, dashStyle);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
      => _inner.DrawText(text, font, color, this.M(bounds), RtlLayout.Mirror(alignment));

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
      => _inner.DrawText(text, font, color, this.M(bounds), RtlLayout.Mirror(alignment), trimming);

  public Size MeasureText(string text, Font font) => _inner.MeasureText(text, font);

  public string Ellipsize(string text, Font font, int maxWidth) => _inner.Ellipsize(text, font, maxWidth);

  public void DrawImage(IImage image, Rectangle bounds) => _inner.DrawImage(image, this.M(bounds));

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImage(image, this.M(bounds), scaling);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImageMirrored(image, this.M(bounds), scaling);

  public double DeviceScale => _inner.DeviceScale;

  public void PushClip(Rectangle bounds) => _inner.PushClip(this.M(bounds));

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.PushClip(this.M(points, edges: true), figureLengths, fillMode);

  public void PopClip() => _inner.PopClip();

  /// <summary>A horizontal gradient runs the other way, so its colours swap ends.</summary>
  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0) {
    if (direction == GradientDirection.Horizontal)
      (start, end) = (end, start);

    _inner.FillGradient(start, end, this.M(bounds), direction, radius);
  }

  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
      => _inner.DrawShadow(this.M(shape), radius, new(-offset.X, offset.Y), blur, color);

  /// <summary>
  /// A part that points sideways is drawn as its mirror image: a left scroll arrow becomes a right one.
  /// A collapsed tree glyph points toward the text, which no platform part does from the right, so it is
  /// declined and the caller draws the toolkit's own glyph, which mirrors with the rest.
  /// </summary>
  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) {
    switch (part) {
      case ThemePart.ScrollBarArrowLeft:
        part = ThemePart.ScrollBarArrowRight;
        break;
      case ThemePart.ScrollBarArrowRight:
        part = ThemePart.ScrollBarArrowLeft;
        break;
      case ThemePart.TreeGlyphCollapsed:
        return false;
    }

    return _inner.DrawThemePart(part, state, this.M(bounds));
  }

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawPolyline(color, this.M(points, edges: false), thickness, dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawPolygon(color, this.M(points, edges: false), thickness, dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => _inner.FillPolygon(color, this.M(points, edges: true));

  /// <summary>The path is mirrored and the pattern with it, as a picture of the unmirrored fill seen in a mirror.</summary>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.FillPath(new PixelPattern(pattern.Argb, pattern.Width, pattern.Height, pattern.Transform * this.Mirror, pattern.Wrap),
          this.M(points, edges: true), figureLengths, fillMode);

  /// <summary>
  /// The box is mirrored with everything else while the text stays readable: it is laid out reversed inside its
  /// own box first, so the mirror turns the glyphs the right way round again, and its alignment swaps sides.
  /// </summary>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform)
      => _inner.DrawText(text, font, color, bounds, RtlLayout.Mirror(alignment), trimming, Within(bounds) * transform * this.Mirror);

  /// <summary>The box is mirrored with everything else; the image keeps its orientation, as without a transform.</summary>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform)
      => _inner.DrawImage(image, bounds, scaling, Within(bounds) * transform * this.Mirror);

  /// <summary>A reflection of <paramref name="bounds"/> onto itself, left edge to right edge.</summary>
  private static System.Numerics.Matrix3x2 Within(Rectangle bounds) => new(-1, 0, 0, 1, bounds.Left + bounds.Right, 0);

  /// <summary>Pixel edge <c>x</c> to edge <c>Axis - x</c>, as a transform.</summary>
  private System.Numerics.Matrix3x2 Mirror => new(-1, 0, 0, 1, _axis, 0);

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawBezier(color, this.P(start), this.P(control1), this.P(control2), this.P(end), thickness, dashStyle);

  private Point P(Point p) => new(this.Column(p.X), p.Y);
}
