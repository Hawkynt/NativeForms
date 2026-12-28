using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// GDI+'s direct pixel access on the toolkit's <see cref="IImage"/> (#768): <c>LockBits</c>/<c>UnlockBits</c> over a
/// buffer in GDI+'s layout, the image's <c>PixelFormat</c> and the pixel format helpers of <c>Image</c>.
/// </summary>
/// <remarks>
/// The buffer is a copy, converted from the image's 32-bit ARGB into the asked format, or the palette indices of an
/// indexed image locked in its own format; any other image locked as indexed gives the nearest of the format's own
/// colours, as in GDI+. Writing through it changes an
/// off-screen bitmap (<c>Bitmaps.Create</c>) on <c>UnlockBits</c>: the pixels are drawn onto it, blended over it where
/// they are translucent, as the bitmap is opaque. A loaded image never changes, so it locks for reading only.
/// </remarks>
public static class LockBitsCompat {
  extension(IImage) {
    /// <summary>The bits per pixel of <paramref name="pixfmt"/>, as GDI+'s <c>Image.GetPixelFormatSize</c>.</summary>
    public static int GetPixelFormatSize(Drawing.PixelFormat pixfmt) => ((int)pixfmt >> 8) & 0xFF;

    /// <summary>Whether <paramref name="pixfmt"/> has an alpha channel, as GDI+'s <c>Image.IsAlphaPixelFormat</c>.</summary>
    public static bool IsAlphaPixelFormat(Drawing.PixelFormat pixfmt) => (pixfmt & Drawing.PixelFormat.Alpha) != 0;

    /// <summary>Whether <paramref name="pixfmt"/> is one GDI+ works in, as GDI+'s <c>Image.IsCanonicalPixelFormat</c>.</summary>
    public static bool IsCanonicalPixelFormat(Drawing.PixelFormat pixfmt) => (pixfmt & Drawing.PixelFormat.Canonical) != 0;

    /// <summary>Whether <paramref name="pixfmt"/> has 16 bits per channel, as GDI+'s <c>Image.IsExtendedPixelFormat</c>.</summary>
    public static bool IsExtendedPixelFormat(Drawing.PixelFormat pixfmt) => (pixfmt & Drawing.PixelFormat.Extended) != 0;
  }

  extension(IImage image) {
    /// <summary>
    /// The format an off-screen bitmap was made in or an image was converted to; <see cref="Drawing.PixelFormat.Format32bppArgb"/>
    /// for any other, as the toolkit draws 32-bit ARGB.
    /// </summary>
    public Drawing.PixelFormat PixelFormat => ImageStore.Of(image)?.Format ?? Drawing.PixelFormat.Format32bppArgb;

    /// <summary>
    /// The pixels of <paramref name="rect"/> in <paramref name="format"/>, as GDI+'s <c>Bitmap.LockBits</c>: a buffer
    /// to read and, on an off-screen bitmap, to write. Hand it back to <c>UnlockBits</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The rectangle lies outside the image, or GDI+ keeps no bitmap in the format.</exception>
    /// <exception cref="InvalidOperationException">A loaded image is locked for writing, or the image gives no pixels.</exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, Drawing.PixelFormat format) => image.LockBits(rect, flags, format, new BitmapData());

    /// <summary>
    /// The pixels of <paramref name="rect"/> into <paramref name="bitmapData"/>, as GDI+'s <c>Bitmap.LockBits</c> with
    /// a caller's buffer: with <see cref="ImageLockMode.UserInputBuffer"/> its <see cref="BitmapData.Scan0"/> and
    /// <see cref="BitmapData.Stride"/> are used as they are.
    /// </summary>
    /// <exception cref="ArgumentException">The rectangle lies outside the image, or GDI+ keeps no bitmap in the format.</exception>
    /// <exception cref="InvalidOperationException">A loaded image is locked for writing, or the image gives no pixels.</exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, Drawing.PixelFormat format, BitmapData bitmapData) {
      ArgumentNullException.ThrowIfNull(image);
      ArgumentNullException.ThrowIfNull(bitmapData);
      if (rect.Width <= 0 || rect.Height <= 0 || rect.X < 0 || rect.Y < 0 || rect.Right > image.Width || rect.Bottom > image.Height)
        throw new ArgumentException("The rectangle lies outside the image.", nameof(rect));
      if (!PixelCodec.IsStored(format))
        throw new ArgumentException($"{format} is no format a bitmap is locked in.", nameof(format));
      var rowBytes = PixelCodec.RowBytes(rect.Width, format);
      if ((flags & ImageLockMode.WriteOnly) != 0 && image is not IBitmapSurface)
        throw new InvalidOperationException("A loaded image never changes; lock a bitmap made by Bitmaps.Create, for example Bitmaps.Create(image), to write.");

      var stride = (rowBytes + 3) & ~3;
      var user = (flags & ImageLockMode.UserInputBuffer) != 0;
      if (user && (bitmapData.Scan0 == 0 || Math.Abs(bitmapData.Stride) < rowBytes))
        throw new ArgumentException("The user buffer is missing or its stride is too small.", nameof(bitmapData));
      if (user)
        stride = bitmapData.Stride;

      bitmapData.Width = rect.Width;
      bitmapData.Height = rect.Height;
      bitmapData.Stride = stride;
      bitmapData.PixelFormat = format;
      bitmapData.Bounds = rect;
      bitmapData.Mode = flags;
      bitmapData.Allocated = !user;
      if (!user)
        bitmapData.Scan0 = Marshal.AllocHGlobal(stride * rect.Height);

      var row = new byte[Math.Abs(stride)];
      if ((flags & ImageLockMode.ReadOnly) != 0 || !user) {
        var all = PixelCodec.IsIndexed(format) ? [] : ImageStore.Source(image);
        var indices = PixelCodec.IsIndexed(format) ? Indices(image, format) : [];
        for (var y = 0; y < rect.Height; ++y) {
          var at = ((rect.Y + y) * image.Width) + rect.X;
          if (indices.Length > 0)
            PixelCodec.Pack(indices.AsSpan(at, rect.Width), row, format);
          else
            PixelCodec.Encode(all.AsSpan(at, rect.Width), row, format);
          Marshal.Copy(row, 0, bitmapData.Scan0 + (y * stride), row.Length);
        }
      }

      return bitmapData;
    }

    /// <summary>
    /// Ends a <c>LockBits</c>, as GDI+'s <c>Bitmap.UnlockBits</c>: what was written into a buffer locked for writing goes
    /// into the off-screen bitmap, and a buffer <c>LockBits</c> allocated is freed.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="bitmapdata"/> is not locked.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void UnlockBits(BitmapData bitmapdata) {
      ArgumentNullException.ThrowIfNull(image);
      ArgumentNullException.ThrowIfNull(bitmapdata);
      if (bitmapdata.Scan0 == 0 || bitmapdata.Width == 0)
        throw new ArgumentException("The data is not locked.", nameof(bitmapdata));

      if ((bitmapdata.Mode & ImageLockMode.WriteOnly) != 0 && image is IBitmapSurface surface) {
        var rect = bitmapdata.Bounds;
        var store = ImageStore.Of(image);
        var format = bitmapdata.PixelFormat;
        var argb = new int[rect.Width * rect.Height];
        var indices = PixelCodec.IsIndexed(format) ? new byte[argb.Length] : [];
        var row = new byte[Math.Abs(bitmapdata.Stride)];
        for (var y = 0; y < rect.Height; ++y) {
          Marshal.Copy(bitmapdata.Scan0 + (y * bitmapdata.Stride), row, 0, row.Length);
          if (indices.Length > 0)
            PixelCodec.Unpack(row, indices.AsSpan(y * rect.Width, rect.Width), format);
          else
            PixelCodec.Decode(row, argb.AsSpan(y * rect.Width, rect.Width), format);
        }

        if (indices.Length > 0 && store?.Format != format)
          argb = new ImageStore(format, Halftone.DefaultPalette(format)).Colors(indices);
        if (store?.Indices is { } kept) {
          if (store.Format != format)
            indices = Halftone.Quantize(argb, rect.Width, PaletteType.Custom, DitherType.Solid, store.Palette!.ToArgb(), 0);
          for (var y = 0; y < rect.Height; ++y)
            indices.AsSpan(y * rect.Width, rect.Width).CopyTo(kept.AsSpan(((rect.Y + y) * image.Width) + rect.X));
          argb = store.Colors(indices);
        }

        using var written = BackendRegistry.Resolve().CreateImage(rect.Width, rect.Height, argb);
        surface.Graphics.DrawImage(written, rect);
        BitmapMemory.Save(image);
      }

      if (bitmapdata.Allocated)
        Marshal.FreeHGlobal(bitmapdata.Scan0);
      bitmapdata.Scan0 = 0;
      bitmapdata.Allocated = false;
    }
  }

  /// <summary>The palette indices of every pixel: the image's own, or the nearest of the format's own colours.</summary>
  private static byte[] Indices(IImage image, Drawing.PixelFormat format) {
    BitmapMemory.Load(image);
    return ImageStore.Of(image) is { Indices: { } own } store && store.Format == format
      ? own
      : Halftone.Quantize(ImageStore.Source(image), image.Width, PaletteType.Custom, DitherType.Solid, Halftone.DefaultPalette(format).ToArgb(), 0);
  }
}
