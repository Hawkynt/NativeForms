using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// GDI+'s <c>Bitmap.ApplyEffect</c> on the toolkit's <see cref="IImage"/> (#768). <c>ApplyEffect</c> changes an off-screen
/// bitmap (<see cref="Bitmaps"/>) in place; a loaded image never changes, so the importer assigns what
/// <c>WithEffect</c> returns.
/// </summary>
public static class ImageEffectsCompat {
  extension(IImage image) {
    /// <summary>
    /// Runs <paramref name="effect"/> over <paramref name="area"/> of an off-screen bitmap, over all of it for an
    /// empty rectangle, as GDI+'s <c>Bitmap.ApplyEffect</c>. The bitmap is opaque: where an effect leaves a pixel
    /// translucent it shows white behind it.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="effect"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="effect"/> was disposed.</exception>
    /// <exception cref="InvalidOperationException">The image is a loaded one, which never changes; use <c>WithEffect</c>.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void ApplyEffect(Effect effect, Rectangle area = default) {
      ArgumentNullException.ThrowIfNull(image);
      if (image is not IBitmapSurface surface)
        throw new InvalidOperationException("A loaded image never changes; assign image.WithEffect(effect), or apply the effect to a bitmap made by Bitmaps.Create(image).");
      if (Run(image, effect, ref area) is not { } pixels)
        return;

      var changed = new int[area.Width * area.Height];
      for (var y = 0; y < area.Height; ++y)
        pixels.AsSpan(((area.Y + y) * image.Width) + area.X, area.Width).CopyTo(changed.AsSpan(y * area.Width));
      if (ImageStore.Of(image) is { Indices: { } indices, Palette: { } palette } store) {
        // An indexed bitmap stays one: the changed colours go to its palette's nearest.
        var near = Halftone.Quantize(changed, area.Width, PaletteType.Custom, DitherType.Solid, palette.ToArgb(), 0);
        for (var y = 0; y < area.Height; ++y)
          near.AsSpan(y * area.Width, area.Width).CopyTo(indices.AsSpan(((area.Y + y) * image.Width) + area.X));
        changed = store.Colors(near);
      }

      ImageStore.Replace(surface, changed, area);
      BitmapMemory.Save(image);
    }

    /// <summary>
    /// The image after <paramref name="effect"/> ran over <paramref name="area"/> of it, over all of it for an empty
    /// rectangle: a new image, or the image itself, changed in place, when it is an off-screen bitmap.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="effect"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="effect"/> was disposed.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage WithEffect(Effect effect, Rectangle area = default) {
      ArgumentNullException.ThrowIfNull(image);
      if (image is IBitmapSurface) {
        image.ApplyEffect(effect, area);
        return image;
      }

      return Run(image, effect, ref area) is { } pixels ? ImageFile.CarryItems(image, BackendRegistry.Resolve().CreateImage(image.Width, image.Height, pixels)) : image;
    }
  }

  /// <summary>The part <paramref name="area"/> of the image after the effect, which sees nothing beyond it, as a new image.</summary>
  internal static IImage Changed(IImage image, Effect effect, Rectangle area) {
    ObjectDisposedException.ThrowIf(effect.IsDisposed, effect);
    var pixels = ImageStore.Source(image);
    if (area.Size != new Size(image.Width, image.Height))
      pixels = ImageEditCompat.Crop(pixels, image.Width, area);
    effect.Apply(pixels, area.Width, new(Point.Empty, area.Size));
    return BackendRegistry.Resolve().CreateImage(area.Width, area.Height, pixels);
  }

  /// <summary>The image's pixels after the effect, <paramref name="area"/> cut to the image; <see langword="null"/> when nothing of it lies in the image.</summary>
  private static int[]? Run(IImage image, Effect effect, ref Rectangle area) {
    ArgumentNullException.ThrowIfNull(effect);
    ObjectDisposedException.ThrowIf(effect.IsDisposed, effect);
    var bounds = new Rectangle(0, 0, image.Width, image.Height);
    area = area.IsEmpty ? bounds : Rectangle.Intersect(area, bounds);
    if (area.Width <= 0 || area.Height <= 0)
      return null;

    var pixels = ImageStore.Source(image);
    effect.Apply(pixels, image.Width, area);
    return pixels;
  }
}
