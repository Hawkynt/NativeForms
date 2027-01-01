using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The drawing surface for an owner-drawn control, backed by a <c>CGContext</c>.
/// </summary>
/// <remarks>
/// <para>
/// CoreGraphics is plain C, so every primitive here is a direct <c>[LibraryImport]</c> call with no
/// messaging involved.
/// </para>
/// <para>
/// The context arrives already in the toolkit's coordinates and is left that way. The canvas view
/// answers <c>isFlipped</c>, which is AppKit's own way of saying "origin top left, y downward", and it
/// flips the drawing context to match — so flipping again here mirrors everything. It did: the grid's
/// header row photographed at the bottom of the canvas with its text upside down, which is what a
/// double flip looks like and is easy to miss while the only things drawn are symmetric rectangles.
/// </para>
/// </remarks>
internal sealed partial class CocoaGraphics(nint context) : IGraphics, IDisposable {
  private readonly nint _context = Enter(context);

  /// <summary>Saves the state this instance will restore, leaving the flipped view's transform alone.</summary>
  private static nint Enter(nint context) {
    CocoaNative.CGContextSaveGState(context);

    // Lite mode: shapes with hard edges. The saved state restores the setting when the paint ends.
    if (Lite)
      CocoaNative.CGContextSetShouldAntialias(context, false);

    return context;
  }

  /// <summary>Set by <see cref="CocoaBackend.SetLiteRendering"/>.</summary>
  internal static bool Lite { get; set; }

  private void SetColor(Color color, bool fill) {
    double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0, a = color.A / 255.0;
    if (fill)
      CocoaNative.CGContextSetRGBFillColor(_context, r, g, b, a);
    else
      CocoaNative.CGContextSetRGBStrokeColor(_context, r, g, b, a);
  }

  private static CocoaRuntime.CGRect Rect(Rectangle bounds) => new(bounds.X, bounds.Y, bounds.Width, bounds.Height);

  public void FillRectangle(Color color, Rectangle bounds) {
    this.SetColor(color, fill: true);
    CocoaNative.CGContextFillRect(_context, Rect(bounds));
  }

  /// <summary>
  /// Outlines <paramref name="bounds"/>, on the pixel grid rather than across it.
  /// </summary>
  /// <remarks>
  /// A stroke is centred on its path, so a one-pixel line laid along an integer edge covers half of
  /// the pixel on each side of it and lands as two rows at half coverage — and half of a colour the
  /// desktop already draws borders in at a tenth of black is nothing you can see. Every frame this
  /// backend painted was that: the ribbon's group panels, the grid's cell buttons, a picture box, a
  /// table layout's cell rules. Half the stroke's width in from the edge puts it on the grid and inside the
  /// bounds; for one pixel that is the half-pixel offset <see cref="DrawLine(Color,int,int,int,int,int)"/> already
  /// used and the same one the Cairo backend applies here, so a rectangle and the lines beside it
  /// land on the same grid.
  /// </remarks>
  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (2 * thickness >= Math.Min(bounds.Width, bounds.Height)) {
      this.FillRectangle(color, bounds); // The strokes meet: nothing is left inside.
      return;
    }

    var inset = thickness / 2.0;
    this.SetColor(color, fill: false);
    CocoaNative.CGContextSetLineWidth(_context, thickness);
    CocoaNative.CGContextStrokeRect(_context, new(bounds.X + inset, bounds.Y + inset, bounds.Width - thickness, bounds.Height - thickness));
  }

  public void FillEllipse(Color color, Rectangle bounds) {
    this.SetColor(color, fill: true);
    CocoaNative.CGContextFillEllipseInRect(_context, Rect(bounds));
  }

  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    this.SetColor(color, fill: false);
    CocoaNative.CGContextSetLineWidth(_context, thickness);
    CocoaNative.CGContextStrokeEllipseInRect(_context, Rect(bounds));
  }

  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= 0) {
      this.FillRectangle(color, bounds);
      return;
    }

    this.SetColor(color, fill: true);
    this.AddRoundedRectPath(bounds.X, bounds.Y, bounds.Right, bounds.Bottom, radius);
    CocoaNative.CGContextFillPath(_context);
  }

  /// <inheritdoc cref="FillRoundedRectangle"/>
  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= thickness / 2) {
      this.DrawRectangle(color, bounds, thickness);
      return;
    }

    this.SetColor(color, fill: false);
    CocoaNative.CGContextSetLineWidth(_context, thickness);

    // The edges sit exactly where DrawRectangle's do — half the stroke in, so it lands on the
    // grid instead of across it — which is also where the Cairo backend puts them.
    var inset = thickness / 2.0;
    this.AddRoundedRectPath(bounds.X + inset, bounds.Y + inset, bounds.Right - inset, bounds.Bottom - inset, radius - (thickness / 2));
    CocoaNative.CGContextStrokePath(_context);
  }

  /// <summary>Limits a corner radius to half the rectangle's smaller dimension.</summary>
  /// <remarks>The same clamp the Cairo backend applies, so a pill asked for a radius larger than it
  /// can hold is the same shape on both — a capsule, not a shape CoreGraphics had to invent.</remarks>
  private static int ClampRadius(int radius, Rectangle bounds)
      => Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);

  /// <summary>
  /// Lays down a rounded rectangle as four corner arcs joined by the straight runs between them.
  /// </summary>
  /// <remarks>
  /// <c>CGContextAddArcToPoint</c> takes the corner it is cutting and where the path goes next, and
  /// fits the arc of the given radius tangent to both — so the path is described by the rectangle's
  /// own corners rather than by four centres and eight angles worked out by hand. It also needs a
  /// current point to start from, which is why the run begins on the top edge past the first corner
  /// and not at the corner itself.
  /// </remarks>
  private void AddRoundedRectPath(double left, double top, double right, double bottom, int radius) {
    CocoaNative.CGContextBeginPath(_context);
    CocoaNative.CGContextMoveToPoint(_context, left + radius, top);
    CocoaNative.CGContextAddArcToPoint(_context, right, top, right, bottom, radius);
    CocoaNative.CGContextAddArcToPoint(_context, right, bottom, left, bottom, radius);
    CocoaNative.CGContextAddArcToPoint(_context, left, bottom, left, top, radius);
    CocoaNative.CGContextAddArcToPoint(_context, left, top, right, top, radius);
    CocoaNative.CGContextClosePath(_context);
  }

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) {
    this.SetColor(color, fill: false);
    CocoaNative.CGContextSetLineWidth(_context, thickness);
    CocoaNative.CGContextBeginPath(_context);
    CocoaNative.CGContextMoveToPoint(_context, x1 + 0.5, y1 + 0.5);
    CocoaNative.CGContextAddLineToPoint(_context, x2 + 0.5, y2 + 0.5);
    CocoaNative.CGContextStrokePath(_context);
  }

  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (Strokes.Pattern(dashStyle).IsEmpty) {
      this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    this.StrokePath(color, ends, thickness, dashStyle, closed: false);
  }

  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.StrokePath(color, points, thickness, dashStyle, closed: false);

  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.StrokePath(color, points, thickness, dashStyle, closed: true);

  /// <summary>Fills the polygon by the nonzero winding rule, its vertices on pixel corners as for <see cref="FillRectangle"/>.</summary>
  public void FillPolygon(Color color, ReadOnlySpan<Point> points) {
    if (points.Length < 3 || color.A == 0)
      return;

    this.SetColor(color, fill: true);
    CocoaNative.CGContextBeginPath(_context);
    CocoaNative.CGContextMoveToPoint(_context, points[0].X, points[0].Y);
    for (var i = 1; i < points.Length; ++i)
      CocoaNative.CGContextAddLineToPoint(_context, points[i].X, points[i].Y);

    CocoaNative.CGContextClosePath(_context);
    CocoaNative.CGContextFillPath(_context);
  }

  /// <summary>Fills the closed figures as one path, by the even-odd or the nonzero winding rule.</summary>
  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3 || color.A == 0)
      return;

    this.SetColor(color, fill: true);
    CocoaNative.CGContextBeginPath(_context);
    var offset = 0;
    foreach (var length in figureLengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      if (count >= 3) {
        CocoaNative.CGContextMoveToPoint(_context, points[offset].X, points[offset].Y);
        for (var i = 1; i < count; ++i)
          CocoaNative.CGContextAddLineToPoint(_context, points[offset + i].X, points[offset + i].Y);
        CocoaNative.CGContextClosePath(_context);
      }

      offset += count;
      if (offset >= points.Length)
        break;
    }

    if (fillMode == FillMode.Alternate)
      CocoaNative.CGContextEOFillPath(_context);
    else
      CocoaNative.CGContextFillPath(_context);
  }

  /// <summary>
  /// Clips to the path, then draws the pattern's tile (with its mirror images for a flipping wrap) under the
  /// pattern's transform: tiled across the clip, or once for a clamped pattern. The tile is drawn the right
  /// way up in this flipped context, as <see cref="DrawImage(IImage, Rectangle)"/> draws an image.
  /// </summary>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3)
      return;

    var (width, height) = pattern.RepeatedSize;
    var tile = System.Buffers.ArrayPool<int>.Shared.Rent(width * height);
    nint image;
    try {
      pattern.WriteRepeatedTile(tile);
      image = CocoaImage.CreateCGImage(width, height, tile.AsSpan(0, width * height));
    } finally {
      System.Buffers.ArrayPool<int>.Shared.Return(tile);
    }

    if (image == 0)
      return;

    CocoaNative.CGContextSaveGState(_context);
    this.AddFigures(points, figureLengths);
    if (fillMode == FillMode.Alternate)
      CocoaNative.CGContextEOClip(_context);
    else
      CocoaNative.CGContextClip(_context);

    var m = pattern.Transform;
    CocoaNative.CGContextConcatCTM(_context, new CocoaNative.CGAffineTransform { A = m.M11, B = m.M12, C = m.M21, D = m.M22, Tx = m.M31, Ty = m.M32 });
    CocoaNative.CGContextTranslateCTM(_context, 0, height);
    CocoaNative.CGContextScaleCTM(_context, 1, -1);
    var rect = new CocoaRuntime.CGRect(0, 0, width, height);
    if (pattern.Wrap == PatternWrap.Clamp)
      CocoaNative.CGContextDrawImage(_context, rect, image);
    else
      CocoaNative.CGContextDrawTiledImage(_context, rect, image);

    CocoaNative.CGContextRestoreGState(_context);
    CocoaNative.CGImageRelease(image);
  }

  /// <summary>Starts a path of the closed figures; a figure of fewer than three points adds nothing.</summary>
  private void AddFigures(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths) {
    CocoaNative.CGContextBeginPath(_context);
    var offset = 0;
    foreach (var length in figureLengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      if (count >= 3) {
        CocoaNative.CGContextMoveToPoint(_context, points[offset].X, points[offset].Y);
        for (var i = 1; i < count; ++i)
          CocoaNative.CGContextAddLineToPoint(_context, points[offset + i].X, points[offset + i].Y);
        CocoaNative.CGContextClosePath(_context);
      }

      offset += count;
      if (offset >= points.Length)
        break;
    }
  }

  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (thickness <= 0)
      return;

    CocoaNative.CGContextBeginPath(_context);
    CocoaNative.CGContextMoveToPoint(_context, start.X + 0.5, start.Y + 0.5);
    CocoaNative.CGContextAddCurveToPoint(_context, control1.X + 0.5, control1.Y + 0.5, control2.X + 0.5, control2.Y + 0.5, end.X + 0.5, end.Y + 0.5);
    this.Stroke(color, thickness, dashStyle);
  }

  /// <summary>Strokes the path through <paramref name="points"/> along pixel centres, like <see cref="DrawLine(Color,int,int,int,int,int)"/>.</summary>
  private void StrokePath(Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle, bool closed) {
    if (thickness <= 0 || points.Length < 2)
      return;

    CocoaNative.CGContextBeginPath(_context);
    CocoaNative.CGContextMoveToPoint(_context, points[0].X + 0.5, points[0].Y + 0.5);
    for (var i = 1; i < points.Length; ++i)
      CocoaNative.CGContextAddLineToPoint(_context, points[i].X + 0.5, points[i].Y + 0.5);

    if (closed)
      CocoaNative.CGContextClosePath(_context);

    this.Stroke(color, thickness, dashStyle);
  }

  /// <summary>
  /// Strokes the current path, dashed as <paramref name="dashStyle"/> asks, the pattern starting on
  /// the pixel edge the first point names (half a pixel before the path) as on the Cairo backend;
  /// dashing is switched off again afterwards.
  /// </summary>
  private unsafe void Stroke(Color color, int thickness, DashStyle dashStyle) {
    this.SetColor(color, fill: false);
    CocoaNative.CGContextSetLineWidth(_context, thickness);
    var pattern = Strokes.Pattern(dashStyle);
    if (pattern.IsEmpty) {
      CocoaNative.CGContextStrokePath(_context);
      return;
    }

    var lengths = stackalloc double[pattern.Length];
    for (var i = 0; i < pattern.Length; ++i)
      lengths[i] = (double)pattern[i] * thickness;

    CocoaNative.CGContextSetLineDash(_context, 0.5, lengths, (nuint)pattern.Length);
    CocoaNative.CGContextStrokePath(_context);
    CocoaNative.CGContextSetLineDash(_context, 0, null, 0);
  }

  /// <summary>
  /// Draws one line of text inside <paramref name="bounds"/>, aligned as asked.
  /// </summary>
  /// <remarks>
  /// The measurement that positions it is the same CoreText call the backend answers
  /// <c>MeasureText</c> with, so what is drawn and what was laid out agree by construction rather
  /// than by two estimates happening to match.
  /// </remarks>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) {
    if (text.Length == 0)
      return;

    var size = this.MeasureText(text, font);
    var x = alignment switch {
      ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter
          => bounds.X + ((bounds.Width - size.Width) / 2),
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight
          => bounds.Right - size.Width,
      _ => bounds.X,
    };

    var top = alignment switch {
      ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight
          => bounds.Y + ((bounds.Height - size.Height) / 2),
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight
          => bounds.Bottom - size.Height,
      _ => bounds.Y,
    };

    // Like GDI's DrawText, nothing lands outside the rectangle; text that fits needs no clip.
    var overflows = size.Width > bounds.Width || size.Height > bounds.Height;
    if (overflows)
      this.PushClip(bounds);

    // CoreText draws from the baseline, not the top of the line box; the ascent is most of the
    // height, and using the top directly puts every string one line too high.
    CocoaNative.TryDrawText(_context, text, font, x, top + (size.Height * 0.8), color);

    if (overflows)
      this.PopClip();
  }

  /// <summary>
  /// Draws text turned a quarter about the centre of <paramref name="bounds"/>. The canvas context is
  /// flipped (y grows downward), so a positive angle turns clockwise, as on the other backends.
  /// </summary>
  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
    if (text.Length == 0)
      return;

    var size = this.MeasureText(text, font);
    this.PushClip(bounds);
    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextTranslateCTM(_context, bounds.X + (bounds.Width / 2.0), bounds.Y + (bounds.Height / 2.0));
    CocoaNative.CGContextRotateCTM(_context, clockwise ? Math.PI / 2 : -Math.PI / 2);
    CocoaNative.TryDrawText(_context, text, font, -size.Width / 2.0, (-size.Height / 2.0) + (size.Height * 0.8), color);
    CocoaNative.CGContextRestoreGState(_context);
    this.PopClip();
  }

  public Size MeasureText(string text, Font font)
      => CocoaNative.TryMeasure(text, font, out var width, out var height)
          ? new((int)Math.Ceiling(width), (int)Math.Ceiling(height))
          : Size.Empty;

  /// <summary>
  /// Blits a backend bitmap into <paramref name="bounds"/>, scaling it to fit.
  /// </summary>
  /// <remarks>
  /// <para>
  /// The flip is handled here and nowhere else. <c>CGContextDrawImage</c> lays an image out from the
  /// bottom of the rectangle upward, which is right in CoreGraphics' own coordinates and wrong in
  /// this context: the canvas view answers <c>isFlipped</c>, so y grows downward and an image drawn
  /// straight arrives on its head. Mirroring the context about the destination rectangle corrects it
  /// inside a saved state, so the text and the primitives around it keep the transform they expect —
  /// flipping the whole context instead would put every string upside down.
  /// </para>
  /// <para>
  /// An image from another backend, or one already disposed, draws nothing rather than throwing: a
  /// painter is called from a native draw callback, where an exception has nowhere to go.
  /// </para>
  /// </remarks>
  public void DrawImage(IImage image, Rectangle bounds) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (image is CocoaBitmapSurface surface) {
      // A snapshot per draw: the surface may have been drawn on since the last one.
      var snapshot = surface.CreateSnapshot();
      if (snapshot == 0)
        return;

      this.DrawCGImage(snapshot, bounds);
      CocoaNative.CGImageRelease(snapshot);
      return;
    }

    if (image is not CocoaImage native)
      return;

    var handle = native.Handle;
    if (handle == 0)
      return;

    this.DrawCGImage(handle, bounds);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <see cref="ImageScaling.Crisp"/> turns interpolation off wherever the image is not reduced in
  /// device pixels, so the copy an image list makes at a box's exact pixel size lands pixel for pixel
  /// on a Retina display rather than through Core Graphics' default filter.
  /// </remarks>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) {
    var scale = this.DeviceScale;
    if (scaling != ImageScaling.Crisp || bounds.Width * scale < image.Width - 0.5 || bounds.Height * scale < image.Height - 0.5) {
      this.DrawImage(image, bounds);
      return;
    }

    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextSetInterpolationQuality(_context, CocoaNative.kCGInterpolationNone);
    this.DrawImage(image, bounds);
    CocoaNative.CGContextRestoreGState(_context);
  }

  /// <inheritdoc/>
  /// <remarks>2 on a Retina display, where AppKit draws a view in points on a context of twice as many pixels.</remarks>
  public double DeviceScale {
    get {
      var size = CocoaNative.CGContextConvertSizeToDeviceSpace(_context, new CocoaRuntime.CGSize(1, 1));
      var scale = Math.Abs(size.Width);
      return scale > 0 && double.IsFinite(scale) ? scale : 1;
    }
  }

  /// <summary>Draws a <c>CGImage</c> upright into <paramref name="bounds"/> of this flipped context.</summary>
  /// <inheritdoc/>
  /// <remarks>The context's x axis is reversed around the box, so the image is flipped without a copy.</remarks>
  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextTranslateCTM(_context, bounds.X + bounds.Right, 0);
    CocoaNative.CGContextScaleCTM(_context, -1, 1);
    this.DrawImage(image, bounds, scaling);
    CocoaNative.CGContextRestoreGState(_context);
  }

  private void DrawCGImage(nint handle, Rectangle bounds) {
    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextTranslateCTM(_context, bounds.X, bounds.Y + bounds.Height);
    CocoaNative.CGContextScaleCTM(_context, 1, -1);
    CocoaNative.CGContextDrawImage(_context, new CocoaRuntime.CGRect(0, 0, bounds.Width, bounds.Height), handle);
    CocoaNative.CGContextRestoreGState(_context);
  }

  /// <summary>The text drawn as ever inside a saved state whose CTM is multiplied by <paramref name="transform"/>.</summary>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform) {
    if (string.IsNullOrEmpty(text))
      return;

    this.Transform(transform);
    ((IGraphics)this).DrawText(text, font, color, bounds, alignment, trimming);
    CocoaNative.CGContextRestoreGState(_context);
  }

  /// <summary>The image drawn as ever inside a saved state whose CTM is multiplied by <paramref name="transform"/>.</summary>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    this.Transform(transform);
    this.DrawImage(image, bounds, scaling);
    CocoaNative.CGContextRestoreGState(_context);
  }

  /// <summary>Saves the state and multiplies the CTM by <paramref name="m"/>; the caller restores it.</summary>
  private void Transform(System.Numerics.Matrix3x2 m) {
    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextConcatCTM(_context, new CocoaNative.CGAffineTransform { A = m.M11, B = m.M12, C = m.M21, D = m.M22, Tx = m.M31, Ty = m.M32 });
  }

  public void PushClip(Rectangle bounds) {
    CocoaNative.CGContextSaveGState(_context);
    CocoaNative.CGContextClipToRect(_context, Rect(bounds));
  }

  /// <summary>Core Graphics clips to the path under the fill rule (<c>CGContextEOClip</c> for even-odd); the saved state takes it back on pop.</summary>
  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    CocoaNative.CGContextSaveGState(_context);
    this.AddFigures(points, figureLengths);
    if (fillMode == FillMode.Alternate)
      CocoaNative.CGContextEOClip(_context);
    else
      CocoaNative.CGContextClip(_context);
  }

  public void PopClip() => CocoaNative.CGContextRestoreGState(_context);

  /// <summary>Restores the state, leaving the context as AppKit handed it over.</summary>
  public void Dispose() => CocoaNative.CGContextRestoreGState(_context);
}
