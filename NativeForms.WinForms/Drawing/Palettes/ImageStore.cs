using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// What GDI+ keeps with a bitmap that the toolkit's 32-bit <see cref="IImage"/> does not (#768): its pixel format, its
/// palette and, in an indexed format, its pixels as palette indices. An image without one is 32-bit ARGB.
/// </summary>
internal sealed class ImageStore(PixelFormat format, ColorPalette? palette = null, byte[]? indices = null) {
  /// <summary>Held as long as the image lives.</summary>
  private static readonly ConditionalWeakTable<IImage, ImageStore> _stores = new();

  public PixelFormat Format { get; } = format;

  public ColorPalette? Palette { get; set; } = palette;

  /// <summary>One palette index per pixel, or <see langword="null"/> in a format that is not indexed.</summary>
  public byte[]? Indices { get; } = indices;

  /// <summary>The same for a copy of the image.</summary>
  public ImageStore Copy() => new(this.Format, this.Palette?.Copy(), (byte[]?)this.Indices?.Clone());

  public static ImageStore? Of(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    return _stores.TryGetValue(image, out var store) ? store : null;
  }

  /// <summary>Keeps <paramref name="store"/> with the image, or drops what it had.</summary>
  public static T Keep<T>(T image, ImageStore? store) where T : IImage {
    if (store is null)
      _stores.Remove(image);
    else
      _stores.AddOrUpdate(image, store);
    return image;
  }

  /// <summary>The image's pixels as ARGB, an indexed one's from its palette, alpha included.</summary>
  public static int[] Source(IImage image) {
    BitmapMemory.Load(image);
    return Of(image) is { Indices: { } indices } store ? store.Colors(indices) : ImageEditCompat.Pixels(image);
  }

  /// <summary>The palette's colours of the indices; an index it does not have is black, as in GDI+.</summary>
  public int[] Colors(ReadOnlySpan<byte> indices) {
    var entries = this.Palette!.ToArgb();
    var result = new int[indices.Length];
    for (var i = 0; i < result.Length; ++i)
      result[i] = indices[i] < entries.Length ? entries[indices[i]] : unchecked((int)0xFF000000);
    return result;
  }

  /// <summary>Puts the pixels into the area of an off-screen bitmap instead of what is there, over white where they are translucent.</summary>
  public static void Replace(IBitmapSurface surface, int[] pixels, Rectangle area) {
    surface.Graphics.FillRectangle(Color.White, area);
    using var written = BackendRegistry.Resolve().CreateImage(area.Width, area.Height, pixels);
    surface.Graphics.DrawImage(written, area);
  }

  /// <summary>
  /// The pixels in another format, as GDI+'s <c>GdipBitmapConvertFormat</c> makes them, and what to keep with them. A
  /// <paramref name="palette"/> given for a format without one is kept with the image all the same.
  /// </summary>
  /// <exception cref="ArgumentException">GDI+ keeps no bitmap in the format, the palette is missing or too large for it, or the dither does not go with the palette type.</exception>
  public static (int[] Pixels, ImageStore Store) Convert(int[] pixels, int width, PixelFormat format, DitherType dither, PaletteType paletteType, ColorPalette? palette, float alphaThresholdPercent) {
    if (!PixelCodec.IsStored(format))
      throw new ArgumentException($"{format} is no format a bitmap is kept in.", nameof(format));
    if (dither is < DitherType.None or > DitherType.ErrorDiffusion)
      throw new ArgumentException("Parameter is not valid.", nameof(dither));

    if (PixelCodec.IsIndexed(format)) {
      if (palette is null || palette.Entries.Length is 0 || palette.Entries.Length > 1 << PixelCodec.Bits(format))
        throw new ArgumentException("An indexed format needs a palette of no more colours than it has indices.", nameof(palette));

      var threshold = ((FloorSingle)alphaThresholdPercent * 2.55f).ToByte();
      var indices = Halftone.Quantize(pixels, width, paletteType, dither, palette.ToArgb(), threshold);
      if (format == PixelFormat.Format1bppIndexed)
        foreach (ref var index in indices.AsSpan())
          index = (byte)(index == 1 ? 1 : 0);
      var store = new ImageStore(format, palette.Copy(), indices);
      return (store.Colors(indices), store);
    }

    var result = new int[pixels.Length];
    var row = new byte[PixelCodec.RowBytes(width, format)];
    for (var y = 0; y * width < result.Length; ++y) {
      PixelCodec.Encode(pixels.AsSpan(y * width, width), row, format, dither == DitherType.Ordered4x4, y);
      PixelCodec.Decode(row, result.AsSpan(y * width, width), format);
    }

    return (result, new(format, palette?.Copy()));
  }

  /// <summary>As <c>Convert</c>, with what GDI+ takes where a call names only the format: the nearest colour of black and white, of the 16 system colours or of the web palette.</summary>
  public static (int[] Pixels, ImageStore Store) Convert(int[] pixels, int width, PixelFormat format) {
    var type = format switch {
      PixelFormat.Format1bppIndexed => PaletteType.FixedBlackAndWhite,
      PixelFormat.Format4bppIndexed => PaletteType.FixedHalftone8,
      PixelFormat.Format8bppIndexed => PaletteType.FixedHalftone216,
      _ => PaletteType.Custom,
    };
    return Convert(pixels, width, format, DitherType.Solid, type, type == PaletteType.Custom ? null : new ColorPalette(type), 0);
  }
}
