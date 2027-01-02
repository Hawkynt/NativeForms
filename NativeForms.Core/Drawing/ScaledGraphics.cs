using System.Drawing;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// An <see cref="IGraphics"/> that translates and scales every coordinate, shape, image and text by
/// independent horizontal and vertical factors before forwarding to an inner surface. Used by
/// <see cref="Viewbox"/> to paint owner-drawn subtrees scaled without per-frame heap allocations.
/// Text measurements stay in the child's unscaled space so layout inside <c>OnPaint</c> matches 1×,
/// while text drawing forwards the exact transform matrix to the backend.
/// </summary>
internal sealed partial class ScaledGraphics : IGraphics {
  /// <summary>Shared instance rebound per paint on the UI thread; nested paints save and restore its binding.</summary>
  internal static ScaledGraphics Shared => field ??= new();

  private IGraphics _inner = null!;
  private double _offsetX;
  private double _offsetY;
  private double _scaleX = 1.0;
  private double _scaleY = 1.0;
  private Point[] _points = new Point[16];

  internal readonly record struct Binding(IGraphics Inner, double OffsetX, double OffsetY, double ScaleX, double ScaleY);

  internal Binding Save() => new(_inner, _offsetX, _offsetY, _scaleX, _scaleY);

  internal ScaledGraphics Bind(IGraphics inner, double offsetX, double offsetY, double scaleX, double scaleY) {
    _inner = inner;
    _offsetX = offsetX;
    _offsetY = offsetY;
    _scaleX = scaleX;
    _scaleY = scaleY;
    return this;
  }

  internal void Restore(Binding binding) {
    _inner = binding.Inner;
    _offsetX = binding.OffsetX;
    _offsetY = binding.OffsetY;
    _scaleX = binding.ScaleX;
    _scaleY = binding.ScaleY;
  }

  private int X(int x) => (int)Math.Round(_offsetX + (x * _scaleX));

  private int Y(int y) => (int)Math.Round(_offsetY + (y * _scaleY));

  private Point P(Point p) => new(this.X(p.X), this.Y(p.Y));

  private Rectangle R(Rectangle r) => Rectangle.FromLTRB(this.X(r.Left), this.Y(r.Top), this.X(r.Right), this.Y(r.Bottom));

  private double MinScale => Math.Min(_scaleX, _scaleY);

  private int T(int thickness) => Math.Max(1, (int)Math.Round(thickness * this.MinScale));

  private int L(int length) => (int)Math.Round(length * this.MinScale);

  private int LX(int length) => (int)Math.Round(length * _scaleX);

  private int LY(int length) => (int)Math.Round(length * _scaleY);

  private Font ScaledFont(Font font) {
    var scale = this.MinScale;
    return scale == 1.0 ? font : new(font.Family, Math.Max(1f, (float)(font.SizeInPoints * scale)), font.Style);
  }

  private Matrix3x2 Matrix => Matrix3x2.CreateScale((float)_scaleX, (float)_scaleY) * Matrix3x2.CreateTranslation((float)_offsetX, (float)_offsetY);

  private ReadOnlySpan<Point> Map(ReadOnlySpan<Point> points) {
    if (_points.Length < points.Length)
      _points = new Point[Math.Max(points.Length, _points.Length * 2)];

    for (var i = 0; i < points.Length; ++i)
      _points[i] = this.P(points[i]);

    return _points.AsSpan(0, points.Length);
  }

  public void FillRectangle(Color color, Rectangle bounds) => _inner.FillRectangle(color, this.R(bounds));

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawRectangle(color, this.R(bounds), this.T(thickness));

  public void FillEllipse(Color color, Rectangle bounds) => _inner.FillEllipse(color, this.R(bounds));

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawEllipse(color, this.R(bounds), this.T(thickness));

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => _inner.FillRoundedRectangle(color, this.R(bounds), this.L(radius));

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => _inner.DrawRoundedRectangle(color, this.R(bounds), this.L(radius), this.T(thickness));

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => _inner.DrawLine(color, this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), this.T(thickness));

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) => _inner.DrawLine(color, this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), this.T(thickness), dashStyle);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
      => _inner.DrawText(text, font, color, bounds, alignment, TextTrimming.None, this.Matrix);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
      => _inner.DrawText(text, font, color, bounds, alignment, trimming, this.Matrix);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform)
      => _inner.DrawText(text, font, color, bounds, alignment, trimming, transform * this.Matrix);

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
      => _inner.DrawTextRotated(text, this.ScaledFont(font), color, this.R(bounds), clockwise);

  public Size MeasureText(string text, Font font) => _inner.MeasureText(text, font);

  public string Ellipsize(string text, Font font, int maxWidth) => _inner.Ellipsize(text, font, maxWidth);

  public void DrawImage(IImage image, Rectangle bounds) => _inner.DrawImage(image, this.R(bounds));

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImage(image, this.R(bounds), scaling);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImageMirrored(image, this.R(bounds), scaling);

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform)
      => _inner.DrawImage(image, bounds, scaling, transform * this.Matrix);

  public double DeviceScale => _inner.DeviceScale * Math.Max(_scaleX, _scaleY);

  public void PushClip(Rectangle bounds) => _inner.PushClip(this.R(bounds));

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.PushClip(this.Map(points), figureLengths, fillMode);

  public void PopClip() => _inner.PopClip();

  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
      => _inner.FillGradient(start, end, this.R(bounds), direction, this.L(radius));

  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
      => _inner.DrawShadow(this.R(shape), this.L(radius), new(this.LX(offset.X), this.LY(offset.Y)), this.L(blur), color);

  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => _inner.DrawThemePart(part, state, this.R(bounds));

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawPolyline(color, this.Map(points), this.T(thickness), dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawPolygon(color, this.Map(points), this.T(thickness), dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => _inner.FillPolygon(color, this.Map(points));

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.FillPath(color, this.Map(points), figureLengths, fillMode);

  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.FillPath(new PixelPattern(pattern.Argb, pattern.Width, pattern.Height, pattern.Transform * this.Matrix, pattern.Wrap), this.Map(points), figureLengths, fillMode);

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawBezier(color, this.P(start), this.P(control1), this.P(control2), this.P(end), this.T(thickness), dashStyle);
}
