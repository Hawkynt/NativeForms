using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>The default member behind <see cref="IGraphics.PushClip(ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/>.</summary>
internal static class Clips {
  /// <summary>The smallest rectangle holding every point; empty for no points.</summary>
  internal static Rectangle Bounds(ReadOnlySpan<Point> points) {
    if (points.IsEmpty)
      return Rectangle.Empty;

    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points) {
      left = Math.Min(left, p.X);
      top = Math.Min(top, p.Y);
      right = Math.Max(right, p.X);
      bottom = Math.Max(bottom, p.Y);
    }

    return Rectangle.FromLTRB(left, top, right, bottom);
  }
}
