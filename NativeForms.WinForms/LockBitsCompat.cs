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
/// The buffer is a copy, converted from the image's 32-bit ARGB into the asked format. Writing through it changes an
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
    /// <summary><see cref="Drawing.PixelFormat.Format32bppArgb"/>: every NativeForms image is 32-bit ARGB, as GDI+ makes a bitmap in memory.</summary>
    public Drawing.PixelFormat PixelFormat => Drawing.PixelFormat.Format32bppArgb;

    /// <summary>
    /// The pixels of <paramref name="rect"/> in <paramref name="format"/>, as GDI+'s <c>Bitmap.LockBits</c>: a buffer
    /// to read and, on an off-screen bitmap, to write. Hand it back to <c>UnlockBits</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The rectangle lies outside the image, or the format is not 24-bit or 32-bit RGB.</exception>
    /// <exception cref="InvalidOperationException">A loaded image is locked for writing, or the image gives no pixels.</exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, Drawing.PixelFormat format) => image.LockBits(rect, flags, format, new BitmapData());

    /// <summary>
    /// The pixels of <paramref name="rect"/> into <paramref name="bitmapData"/>, as GDI+'s <c>Bitmap.LockBits</c> with
    /// a caller's buffer: with <see cref="ImageLockMode.UserInputBuffer"/> its <see cref="BitmapData.Scan0"/> and
    /// <see cref="BitmapData.Stride"/> are used as they are.
    /// </summary>
    /// <exception cref="ArgumentException">The rectangle lies outside the image, or the format is not 24-bit or 32-bit RGB.</exception>
    /// <exception cref="InvalidOperationException">A loaded image is locked for writing, or the image gives no pixels.</exception>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, Drawing.PixelFormat format, BitmapData bitmapData) {
      ArgumentNullException.ThrowIfNull(image);
      ArgumentNullException.ThrowIfNull(bitmapData);
      if (rect.Width <= 0 || rect.Height <= 0 || rect.X < 0 || rect.Y < 0 || rect.Right > image.Width || rect.Bottom > image.Height)
        throw new ArgumentException("The rectangle lies outside the image.", nameof(rect));
      var bytesPerPixel = BytesPerPixel(format);
      if ((flags & ImageLockMode.WriteOnly) != 0 && image is not IBitmapSurface)
        throw new InvalidOperationException("A loaded image never changes; lock a bitmap made by Bitmaps.Create, for example Bitmaps.Create(image), to write.");

      var stride = (rect.Width * bytesPerPixel + 3) & ~3;
      var user = (flags & ImageLockMode.UserInputBuffer) != 0;
      if (user && (bitmapData.Scan0 == 0 || Math.Abs(bitmapData.Stride) < rect.Width * bytesPerPixel))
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
        var all = Pixels(image);
        for (var y = 0; y < rect.Height; ++y) {
          Encode(all.AsSpan(((rect.Y + y) * image.Width) + rect.X, rect.Width), row, format);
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
        var argb = new int[rect.Width * rect.Height];
        var row = new byte[Math.Abs(bitmapdata.Stride)];
        for (var y = 0; y < rect.Height; ++y) {
          Marshal.Copy(bitmapdata.Scan0 + (y * bitmapdata.Stride), row, 0, row.Length);
          Decode(row, argb.AsSpan(y * rect.Width, rect.Width), bitmapdata.PixelFormat);
        }

        using var written = BackendRegistry.Resolve().CreateImage(rect.Width, rect.Height, argb);
        surface.Graphics.DrawImage(written, rect);
      }

      if (bitmapdata.Allocated)
        Marshal.FreeHGlobal(bitmapdata.Scan0);
      bitmapdata.Scan0 = 0;
      bitmapdata.Allocated = false;
    }
  }

  private static int BytesPerPixel(Drawing.PixelFormat format) => format switch {
    Drawing.PixelFormat.Format24bppRgb => 3,
    Drawing.PixelFormat.Format32bppRgb or Drawing.PixelFormat.Format32bppArgb or Drawing.PixelFormat.Format32bppPArgb => 4,
    _ => throw new ArgumentException($"{format} is not a format NativeForms locks: images are 32-bit ARGB; use Format24bppRgb, Format32bppRgb, Format32bppArgb or Format32bppPArgb.", nameof(format)),
  };

  private static int[] Pixels(IImage image) {
    var all = new int[image.Width * image.Height];
    if (image is IBitmapSurface surface)
      surface.CopyPixels(all);
    else if (!image.TryCopyPixels(all))
      throw new InvalidOperationException("The image gives no pixels to lock.");
    return all;
  }

  /// <summary>ARGB pixels into a row of <paramref name="format"/>: blue, green, red and, in 32 bits, alpha.</summary>
  private static void Encode(ReadOnlySpan<int> pixels, Span<byte> row, Drawing.PixelFormat format) {
    var at = 0;
    foreach (var pixel in pixels) {
      var c = (uint)pixel;
      uint a = c >> 24, r = (c >> 16) & 0xFF, g = (c >> 8) & 0xFF, b = c & 0xFF;
      if (format == Drawing.PixelFormat.Format32bppPArgb)
        (r, g, b) = ((r * a + 127) / 255, (g * a + 127) / 255, (b * a + 127) / 255);
      row[at++] = (byte)b;
      row[at++] = (byte)g;
      row[at++] = (byte)r;
      if (format != Drawing.PixelFormat.Format24bppRgb)
        row[at++] = format == Drawing.PixelFormat.Format32bppRgb ? (byte)255 : (byte)a;
    }
  }

  /// <summary>A row of <paramref name="format"/> into ARGB pixels; 24-bit and 32-bit RGB are opaque.</summary>
  private static void Decode(ReadOnlySpan<byte> row, Span<int> pixels, Drawing.PixelFormat format) {
    var at = 0;
    for (var i = 0; i < pixels.Length; ++i) {
      uint b = row[at++], g = row[at++], r = row[at++], a = 255;
      if (format != Drawing.PixelFormat.Format24bppRgb) {
        var stored = row[at++];
        if (format != Drawing.PixelFormat.Format32bppRgb)
          a = stored;
      }

      if (format == Drawing.PixelFormat.Format32bppPArgb && a is > 0 and < 255)
        (r, g, b) = (Math.Min(255, (r * 255 + (a / 2)) / a), Math.Min(255, (g * 255 + (a / 2)) / a), Math.Min(255, (b * 255 + (a / 2)) / a));
      pixels[i] = (int)((a << 24) | (r << 16) | (g << 8) | b);
    }
  }
}
