using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>new Bitmap(width, height)</c>: an off-screen bitmap of the running backend that
/// <see cref="Graphics.FromImage"/> draws on and any surface draws as an image.
/// </summary>
/// <remarks>
/// The bitmap is opaque (see <see cref="IBitmapSurface"/>): it starts white rather than transparent, and what is
/// drawn on it is blended over that. Dispose it when done.
/// </remarks>
public static class Bitmaps {
  /// <summary>A white bitmap of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height) => Create(width, height, Color.White);

  /// <summary>A bitmap of <paramref name="width"/> × <paramref name="height"/> pixels filled with the opaque <paramref name="background"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException"><paramref name="background"/> is not opaque.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public static IBitmapSurface Create(int width, int height, Color background) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    return BackendRegistry.Resolve().CreateBitmapSurface(width, height, background);
  }
}
