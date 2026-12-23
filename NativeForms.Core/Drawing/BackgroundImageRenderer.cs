using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Lays a background image out over a client area and draws it, as WinForms'
/// <c>ControlPaint.DrawBackgroundImage</c> does: converted from its MIT-licensed source
/// (<c>CalculateBackgroundImageRectangle</c>), with the texture brush of <see cref="ImageLayout.Tile"/>
/// replaced by one draw per visible tile. Shared by the owner-drawn paint path and by the window peers
/// of every backend, so a form and a panel place the same image the same way.
/// </summary>
internal static class BackgroundImageRenderer {
  /// <summary>
  /// Where a <paramref name="image"/>-sized picture lands inside <paramref name="bounds"/> under
  /// <paramref name="layout"/>: the first tile for <see cref="ImageLayout.Tile"/>, the one rectangle
  /// otherwise. A centred image larger than the bounds starts at their top-left corner, as in WinForms.
  /// </summary>
  internal static Rectangle Place(Rectangle bounds, Size image, ImageLayout layout, bool rightToLeft = false) {
    var result = new Rectangle(bounds.Location, image);
    switch (layout) {
      case ImageLayout.Stretch:
        return bounds;

      case ImageLayout.Center:
        if (bounds.Width > image.Width)
          result.X += (bounds.Width - image.Width) / 2;
        if (bounds.Height > image.Height)
          result.Y += (bounds.Height - image.Height) / 2;
        return result;

      case ImageLayout.Zoom:
        if (image.Width <= 0 || image.Height <= 0)
          return bounds;

        var xRatio = bounds.Width / (float)image.Width;
        var yRatio = bounds.Height / (float)image.Height;
        if (xRatio < yRatio) {
          result.Width = bounds.Width;
          result.Height = (int)((image.Height * xRatio) + .5f);
          result.Y += (bounds.Height - result.Height) / 2;
        } else {
          result.Height = bounds.Height;
          result.Width = (int)((image.Width * yRatio) + .5f);
          result.X += (bounds.Width - result.Width) / 2;
        }

        return result;

      case ImageLayout.None:
        // Only the unscaled layout mirrors: the others are centred or fill the area anyway.
        if (rightToLeft)
          result.X = bounds.Right - image.Width;
        return result;

      case ImageLayout.Tile:
      default:
        return result;
    }
  }

  /// <summary>
  /// Draws <paramref name="image"/> over <paramref name="bounds"/> under <paramref name="layout"/>,
  /// clipped to the bounds. <paramref name="clip"/> is the area being repainted: tiles wholly outside it
  /// are skipped. Allocation-free — a tiled background is a loop of draws, not a brush.
  /// </summary>
  internal static void Paint(IGraphics graphics, IImage image, ImageLayout layout, Rectangle bounds, Rectangle clip, bool rightToLeft = false) {
    var width = image.Width;
    var height = image.Height;
    if (width <= 0 || height <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var visible = Rectangle.Intersect(bounds, clip);
    if (visible.Width <= 0 || visible.Height <= 0)
      return;

    graphics.PushClip(bounds);
    try {
      if (layout != ImageLayout.Tile) {
        graphics.DrawImage(image, Place(bounds, new(width, height), layout, rightToLeft));
        return;
      }

      // The tiles stay anchored to the bounds' corner whatever is repainted, so a partial repaint
      // continues the pattern seamlessly; only the rows and columns that meet the clip are drawn.
      var firstColumn = (visible.X - bounds.X) / width;
      var firstRow = (visible.Y - bounds.Y) / height;
      for (var y = bounds.Y + (firstRow * height); y < visible.Bottom; y += height)
        for (var x = bounds.X + (firstColumn * width); x < visible.Right; x += width)
          graphics.DrawImage(image, new(x, y, width, height));
    } finally {
      graphics.PopClip();
    }
  }
}
