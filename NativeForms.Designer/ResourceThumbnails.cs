using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// Thumbnails and previews of image and icon resources (#229), decoded with the toolkit's own
/// <see cref="ImageDecoder"/> and scaled here, so the editor needs no imaging library.
/// </summary>
internal static class ResourceThumbnails {
  /// <summary>The largest preview edge; bigger images are scaled down to it.</summary>
  public const int PreviewEdge = 256;

  /// <summary>
  /// An image or icon value fitted into an <paramref name="edge"/>-pixel square (centred, aspect kept,
  /// transparent around it), as ARGB pixels; <see langword="null"/> when the value is not a decodable image.
  /// </summary>
  public static int[]? Pixels(ResxEntry entry, string directory, int edge) {
    if (Decode(entry, directory) is not { } image)
      return null;

    return Fit(image.Frames[0].Argb, image.Width, image.Height, edge, edge);
  }

  /// <summary>A preview of an image or icon value at its size, or scaled down to <see cref="PreviewEdge"/>; <see langword="null"/> without a backend or an image.</summary>
  public static IImage? Preview(ResxEntry entry, string directory) {
    if (Decode(entry, directory) is not { } image)
      return null;

    var scale = Math.Min(1.0, (double)PreviewEdge / Math.Max(image.Width, image.Height));
    var width = Math.Max(1, (int)Math.Round(image.Width * scale));
    var height = Math.Max(1, (int)Math.Round(image.Height * scale));
    return Realize(Fit(image.Frames[0].Argb, image.Width, image.Height, width, height), width, height);
  }

  /// <summary>Square pixels as a backend image; <see langword="null"/> for no pixels or without a backend (headless).</summary>
  public static IImage? Realize(int[]? pixels, int edge) => Realize(pixels, edge, edge);

  /// <summary>Scales ARGB pixels into a <paramref name="width"/> × <paramref name="height"/> box, centred, aspect kept; each target pixel averages the source pixels it covers.</summary>
  public static int[] Fit(int[] argb, int sourceWidth, int sourceHeight, int width, int height) {
    var scale = Math.Min((double)width / sourceWidth, (double)height / sourceHeight);
    var w = Math.Max(1, (int)Math.Round(sourceWidth * scale));
    var h = Math.Max(1, (int)Math.Round(sourceHeight * scale));
    var (left, top) = ((width - w) / 2, (height - h) / 2);
    var result = new int[width * height];
    for (var y = 0; y < h; ++y) {
      var y0 = y * sourceHeight / h;
      var y1 = Math.Max(y0 + 1, (y + 1) * sourceHeight / h);
      for (var x = 0; x < w; ++x) {
        var x0 = x * sourceWidth / w;
        var x1 = Math.Max(x0 + 1, (x + 1) * sourceWidth / w);
        long a = 0, r = 0, g = 0, b = 0;
        var n = 0;
        for (var sy = y0; sy < y1; ++sy)
          for (var sx = x0; sx < x1; ++sx) {
            var p = argb[sy * sourceWidth + sx];
            var alpha = (p >>> 24) & 0xFF;
            // Premultiplied, so transparent pixels do not darken the edges.
            a += alpha;
            r += ((p >> 16) & 0xFF) * alpha;
            g += ((p >> 8) & 0xFF) * alpha;
            b += (p & 0xFF) * alpha;
            ++n;
          }

        var pixel = 0;
        if (a > 0)
          pixel = (int)((a / n) << 24) | (int)((r / a) << 16) | (int)((g / a) << 8) | (int)(b / a);
        result[(top + y) * width + left + x] = pixel;
      }
    }

    return result;
  }

  private static IImage? Realize(int[]? pixels, int width, int height) {
    if (pixels is null)
      return null;

    try {
      return BackendRegistry.Resolve().CreateImage(width, height, pixels);
    } catch (PlatformNotSupportedException) {
      return null;
    }
  }

  private static DecodedImage? Decode(ResxEntry entry, string directory) {
    if (ResourceValues.ReadBytes(entry, directory) is not { Length: > 0 } bytes || ResourceValues.ImageInfo(bytes) is null)
      return null;

    try {
      var image = ImageDecoder.Decode(bytes);
      return image.Width > 0 && image.Height > 0 && image.Frames.Count > 0 ? image : null;
    } catch (Exception e) when (e is FormatException or NotSupportedException or InvalidDataException or IndexOutOfRangeException or ArgumentException) {
      return null;
    }
  }
}
