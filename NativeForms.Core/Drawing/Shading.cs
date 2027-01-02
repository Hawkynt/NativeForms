using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Gradients and shadows composed from the fills every backend already has, so the geometry is the
/// same on GDI, Cairo and Core Graphics — and on any third-party <see cref="IGraphics"/>.
/// </summary>
internal static class Shading {
  /// <summary>One span per row (or column) in its exactly interpolated colour, inset to the rounded
  /// outline when <paramref name="radius"/> is positive.</summary>
  internal static void FillGradient(IGraphics g, Color start, Color end, Rectangle bounds, GradientDirection direction, int radius) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var vertical = direction == GradientDirection.Vertical;
    var steps = vertical ? bounds.Height : bounds.Width;
    var across = vertical ? bounds.Width : bounds.Height;
    radius = Math.Clamp(radius, 0, Math.Min(bounds.Width, bounds.Height) / 2);

    for (var i = 0; i < steps; ++i) {
      var inset = Inset(i, steps, radius);
      var length = across - (2 * inset);
      if (length <= 0)
        continue;

      var color = Lerp(start, end, i, steps - 1);
      var span = vertical
          ? new Rectangle(bounds.X + inset, bounds.Y + i, length, 1)
          : new Rectangle(bounds.X + i, bounds.Y + inset, 1, length);
      g.FillRectangle(color, span);
    }
  }

  /// <summary>
  /// <paramref name="blur"/> translucent rounded layers around the offset shape, outermost first,
  /// each one pixel larger than the next. Where all of them overlap they compose to
  /// <paramref name="color"/>'s alpha; the band around it is covered by fewer and fades out.
  /// </summary>
  internal static void DrawShadow(IGraphics g, Rectangle shape, int radius, Point offset, int blur, Color color) {
    if (shape.Width <= 0 || shape.Height <= 0 || color.A == 0)
      return;

    var core = shape with { X = shape.X + offset.X, Y = shape.Y + offset.Y };
    radius = Math.Max(0, radius);
    if (blur <= 0) {
      g.FillRoundedRectangle(color, core, radius);
      return;
    }

    // 1 - (1 - a)^blur = A  →  a = 1 - (1 - A)^(1/blur), per layer.
    var target = color.A / 255.0;
    var perLayer = target >= 1 ? 1.0 - Math.Pow(1.0 / 255, 1.0 / blur) : 1.0 - Math.Pow(1.0 - target, 1.0 / blur);
    var alpha = Math.Clamp((int)Math.Round(perLayer * 255), 1, 255);
    var layer = Color.FromArgb(alpha, color.R, color.G, color.B);

    for (var k = blur; k >= 1; --k)
      g.FillRoundedRectangle(layer, Rectangle.Inflate(core, k, k), radius + k);
  }

  /// <summary>How far span <paramref name="i"/> of <paramref name="steps"/> is pulled in by a
  /// corner of <paramref name="radius"/>: 0 along the straight edges.</summary>
  private static int Inset(int i, int steps, int radius) {
    var fromEdge = Math.Min(i, steps - 1 - i);
    if (fromEdge >= radius)
      return 0;

    var dy = radius - (fromEdge + 0.5);
    return (int)Math.Round(radius - Math.Sqrt((radius * radius) - (dy * dy)));
  }

  /// <summary>Channel-wise linear interpolation, alpha included; step 0 is exactly
  /// <paramref name="from"/> and step <paramref name="last"/> exactly <paramref name="to"/>.</summary>
  private static Color Lerp(Color from, Color to, int step, int last) {
    if (last <= 0)
      return from;

    return Color.FromArgb(Mix(from.A, to.A), Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));

    int Mix(byte a, byte b) => ((a * (last - step)) + (b * step) + (last / 2)) / last;
  }
}
