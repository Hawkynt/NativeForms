using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// GDI+'s palettes and format conversions on the toolkit's <see cref="IImage"/> (#768). The toolkit draws 32-bit pixels;
/// the package keeps an image's GDI+ format, palette and indices beside it, so an 8-bit bitmap can be locked, written and
/// recoloured by its palette. An off-screen bitmap (<see cref="Bitmaps"/>) changes in place; a loaded image never
/// changes, so the importer assigns what <c>WithFormat</c> and <c>WithPalette</c> return.
/// </summary>
public static class PaletteCompat {
  extension(IImage image) {
    /// <summary>
    /// The colours of an indexed image, as GDI+'s <c>Image.Palette</c>: a copy, empty for any other image. Setting it
    /// recolours an off-screen bitmap.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The image is a loaded one that is indexed, which never changes; use <c>WithPalette</c>.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public ColorPalette Palette {
      get => ImageStore.Of(image)?.Palette?.Copy() ?? new ColorPalette((int)PaletteFlags.GrayScale, []);
      set {
        ArgumentNullException.ThrowIfNull(value);
        var store = ImageStore.Of(image);
        if (store is null)
          ImageStore.Keep(image, store = new(Drawing.PixelFormat.Format32bppArgb));
        if (store.Indices is not { } indices) {
          store.Palette = value.Copy();
          return;
        }

        if (image is not IBitmapSurface surface)
          throw new InvalidOperationException("A loaded image never changes; assign image.WithPalette(palette), or set the palette of a bitmap made by Bitmaps.Create.");
        BitmapMemory.Load(image);
        store.Palette = value.Copy();
        ImageStore.Replace(surface, store.Colors(indices), new(0, 0, image.Width, image.Height));
      }
    }

    /// <summary>The image with another palette: a new image, or the image itself where setting its <c>Palette</c> does it.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="palette"/> is <see langword="null"/>.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage WithPalette(ColorPalette palette) {
      ArgumentNullException.ThrowIfNull(palette);
      if (image is IBitmapSurface || ImageStore.Of(image) is not { Indices: { } indices } old) {
        image.Palette = palette;
        return image;
      }

      var store = new ImageStore(old.Format, palette.Copy(), indices);
      return ImageFile.Carry(image, ImageStore.Keep(BackendRegistry.Resolve().CreateImage(image.Width, image.Height, store.Colors(indices)), store));
    }

    /// <summary>
    /// Changes an off-screen bitmap to another format, as GDI+'s <c>Bitmap.ConvertFormat(format)</c>: to an indexed one
    /// with the palette that suits it best and error diffusion.
    /// </summary>
    /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format.</exception>
    /// <exception cref="InvalidOperationException">The image is a loaded one, which never changes; use <c>WithFormat</c>.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void ConvertFormat(Drawing.PixelFormat format) {
      Changeable(image);
      image.WithFormat(format);
    }

    /// <summary>Changes an off-screen bitmap to another format, as GDI+'s <c>Bitmap.ConvertFormat</c>; see <c>WithFormat</c>.</summary>
    /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format, the palette is missing or too large for it, or the dither does not go with the palette type.</exception>
    /// <exception cref="InvalidOperationException">The image is a loaded one, which never changes; use <c>WithFormat</c>.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void ConvertFormat(Drawing.PixelFormat format, DitherType ditherType, PaletteType paletteType = PaletteType.Custom, ColorPalette? palette = null, float alphaThresholdPercent = 0f) {
      Changeable(image);
      image.WithFormat(format, ditherType, paletteType, palette, alphaThresholdPercent);
    }

    /// <summary>The image in another format, as GDI+'s <c>Bitmap.ConvertFormat(format)</c> leaves it: a new image, or the image itself, changed in place, when it is an off-screen bitmap.</summary>
    /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage WithFormat(Drawing.PixelFormat format) {
      ArgumentNullException.ThrowIfNull(image);
      if (!PixelCodec.IsIndexed(format))
        return image.WithFormat(format, PixelCodec.Bits(format) > PixelCodec.Bits(image.PixelFormat) ? DitherType.None : DitherType.Solid);
      if (!PixelCodec.IsStored(format))
        throw new ArgumentException($"{format} is no format a bitmap is kept in.", nameof(format));

      var palette = ColorPalette.CreateOptimalPalette(1 << PixelCodec.Bits(format), useTransparentColor: false, image);
      return image.WithFormat(format, DitherType.ErrorDiffusion, PaletteType.Custom, palette, 0.25f);
    }

    /// <summary>
    /// The image in another format, as GDI+'s <c>Bitmap.ConvertFormat</c> leaves it: a new image, or the image itself,
    /// changed in place, when it is an off-screen bitmap.
    /// </summary>
    /// <param name="format">The format to change to.</param>
    /// <param name="ditherType">How to make up colours the format or palette lacks; <c>Solid</c> or <c>ErrorDiffusion</c> for a custom palette or black and white.</param>
    /// <param name="paletteType">The halftone palette a threshold pattern works with, whose colours then go to the nearest of <paramref name="palette"/>.</param>
    /// <param name="palette">The colours of an indexed format.</param>
    /// <param name="alphaThresholdPercent">The alpha in percent below which a pixel becomes the palette's transparent colour.</param>
    /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format, the palette is missing or too large for it, or the dither does not go with the palette type.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage WithFormat(Drawing.PixelFormat format, DitherType ditherType, PaletteType paletteType = PaletteType.Custom, ColorPalette? palette = null, float alphaThresholdPercent = 0f) {
      ArgumentNullException.ThrowIfNull(image);
      if (format == image.PixelFormat && !PixelCodec.IsIndexed(format))
        return image;

      var (pixels, store) = ImageStore.Convert(ImageStore.Source(image), image.Width, format, ditherType, paletteType, palette, alphaThresholdPercent);
      if (image is not IBitmapSurface surface)
        return ImageFile.CarryItems(image, ImageStore.Keep(BackendRegistry.Resolve().CreateImage(image.Width, image.Height, pixels), store));

      BitmapMemory.Detach(image);
      ImageStore.Replace(surface, pixels, new(0, 0, image.Width, image.Height));
      return ImageStore.Keep(image, store);
    }
  }

  private static void Changeable(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    if (image is not IBitmapSurface)
      throw new InvalidOperationException("A loaded image never changes; assign image.WithFormat(format), or convert a bitmap made by Bitmaps.Create(image).");
  }
}
