using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The argument checks every <see cref="IBitmapSurface"/> implementation shares, so a bad size or a
/// short buffer fails the same way on every backend.
/// </summary>
internal static class BitmapSurfaces {
  /// <summary>Rejects a non-positive or overflowing size and a background that is not opaque.</summary>
  internal static void Validate(int width, int height, Color background) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    if ((long)width * height > int.MaxValue / 4)
      throw new ArgumentOutOfRangeException(nameof(height), "The surface is too large to address.");
    if (background.A != 255)
      throw new ArgumentException("A bitmap surface is opaque; its background must have an alpha of 255.", nameof(background));
  }

  /// <summary>Rejects a destination that cannot hold <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
  internal static void ValidateDestination(int length, int width, int height) {
    if (length < width * height)
      throw new ArgumentException($"The destination holds {length} pixels; {width} × {height} = {width * height} are needed.", "argb");
  }
}
