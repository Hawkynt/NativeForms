using System.Buffers.Binary;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The device-independent bitmap (DIB) half of <see cref="ImageDecoder"/>, shared by BMP files and the
/// bitmap entries of ICO/CUR files. Follows Microsoft's BMP format documentation:
/// <c>BITMAPCOREHEADER</c> (OS/2, 12 bytes), <c>BITMAPINFOHEADER</c> (40) and its V2–V5 extensions
/// (52/56/108/124, masks in the header); 1, 4 and 8 bpp colour tables (<c>biClrUsed = 0</c> meaning
/// 2^bpp entries), 16 bpp (5-5-5 under <c>BI_RGB</c>), 24 bpp, and 32 bpp; <c>BI_BITFIELDS</c> and
/// <c>BI_ALPHABITFIELDS</c> masks at 16 and 32 bpp; <c>BI_RLE8</c> and <c>BI_RLE4</c>, whose skipped
/// pixels stay transparent, as GDI leaves them. <c>BI_JPEG</c>/<c>BI_PNG</c> are rejected by name.
/// </summary>
public static partial class ImageDecoder {
  private const int BiRgb = 0, BiRle8 = 1, BiRle4 = 2, BiBitfields = 3, BiJpeg = 4, BiPng = 5, BiAlphaBitfields = 6;

  /// <summary>The largest image decoded (2^28 pixels, 1 GiB of ARGB), so a forged header cannot make an RLE stream of a few bytes allocate gigabytes.</summary>
  private const long MaxDibPixels = 1L << 28;

  /// <summary>What a DIB header says about the pixels after it.</summary>
  private readonly record struct DibHeader(
      int Width, int Height, bool TopDown, int BitCount, int Compression,
      uint RedMask, uint GreenMask, uint BlueMask, uint AlphaMask,
      int PaletteStart, int PaletteEntries, int PaletteEntrySize) {
    /// <summary>Where the pixels start when nothing (a file header's offset) says otherwise: right after the colour table.</summary>
    public int PaletteEnd => this.PaletteStart + (this.PaletteEntries * this.PaletteEntrySize);
  }

  /// <summary>Decodes a BMP file — any header from the OS/2 core header to V5, 1/4/8/16/24/32 bpp,
  /// <c>BI_RGB</c>, <c>BI_BITFIELDS</c>, <c>BI_RLE8</c> or <c>BI_RLE4</c>, bottom-up or (negative height)
  /// top-down — into row-major 32-bit ARGB.</summary>
  /// <exception cref="FormatException">The data is not a BMP, is malformed or truncated, or uses an unsupported feature.</exception>
  public static (int Width, int Height, int[] Argb) DecodeBmp(ReadOnlySpan<byte> data) {
    const int fileHeader = 14;
    if (data.Length < fileHeader + 12 || data[0] != 0x42 || data[1] != 0x4D)
      throw new FormatException("Not a BMP: the file header is missing.");

    var dib = data[fileHeader..];
    var header = ReadDibHeader(dib, "BMP", icon: false);
    var pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(data[10..]) - fileHeader;
    if (pixelOffset < header.PaletteStart || pixelOffset > dib.Length)
      throw new FormatException("Not a BMP: the pixel data offset lies outside the file.");

    var argb = DecodeDibPixels(dib, header, pixelOffset, "BMP", out _);
    return (header.Width, header.Height, argb);
  }

  /// <summary>Decodes a classic ICO bitmap entry: a DIB header whose height covers the XOR rows and the
  /// 1 bpp AND mask after them. A 32-bit entry carries its own alpha; below 32 bpp a set AND bit makes the
  /// pixel transparent.</summary>
  private static (int Width, int Height, int[] Argb) DecodeIcoBitmap(ReadOnlySpan<byte> data) {
    const string kind = "ICO bitmap";
    var header = ReadDibHeader(data, kind, icon: true);
    if (header.Compression is BiRle8 or BiRle4)
      throw new FormatException($"Unsupported {kind}: run-length compression.");

    var argb = DecodeDibPixels(data, header, header.PaletteEnd, kind, out var maskStart);
    if (header.BitCount == 32)
      return (header.Width, header.Height, argb);

    var width = header.Width;
    var height = header.Height;
    var maskStride = ((width + 31) / 32) * 4; // 1 bpp, rows pad to 32-bit boundaries
    if (maskStart + ((long)maskStride * height) > data.Length)
      throw new FormatException($"Not an {kind}: the AND mask overruns the entry.");

    for (var y = 0; y < height; ++y) {
      var row = data.Slice(maskStart + ((height - 1 - y) * maskStride), maskStride);
      var target = y * width;
      for (var x = 0; x < width; ++x)
        if ((row[x >> 3] & (0x80 >> (x & 7))) != 0)
          argb[target + x] = 0;
    }

    return (width, height, argb);
  }

  /// <summary>Reads and validates the DIB header at the start of <paramref name="dib"/>. An icon's header
  /// height counts the AND mask too, so it is halved, and its 32-bit <c>BI_RGB</c> pixels carry alpha.</summary>
  private static DibHeader ReadDibHeader(ReadOnlySpan<byte> dib, string kind, bool icon) {
    if (dib.Length < 12)
      throw new FormatException($"Not a {kind}: the bitmap header is truncated.");

    var size = BinaryPrimitives.ReadInt32LittleEndian(dib);
    if (size < 12 || size > dib.Length)
      throw new FormatException($"Not a {kind}: the bitmap header is truncated.");

    int width, height, bitCount, compression = BiRgb, colorsUsed = 0, paletteEntrySize = 4;
    uint red = 0, green = 0, blue = 0, alpha = 0;
    var paletteStart = size;
    var topDown = false;
    if (size == 12) { // BITMAPCOREHEADER: unsigned 16-bit dimensions, RGBTRIPLE colour table
      width = BinaryPrimitives.ReadUInt16LittleEndian(dib[4..]);
      height = BinaryPrimitives.ReadUInt16LittleEndian(dib[6..]);
      bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib[10..]);
      paletteEntrySize = 3;
    } else if (size < 40) {
      throw new FormatException($"Unsupported {kind}: a {size}-byte bitmap header.");
    } else {
      width = BinaryPrimitives.ReadInt32LittleEndian(dib[4..]);
      var rawHeight = BinaryPrimitives.ReadInt32LittleEndian(dib[8..]);
      bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]);
      compression = BinaryPrimitives.ReadInt32LittleEndian(dib[16..]);
      colorsUsed = BinaryPrimitives.ReadInt32LittleEndian(dib[32..]);
      if (rawHeight == int.MinValue)
        throw new FormatException($"Not a {kind}: the header dimensions are invalid.");

      topDown = rawHeight < 0;
      height = Math.Abs(rawHeight);

      if (size >= 52) { // V2 and later carry the masks in the header
        red = BinaryPrimitives.ReadUInt32LittleEndian(dib[40..]);
        green = BinaryPrimitives.ReadUInt32LittleEndian(dib[44..]);
        blue = BinaryPrimitives.ReadUInt32LittleEndian(dib[48..]);
        if (size >= 56)
          alpha = BinaryPrimitives.ReadUInt32LittleEndian(dib[52..]);
      } else if (compression is BiBitfields or BiAlphaBitfields) { // a plain info header: the masks follow it
        var maskBytes = compression == BiBitfields ? 12 : 16;
        if (size + maskBytes > dib.Length)
          throw new FormatException($"Not a {kind}: the colour masks are truncated.");

        red = BinaryPrimitives.ReadUInt32LittleEndian(dib[size..]);
        green = BinaryPrimitives.ReadUInt32LittleEndian(dib[(size + 4)..]);
        blue = BinaryPrimitives.ReadUInt32LittleEndian(dib[(size + 8)..]);
        if (compression == BiAlphaBitfields)
          alpha = BinaryPrimitives.ReadUInt32LittleEndian(dib[(size + 12)..]);

        paletteStart += maskBytes;
      }
    }

    if (icon)
      height /= 2;
    if (width <= 0 || height <= 0)
      throw new FormatException($"Not a {kind}: the header dimensions are invalid.");
    if ((long)width * height > MaxDibPixels)
      throw new FormatException($"Unsupported {kind}: {width}×{height} pixels is too large.");

    switch (compression) {
      case BiJpeg or BiPng:
        throw new FormatException($"Unsupported {kind}: embedded {(compression == BiJpeg ? "JPEG" : "PNG")} data; decode it as that format.");
      case BiRle8 when bitCount != 8:
      case BiRle4 when bitCount != 4:
        throw new FormatException($"Not a {kind}: compression {compression} at {bitCount} bpp.");
      case BiRle8 or BiRle4 when topDown:
        throw new FormatException($"Not a {kind}: a run-length image cannot be top-down.");
      case BiBitfields or BiAlphaBitfields when bitCount is not (16 or 32):
        throw new FormatException($"Not a {kind}: bit-field masks at {bitCount} bpp.");
      case BiRgb when bitCount is not (1 or 4 or 8 or 16 or 24 or 32):
        throw new FormatException($"Unsupported {kind}: {bitCount} bpp.");
      case BiRgb or BiRle8 or BiRle4 or BiBitfields or BiAlphaBitfields:
        break;
      default:
        throw new FormatException($"Unsupported {kind}: compression {compression}.");
    }

    if (compression == BiRgb && bitCount == 16) {
      (red, green, blue) = (0x7C00, 0x03E0, 0x001F);
    } else if (compression == BiRgb && bitCount == 32) {
      (red, green, blue) = (0x00FF0000, 0x0000FF00, 0x000000FF);
      alpha = icon ? 0xFF000000 : 0; // a BMP's fourth byte is unused; an icon's is its alpha
    }

    if (colorsUsed < 0)
      throw new FormatException($"Not a {kind}: a negative colour count.");

    var paletteEntries = colorsUsed > 0 ? colorsUsed : bitCount <= 8 ? 1 << bitCount : 0;
    if (paletteStart + ((long)paletteEntries * paletteEntrySize) > dib.Length)
      throw new FormatException($"Not a {kind}: the colour table is truncated.");

    return new(width, height, topDown, bitCount, compression, red, green, blue, alpha, paletteStart, paletteEntries, paletteEntrySize);
  }

  /// <summary>Decodes the pixels starting at <paramref name="pixelStart"/>; <paramref name="pixelEnd"/> is
  /// where an uncompressed image's rows end (an icon's AND mask follows there).</summary>
  private static int[] DecodeDibPixels(ReadOnlySpan<byte> dib, DibHeader header, int pixelStart, string kind, out int pixelEnd) {
    var width = header.Width;
    var height = header.Height;
    var bitCount = header.BitCount;
    var palette = bitCount <= 8 ? ReadDibPalette(dib, header) : [];

    if (header.Compression is BiRle8 or BiRle4) {
      var image = new int[width * height];
      DecodeRle(dib[pixelStart..], header.Compression == BiRle8, width, height, palette, image, kind);
      pixelEnd = dib.Length;
      return image;
    }

    var stride = (int)((((long)width * bitCount) + 31) / 32 * 4); // rows pad to 32-bit boundaries
    if (pixelStart + ((long)stride * height) > dib.Length)
      throw new FormatException($"Not a {kind}: the pixel data is truncated.");

    var red = MaskChannel.Of(header.RedMask);
    var green = MaskChannel.Of(header.GreenMask);
    var blue = MaskChannel.Of(header.BlueMask);
    var alpha = MaskChannel.Of(header.AlphaMask);

    var argb = new int[width * height];
    for (var y = 0; y < height; ++y) {
      var row = dib.Slice(pixelStart + ((header.TopDown ? y : height - 1 - y) * stride), stride);
      var target = y * width;
      for (var x = 0; x < width; ++x) {
        switch (bitCount) {
          case 1:
            argb[target + x] = Indexed(palette, (row[x >> 3] >> (7 - (x & 7))) & 1, kind);
            break;
          case 4:
            argb[target + x] = Indexed(palette, (x & 1) == 0 ? row[x >> 1] >> 4 : row[x >> 1] & 0xF, kind);
            break;
          case 8:
            argb[target + x] = Indexed(palette, row[x], kind);
            break;
          case 24:
            argb[target + x] = Argb(0xFF, row[(x * 3) + 2], row[(x * 3) + 1], row[x * 3]);
            break;
          default:
            var value = bitCount == 16 ? BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 2)..]) : BinaryPrimitives.ReadUInt32LittleEndian(row[(x * 4)..]);
            argb[target + x] = Argb(header.AlphaMask == 0 ? 0xFF : alpha.Scale(value), red.Scale(value), green.Scale(value), blue.Scale(value));
            break;
        }
      }
    }

    pixelEnd = pixelStart + (stride * height);
    return argb;
  }

  /// <summary>Unpacks the colour table into opaque ARGB.</summary>
  private static int[] ReadDibPalette(ReadOnlySpan<byte> dib, DibHeader header) {
    var palette = new int[header.PaletteEntries];
    for (var i = 0; i < palette.Length; ++i) {
      var entry = header.PaletteStart + (i * header.PaletteEntrySize); // B, G, R[, reserved]
      palette[i] = Argb(0xFF, dib[entry + 2], dib[entry + 1], dib[entry]);
    }

    return palette;
  }

  private static int Indexed(int[] palette, int index, string kind)
      => (uint)index < (uint)palette.Length ? palette[index] : throw new FormatException($"Not a {kind}: a pixel indexes past the colour table.");

  /// <summary>Decodes a <c>BI_RLE8</c>/<c>BI_RLE4</c> stream into the bottom-up <paramref name="argb"/>.
  /// Pixels it skips (end of line, end of bitmap, delta) stay transparent.</summary>
  private static void DecodeRle(ReadOnlySpan<byte> source, bool eightBit, int width, int height, int[] palette, int[] argb, string kind) {
    int x = 0, y = 0, pos = 0;
    while (pos < source.Length) {
      if (pos + 2 > source.Length)
        throw new FormatException($"Not a {kind}: the run-length data is truncated.");

      int count = source[pos], value = source[pos + 1];
      pos += 2;
      if (count > 0) { // encoded run: one byte (RLE4: two alternating nibbles) repeated
        if (x + count > width || y >= height)
          throw new FormatException($"Not a {kind}: a run-length run passes the edge of the image.");

        var target = ((height - 1 - y) * width) + x;
        for (var i = 0; i < count; ++i)
          argb[target + i] = Indexed(palette, eightBit ? value : (i & 1) == 0 ? value >> 4 : value & 0xF, kind);
        x += count;
        continue;
      }

      switch (value) {
        case 0: // end of line
          x = 0;
          ++y;
          break;
        case 1: // end of bitmap
          return;
        case 2: // delta
          if (pos + 2 > source.Length)
            throw new FormatException($"Not a {kind}: the run-length data is truncated.");

          x += source[pos];
          y += source[pos + 1];
          pos += 2;
          if (x > width || y > height)
            throw new FormatException($"Not a {kind}: a run-length delta passes the edge of the image.");
          break;
        default: { // absolute run of `value` pixels, padded to a 16-bit boundary
          var bytes = eightBit ? value : (value + 1) / 2;
          if (pos + bytes > source.Length)
            throw new FormatException($"Not a {kind}: the run-length data is truncated.");
          if (x + value > width || y >= height)
            throw new FormatException($"Not a {kind}: a run-length run passes the edge of the image.");

          var target = ((height - 1 - y) * width) + x;
          for (var i = 0; i < value; ++i) {
            var index = eightBit ? source[pos + i] : (i & 1) == 0 ? source[pos + (i >> 1)] >> 4 : source[pos + (i >> 1)] & 0xF;
            argb[target + i] = Indexed(palette, index, kind);
          }

          x += value;
          pos = Math.Min(pos + ((bytes + 1) & ~1), source.Length);
          break;
        }
      }
    }
  }

  /// <summary>One colour channel of a bit-field pixel: where its mask sits and how wide it is.</summary>
  private readonly record struct MaskChannel(int Shift, int Bits) {
    public static MaskChannel Of(uint mask)
        => mask == 0 ? default : new(BitOperations.TrailingZeroCount(mask), BitOperations.PopCount(mask));

    /// <summary>The channel scaled to 8 bits: wider channels keep their top bits, narrower ones stretch so full scale is 255.</summary>
    public int Scale(uint pixel) {
      if (this.Bits == 0)
        return 0;

      var max = this.Bits >= 32 ? uint.MaxValue : (1u << this.Bits) - 1;
      var value = (pixel >> this.Shift) & max;
      return this.Bits >= 8
          ? (int)(value >> (this.Bits - 8))
          : (int)(((value * 255) + (max / 2)) / max);
    }
  }
}
