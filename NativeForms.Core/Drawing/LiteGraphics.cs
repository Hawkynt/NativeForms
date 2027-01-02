using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The surface owner-drawn controls paint through in <see cref="RenderingMode.Lite"/>: every call goes
/// to the backend's surface unchanged, except the decorative ones — a gradient becomes one flat fill in
/// the blend of its two colours, and a shadow is not drawn at all. One instance per control, rebound
/// to each paint's surface, so a steady-state Lite repaint allocates nothing.
/// </summary>
internal sealed partial class LiteGraphics : IGraphics {
  private IGraphics _inner = null!;

  /// <summary>Rebinds the wrapper to the next paint's surface.</summary>
  internal LiteGraphics Bind(IGraphics inner) {
    _inner = inner;
    return this;
  }

  /// <summary>The surface the wrapper forwards to.</summary>
  internal IGraphics Inner => _inner;

  public void FillRectangle(Color color, Rectangle bounds) => _inner.FillRectangle(color, bounds);

  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawRectangle(color, bounds, thickness);

  public void FillEllipse(Color color, Rectangle bounds) => _inner.FillEllipse(color, bounds);

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => _inner.DrawEllipse(color, bounds, thickness);

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => _inner.FillRoundedRectangle(color, bounds, radius);

  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => _inner.DrawRoundedRectangle(color, bounds, radius, thickness);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => _inner.DrawLine(color, x1, y1, x2, y2, thickness);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
      => _inner.DrawText(text, font, color, bounds, alignment);

  public Size MeasureText(string text, Font font) => _inner.MeasureText(text, font);

  public void DrawImage(IImage image, Rectangle bounds) => _inner.DrawImage(image, bounds);

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImage(image, bounds, scaling);

  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => _inner.DrawImageMirrored(image, bounds, scaling);

  public double DeviceScale => _inner.DeviceScale;

  public void PushClip(Rectangle bounds) => _inner.PushClip(bounds);

  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.PushClip(points, figureLengths, fillMode);

  public void PopClip() => _inner.PopClip();

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
      => _inner.DrawText(text, font, color, bounds, alignment, trimming);

  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
      => _inner.DrawTextRotated(text, font, color, bounds, clockwise);

  public string Ellipsize(string text, Font font, int maxWidth) => _inner.Ellipsize(text, font, maxWidth);

  /// <summary>A flat fill in the midpoint of the two colours, rounded corners kept.</summary>
  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0) {
    var flat = Color.FromArgb(
        (start.A + end.A) / 2,
        (start.R + end.R) / 2,
        (start.G + end.G) / 2,
        (start.B + end.B) / 2);
    if (radius > 0)
      _inner.FillRoundedRectangle(flat, bounds, radius);
    else
      _inner.FillRectangle(flat, bounds);
  }

  /// <summary>Not drawn: a shadow is decoration.</summary>
  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color) { }

  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => _inner.DrawThemePart(part, state, bounds);

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) => _inner.DrawLine(color, x1, y1, x2, y2, thickness, dashStyle);

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) => _inner.DrawPolyline(color, points, thickness, dashStyle);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) => _inner.DrawPolygon(color, points, thickness, dashStyle);

  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => _inner.FillPolygon(color, points);

  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.FillPath(color, points, figureLengths, fillMode);

  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform)
      => _inner.DrawText(text, font, color, bounds, alignment, trimming, transform);

  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform)
      => _inner.DrawImage(image, bounds, scaling, transform);

  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => _inner.FillPath(pattern, points, figureLengths, fillMode);

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => _inner.DrawBezier(color, start, control1, control2, end, thickness, dashStyle);
}
