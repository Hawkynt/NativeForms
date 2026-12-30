using System.Buffers;
using System.Drawing;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The defaults behind <see cref="IGraphics.DrawText(string, Font, Color, Rectangle, ContentAlignment, TextTrimming, Matrix3x2)"/>
/// and <see cref="IGraphics.DrawImage(IImage, Rectangle, ImageScaling, Matrix3x2)"/>, and the geometry the wrapping
/// surfaces share. Nothing here allocates on the managed heap.
/// </summary>
internal static class Transforms {
  /// <summary>Whether <paramref name="m"/> only moves: no scale, rotation or shear.</summary>
  internal static bool IsTranslation(Matrix3x2 m) => m.M11 == 1 && m.M12 == 0 && m.M21 == 0 && m.M22 == 1;

  /// <summary>Whether <paramref name="m"/> keeps a rectangle's edges horizontal and vertical.</summary>
  internal static bool IsAxisAligned(Matrix3x2 m) => m.M12 == 0 && m.M21 == 0;

  /// <summary><paramref name="bounds"/> moved by the translation of <paramref name="m"/>, rounded to whole pixels.</summary>
  internal static Rectangle Offset(Rectangle bounds, Matrix3x2 m)
      => new(bounds.X + (int)MathF.Round(m.M31), bounds.Y + (int)MathF.Round(m.M32), bounds.Width, bounds.Height);

  /// <summary>The device pixels around <paramref name="bounds"/> once mapped through <paramref name="m"/>.</summary>
  internal static Rectangle Bounds(Rectangle bounds, Matrix3x2 m) {
    Span<Vector2> corners = stackalloc Vector2[4];
    Corners(bounds, m, corners);
    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var c in corners)
      (left, top, right, bottom) = (MathF.Min(left, c.X), MathF.Min(top, c.Y), MathF.Max(right, c.X), MathF.Max(bottom, c.Y));
    return Rectangle.FromLTRB((int)MathF.Round(left), (int)MathF.Round(top), (int)MathF.Round(right), (int)MathF.Round(bottom));
  }

  /// <summary>The corners of <paramref name="bounds"/> through <paramref name="m"/>, clockwise from the top left.</summary>
  internal static void Corners(Rectangle bounds, Matrix3x2 m, Span<Vector2> into) {
    into[0] = Vector2.Transform(new(bounds.Left, bounds.Top), m);
    into[1] = Vector2.Transform(new(bounds.Right, bounds.Top), m);
    into[2] = Vector2.Transform(new(bounds.Right, bounds.Bottom), m);
    into[3] = Vector2.Transform(new(bounds.Left, bounds.Bottom), m);
  }

  internal static void DrawImage(IGraphics g, IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 m) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (IsAxisAligned(m)) {
      var box = Bounds(bounds, m);
      if (m.M11 < 0 && m.M22 > 0)
        g.DrawImageMirrored(image, box, scaling);
      else
        g.DrawImage(image, box, scaling);
      return;
    }

    var count = image.Width * image.Height;
    var pixels = count > 0 ? ArrayPool<int>.Shared.Rent(count) : null;
    try {
      if (pixels is null || !image.TryCopyPixels(pixels.AsSpan(0, count))) {
        g.DrawImage(image, Bounds(bounds, m), scaling);
        return;
      }

      // The image's pixels onto its box, then the box through the transform.
      var place = Matrix3x2.CreateScale((float)bounds.Width / image.Width, (float)bounds.Height / image.Height)
          * Matrix3x2.CreateTranslation(bounds.X, bounds.Y) * m;
      Span<Vector2> corners = stackalloc Vector2[4];
      Corners(bounds, m, corners);
      Span<Point> polygon = stackalloc Point[4];
      for (var i = 0; i < 4; ++i)
        polygon[i] = new((int)MathF.Round(corners[i].X), (int)MathF.Round(corners[i].Y));
      ReadOnlySpan<int> one = [4];
      g.FillPath(new PixelPattern(pixels.AsSpan(0, count), image.Width, image.Height, place, PatternWrap.Clamp), polygon, one, FillMode.Winding);
    } finally {
      if (pixels is not null)
        ArrayPool<int>.Shared.Return(pixels);
    }
  }
}
