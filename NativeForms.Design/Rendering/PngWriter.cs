using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>Writes ARGB pixels as a PNG through the toolkit's <see cref="ImageEncoder.EncodePng"/>.</summary>
public static class PngWriter {
  /// <summary>Encodes pixels.</summary>
  /// <param name="width">Width in pixels.</param>
  /// <param name="height">Height in pixels.</param>
  /// <param name="argb">Row-major 0xAARRGGBB pixels; alpha is ignored.</param>
  /// <returns>The PNG file's bytes.</returns>
  public static byte[] Encode(int width, int height, ReadOnlySpan<int> argb) => ImageEncoder.EncodePng(width, height, argb, alpha: false);

  /// <summary>Encodes pixels with straight alpha, including transparent pixels from image list masks.</summary>
  public static byte[] EncodeRgba(int width, int height, ReadOnlySpan<int> argb) => ImageEncoder.EncodePng(width, height, argb, alpha: true);
}
