using System.Buffers;
using System.Drawing;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The default behind <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>:
/// the path is scanned row by row as <see cref="Strokes.FillPath"/> scans it, and every run of pixels whose
/// centres are inside is filled one rectangle per stretch of equal pattern colour, sampled at the pixel
/// centre. Exact on any surface that fills rectangles; nothing here allocates on the managed heap.
/// </summary>
internal static class Patterns {
  private const int _StackCrossings = 64;

  internal static void FillPath(IGraphics g, in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> lengths, FillMode mode) {
    if (points.Length < 3 || !Matrix3x2.Invert(pattern.Transform, out var inverse))
      return;

    int top = int.MaxValue, bottom = int.MinValue;
    foreach (var p in points) {
      top = Math.Min(top, p.Y);
      bottom = Math.Max(bottom, p.Y);
    }

    Strokes.Crossing[]? rented = null;
    var crossings = points.Length <= _StackCrossings
        ? stackalloc Strokes.Crossing[points.Length]
        : rented = ArrayPool<Strokes.Crossing>.Shared.Rent(points.Length);
    try {
      for (var y = top; y < bottom; ++y) {
        var count = 0;
        var offset = 0;
        foreach (var length in lengths) {
          var figure = Math.Min(Math.Max(length, 0), points.Length - offset);
          if (figure >= 3)
            count = Strokes.RowCrossings(points.Slice(offset, figure), y + 0.5, crossings, count);
          offset += figure;
          if (offset >= points.Length)
            break;
        }

        var winding = 0;
        var start = 0.0;
        for (var k = 0; k < count; ++k) {
          var before = Inside(winding, mode);
          winding += mode == FillMode.Winding ? crossings[k].Direction : 1;
          var after = Inside(winding, mode);
          if (!before && after) {
            start = crossings[k].X;
            continue;
          }

          if (!before || after)
            continue;

          var left = (int)Math.Ceiling(start - 0.5);
          var right = (int)Math.Ceiling(crossings[k].X - 0.5);
          if (right > left)
            FillRun(g, pattern, inverse, left, right, y);
        }
      }
    } finally {
      if (rented is not null)
        ArrayPool<Strokes.Crossing>.Shared.Return(rented);
    }

    static bool Inside(int winding, FillMode mode) => mode == FillMode.Winding ? winding != 0 : (winding & 1) != 0;
  }

  /// <summary>Fills pixels <paramref name="left"/> to <paramref name="right"/> (exclusive) of row <paramref name="y"/>, one rectangle per stretch of one colour.</summary>
  private static void FillRun(IGraphics g, in PixelPattern pattern, Matrix3x2 inverse, int left, int right, int y) {
    var runStart = left;
    var runColor = Sample(pattern, inverse, left, y);
    for (var x = left + 1; x <= right; ++x) {
      var color = x < right ? Sample(pattern, inverse, x, y) : ~runColor;
      if (color == runColor)
        continue;

      if (((uint)runColor >> 24) != 0)
        g.FillRectangle(Color.FromArgb(runColor), new(runStart, y, x - runStart, 1));
      runStart = x;
      runColor = color;
    }
  }

  internal static int Sample(in PixelPattern pattern, Matrix3x2 inverse, int x, int y) {
    var at = Vector2.Transform(new Vector2(x + 0.5f, y + 0.5f), inverse);
    return pattern.Sample(at.X, at.Y);
  }
}
