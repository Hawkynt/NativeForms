using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// An <see cref="IGraphics"/> that offsets and scales every coordinate, thickness and font before handing
/// the call to another one, so a control that paints at its own origin lands at its place in a larger
/// picture, at any zoom. Theme parts, gradients and shadows are forwarded too, so a platform surface still
/// draws them natively.
/// </summary>
internal sealed class TransformedGraphics(IGraphics inner, Point origin, double scale) : IGraphics {
  private int X(int x) => origin.X + (int)Math.Round(x * scale);

  private int Y(int y) => origin.Y + (int)Math.Round(y * scale);

  private Point P(Point p) => new(this.X(p.X), this.Y(p.Y));

  private Rectangle R(Rectangle r) => Rectangle.FromLTRB(this.X(r.Left), this.Y(r.Top), this.X(r.Right), this.Y(r.Bottom));

  private int T(int thickness) => Math.Max(1, (int)Math.Round(thickness * scale));

  private int L(int length) => (int)Math.Round(length * scale);

  private Font F(Font font) => scale == 1 ? font : new(font.Family, (float)(font.SizeInPoints * scale), font.Style);

  public void FillRectangle(Color color, Rectangle bounds) => inner.FillRectangle(color, this.R(bounds));

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => inner.DrawRectangle(color, this.R(bounds), this.T(thickness));

  public void FillEllipse(Color color, Rectangle bounds) => inner.FillEllipse(color, this.R(bounds));

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => inner.DrawEllipse(color, this.R(bounds), this.T(thickness));

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => inner.FillRoundedRectangle(color, this.R(bounds), this.L(radius));

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => inner.DrawRoundedRectangle(color, this.R(bounds), this.L(radius), this.T(thickness));

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => inner.DrawLine(color, this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), this.T(thickness));

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
    => inner.DrawText(text, this.F(font), color, this.R(bounds), alignment);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
    => inner.DrawText(text, this.F(font), color, this.R(bounds), alignment, trimming);

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
    => inner.DrawTextRotated(text, this.F(font), color, this.R(bounds), clockwise);

  public Size MeasureText(string text, Font font) {
    var size = inner.MeasureText(text, this.F(font));
    return scale == 1 ? size : new((int)Math.Ceiling(size.Width / scale), (int)Math.Ceiling(size.Height / scale));
  }

  public string Ellipsize(string text, Font font, int maxWidth) => inner.Ellipsize(text, this.F(font), this.L(maxWidth));

  public void DrawImage(IImage image, Rectangle bounds) => inner.DrawImage(image, this.R(bounds));

  // An icon keeps its scaling through the zoom, and the zoom counts towards the device pixels a box
  // covers: at 200 % an image list hands over its copy at twice the size rather than having the
  // surface stretch the 1× one.
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => inner.DrawImage(image, this.R(bounds), scaling);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => inner.DrawImageMirrored(image, this.R(bounds), scaling);

  public double DeviceScale => inner.DeviceScale * scale;

  public void PushClip(Rectangle bounds) => inner.PushClip(this.R(bounds));

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
    => inner.PushClip(this.Map(points), figureLengths, fillMode);

  public void PopClip() => inner.PopClip();

  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
    => inner.FillGradient(start, end, this.R(bounds), direction, this.L(radius));

  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
    => inner.DrawShadow(this.R(shape), this.L(radius), new(this.L(offset.X), this.L(offset.Y)), this.L(blur), color);

  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => inner.DrawThemePart(part, state, this.R(bounds));

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle)
    => inner.DrawLine(color, this.X(x1), this.Y(y1), this.X(x2), this.Y(y2), this.T(thickness), dashStyle);

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => inner.DrawPolyline(color, this.Map(points), this.T(thickness), dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => inner.DrawPolygon(color, this.Map(points), this.T(thickness), dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => inner.FillPolygon(color, this.Map(points));

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
    => inner.FillPath(color, this.Map(points), figureLengths, fillMode);

  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
    => inner.FillPath(new PixelPattern(pattern.Argb, pattern.Width, pattern.Height, pattern.Transform * this.Zoom, pattern.Wrap), this.Map(points), figureLengths, fillMode);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform)
    => inner.DrawText(text, font, color, bounds, alignment, trimming, transform * this.Zoom);

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform)
    => inner.DrawImage(image, bounds, scaling, transform * this.Zoom);

  /// <summary>The offset and scale as a transform.</summary>
  private System.Numerics.Matrix3x2 Zoom => System.Numerics.Matrix3x2.CreateScale((float)scale) * System.Numerics.Matrix3x2.CreateTranslation(origin.X, origin.Y);

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
    => inner.DrawBezier(color, this.P(start), this.P(control1), this.P(control2), this.P(end), this.T(thickness), dashStyle);

  private Point[] Map(ReadOnlySpan<Point> points) {
    var mapped = new Point[points.Length];
    for (var i = 0; i < points.Length; ++i)
      mapped[i] = this.P(points[i]);

    return mapped;
  }
}
