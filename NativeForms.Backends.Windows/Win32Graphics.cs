using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// A GDI-backed <see cref="IGraphics"/> valid for the duration of one <c>WM_PAINT</c>. It borrows the
/// paint <c>HDC</c> (it does not own it); the owning canvas peer keeps one instance alive and
/// <see cref="Bind"/>s it to each paint's DC, so a steady-state repaint allocates no managed memory.
/// Pens and brushes come from small process-wide caches keyed by color/thickness instead of being
/// created and destroyed per call — the GDI-object churn would otherwise dominate the paint path.
/// Fonts come from the shared <see cref="Win32FontCache"/> (also feeding <c>WM_SETFONT</c>) and are
/// never deleted here. Clipping is layered on the DC's own save/restore stack, mirrored by
/// <see cref="_clipStack"/> so <see cref="PopClip"/> restores the matching state.
/// </summary>
/// <remarks>
/// GDI cannot anti-alias, so ellipses, rounded rectangles, slanted lines, polygons, curves and dashed
/// strokes go through GDI+ (<see cref="Win32Smooth"/>), which blends their edges by coverage as Cairo
/// does on GTK; rectangles, horizontal and vertical lines and text stay on GDI, pixel-exact. When
/// GDI+ cannot be started the GDI drawing stays as the fallback, with hard edges.
/// </remarks>
internal sealed partial class Win32Graphics : IGraphics, IDisposable {
  /// <summary>The cache ceiling; reaching it flushes everything (a paint immediately re-primes the
  /// handful of theme entries, so the flush is a rare, cheap safety valve against unbounded growth).</summary>
  private const int _CacheLimit = 64;

  // GDI objects are process-global (not DC-bound), so one UI-thread cache serves every DC.
  private static readonly Dictionary<uint, nint> _brushes = new();
  private static readonly Dictionary<ulong, nint> _pens = new();

  private nint _hdc;
  private int _dpi;
  private readonly Stack<int> _clipStack = new();

  /// <summary>Wraps a paint device context, caching its vertical DPI for font sizing.</summary>
  public Win32Graphics(nint hdc) => this.Bind(hdc);

  /// <summary>Wraps a device context that paints at <paramref name="dpi"/> rather than at its own <c>LOGPIXELSY</c>.</summary>
  internal Win32Graphics(nint hdc, int dpi) {
    this.Bind(hdc);
    this._dpi = dpi > 0 ? dpi : this._dpi;
  }

  /// <summary>The window whose device context this holds, outside a paint (<see cref="ForWindow"/>); 0 for a borrowed one.</summary>
  private nint _window;

  /// <summary>
  /// Draws on <paramref name="hwnd"/>'s client area outside its paint, on the window's own device context (<c>GetDC</c>),
  /// which <see cref="Dispose"/> releases; <see langword="null"/> when Windows hands out none.
  /// </summary>
  internal static Win32Graphics? ForWindow(nint hwnd) {
    var hdc = hwnd == 0 ? 0 : NativeMethods.GetDC(hwnd);
    return hdc == 0 ? null : new Win32Graphics(hdc) { _window = hwnd };
  }

  /// <summary>Releases the window's device context taken by <see cref="ForWindow"/>; a borrowed paint DC is left alone.</summary>
  public void Dispose() {
    if (this._window == 0)
      return;

    NativeMethods.ReleaseDC(this._window, this._hdc);
    this._window = 0;
    this._hdc = 0;
  }

  /// <summary>The device context painted into.</summary>
  internal nint Hdc => this._hdc;

  /// <summary>Rebinds the instance to the next paint's device context — the peer-side reuse hook.</summary>
  internal void Bind(nint hdc) {
    this._hdc = hdc;
    var dpi = NativeMethods.GetDeviceCaps(hdc, NativeMethods.LOGPIXELSY);
    this._dpi = dpi > 0 ? dpi : 96;
    this._clipStack.Clear();
  }

  /// <summary>The fill shapes <see cref="FillTranslucent"/> can blend.</summary>
  private enum FillShape { Rectangle, Ellipse, RoundedRectangle }

  /// <inheritdoc/>
  public void FillRectangle(Color color, Rectangle bounds) {
    if (color.A == 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (color.A < 255)
      this.FillTranslucent(color, bounds, FillShape.Rectangle, 0);
    else
      FillOpaque(this._hdc, color, bounds, FillShape.Rectangle, 0);
  }

  /// <summary>
  /// Blends a fill whose colour is translucent. GDI brushes ignore alpha, so the shape is drawn opaque
  /// over a copy of the destination region and that copy is blended back with the colour's alpha as
  /// a constant: pixels the shape covered come out as the blend, the rest blend with themselves and
  /// stay as they were. The destination DC's clip applies to the blend.
  /// </summary>
  private void FillTranslucent(Color color, Rectangle bounds, FillShape shape, int radius) {
    var memoryDc = NativeMethods.CreateCompatibleDC(this._hdc);
    if (memoryDc == 0)
      return;

    var bitmap = NativeMethods.CreateCompatibleBitmap(this._hdc, bounds.Width, bounds.Height);
    if (bitmap == 0) {
      NativeMethods.DeleteDC(memoryDc);
      return;
    }

    var oldBitmap = NativeMethods.SelectObject(memoryDc, bitmap);
    NativeMethods.BitBlt(memoryDc, 0, 0, bounds.Width, bounds.Height, this._hdc, bounds.X, bounds.Y, NativeMethods.SRCCOPY);
    FillOpaque(memoryDc, color, new Rectangle(0, 0, bounds.Width, bounds.Height), shape, radius);

    var blend = new NativeMethods.BLENDFUNCTION {
      BlendOp = NativeMethods.AC_SRC_OVER,
      BlendFlags = 0,
      SourceConstantAlpha = color.A,
      AlphaFormat = 0,
    };
    NativeMethods.AlphaBlend(this._hdc, bounds.X, bounds.Y, bounds.Width, bounds.Height, memoryDc, 0, 0, bounds.Width, bounds.Height, blend);

    NativeMethods.SelectObject(memoryDc, oldBitmap);
    NativeMethods.DeleteObject(bitmap);
    NativeMethods.DeleteDC(memoryDc);
  }

  /// <summary>Draws a fill with the colour's alpha ignored — GDI's own behaviour.</summary>
  private static void FillOpaque(nint hdc, Color color, Rectangle bounds, FillShape shape, int radius) {
    var brush = GetBrush(color);
    if (brush == 0)
      return;

    if (shape == FillShape.Rectangle) {
      var rect = ToRect(bounds);
      NativeMethods.FillRect(hdc, in rect, brush);
      return;
    }

    // A matching pen paints the boundary so the whole shape is covered.
    var pen = GetPen(color, 1);
    if (pen == 0)
      return;

    var oldBrush = NativeMethods.SelectObject(hdc, brush);
    var oldPen = NativeMethods.SelectObject(hdc, pen);
    if (shape == FillShape.Ellipse)
      NativeMethods.Ellipse(hdc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    else
      NativeMethods.RoundRect(hdc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, 2 * radius, 2 * radius);

    NativeMethods.SelectObject(hdc, oldPen);
    NativeMethods.SelectObject(hdc, oldBrush);
  }

  /// <inheritdoc/>
  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var brush = GetBrush(color);
    if (brush == 0)
      return;

    var t = Math.Min(thickness, Math.Min(bounds.Width, bounds.Height));

    // Four filled edges honor an arbitrary thickness without a pen's centered-stroke quirks.
    FillEdge(bounds.X, bounds.Y, bounds.Width, t);                                   // top
    FillEdge(bounds.X, bounds.Bottom - t, bounds.Width, t);                          // bottom
    FillEdge(bounds.X, bounds.Y + t, t, bounds.Height - 2 * t);                      // left
    FillEdge(bounds.Right - t, bounds.Y + t, t, bounds.Height - 2 * t);             // right

    void FillEdge(int x, int y, int w, int h) {
      if (w <= 0 || h <= 0)
        return;

      var rect = new NativeMethods.RECT { left = x, top = y, right = x + w, bottom = y + h };
      NativeMethods.FillRect(this._hdc, in rect, brush);
    }
  }

  /// <inheritdoc/>
  public void FillEllipse(Color color, Rectangle bounds) {
    if (color.A == 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (this.FillSmooth(color, bounds, 0))
      return;

    if (color.A < 255)
      this.FillTranslucent(color, bounds, FillShape.Ellipse, 0);
    else
      FillOpaque(this._hdc, color, bounds, FillShape.Ellipse, 0);
  }

  /// <inheritdoc/>
  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (this.StrokeSmooth(color, bounds, -1, thickness))
      return;

    var pen = GetPen(color, thickness);
    if (pen == 0)
      return;

    // A stock hollow brush leaves the interior untouched — only the outline is stroked.
    var nullBrush = NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH);
    var oldPen = NativeMethods.SelectObject(this._hdc, pen);
    var oldBrush = NativeMethods.SelectObject(this._hdc, nullBrush);
    NativeMethods.Ellipse(this._hdc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    NativeMethods.SelectObject(this._hdc, oldBrush);
    NativeMethods.SelectObject(this._hdc, oldPen);
  }

  /// <inheritdoc/>
  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= 0) {
      this.FillRectangle(color, bounds);
      return;
    }

    if (color.A == 0 || this.FillSmooth(color, bounds, radius))
      return;

    if (color.A < 255)
      this.FillTranslucent(color, bounds, FillShape.RoundedRectangle, radius);
    else
      FillOpaque(this._hdc, color, bounds, FillShape.RoundedRectangle, radius);
  }

  /// <inheritdoc/>
  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) {
    if (thickness <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    radius = ClampRadius(radius, bounds);
    if (radius <= 0) {
      this.DrawRectangle(color, bounds, thickness);
      return;
    }

    if (this.StrokeSmooth(color, bounds, radius, thickness))
      return;

    var pen = GetPen(color, thickness);
    if (pen == 0)
      return;

    var nullBrush = NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH);
    var oldPen = NativeMethods.SelectObject(this._hdc, pen);
    var oldBrush = NativeMethods.SelectObject(this._hdc, nullBrush);
    NativeMethods.RoundRect(this._hdc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, 2 * radius, 2 * radius);
    NativeMethods.SelectObject(this._hdc, oldBrush);
    NativeMethods.SelectObject(this._hdc, oldPen);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A horizontal or vertical line stays a GDI line, pixel-exact; a slanted one is anti-aliased.
  /// </remarks>
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) {
    if (x1 != x2 && y1 != y2 && this.LineSmooth(color, x1, y1, x2, y2, thickness, DashStyle.Solid))
      return;

    var pen = GetPen(color, thickness);
    if (pen == 0)
      return;

    var oldPen = NativeMethods.SelectObject(this._hdc, pen);
    NativeMethods.MoveToEx(this._hdc, x1, y1, 0);
    NativeMethods.LineTo(this._hdc, x2, y2);
    NativeMethods.SelectObject(this._hdc, oldPen);
  }

  /// <inheritdoc/>
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (Strokes.Pattern(dashStyle).IsEmpty) {
      this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    if (thickness <= 0 || this.LineSmooth(color, x1, y1, x2, y2, thickness, dashStyle))
      return;

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    Strokes.Polyline(this, color, ends, thickness, dashStyle, closed: false);
  }

  /// <inheritdoc/>
  public unsafe void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (thickness <= 0 || points.Length < 2)
      return;

    var graphics = Win32Smooth.Begin(this._hdc, stroke: true);
    if (graphics == 0) {
      Strokes.Polyline(this, color, points, thickness, dashStyle, closed: false);
      return;
    }

    var pen = Win32Smooth.Pen(color, thickness, dashStyle);
    if (pen != 0) {
      fixed (Point* first = points)
        NativeMethods.GdipDrawLinesI(graphics, pen, first, points.Length);

      Win32Smooth.ReleasePen(pen);
    }

    Win32Smooth.End(graphics);
  }

  /// <inheritdoc/>
  public unsafe void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (thickness <= 0 || points.Length < 2)
      return;

    // GDI+ wants three points for a polygon; two make a line there and back.
    var graphics = points.Length < 3 ? 0 : Win32Smooth.Begin(this._hdc, stroke: true);
    if (graphics == 0) {
      Strokes.Polyline(this, color, points, thickness, dashStyle, closed: true);
      return;
    }

    var pen = Win32Smooth.Pen(color, thickness, dashStyle);
    if (pen != 0) {
      fixed (Point* first = points)
        NativeMethods.GdipDrawPolygonI(graphics, pen, first, points.Length);

      Win32Smooth.ReleasePen(pen);
    }

    Win32Smooth.End(graphics);
  }

  /// <inheritdoc/>
  public unsafe void FillPolygon(Color color, ReadOnlySpan<Point> points) {
    if (points.Length < 3 || color.A == 0)
      return;

    var graphics = Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0) {
      Strokes.FillPolygon(this, color, points);
      return;
    }

    var brush = Win32Smooth.Brush(color);
    if (brush != 0) {
      fixed (Point* first = points)
        NativeMethods.GdipFillPolygonI(graphics, brush, first, points.Length, NativeMethods.FillModeWinding);

      Win32Smooth.Release(brush);
    }

    Win32Smooth.End(graphics);
  }

  /// <inheritdoc/>
  public unsafe void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3 || color.A == 0)
      return;

    var graphics = Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0) {
      Strokes.FillPath(this, color, points, figureLengths, fillMode);
      return;
    }

    var mode = fillMode == FillMode.Alternate ? NativeMethods.FillModeAlternate : NativeMethods.FillModeWinding;
    var brush = Win32Smooth.Brush(color);
    if (brush != 0 && NativeMethods.GdipCreatePath(mode, out var path) == 0) {
      fixed (Point* first = points) {
        var offset = 0;
        foreach (var length in figureLengths) {
          var count = Math.Min(Math.Max(length, 0), points.Length - offset);
          if (count >= 3)
            NativeMethods.GdipAddPathPolygonI(path, first + offset, count);
          offset += count;
          if (offset >= points.Length)
            break;
        }
      }

      NativeMethods.GdipFillPath(graphics, brush, path);
      NativeMethods.GdipDeletePath(path);
    }

    if (brush != 0)
      Win32Smooth.Release(brush);
    Win32Smooth.End(graphics);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A GDI+ texture brush over the pattern's own pixels (pinned for the call, never copied on the managed
  /// heap), under the pattern's transform and with its wrap mode, which has GDI+'s values. Without GDI+ the
  /// default fills it from rectangles.
  /// </remarks>
  public unsafe void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    if (points.Length < 3)
      return;

    var graphics = Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0) {
      Patterns.FillPath(this, pattern, points, figureLengths, fillMode);
      return;
    }

    var m = pattern.Transform;
    fixed (int* pixels = pattern.Argb)
    fixed (Point* first = points) {
      if (NativeMethods.GdipCreateBitmapFromScan0(pattern.Width, pattern.Height, pattern.Width * 4, NativeMethods.PixelFormat32bppARGB, pixels, out var bitmap) == 0) {
        if (NativeMethods.GdipCreateTexture(bitmap, (int)pattern.Wrap, out var texture) == 0) {
          if (NativeMethods.GdipCreateMatrix2(m.M11, m.M12, m.M21, m.M22, m.M31, m.M32, out var matrix) == 0) {
            NativeMethods.GdipSetTextureTransform(texture, matrix);
            NativeMethods.GdipDeleteMatrix(matrix);
          }

          var mode = fillMode == FillMode.Alternate ? NativeMethods.FillModeAlternate : NativeMethods.FillModeWinding;
          if (NativeMethods.GdipCreatePath(mode, out var path) == 0) {
            var offset = 0;
            foreach (var length in figureLengths) {
              var count = Math.Min(Math.Max(length, 0), points.Length - offset);
              if (count >= 3)
                NativeMethods.GdipAddPathPolygonI(path, first + offset, count);
              offset += count;
              if (offset >= points.Length)
                break;
            }

            NativeMethods.GdipFillPath(graphics, texture, path);
            NativeMethods.GdipDeletePath(path);
          }

          Win32Smooth.Release(texture);
        }

        NativeMethods.GdipDisposeImage(bitmap);
      }
    }

    Win32Smooth.End(graphics);
  }

  /// <inheritdoc/>
  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
    if (thickness <= 0)
      return;

    var graphics = Win32Smooth.Begin(this._hdc, stroke: true);
    if (graphics == 0) {
      Strokes.Bezier(this, color, start, control1, control2, end, thickness, dashStyle);
      return;
    }

    var pen = Win32Smooth.Pen(color, thickness, dashStyle);
    if (pen != 0) {
      NativeMethods.GdipDrawBezierI(graphics, pen, start.X, start.Y, control1.X, control1.Y, control2.X, control2.Y, end.X, end.Y);
      Win32Smooth.ReleasePen(pen);
    }

    Win32Smooth.End(graphics);
  }

  /// <summary>
  /// Fills an ellipse (<paramref name="radius"/> 0) or a rounded rectangle anti-aliased, alpha
  /// included; <see langword="false"/> when GDI+ is unavailable and GDI has to draw it.
  /// </summary>
  private bool FillSmooth(Color color, Rectangle bounds, int radius) {
    var graphics = Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0)
      return false;

    var brush = Win32Smooth.Brush(color);
    if (brush != 0) {
      if (radius <= 0)
        NativeMethods.GdipFillEllipse(graphics, brush, bounds.X, bounds.Y, bounds.Width, bounds.Height);
      else {
        var path = RoundedPath(bounds.X, bounds.Y, bounds.Width, bounds.Height, radius);
        if (path != 0) {
          NativeMethods.GdipFillPath(graphics, brush, path);
          NativeMethods.GdipDeletePath(path);
        }
      }

      Win32Smooth.Release(brush);
    }

    Win32Smooth.End(graphics);
    return true;
  }

  /// <summary>
  /// Outlines an ellipse (<paramref name="radius"/> negative) or a rounded rectangle anti-aliased,
  /// the stroke lying inside <paramref name="bounds"/> as GDI's does and a rounded corner's outer edge
  /// following <see cref="FillRoundedRectangle"/>'s. <see langword="false"/> when GDI+ is unavailable.
  /// </summary>
  private bool StrokeSmooth(Color color, Rectangle bounds, int radius, int thickness) {
    if (!Win32Smooth.IsAvailable)
      return false;

    var half = thickness / 2f;
    float x = bounds.X + half, y = bounds.Y + half, width = bounds.Width - thickness, height = bounds.Height - thickness;
    if (width <= 0 || height <= 0) {
      // The stroke covers the whole shape.
      if (radius < 0)
        this.FillEllipse(color, bounds);
      else
        this.FillRoundedRectangle(color, bounds, radius);

      return true;
    }

    var graphics = Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0)
      return false;

    var pen = Win32Smooth.Pen(color, thickness, DashStyle.Solid);
    if (pen != 0) {
      if (radius < 0)
        NativeMethods.GdipDrawEllipse(graphics, pen, x, y, width, height);
      else {
        var path = RoundedPath(x, y, width, height, Math.Max(radius - half, 0.5f));
        if (path != 0) {
          NativeMethods.GdipDrawPath(graphics, pen, path);
          NativeMethods.GdipDeletePath(path);
        }
      }

      Win32Smooth.ReleasePen(pen);
    }

    Win32Smooth.End(graphics);
    return true;
  }

  /// <summary>Strokes one straight line anti-aliased; <see langword="false"/> when GDI+ is unavailable.</summary>
  private bool LineSmooth(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    var graphics = Win32Smooth.Begin(this._hdc, stroke: true);
    if (graphics == 0)
      return false;

    var pen = Win32Smooth.Pen(color, thickness, dashStyle);
    if (pen != 0) {
      NativeMethods.GdipDrawLine(graphics, pen, x1, y1, x2, y2);
      Win32Smooth.ReleasePen(pen);
    }

    Win32Smooth.End(graphics);
    return true;
  }

  /// <summary>A GDI+ path of a rectangle with quarter-circle corners of <paramref name="radius"/>; 0 on failure.</summary>
  private static nint RoundedPath(float x, float y, float width, float height, float radius) {
    if (NativeMethods.GdipCreatePath(NativeMethods.FillModeWinding, out var path) != 0)
      return 0;

    var d = Math.Min(2 * radius, Math.Min(width, height));
    NativeMethods.GdipAddPathArc(path, x, y, d, d, 180, 90);
    NativeMethods.GdipAddPathArc(path, x + width - d, y, d, d, 270, 90);
    NativeMethods.GdipAddPathArc(path, x + width - d, y + height - d, d, d, 0, 90);
    NativeMethods.GdipAddPathArc(path, x, y + height - d, d, d, 90, 90);
    NativeMethods.GdipClosePathFigure(path);
    return path;
  }

  /// <inheritdoc/>
  public void DrawText(
      string text,
      Font font,
      Color color,
      Rectangle bounds,
      ContentAlignment alignment = ContentAlignment.TopLeft) {
    if (string.IsNullOrEmpty(text))
      return;

    // Colour glyphs are the exception: the scan is a walk over the UTF-16 that allocates nothing and
    // stops at the first hit, so a string of plain text — nearly all of them — reaches the GDI call
    // below having paid nothing at all (PRD §13).
    if (ColorGlyphScan.MayContainColorGlyphs(text)
        && Win32ColorText.TryDraw(this._hdc, text, font, this._dpi, color, bounds, alignment))
      return;

    var hFont = Win32FontCache.Get(font, this._dpi);
    if (hFont == 0)
      return;

    var oldFont = NativeMethods.SelectObject(this._hdc, hFont);
    NativeMethods.SetBkMode(this._hdc, NativeMethods.TRANSPARENT);
    NativeMethods.SetTextColor(this._hdc, ToColorRef(color));

    var rect = ToRect(bounds);
    NativeMethods.DrawTextW(this._hdc, text, text.Length, ref rect, FormatFor(alignment));

    NativeMethods.SelectObject(this._hdc, oldFont);
  }

  /// <summary>
  /// Draws text turned a quarter, centred in <paramref name="bounds"/>, through a GDI font with an
  /// escapement: 2700 tenths of a degree reads top to bottom, 900 bottom to top. The pen position is the
  /// upright text's top-left corner, which the turn carries to the box's top-right (clockwise) or
  /// bottom-left (anticlockwise) corner.
  /// </summary>
  public unsafe void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
    if (string.IsNullOrEmpty(text))
      return;

    var size = MeasureText(this._hdc, text, font, this._dpi);
    var hFont = Win32FontCache.GetRotated(font, this._dpi, clockwise ? 2700 : 900);
    if (hFont == 0)
      return;

    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    var (x, y) = clockwise
        ? (cx + (size.Height / 2), cy - (size.Width / 2))
        : (cx - (size.Height / 2), cy + (size.Width / 2));

    this.PushClip(bounds);
    var oldFont = NativeMethods.SelectObject(this._hdc, hFont);
    NativeMethods.SetBkMode(this._hdc, NativeMethods.TRANSPARENT);
    NativeMethods.SetTextColor(this._hdc, ToColorRef(color));
    fixed (char* chars = text)
      NativeMethods.ExtTextOutW(this._hdc, x, y, 0, 0, chars, (uint)text.Length, 0);

    NativeMethods.SelectObject(this._hdc, oldFont);
    this.PopClip();
  }

  /// <inheritdoc/>
  public Size MeasureText(string text, Font font) => MeasureText(this._hdc, text, font, this._dpi);

  /// <summary>
  /// Measures <paramref name="text"/> in <paramref name="font"/> on an arbitrary DC — shared by the
  /// per-paint instance above and <see cref="Win32Backend.MeasureText"/>, which brings a screen DC.
  /// </summary>
  internal static Size MeasureText(nint hdc, string text, Font font, int dpi) {
    if (string.IsNullOrEmpty(text))
      return Size.Empty;

    // Measured by whichever renderer will paint it, so a caret lands where the glyph is.
    if (ColorGlyphScan.MayContainColorGlyphs(text) && Win32ColorText.TryMeasure(text, font, dpi, out var measured))
      return measured;

    var hFont = Win32FontCache.Get(font, dpi);
    if (hFont == 0)
      return Size.Empty;

    var oldFont = NativeMethods.SelectObject(hdc, hFont);
    Size result;

    if (text.IndexOf('\n') < 0) {
      NativeMethods.GetTextExtentPoint32W(hdc, text, text.Length, out var size);
      result = new Size(size.cx + Win32InkOverhang.Of(hFont, text, text.Length), size.cy);
    } else {
      var rect = new NativeMethods.RECT();
      NativeMethods.DrawTextW(
          hdc,
          text,
          text.Length,
          ref rect,
          NativeMethods.DT_CALCRECT | NativeMethods.DT_LEFT | NativeMethods.DT_WORDBREAK | NativeMethods.DT_NOPREFIX);
      result = new Size(rect.right - rect.left + LinesOverhang(hFont, text), rect.bottom - rect.top);
    }

    NativeMethods.SelectObject(hdc, oldFont);
    return result;
  }

  /// <summary>
  /// What Windows Forms' <c>Label.GetPreferredSizeCore</c> measures for <paramref name="text"/> (#653):
  /// <c>TextRenderer.MeasureText</c> without <c>NoPadding</c>, which is <c>DrawTextEx</c> with
  /// <c>DT_CALCRECT</c>, no width limit and glyph-overhang margins of <c>ceil(tmHeight / 6)</c> left and
  /// <c>ceil(tmHeight / 6 * 1.5)</c> right (dotnet/winforms <c>TextExtensions.GetTextMargins</c>, MIT;
  /// the factors are copied from there). The extent comes from <c>DrawTextEx</c> itself, so the line's
  /// ink overhang is not added: the right margin is what covers it in Windows Forms too.
  /// </summary>
  internal static unsafe Size MeasureLabelText(nint hdc, string text, Font font, int dpi) {
    if (string.IsNullOrEmpty(text))
      return Size.Empty;

    var hFont = Win32FontCache.Get(font, dpi);
    if (hFont == 0)
      return Size.Empty;

    var oldFont = NativeMethods.SelectObject(hdc, hFont);
    try {
      NativeMethods.GetTextMetricsW(hdc, out var metrics);
      var overhang = metrics.tmHeight / 6f;
      var margins = new NativeMethods.DRAWTEXTPARAMS {
        cbSize = (uint)sizeof(NativeMethods.DRAWTEXTPARAMS),
        iLeftMargin = (int)Math.Ceiling(overhang),
        iRightMargin = (int)Math.Ceiling(overhang * (1 + _ItalicPaddingFactor)),
      };

      // Colour glyphs are painted and measured by DirectWrite; the margins are the font's either way.
      if (ColorGlyphScan.MayContainColorGlyphs(text) && Win32ColorText.TryMeasure(text, font, dpi, out var measured))
        return new(measured.Width + margins.iLeftMargin + margins.iRightMargin, measured.Height);

      var rect = new NativeMethods.RECT { right = int.MaxValue, bottom = int.MaxValue };
      NativeMethods.DrawTextExW(hdc, text, text.Length, ref rect, NativeMethods.DT_CALCRECT | NativeMethods.DT_NOPREFIX, ref margins);
      return new(rect.right - rect.left, rect.bottom - rect.top);
    } finally {
      NativeMethods.SelectObject(hdc, oldFont);
    }
  }

  /// <summary>The extra right margin, in overhang paddings, Windows Forms keeps for italics (<c>ItalicPaddingFactor</c>).</summary>
  private const float _ItalicPaddingFactor = 1 / 2f;

  /// <summary>
  /// The widest <see cref="Win32InkOverhang"/> of the characters that end the lines of
  /// <paramref name="text"/>, so a multi-line measure covers its overhanging line ends too.
  /// </summary>
  private static int LinesOverhang(nint hFont, string text) {
    var widest = 0;
    var end = text.Length;
    while (end > 0) {
      var start = text.LastIndexOf('\n', end - 1);
      var last = end;
      while (last > start + 1 && text[last - 1] is '\r' or '\n')
        --last;

      if (last > start + 1)
        widest = Math.Max(widest, Win32InkOverhang.Of(hFont, text, last));

      end = start < 0 ? 0 : start;
    }

    return widest;
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks><c>AlphaBlend</c> takes no negative extent, so the image's flipped twin (made once and kept with it) is drawn instead.</remarks>
  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling)
      => this.DrawImage(image is Win32Image native ? native.Mirrored : image, bounds);

  public void DrawImage(IImage image, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(image);
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (image is Win32BitmapSurface surface) {
      this.DrawSurface(surface, bounds);
      return;
    }

    if (image is not Win32Image win32Image || win32Image.Handle == 0)
      return;

    var memoryDc = NativeMethods.CreateCompatibleDC(this._hdc);
    if (memoryDc == 0)
      return;

    var oldBitmap = NativeMethods.SelectObject(memoryDc, win32Image.Handle);

    var blend = new NativeMethods.BLENDFUNCTION {
      BlendOp = NativeMethods.AC_SRC_OVER,
      BlendFlags = 0,
      SourceConstantAlpha = 0xFF,
      AlphaFormat = NativeMethods.AC_SRC_ALPHA,
    };

    NativeMethods.AlphaBlend(
        this._hdc,
        bounds.X,
        bounds.Y,
        bounds.Width,
        bounds.Height,
        memoryDc,
        0,
        0,
        win32Image.Width,
        win32Image.Height,
        blend);

    NativeMethods.SelectObject(memoryDc, oldBitmap);
    NativeMethods.DeleteDC(memoryDc);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// GDI's own world transform (<c>GM_ADVANCED</c>, <c>SetWorldTransform</c>) around the ordinary text call, so
  /// the platform's text renderer rotates, shears and scales the glyphs; the clip stays in device pixels. Reset to
  /// the identity and the previous graphics mode afterwards.
  /// </remarks>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, System.Numerics.Matrix3x2 transform) {
    if (string.IsNullOrEmpty(text))
      return;

    IGraphics self = this;
    if (Transforms.IsTranslation(transform)) {
      self.DrawText(text, font, color, Transforms.Offset(bounds, transform), alignment, trimming);
      return;
    }

    var previous = NativeMethods.SetGraphicsMode(this._hdc, NativeMethods.GM_ADVANCED);
    var xform = new NativeMethods.XFORM { eM11 = transform.M11, eM12 = transform.M12, eM21 = transform.M21, eM22 = transform.M22, eDx = transform.M31, eDy = transform.M32 };
    if (previous == 0 || !NativeMethods.SetWorldTransform(this._hdc, in xform)) {
      if (previous != 0)
        NativeMethods.SetGraphicsMode(this._hdc, previous);
      self.DrawText(text, font, color, Transforms.Bounds(bounds, transform), alignment, trimming);
      return;
    }

    self.DrawText(text, font, color, bounds, alignment, trimming);
    NativeMethods.ModifyWorldTransform(this._hdc, in xform, NativeMethods.MWT_IDENTITY);
    NativeMethods.SetGraphicsMode(this._hdc, previous);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Through GDI+ under the transform: a bitmap over the image's own pixels (premultiplied, or the surface's with
  /// its alpha ignored), resampled nearest-neighbour for <see cref="ImageScaling.Crisp"/> and bilinearly otherwise.
  /// Without GDI+ the default fills the box with the image's pixels.
  /// </remarks>
  public unsafe void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, System.Numerics.Matrix3x2 transform) {
    ArgumentNullException.ThrowIfNull(image);
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var (bits, format) = image switch {
      Win32Image native => (native.Bits, NativeMethods.PixelFormat32bppPARGB),
      Win32BitmapSurface surface => (surface.Bits, NativeMethods.PixelFormat32bppRGB),
      _ => (0, 0),
    };
    var graphics = bits == 0 ? 0 : Win32Smooth.Begin(this._hdc, stroke: false);
    if (graphics == 0) {
      Transforms.DrawImage(this, image, bounds, scaling, transform);
      return;
    }

    if (image is Win32BitmapSurface)
      NativeMethods.GdiFlush();

    if (NativeMethods.GdipCreateBitmapFromScan0(image.Width, image.Height, image.Width * 4, format, (void*)bits, out var bitmap) == 0) {
      if (NativeMethods.GdipCreateMatrix2(transform.M11, transform.M12, transform.M21, transform.M22, transform.M31, transform.M32, out var matrix) == 0) {
        NativeMethods.GdipSetWorldTransform(graphics, matrix);
        NativeMethods.GdipDeleteMatrix(matrix);
      }

      NativeMethods.GdipSetInterpolationMode(graphics,
          scaling == ImageScaling.Crisp ? NativeMethods.InterpolationModeNearestNeighbor : NativeMethods.InterpolationModeHighQualityBilinear);
      NativeMethods.GdipDrawImageRectI(graphics, bitmap, bounds.X, bounds.Y, bounds.Width, bounds.Height);
      NativeMethods.GdipDisposeImage(bitmap);
    }

    Win32Smooth.End(graphics);
  }

  /// <summary>
  /// Copies an off-screen surface into <paramref name="bounds"/>, scaled to fit. Its DIB stays
  /// selected in its own DC, so the blit reads from there; the blend uses a constant alpha because the
  /// surface's alpha bytes are whatever GDI left in them (see <see cref="Win32BitmapSurface"/>).
  /// </summary>
  private void DrawSurface(Win32BitmapSurface surface, Rectangle bounds) {
    var source = surface.Hdc;
    if (source == 0 || source == this._hdc)
      return;

    var blend = new NativeMethods.BLENDFUNCTION {
      BlendOp = NativeMethods.AC_SRC_OVER,
      BlendFlags = 0,
      SourceConstantAlpha = 0xFF,
      AlphaFormat = 0,
    };

    NativeMethods.AlphaBlend(
        this._hdc,
        bounds.X,
        bounds.Y,
        bounds.Width,
        bounds.Height,
        source,
        0,
        0,
        surface.Width,
        surface.Height,
        blend);
  }

  /// <inheritdoc/>
  public void PushClip(Rectangle bounds) {
    var saved = NativeMethods.SaveDC(this._hdc);
    this._clipStack.Push(saved);
    NativeMethods.IntersectClipRect(this._hdc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
  }

  /// <inheritdoc/>
  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds)
      => Win32VisualStyles.Draw(this._hdc, this._dpi, part, state, bounds);

  /// <inheritdoc/>
  /// <remarks>
  /// A GDI polygon region (<c>CreatePolyPolygonRgn</c>, even-odd or winding) intersected into the DC's clip
  /// (<c>ExtSelectClipRgn</c> with <c>RGN_AND</c>) after a <c>SaveDC</c>, so <see cref="PopClip"/> restores it.
  /// GDI+ drawing picks the clip up from the DC.
  /// </remarks>
  public unsafe void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
    var saved = NativeMethods.SaveDC(this._hdc);
    this._clipStack.Push(saved);

    var counts = figureLengths.Length <= 64 ? stackalloc int[figureLengths.Length] : new int[figureLengths.Length];
    int figures = 0, offset = 0, used = 0;
    var gathered = points.Length <= 256 ? stackalloc Point[points.Length] : new Point[points.Length];
    foreach (var length in figureLengths) {
      var count = Math.Min(Math.Max(length, 0), points.Length - offset);
      if (count >= 3) {
        points.Slice(offset, count).CopyTo(gathered[used..]);
        used += count;
        counts[figures++] = count;
      }

      offset += count;
      if (offset >= points.Length)
        break;
    }

    if (figures == 0) {
      NativeMethods.IntersectClipRect(this._hdc, 0, 0, 0, 0);
      return;
    }

    nint region;
    fixed (Point* first = gathered)
    fixed (int* count = counts)
      region = NativeMethods.CreatePolyPolygonRgn(first, count, figures,
          fillMode == FillMode.Alternate ? NativeMethods.ALTERNATE : NativeMethods.WINDING);

    if (region == 0) {
      NativeMethods.IntersectClipRect(this._hdc, 0, 0, 0, 0);
      return;
    }

    NativeMethods.ExtSelectClipRgn(this._hdc, region, NativeMethods.RGN_AND);
    NativeMethods.DeleteObject(region);
  }

  /// <inheritdoc/>
  public void PopClip() {
    if (this._clipStack.Count == 0)
      return;

    var saved = this._clipStack.Pop();
    NativeMethods.RestoreDC(this._hdc, saved);
  }

  /// <summary>Limits a corner radius to half the rectangle's smaller dimension.</summary>
  private static int ClampRadius(int radius, Rectangle bounds)
      => Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);

  /// <summary>Returns the cached solid brush for a color, creating it on first use.</summary>
  private static nint GetBrush(Color color) {
    var key = ToColorRef(color);
    if (_brushes.TryGetValue(key, out var brush))
      return brush;

    TrimCache(_brushes);
    brush = NativeMethods.CreateSolidBrush(key);
    if (brush != 0)
      _brushes[key] = brush;

    return brush;
  }

  /// <summary>Returns the cached solid pen for a color and thickness, creating it on first use.</summary>
  private static nint GetPen(Color color, int thickness) {
    var key = ToColorRef(color) | ((ulong)(uint)thickness << 32);
    if (_pens.TryGetValue(key, out var pen))
      return pen;

    TrimCache(_pens);
    pen = NativeMethods.CreatePen(NativeMethods.PS_SOLID, thickness, ToColorRef(color));
    if (pen != 0)
      _pens[key] = pen;

    return pen;
  }

  /// <summary>Deletes and forgets every cached GDI object once <paramref name="cache"/> hits the ceiling.</summary>
  private static void TrimCache<TKey>(Dictionary<TKey, nint> cache) where TKey : notnull {
    if (cache.Count < _CacheLimit)
      return;

    foreach (var handle in cache.Values)
      NativeMethods.DeleteObject(handle);

    cache.Clear();
  }

  /// <summary>Converts a managed color to a Win32 <c>COLORREF</c> (0x00BBGGRR); alpha is dropped for GDI.</summary>
  private static uint ToColorRef(Color color)
      => (uint)(color.R | (color.G << 8) | (color.B << 16));

  /// <summary>Converts a managed rectangle to a Win32 edge <see cref="NativeMethods.RECT"/>.</summary>
  private static NativeMethods.RECT ToRect(Rectangle bounds)
      => new() { left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom };

  /// <summary>Maps a nine-point alignment to the corresponding <c>DT_*</c> format flags.</summary>
  private static uint FormatFor(ContentAlignment alignment) {
    var format = NativeMethods.DT_NOPREFIX;

    switch (alignment) {
      case ContentAlignment.TopCenter:
      case ContentAlignment.MiddleCenter:
      case ContentAlignment.BottomCenter:
        format |= NativeMethods.DT_CENTER;
        break;
      case ContentAlignment.TopRight:
      case ContentAlignment.MiddleRight:
      case ContentAlignment.BottomRight:
        format |= NativeMethods.DT_RIGHT;
        break;
      default:
        format |= NativeMethods.DT_LEFT;
        break;
    }

    switch (alignment) {
      case ContentAlignment.MiddleLeft:
      case ContentAlignment.MiddleCenter:
      case ContentAlignment.MiddleRight:
        // DT_VCENTER only takes effect on a single line.
        format |= NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE;
        break;
      case ContentAlignment.BottomLeft:
      case ContentAlignment.BottomCenter:
      case ContentAlignment.BottomRight:
        format |= NativeMethods.DT_BOTTOM | NativeMethods.DT_SINGLELINE;
        break;
      default:
        format |= NativeMethods.DT_TOP;
        break;
    }

    return format;
  }
}
