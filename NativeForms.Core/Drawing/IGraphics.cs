using System.Drawing;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The drawing surface passed to a control's paint handler. A minimal, immediate-mode API — enough to
/// render every owner-drawn control in the toolkit — that each backend maps onto its native drawing
/// stack (GDI on Win32, Cairo/GDK on GTK, CoreGraphics on Cocoa). Colors carry alpha; coordinates are
/// device pixels in the control's client space.
/// </summary>
/// <remarks>
/// Curved and slanted edges — ellipses, rounded rectangles, diagonal lines, polygons, curves — are
/// anti-aliased on every shipped backend (GDI+ on Win32, Cairo on GTK, Core Graphics on Cocoa), while
/// rectangles and horizontal or vertical lines stay pixel-exact.
/// </remarks>
public interface IGraphics {
  /// <summary>Fills a rectangle with a solid color.</summary>
  void FillRectangle(Color color, Rectangle bounds);

  /// <summary>Strokes the outline of a rectangle. The stroke stays inside <paramref name="bounds"/>: its right and bottom lines are the last pixels of the bounds.</summary>
  /// <remarks>This holds for every <paramref name="thickness"/>. A frame over a whole control is <c>(0, 0, Width, Height)</c>, not one less as with GDI+.</remarks>
  void DrawRectangle(Color color, Rectangle bounds, int thickness = 1);

  /// <summary>Fills an ellipse inscribed in the given bounds.</summary>
  void FillEllipse(Color color, Rectangle bounds);

  /// <summary>Strokes the outline of an ellipse inscribed in the given bounds.</summary>
  void DrawEllipse(Color color, Rectangle bounds, int thickness = 1);

  /// <summary>Fills a rectangle whose corners are rounded with the given radius; a radius of at
  /// least half the smaller dimension yields a pill/circle.</summary>
  void FillRoundedRectangle(Color color, Rectangle bounds, int radius);

  /// <summary>Strokes the outline of a rounded rectangle, inside <paramref name="bounds"/> as <see cref="DrawRectangle"/> does.</summary>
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

  /// <summary>
  /// Draws an image scaled into <paramref name="bounds"/>, resampled as <paramref name="scaling"/>
  /// asks: nearest-neighbour where <see cref="ImageScaling.Crisp"/> enlarges it, the smooth filter of
  /// <see cref="DrawImage(IImage, Rectangle)"/> otherwise. The box is not adjusted — placing an icon on
  /// whole multiples of its size is the caller's part. The default draws as the two-argument overload.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => this.DrawImage(image, bounds);
#else
  void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling);
#endif

  /// <summary>
  /// Draws an image flipped left to right into <paramref name="bounds"/>, resampled as
  /// <paramref name="scaling"/> asks — a direction-dependent icon (a back arrow, an indent glyph) shown
  /// in a right-to-left context, as <c>ToolStripItem.RightToLeftAutoMirrorImage</c> asks for. The
  /// default draws it unflipped; the shipped backends flip it.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => this.DrawImage(image, bounds, scaling);
#else
  void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling);
#endif

  /// <summary>
  /// How many device pixels one unit of this surface covers along each axis: 1 where units are
  /// pixels (a Win32 window, any off-screen surface), 2 on a GTK window under a 2× scale factor or
  /// on a Retina display, where the platform scales logical units itself. An image as many pixels
  /// wide as a box is units wide times this scale is drawn unscaled.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  double DeviceScale => 1.0;
#else
  double DeviceScale { get; }
#endif

  /// <summary>Intersects the clip region with <paramref name="bounds"/> and pushes it on a stack.</summary>
  void PushClip(Rectangle bounds);

  /// <summary>
  /// Intersects the clip region with a path of closed figures, filled by <paramref name="fillMode"/>'s rule
  /// (with <see cref="FillMode.Alternate"/> a figure inside another cuts a hole), and pushes it on the same
  /// stack as <see cref="PushClip(Rectangle)"/>; <see cref="PopClip"/> takes it off again. Points are pixel
  /// corners, as for <see cref="FillPath(Color, ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>. The default
  /// clips to the path's bounding box.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.PushClip(Clips.Bounds(points));
#else
  void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate);
#endif

  /// <summary>Restores the clip region pushed by the matching <see cref="PushClip(Rectangle)"/>.</summary>
  void PopClip();

  /// <summary>
  /// Draws one line of text turned a quarter, centred in <paramref name="bounds"/>: reading top to bottom
  /// when <paramref name="clockwise"/>, bottom to top otherwise — the vertical captions of a strip
  /// (<c>ToolStripTextDirection.Vertical90</c>/<c>Vertical270</c>). The box is the turned text's: as wide as
  /// a line is tall. The shipped backends turn the text; the default draws it level, centred, so a surface
  /// that cannot turn text still shows it.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
      => this.DrawText(text, font, color, bounds, ContentAlignment.MiddleCenter);
#else
  void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise);
#endif

  /// <summary>
  /// Draws text within <paramref name="bounds"/>, shortening it first as <paramref name="trimming"/>
  /// asks when it is wider than the rectangle.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming) {
    if (trimming == TextTrimming.Ellipsis) {
      text = this.Ellipsize(text, font, bounds.Width);
      if (text.Length == 0)
        return;
    }

    this.DrawText(text, font, color, bounds, alignment);
  }
#else
  void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming);
#endif

  /// <summary>
  /// Fits <paramref name="text"/> to <paramref name="maxWidth"/> pixels: the same string when it
  /// already fits, otherwise the longest prefix of whole grapheme clusters that fits together with a
  /// trailing "…" — or "…" alone. Empty when not even "…" fits or the width is zero or negative.
  /// Measured with <see cref="MeasureText"/>, so the answer is what this surface will draw; results
  /// are memoized, so a repaint allocates nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string Ellipsize(string text, Font font, int maxWidth) => TextTrim.ToWidth(this, text, font, maxWidth);
#else
  string Ellipsize(string text, Font font, int maxWidth);
#endif

  /// <summary>
  /// Draws text as <see cref="DrawText(string, Font, Color, Rectangle, ContentAlignment, TextTrimming)"/> lays it out
  /// in <paramref name="bounds"/>, then maps the result onto the surface through <paramref name="transform"/>: under
  /// a rotation or shear the glyphs are rotated or sheared with their box, under a scale the font grows with it.
  /// </summary>
  /// <remarks>
  /// The default draws a translation exactly and, for anything else, the text upright and unscaled in the box
  /// around where it would be; the shipped backends apply the transform natively (GDI's world transform, Cairo's
  /// and Core Graphics' current transformation), and the clip stays where it was pushed, in device pixels.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
    if (Transforms.IsTranslation(transform)) {
      this.DrawText(text, font, color, Transforms.Offset(bounds, transform), alignment, trimming);
      return;
    }

    this.DrawText(text, font, color, Transforms.Bounds(bounds, transform), alignment, trimming);
  }
#else
  void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform);
#endif

  /// <summary>
  /// Draws an image scaled into <paramref name="bounds"/>, as <see cref="DrawImage(IImage, Rectangle, ImageScaling)"/>
  /// does, then maps it onto the surface through <paramref name="transform"/>: rotated, sheared, scaled or mirrored
  /// with its box.
  /// </summary>
  /// <remarks>
  /// The default draws a transform that keeps rectangles rectangles as a plain (or mirrored) image in the mapped
  /// box; under a rotation or shear it fills the mapped box with the image's pixels
  /// (<see cref="IImage.TryCopyPixels"/>, from a shared pool) through
  /// <see cref="FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>, and draws an image
  /// without pixels upright in the box around it. The shipped backends apply the transform natively.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform)
      => Transforms.DrawImage(this, image, bounds, scaling, transform);
#else
  void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform);
#endif

  /// <summary>
  /// Fills a rectangle — rounded when <paramref name="radius"/> is positive — with a linear gradient:
  /// the first row (or column) is <paramref name="start"/>, the last <paramref name="end"/>, every
  /// channel including alpha linear in between. The radius is clamped to half the shorter side.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
      => Shading.FillGradient(this, start, end, bounds, direction, radius);
#else
  void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0);
#endif

  /// <summary>
  /// Paints a soft shadow for a (rounded) <paramref name="shape"/>, moved by <paramref name="offset"/>
  /// and fading out over <paramref name="blur"/> pixels around it; where it is fully covered it has
  /// <paramref name="color"/>'s opacity. A <paramref name="blur"/> of 0 or less is a hard shadow.
  /// Paint the shadow first and the shape over it — the shadow also covers the area under the shape.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
      => Shading.DrawShadow(this, shape, radius, offset, blur, color);
#else
  void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color);
#endif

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
  /// surface's DPI, and from the classic frame controls when visual styles are off. Controls call it
  /// through <see cref="ThemeParts.TryDrawThemePart"/>, which declines while an application theme of
  /// its own is set.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => false;
#else
  bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds);
#endif

  /// <summary>
  /// Draws a straight line in a dash pattern; <see cref="DashStyle.Solid"/> is
  /// <see cref="DrawLine(Color,int,int,int,int,int)"/>. The pattern starts at
  /// (<paramref name="x1"/>, <paramref name="y1"/>).
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (dashStyle == DashStyle.Solid) {
      this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    this.DrawPolyline(color, ends, thickness, dashStyle);
  }
#else
  void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle);
#endif

  /// <summary>
  /// Strokes the open path through <paramref name="points"/> as one line: a dash pattern runs on
  /// around the corners instead of restarting at each segment. Fewer than two points draw nothing.
  /// </summary>
  /// <remarks>
  /// The default composes the path from <see cref="DrawLine(Color,int,int,int,int,int)"/> calls; the
  /// shipped backends draw it as one native, anti-aliased path.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => Strokes.Polyline(this, color, points, thickness, dashStyle, closed: false);
#else
  void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid);
#endif

  /// <summary>
  /// Strokes the closed outline through <paramref name="points"/> — the last point joins back to the
  /// first. Fewer than two points draw nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => Strokes.Polyline(this, color, points, thickness, dashStyle, closed: true);
#else
  void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid);
#endif

  /// <summary>
  /// Fills the polygon through <paramref name="points"/> by the nonzero winding rule (a
  /// self-intersecting star is filled solid). The vertices are pixel corners, as for
  /// <see cref="FillRectangle"/>: a polygon on the corners of a rectangle fills exactly that
  /// rectangle. Fewer than three points fill nothing.
  /// </summary>
  /// <remarks>
  /// The default fills it with one rectangle per run of pixels whose centres are inside; the shipped
  /// backends fill it as one native, anti-aliased path.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void FillPolygon(Color color, ReadOnlySpan<Point> points) => Strokes.FillPolygon(this, color, points);
#else
  void FillPolygon(Color color, ReadOnlySpan<Point> points);
#endif

  /// <summary>
  /// Fills a path of several closed figures as one shape: <paramref name="points"/> holds the figures'
  /// vertices one after the other, <paramref name="figureLengths"/> how many belong to each, and
  /// <paramref name="fillMode"/> decides what is inside where figures overlap — by the default
  /// <see cref="FillMode.Alternate"/> rule a figure inside another is a hole, as in a GDI+
  /// <c>GraphicsPath</c>. Vertices are pixel corners, as for <see cref="FillPolygon"/>; a figure of
  /// fewer than three points adds nothing, and lengths beyond the points given are cut short.
  /// </summary>
  /// <remarks>
  /// The default fills it with one rectangle per run of pixels whose centres are inside; the shipped
  /// backends fill it as one native, anti-aliased path.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => Strokes.FillPath(this, color, points, figureLengths, fillMode);
#else
  void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate);
#endif

  /// <summary>
  /// Fills a path of several closed figures, as <see cref="FillPath(Color, ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>
  /// does, with a picture instead of one colour: <paramref name="pattern"/>'s pixels, placed by its transform
  /// and repeated as its wrap says — a GDI+ hatch, texture or path gradient. Each pixel's colour blends by its
  /// alpha as a translucent fill does.
  /// </summary>
  /// <remarks>
  /// The default fills one rectangle per run of equal colour among the pixels whose centres are inside,
  /// sampled at the centre; the shipped backends fill it natively, anti-aliased, with the pattern as the
  /// source (a GDI+ texture brush, a Cairo surface pattern, a Core Graphics tiled image).
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => Patterns.FillPath(this, pattern, points, figureLengths, fillMode);
#else
  void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate);
#endif

  /// <summary>
  /// Strokes the cubic Bezier curve from <paramref name="start"/> to <paramref name="end"/> pulled
  /// towards <paramref name="control1"/> and <paramref name="control2"/>.
  /// </summary>
  /// <remarks>
  /// The default flattens the curve into a <see cref="DrawPolyline"/> of chords at most about two
  /// pixels long; the shipped backends draw it as one native, anti-aliased curve.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => Strokes.Bezier(this, color, start, control1, control2, end, thickness, dashStyle);
#else
  void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid);
#endif
}
