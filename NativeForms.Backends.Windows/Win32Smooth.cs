using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Anti-aliased drawing on a GDI device context through the GDI+ flat API. GDI rasterizes every
/// edge at full or no coverage, so an ellipse, a rounded corner or a slanted line comes out jagged;
/// GDI+ blends edge pixels by coverage, as Cairo does on GTK. A GDI+ graphics object is made for each
/// shape and released right after it: it takes the DC's clip and origin when it is made, so it always
/// sees the clip <see cref="Win32Graphics.PushClip(System.Drawing.Rectangle)"/> left, and releasing it flushes the shape before
/// the next GDI call draws over it. Nothing here allocates on the managed heap.
/// </summary>
/// <remarks>
/// GDI+ ships with every Windows since XP. Should it fail to start all the same, <see cref="Begin"/>
/// answers 0 and <see cref="Win32Graphics"/> falls back to its aliased GDI drawing — the shapes are
/// still drawn, only with hard edges.
/// </remarks>
internal static class Win32Smooth {
  /// <summary>0 before the first use, 1 once GDI+ is running, -1 when it could not be started.</summary>
  private static int _state;

  /// <summary>Set in <see cref="RenderingMode.Lite"/>: <see cref="Begin"/> hands out no anti-aliasing
  /// graphics, so every caller takes its plain GDI fall-back.</summary>
  internal static bool Lite { get; set; }

  /// <summary>Whether GDI+ is running, starting it on first use.</summary>
  internal static bool IsAvailable {
    get {
      if (_state == 0)
        Start();

      return _state > 0;
    }
  }

  private static void Start() {
    try {
      var input = new NativeMethods.GdiplusStartupInput { GdiplusVersion = 1 };
      _state = NativeMethods.GdiplusStartup(out _, in input, 0) == 0 ? 1 : -1;
    } catch (DllNotFoundException) {
      _state = -1;
    } catch (EntryPointNotFoundException) {
      _state = -1;
    }
  }

  /// <summary>
  /// An anti-aliasing GDI+ graphics object on <paramref name="hdc"/>, or 0 when GDI+ is unavailable.
  /// Pixel (x, y) covers [x, x+1) × [y, y+1), as in Cairo; for a <paramref name="stroke"/> the origin
  /// moves half a pixel so a line through integer points runs along pixel centres and a one-pixel
  /// horizontal or vertical stroke covers exactly one row or column. Release it with <see cref="End"/>.
  /// </summary>
  internal static nint Begin(nint hdc, bool stroke) {
    if (Lite || !IsAvailable || NativeMethods.GdipCreateFromHDC(hdc, out var graphics) != 0)
      return 0;

    NativeMethods.GdipSetSmoothingMode(graphics, NativeMethods.SmoothingModeAntiAlias);
    NativeMethods.GdipSetPixelOffsetMode(graphics, NativeMethods.PixelOffsetModeHalf);
    if (stroke)
      NativeMethods.GdipTranslateWorldTransform(graphics, 0.5f, 0.5f, NativeMethods.MatrixOrderPrepend);

    return graphics;
  }

  /// <summary>Releases a graphics object from <see cref="Begin"/>, flushing its drawing into the DC.</summary>
  internal static void End(nint graphics) => NativeMethods.GdipDeleteGraphics(graphics);

  /// <summary>A solid brush of <paramref name="color"/>, alpha included; release it with <see cref="Release"/>.</summary>
  internal static nint Brush(Color color)
      => NativeMethods.GdipCreateSolidFill((uint)color.ToArgb(), out var brush) == 0 ? brush : 0;

  /// <summary>
  /// A pen of <paramref name="color"/> (alpha included), <paramref name="thickness"/> pixels wide and
  /// dashed as <paramref name="dashStyle"/> asks — GDI+'s predefined patterns have the same lengths as
  /// <see cref="DashStyle"/>. The pattern starts half a pixel before the stroke, on the pixel edge
  /// the first point names, so the dots of a horizontal or vertical one-pixel line fall on whole
  /// pixels instead of straddling two. Release it with <see cref="ReleasePen"/>.
  /// </summary>
  internal static nint Pen(Color color, int thickness, DashStyle dashStyle) {
    var width = Math.Max(1, thickness);
    if (NativeMethods.GdipCreatePen1((uint)color.ToArgb(), width, NativeMethods.UnitPixel, out var pen) != 0)
      return 0;

    if (!Strokes.Pattern(dashStyle).IsEmpty) {
      NativeMethods.GdipSetPenDashStyle(pen, (int)dashStyle);
      NativeMethods.GdipSetPenDashOffset(pen, 0.5f / width);
    }

    return pen;
  }

  /// <summary>Releases a brush from <see cref="Brush"/>.</summary>
  internal static void Release(nint brush) => NativeMethods.GdipDeleteBrush(brush);

  /// <summary>Releases a pen from <see cref="Pen"/>.</summary>
  internal static void ReleasePen(nint pen) => NativeMethods.GdipDeletePen(pen);
}
