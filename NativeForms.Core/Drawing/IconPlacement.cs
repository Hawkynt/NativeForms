using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Where an image lands in a box under <see cref="ImageScaling"/>, and the draw that puts it there —
/// shared by every control that paints an icon into a slot.
/// </summary>
internal static class IconPlacement {

  /// <summary>The device pixels behind <paramref name="box"/> on <paramref name="g"/>: what an image variant should measure to be drawn unscaled.</summary>
  internal static Size DeviceSize(IGraphics g, Size box) {
    var scale = Scale(g);
    return scale == 1 ? box : new((int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale));
  }

  /// <summary>
  /// The rectangle a <paramref name="width"/> × <paramref name="height"/> pixel image is drawn into
  /// inside <paramref name="box"/> on a surface with <paramref name="deviceScale"/> device pixels per
  /// unit: the box itself for <see cref="ImageScaling.Smooth"/> or an image at least as large as the box,
  /// otherwise the image enlarged by the largest whole factor that fits, centred. An image list hands
  /// over a copy already at the box's device size, which lands on the box itself.
  /// </summary>
  internal static Rectangle Place(int width, int height, Rectangle box, double deviceScale, ImageScaling scaling) {
    if (scaling != ImageScaling.Crisp || width <= 0 || height <= 0 || box.Width <= 0 || box.Height <= 0)
      return box;

    var boxWidth = box.Width * deviceScale;
    var boxHeight = box.Height * deviceScale;
    if (width >= boxWidth || height >= boxHeight)
      return box;

    var factor = Math.Max(1, (int)Math.Min(Math.Floor(boxWidth / width), Math.Floor(boxHeight / height)));
    var drawnWidth = (int)Math.Round(width * factor / deviceScale);
    var drawnHeight = (int)Math.Round(height * factor / deviceScale);
    return new(box.X + ((box.Width - drawnWidth) / 2), box.Y + ((box.Height - drawnHeight) / 2), drawnWidth, drawnHeight);
  }

  /// <summary>Draws <paramref name="image"/> into <paramref name="box"/> as <paramref name="scaling"/> places it, and returns where it landed.</summary>
  internal static Rectangle Draw(IGraphics g, IImage image, Rectangle box, ImageScaling scaling = ImageScaling.Crisp, bool mirrored = false) {
    var placed = Place(image.Width, image.Height, box, Scale(g), scaling);
    if (mirrored)
      g.DrawImageMirrored(image, placed, scaling);
    else
      g.DrawImage(image, placed, scaling);

    return placed;
  }

  private static double Scale(IGraphics g) => g.DeviceScale is var scale && scale > 0 && double.IsFinite(scale) ? scale : 1;
}
