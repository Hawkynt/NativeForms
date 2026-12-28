using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// GDI+'s image edits on the toolkit's <see cref="IImage"/> (#768). A NativeForms image never changes, so each edit
/// is a new image of the running backend: <c>RotateFlipped</c> and <c>MadeTransparent</c> are what the importer
/// assigns for GDI+'s in-place <c>RotateFlip</c> and <c>MakeTransparent</c>; <c>Clone(rectangle, format)</c> crops and
/// <c>GetThumbnailImage</c> scales.
/// </summary>
public static class ImageEditCompat {
  extension(IImage image) {
    /// <summary>The image turned and flipped as <paramref name="rotateFlipType"/> says, as GDI+'s <c>Image.RotateFlip</c> leaves it.</summary>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage RotateFlipped(Drawing.RotateFlipType rotateFlipType) {
      var (w, h) = (image.Width, image.Height);
      var source = Pixels(image);
      var turns = (int)rotateFlipType & 3;
      var flip = ((int)rotateFlipType & 4) != 0;
      var (width, height) = turns is 1 or 3 ? (h, w) : (w, h);
      var result = new int[source.Length];
      for (var y = 0; y < h; ++y)
        for (var x = 0; x < w; ++x) {
          var (tx, ty) = turns switch {
            1 => (h - 1 - y, x),
            2 => (w - 1 - x, h - 1 - y),
            3 => (y, w - 1 - x),
            _ => (x, y),
          };
          if (flip)
            tx = width - 1 - tx;
          result[(ty * width) + tx] = source[(y * w) + x];
        }

      return BackendRegistry.Resolve().CreateImage(width, height, result);
    }

    /// <summary>The image with the colour of its bottom-left pixel made transparent, as GDI+'s <c>Bitmap.MakeTransparent()</c> leaves it.</summary>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage MadeTransparent() {
      var pixels = Pixels(image);
      return image.MadeTransparent(Color.FromArgb(pixels[(image.Height - 1) * image.Width]));
    }

    /// <summary>The image with every pixel of <paramref name="transparentColor"/> made transparent, as GDI+'s <c>Bitmap.MakeTransparent(color)</c> leaves it.</summary>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage MadeTransparent(Color transparentColor) {
      var pixels = Pixels(image);
      var key = transparentColor.ToArgb();
      for (var i = 0; i < pixels.Length; ++i)
        if (pixels[i] == key)
          pixels[i] = 0;
      return BackendRegistry.Resolve().CreateImage(image.Width, image.Height, pixels);
    }

    /// <summary>The pixels of <paramref name="rect"/> as a new image, as GDI+'s <c>Bitmap.Clone(rectangle, format)</c>; it is 32-bit whatever the format.</summary>
    /// <exception cref="OutOfMemoryException">The rectangle is empty or lies outside the image, as GDI+ reports it.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage Clone(Rectangle rect, Drawing.PixelFormat format) {
      if (rect.Width <= 0 || rect.Height <= 0 || rect.X < 0 || rect.Y < 0 || rect.Right > image.Width || rect.Bottom > image.Height)
        throw new OutOfMemoryException("The rectangle lies outside the image.");
      var source = Pixels(image);
      var crop = new int[rect.Width * rect.Height];
      for (var y = 0; y < rect.Height; ++y)
        source.AsSpan(((rect.Y + y) * image.Width) + rect.X, rect.Width).CopyTo(crop.AsSpan(y * rect.Width));
      return BackendRegistry.Resolve().CreateImage(rect.Width, rect.Height, crop);
    }

    /// <summary>The pixels of <paramref name="rect"/>, rounded out to whole pixels, as a new image; see <c>Clone(Rectangle, PixelFormat)</c>.</summary>
    /// <exception cref="OutOfMemoryException">The rectangle is empty or lies outside the image.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage Clone(RectangleF rect, Drawing.PixelFormat format) => image.Clone(Rectangle.Round(rect), format);

    /// <summary>
    /// The image scaled to <paramref name="thumbWidth"/> × <paramref name="thumbHeight"/>, as GDI+'s
    /// <c>Image.GetThumbnailImage</c>: each pixel the average of those it covers. The callback is never called, as
    /// GDI+ never calls it either.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage GetThumbnailImage(int thumbWidth, int thumbHeight, Func<bool>? callback, nint callbackData) {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(thumbWidth);
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(thumbHeight);
      var source = Pixels(image);
      var pixels = thumbWidth == image.Width && thumbHeight == image.Height ? source : Icons.Scale(source, image.Width, image.Height, thumbWidth, thumbHeight);
      return BackendRegistry.Resolve().CreateImage(thumbWidth, thumbHeight, pixels);
    }

    /// <summary>The image's bounds in pixels, as GDI+'s <c>Image.GetBounds</c> gives them for a bitmap.</summary>
    public RectangleF GetBounds(ref Drawing.GraphicsUnit pageUnit) {
      pageUnit = Drawing.GraphicsUnit.Pixel;
      return new(0, 0, image.Width, image.Height);
    }

    /// <summary>Does nothing: NativeForms draws images pixel for pixel, and every image reads 96 dots per inch.</summary>
    public void SetResolution(float xDpi, float yDpi) { }
  }

  internal static int[] Pixels(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    var pixels = new int[image.Width * image.Height];
    if (image is IBitmapSurface surface)
      surface.CopyPixels(pixels);
    else if (!image.TryCopyPixels(pixels))
      throw new InvalidOperationException("The image gives no pixels to edit.");
    return pixels;
  }
}
