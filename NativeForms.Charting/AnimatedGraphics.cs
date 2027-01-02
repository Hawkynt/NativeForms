using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The surface a chart draws its data on while it appears: moves and scales every shape around an anchor, fades
/// colours and passes them on, so no renderer has to know about animation. One instance serves every frame, and its
/// buffer only grows, so a frame allocates nothing.
/// </summary>
internal sealed partial class AnimatedGraphics : IGraphics, IMarkerSurface {
  private IGraphics _inner = null!;
  private Point[] _points = [];
  private double _scaleX, _scaleY, _opacity, _textOpacity;
  private int _anchorX, _anchorY, _offsetX;

  /// <summary>Puts the surface in front of another for the next calls: shapes scaled around <paramref name="anchor"/>, then moved, then faded, texts by an opacity of their own.</summary>
  public IGraphics Over(IGraphics inner, Point anchor, double scaleX, double scaleY, int offsetX, double opacity, double textOpacity) {
    (_inner, _anchorX, _anchorY) = (inner, anchor.X, anchor.Y);
    (_scaleX, _scaleY, _offsetX, _opacity, _textOpacity) = (scaleX, scaleY, offsetX, opacity, textOpacity);
    return this;
  }

  public bool Turns => _inner is IMarkerSurface { Turns: true };

  public void Pin(Point point) => (_inner as IMarkerSurface)?.Pin(this.At(point));

  public void Unpin() => (_inner as IMarkerSurface)?.Unpin();

  private bool IsScaled => _scaleX != 1 || _scaleY != 1;

  private int X(int x) => _anchorX + _offsetX + (int)Math.Round((x - _anchorX) * _scaleX);

  private int Y(int y) => _anchorY + (int)Math.Round((y - _anchorY) * _scaleY);

  private Point At(Point point) => new(this.X(point.X), this.Y(point.Y));

  private Rectangle At(Rectangle bounds) {
    int left = this.X(bounds.X), top = this.Y(bounds.Y);
    return new(left, top, this.X(bounds.Right) - left, this.Y(bounds.Bottom) - top);
  }

  /// <summary>Text keeps its size and place while shapes grow: it only moves with them and fades.</summary>
  private Rectangle Beside(Rectangle bounds) => new(bounds.X + _offsetX, bounds.Y, bounds.Width, bounds.Height);

  private Color FadeText(Color color) => _textOpacity >= 1 ? color : Color.FromArgb((int)(color.A * _textOpacity), color);

  private Color Fade(Color color) => _opacity >= 1 ? color : Color.FromArgb((int)(color.A * _opacity), color);

  /// <summary>Markers of a growing line stay round: only their middle moves.</summary>
  private Rectangle Round(Rectangle bounds) {
    if (_scaleX == _scaleY || bounds.Width > 24 || bounds.Width != bounds.Height)
      return this.At(bounds);

    var middle = this.At(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));
    return new(middle.X - bounds.Width / 2, middle.Y - bounds.Height / 2, bounds.Width, bounds.Height);
  }

  private int Radius(int radius) => this.IsScaled ? (int)(radius * Math.Min(_scaleX, _scaleY)) : radius;

  private ReadOnlySpan<Point> At(ReadOnlySpan<Point> points) {
    if (_points.Length < points.Length)
      _points = new Point[Math.Max(points.Length, Math.Max(64, _points.Length * 2))];
    for (var i = 0; i < points.Length; ++i)
      _points[i] = this.At(points[i]);
    return _points.AsSpan(0, points.Length);
  }

  public double DeviceScale => _inner.DeviceScale;

  public void FillRectangle(Color color, Rectangle bounds) => _inner.FillRectangle(this.Fade(color), this.At(bounds));

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawRectangle(this.Fade(color), this.At(bounds), thickness);

  /// <summary>An ellipse without an extent is no shape to every surface.</summary>
  public void FillEllipse(Color color, Rectangle bounds) {
    if (this.Round(bounds) is { Width: > 0, Height: > 0 } round)
      _inner.FillEllipse(this.Fade(color), round);
  }

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    if (this.Round(bounds) is { Width: > 0, Height: > 0 } round)
      _inner.DrawEllipse(this.Fade(color), round, thickness);
  }

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => _inner.FillRoundedRectangle(this.Fade(color), this.At(bounds), this.Radius(radius));

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1)
    => _inner.DrawRoundedRectangle(this.Fade(color), this.At(bounds), this.Radius(radius), thickness);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1)
    => _inner.DrawLine(this.Fade(color), this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), thickness);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle)
    => _inner.DrawLine(this.Fade(color), this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), thickness, dashStyle);

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => _inner.DrawPolyline(this.Fade(color), this.At(points), thickness, dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => _inner.DrawPolygon(this.Fade(color), this.At(points), thickness, dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => _inner.FillPolygon(this.Fade(color), this.At(points));

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
    => _inner.FillPath(this.Fade(color), this.At(points), figureLengths, fillMode);

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => _inner.DrawBezier(this.Fade(color), this.At(start), this.At(control1), this.At(control2), this.At(end), thickness, dashStyle);

  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
    => _inner.FillGradient(this.Fade(start), this.Fade(end), this.At(bounds), direction, this.Radius(radius));

  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
    => _inner.DrawShadow(this.At(shape), this.Radius(radius), offset, blur, this.Fade(color));

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
    => _inner.DrawText(text, font, this.FadeText(color), this.Beside(bounds), alignment);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
    => _inner.DrawText(text, font, this.FadeText(color), this.Beside(bounds), alignment, trimming);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform)
    => _inner.DrawText(text, font, this.FadeText(color), bounds, alignment, trimming, transform * Matrix3x2.CreateTranslation(_offsetX, 0));

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
    => _inner.DrawTextRotated(text, font, this.FadeText(color), this.Beside(bounds), clockwise);

  public Size MeasureText(string text, Font font) => _inner.MeasureText(text, font);

  public string Ellipsize(string text, Font font, int maxWidth) => _inner.Ellipsize(text, font, maxWidth);

  public void DrawImage(IImage image, Rectangle bounds) => _inner.DrawImage(image, this.At(bounds));

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImage(image, this.At(bounds), scaling);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImageMirrored(image, this.At(bounds), scaling);

  public void PushClip(Rectangle bounds) => _inner.PushClip(this.At(bounds));

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
    => _inner.PushClip(this.At(points), figureLengths, fillMode);

  public void PopClip() => _inner.PopClip();

  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => _inner.DrawThemePart(part, state, this.At(bounds));
}
