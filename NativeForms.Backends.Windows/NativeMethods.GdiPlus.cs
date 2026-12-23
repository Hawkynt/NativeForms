using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The GDI+ flat API — the C entry points of <c>gdiplus.dll</c> that the C++ wrapper classes (and
/// <c>System.Drawing</c>) are built on. <see cref="Win32Graphics"/> uses them for the shapes GDI
/// cannot anti-alias: ellipses, rounded rectangles, slanted lines, polygons, curves and dashed
/// strokes. Every call takes and returns blittable handles and numbers, so the binding is
/// source-generated and trim/AOT safe. Each returns a <c>GpStatus</c>, 0 on success.
/// </summary>
internal static unsafe partial class NativeMethods {
  private const string _GdiPlus = "gdiplus.dll";

  /// <summary><c>SmoothingModeAntiAlias</c>: edges blended by coverage.</summary>
  internal const int SmoothingModeAntiAlias = 4;

  /// <summary><c>PixelOffsetModeHalf</c>: pixel (x, y) covers [x, x+1) × [y, y+1), as in Cairo.</summary>
  internal const int PixelOffsetModeHalf = 4;

  /// <summary><c>UnitPixel</c>: pen widths in device pixels.</summary>
  internal const int UnitPixel = 2;

  /// <summary><c>FillModeWinding</c>: the nonzero winding rule.</summary>
  internal const int FillModeWinding = 1;

  /// <summary><c>FillModeAlternate</c>: the even-odd rule.</summary>
  internal const int FillModeAlternate = 0;

  /// <summary><c>MatrixOrderPrepend</c>.</summary>
  internal const int MatrixOrderPrepend = 0;

  /// <summary>The <c>GdiplusStartupInput</c> structure.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct GdiplusStartupInput {
    public uint GdiplusVersion;
    public nint DebugEventCallback;
    public int SuppressBackgroundThread;
    public int SuppressExternalCodecs;
  }

  /// <summary>Initializes GDI+ for the process.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdiplusStartup(out nuint token, in GdiplusStartupInput input, nint output);

  /// <summary>Creates a graphics object drawing into <paramref name="hdc"/>, under its current clip and origin.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipCreateFromHDC(nint hdc, out nint graphics);

  /// <summary>Releases a graphics object, flushing what it drew into the DC.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDeleteGraphics(nint graphics);

  /// <summary>Sets the anti-aliasing mode of a graphics object.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipSetSmoothingMode(nint graphics, int smoothingMode);

  /// <summary>Sets where pixel centres lie relative to integer coordinates.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipSetPixelOffsetMode(nint graphics, int pixelOffsetMode);

  /// <summary>Moves the world origin.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipTranslateWorldTransform(nint graphics, float dx, float dy, int order);

  /// <summary>Creates a solid brush of an ARGB colour.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipCreateSolidFill(uint argb, out nint brush);

  /// <summary>Releases a brush.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDeleteBrush(nint brush);

  /// <summary>Creates a pen of an ARGB colour and a width in <paramref name="unit"/>.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipCreatePen1(uint argb, float width, int unit, out nint pen);

  /// <summary>Releases a pen.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDeletePen(nint pen);

  /// <summary>Sets a pen's predefined dash style (solid, dash, dot, dash-dot, dash-dot-dot).</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipSetPenDashStyle(nint pen, int dashStyle);

  /// <summary>Shifts the dash pattern along the stroke, in multiples of the pen width.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipSetPenDashOffset(nint pen, float offset);

  /// <summary>Fills an ellipse inscribed in a rectangle.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipFillEllipse(nint graphics, nint brush, float x, float y, float width, float height);

  /// <summary>Strokes an ellipse inscribed in a rectangle.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawEllipse(nint graphics, nint pen, float x, float y, float width, float height);

  /// <summary>Strokes a straight line.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawLine(nint graphics, nint pen, float x1, float y1, float x2, float y2);

  /// <summary>Strokes an open polyline through integer points.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawLinesI(nint graphics, nint pen, Point* points, int count);

  /// <summary>Strokes a closed polygon through integer points.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawPolygonI(nint graphics, nint pen, Point* points, int count);

  /// <summary>Fills a polygon through integer points by the given fill mode.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipFillPolygonI(nint graphics, nint brush, Point* points, int count, int fillMode);

  /// <summary>Strokes a cubic Bezier curve.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawBezierI(nint graphics, nint pen, int x1, int y1, int x2, int y2, int x3, int y3, int x4, int y4);

  /// <summary>Creates an empty path.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipCreatePath(int fillMode, out nint path);

  /// <summary>Releases a path.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDeletePath(nint path);

  /// <summary>Appends an elliptical arc to the current figure.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipAddPathArc(nint path, float x, float y, float width, float height, float startAngle, float sweepAngle);

  /// <summary>Appends a closed polygon through integer points to the path as a figure of its own.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipAddPathPolygonI(nint path, Point* points, int count);

  /// <summary>Closes the current figure.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipClosePathFigure(nint path);

  /// <summary>Fills a path.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipFillPath(nint graphics, nint brush, nint path);

  /// <summary>Strokes a path.</summary>
  [LibraryImport(_GdiPlus)]
  internal static partial int GdipDrawPath(nint graphics, nint pen, nint path);
}
