namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s pixel formats (<c>System.Drawing.Imaging.PixelFormat</c>), with GDI+'s values: bits 8 to 15 hold the bits
/// per pixel, the high bits the flags. NativeForms images are 32-bit ARGB; <c>LockBits</c> converts to and from
/// <see cref="Format24bppRgb"/>, <see cref="Format32bppRgb"/>, <see cref="Format32bppArgb"/> and
/// <see cref="Format32bppPArgb"/>.
/// </summary>
public enum PixelFormat {
  /// <summary>No format.</summary>
  DontCare = 0,
  /// <summary>No format.</summary>
  Undefined = 0,
  /// <summary>The maximum value of the enumeration.</summary>
  Max = 15,
  /// <summary>Flag: the pixels index a palette.</summary>
  Indexed = 0x00010000,
  /// <summary>Flag: a format GDI handles.</summary>
  Gdi = 0x00020000,
  /// <summary>Flag: the pixels have an alpha channel.</summary>
  Alpha = 0x00040000,
  /// <summary>Flag: the colour channels are premultiplied by alpha.</summary>
  PAlpha = 0x00080000,
  /// <summary>Flag: 16 bits per channel.</summary>
  Extended = 0x00100000,
  /// <summary>Flag: a format GDI+ works in.</summary>
  Canonical = 0x00200000,
  /// <summary>One bit per pixel, indexed.</summary>
  Format1bppIndexed = 1 | (1 << 8) | Indexed | Gdi,
  /// <summary>Four bits per pixel, indexed.</summary>
  Format4bppIndexed = 2 | (4 << 8) | Indexed | Gdi,
  /// <summary>Eight bits per pixel, indexed.</summary>
  Format8bppIndexed = 3 | (8 << 8) | Indexed | Gdi,
  /// <summary>16 bits of grey per pixel.</summary>
  Format16bppGrayScale = 4 | (16 << 8) | Extended,
  /// <summary>Five bits each of red, green and blue.</summary>
  Format16bppRgb555 = 5 | (16 << 8) | Gdi,
  /// <summary>Five bits of red, six of green, five of blue.</summary>
  Format16bppRgb565 = 6 | (16 << 8) | Gdi,
  /// <summary>One bit of alpha, five bits each of red, green and blue.</summary>
  Format16bppArgb1555 = 7 | (16 << 8) | Alpha | Gdi,
  /// <summary>Eight bits each of blue, green and red.</summary>
  Format24bppRgb = 8 | (24 << 8) | Gdi,
  /// <summary>Eight bits each of blue, green and red, and an unused byte.</summary>
  Format32bppRgb = 9 | (32 << 8) | Gdi,
  /// <summary>Eight bits each of blue, green, red and alpha.</summary>
  Format32bppArgb = 10 | (32 << 8) | Alpha | Gdi | Canonical,
  /// <summary>Eight bits each of blue, green, red and alpha, the colours premultiplied by alpha.</summary>
  Format32bppPArgb = 11 | (32 << 8) | Alpha | PAlpha | Gdi,
  /// <summary>16 bits each of blue, green and red.</summary>
  Format48bppRgb = 12 | (48 << 8) | Extended,
  /// <summary>16 bits each of blue, green, red and alpha.</summary>
  Format64bppArgb = 13 | (64 << 8) | Alpha | Canonical | Extended,
  /// <summary>16 bits each of blue, green, red and alpha, the colours premultiplied by alpha.</summary>
  Format64bppPArgb = 14 | (64 << 8) | Alpha | PAlpha | Extended,
}

/// <summary>How <c>LockBits</c> locks an image (<c>System.Drawing.Imaging.ImageLockMode</c>), with GDI+'s values.</summary>
[Flags]
public enum ImageLockMode {
  /// <summary>The buffer holds the image's pixels to read.</summary>
  ReadOnly = 1,
  /// <summary>What is written into the buffer goes into the image on <c>UnlockBits</c>.</summary>
  WriteOnly = 2,
  /// <summary>Both.</summary>
  ReadWrite = ReadOnly | WriteOnly,
  /// <summary>The caller's <see cref="BitmapData.Scan0"/> is the buffer.</summary>
  UserInputBuffer = 4,
}

/// <summary>
/// The pixels <c>LockBits</c> hands out (<c>System.Drawing.Imaging.BitmapData</c>): <see cref="Height"/> rows of
/// <see cref="Stride"/> bytes from <see cref="Scan0"/>, top row first, in GDI+'s byte order (blue, green, red, alpha).
/// </summary>
public sealed class BitmapData {
  /// <summary>The width of the locked rectangle, in pixels.</summary>
  public int Width { get; set; }

  /// <summary>The height of the locked rectangle, in pixels.</summary>
  public int Height { get; set; }

  /// <summary>The bytes from one row to the next, a multiple of four.</summary>
  public int Stride { get; set; }

  /// <summary>The format of the pixels in the buffer.</summary>
  public PixelFormat PixelFormat { get; set; }

  /// <summary>The address of the first row.</summary>
  public nint Scan0 { get; set; }

  /// <summary>Kept for imported code.</summary>
  public int Reserved { get; set; }

  /// <summary>The rectangle locked, in the image's pixels.</summary>
  internal System.Drawing.Rectangle Bounds { get; set; }

  /// <summary>How it was locked.</summary>
  internal ImageLockMode Mode { get; set; }

  /// <summary>Whether <see cref="Scan0"/> is a buffer <c>LockBits</c> allocated, freed on <c>UnlockBits</c>.</summary>
  internal bool Allocated { get; set; }
}
