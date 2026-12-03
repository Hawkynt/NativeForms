using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The drawing surface passed to a control's paint handler. A minimal, immediate-mode API — enough to
/// render every owner-drawn control in the toolkit — that each backend maps onto its native drawing
/// stack (GDI on Win32, Cairo/GDK on GTK, CoreGraphics on Cocoa). Colors carry alpha; coordinates are
/// device pixels in the control's client space.
/// </summary>
public interface IGraphics {
  /// <summary>Fills a rectangle with a solid color.</summary>
  void FillRectangle(Color color, Rectangle bounds);

  /// <summary>Strokes the outline of a rectangle.</summary>
  void DrawRectangle(Color color, Rectangle bounds, int thickness = 1);

  /// <summary>Fills an ellipse inscribed in the given bounds.</summary>
  void FillEllipse(Color color, Rectangle bounds);

  /// <summary>Strokes the outline of an ellipse inscribed in the given bounds.</summary>
  void DrawEllipse(Color color, Rectangle bounds, int thickness = 1);

  /// <summary>Fills a rectangle whose corners are rounded with the given radius; a radius of at
  /// least half the smaller dimension yields a pill/circle.</summary>
  void FillRoundedRectangle(Color color, Rectangle bounds, int radius);

  /// <summary>Strokes the outline of a rounded rectangle.</summary>
  void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1);

  /// <summary>Draws a straight line.</summary>
  void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1);

  /// <summary>
  /// Draws text within <paramref name="bounds"/> using the given alignment. Text wider than the
  /// rectangle is clipped at its edges, whatever the alignment, on every backend.
  /// </summary>
  void DrawText(
      string text,
      Font font,
      Color color,
      Rectangle bounds,
      ContentAlignment alignment = ContentAlignment.TopLeft);

  /// <summary>Measures the pixel size a string would occupy in the given font.</summary>
  Size MeasureText(string text, Font font);

  /// <summary>Draws an image, scaled into <paramref name="bounds"/>.</summary>
  void DrawImage(IImage image, Rectangle bounds);

  /// <summary>Intersects the clip region with <paramref name="bounds"/> and pushes it on a stack.</summary>
  void PushClip(Rectangle bounds);

  /// <summary>Restores the clip region pushed by the matching <see cref="PushClip"/>.</summary>
  void PopClip();

  /// <summary>
  /// Draws text within <paramref name="bounds"/>, shortening it first as <paramref name="trimming"/>
  /// asks when it is wider than the rectangle.
  /// </summary>
  void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming) {
    if (trimming == TextTrimming.Ellipsis) {
      text = this.Ellipsize(text, font, bounds.Width);
      if (text.Length == 0)
        return;
    }

    this.DrawText(text, font, color, bounds, alignment);
  }

  /// <summary>
  /// Fits <paramref name="text"/> to <paramref name="maxWidth"/> pixels: the same string when it
  /// already fits, otherwise the longest prefix of whole grapheme clusters that fits together with a
  /// trailing "…" — or "…" alone. Empty when not even "…" fits or the width is zero or negative.
  /// Measured with <see cref="MeasureText"/>, so the answer is what this surface will draw; results
  /// are memoized, so a repaint allocates nothing.
  /// </summary>
  string Ellipsize(string text, Font font, int maxWidth) => TextTrim.ToWidth(this, text, font, maxWidth);

  /// <summary>
  /// Fills a rectangle — rounded when <paramref name="radius"/> is positive — with a linear gradient:
  /// the first row (or column) is <paramref name="start"/>, the last <paramref name="end"/>, every
  /// channel including alpha linear in between. The radius is clamped to half the shorter side.
  /// </summary>
  void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
      => Shading.FillGradient(this, start, end, bounds, direction, radius);

  /// <summary>
  /// Paints a soft shadow for a (rounded) <paramref name="shape"/>, moved by <paramref name="offset"/>
  /// and fading out over <paramref name="blur"/> pixels around it; where it is fully covered it has
  /// <paramref name="color"/>'s opacity. A <paramref name="blur"/> of 0 or less is a hard shadow.
  /// Paint the shadow first and the shape over it — the shadow also covers the area under the shape.
  /// </summary>
  void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
      => Shading.DrawShadow(this, shape, radius, offset, blur, color);

  /// <summary>
  /// Draws a standard piece of chrome — a check box, a scroll-bar arrow, a tree glyph — exactly as the
  /// platform's own controls draw it in the active visual style, stretched into
  /// <paramref name="bounds"/>. Returns <see langword="false"/> when this surface cannot, and the
  /// caller then draws the toolkit's own rendering; the default declines, so a backend that has not
  /// been taught a platform renderer keeps today's look.
  /// </summary>
  /// <remarks>
  /// This is what keeps an owner-drawn twin indistinguishable from the stock control beside it: on
  /// Windows the parts come from the visual style (XP, 7, 10, 11 — whatever the desktop runs) at the
  /// surface's DPI, and from the classic frame controls when visual styles are off.
  /// </remarks>
  bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => false;
}
