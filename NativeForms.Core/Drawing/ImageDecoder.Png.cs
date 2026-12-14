using System.Buffers.Binary;
using System.IO.Compression;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The PNG half of <see cref="ImageDecoder"/>, following the W3C PNG specification (third edition):
/// colour types 0 (grey), 2 (RGB), 3 (palette), 4 (grey + alpha) and 6 (RGBA) at every bit depth the
/// specification allows for them — 1/2/4/8/16 for grey, 1/2/4/8 for palette, 8/16 otherwise — plain
/// or Adam7-interlaced, all five scanline filters. <c>tRNS</c> is honoured in full: for a palette
/// image it gives the alpha of the first entries (any entry past the chunk stays opaque); for grey
/// and RGB it names one colour, compared against the raw samples at the image's own bit depth (16-bit
/// samples at full precision), that becomes fully transparent. The output is 8 bits per channel:
/// 16-bit samples are rounded (<c>v·255/65535</c>), 1/2/4-bit grey is scaled to the full range.
/// Ancillary chunks that only describe the colours (<c>gAMA</c>, <c>sBIT</c>, <c>cHRM</c>, <c>sRGB</c>,
/// <c>iCCP</c>, <c>bKGD</c>, …) are skipped and the samples are returned as stored. The zlib stream is
/// inflated with <see cref="DeflateStream"/> (header and Adler32 trailer skipped); chunk CRCs are not
/// verified — the input is the application's own resource, not hostile data. The pass layout and the
/// transparency rules are converted from stb_image (MIT; THIRD-PARTY-NOTICE.stb_image.txt).
/// </summary>
public static partial class ImageDecoder {
  private const uint ChunkPlte = 0x504C5445u, ChunkTrns = 0x74524E53u, ChunkIdat = 0x49444154u, ChunkIend = 0x49454E44u;

  /// <summary>The largest PNG decoded (2^28 pixels, 1 GiB of ARGB), so a forged header cannot ask for gigabytes.</summary>
  private const long MaxPngPixels = 1L << 28;

  /// <summary>The seven Adam7 passes: first column, first row, column step and row step (PNG §8.2).</summary>
  private static ReadOnlySpan<byte> Adam7 => [
    0, 0, 8, 8,
    4, 0, 8, 8,
    0, 4, 4, 8,
    2, 0, 4, 4,
    0, 2, 2, 4,
    1, 0, 2, 2,
    0, 1, 1, 2,
  ];

  /// <summary>
  /// Decodes a PNG (see the type summary for what is covered) into row-major 32-bit ARGB pixels.
  /// </summary>
  /// <exception cref="FormatException">The data is not a PNG or is malformed.</exception>
  public static (int Width, int Height, int[] Argb) DecodePng(ReadOnlySpan<byte> data) {
    if (data.Length < PngSignature.Length + 25 || !data.StartsWith(PngSignature))
      throw new FormatException("Not a PNG: the file signature is missing.");

    // --- IHDR: always the first chunk. ---
    var offset = PngSignature.Length;
    ReadChunkHeader(data, ref offset, out var headerLength, out var headerType);
    if (headerType != 0x49484452u || headerLength != 13) // "IHDR"
      throw new FormatException("Not a PNG: the IHDR chunk is missing or malformed.");

    var width = BinaryPrimitives.ReadInt32BigEndian(data[offset..]);
    var height = BinaryPrimitives.ReadInt32BigEndian(data[(offset + 4)..]);
    var bitDepth = data[offset + 8];
    var colorType = data[offset + 9];
    var interlace = data[offset + 12];
    offset += 13 + 4; // data + CRC

    if (width <= 0 || height <= 0)
      throw new FormatException("Not a PNG: the IHDR dimensions are invalid.");
    if ((long)width * height > MaxPngPixels)
      throw new FormatException($"Unsupported PNG: {width}x{height} is larger than the decoder accepts.");

    var channels = colorType switch {
      0 => 1, // grey
      2 => 3, // RGB
      3 => 1, // palette index
      4 => 2, // grey + alpha
      6 => 4, // RGBA
      _ => throw new FormatException($"Not a PNG: color type {colorType} does not exist."),
    };

    var depthAllowed = colorType switch {
      0 => bitDepth is 1 or 2 or 4 or 8 or 16,
      3 => bitDepth is 1 or 2 or 4 or 8,
      _ => bitDepth is 8 or 16,
    };
    if (!depthAllowed)
      throw new FormatException($"Not a PNG: bit depth {bitDepth} is not allowed for color type {colorType}.");
    if (interlace > 1)
      throw new FormatException($"Not a PNG: interlace method {interlace} does not exist.");

    // --- Remaining chunks: the palette, the transparency and the IDAT segments. ---
    ReadOnlySpan<byte> palette = default;
    ReadOnlySpan<byte> transparency = default;
    var compressedLength = 0;
    var scan = offset;
    while (scan < data.Length - 4) {
      ReadChunkHeader(data, ref scan, out var length, out var type);
      if (scan + length + 4 > data.Length)
        throw new FormatException("Not a PNG: a chunk overruns the file.");

      switch (type) {
        case ChunkPlte:
          palette = data.Slice(scan, length);
          break;
        case ChunkTrns:
          transparency = data.Slice(scan, length);
          break;
        case ChunkIdat:
          compressedLength += length;
          break;
      }

      scan += length + 4;
      if (type == ChunkIend)
        break;
    }

    if (compressedLength < 3)
      throw new FormatException("Not a PNG: no image data (IDAT) found.");
    if (colorType == 3 && (palette.IsEmpty || palette.Length % 3 != 0 || palette.Length > 256 * 3))
      throw new FormatException("Not a PNG: the palette (PLTE) is missing or malformed.");

    // --- Concatenate the IDAT payloads and inflate, skipping the 2-byte zlib header. ---
    var compressed = new byte[compressedLength];
    var copied = 0;
    scan = offset;
    while (scan < data.Length - 4) {
      ReadChunkHeader(data, ref scan, out var length, out var type);
      if (type == ChunkIdat) {
        data.Slice(scan, length).CopyTo(compressed.AsSpan(copied));
        copied += length;
      }

      scan += length + 4;
      if (type == ChunkIend)
        break;
    }

    var bitsPerPixel = channels * bitDepth;
    var bytesPerPixel = Math.Max(1, bitsPerPixel >> 3); // the filters' unit: whole bytes, at least one
    long rawLength = 0;
    for (var pass = interlace == 0 ? 6 : 0; pass < 7; ++pass) {
      var (_, _, columns, rows) = PassSize(pass, interlace, width, height);
      if (columns > 0 && rows > 0)
        rawLength += (RowBytes(columns, bitsPerPixel) + 1L) * rows;
    }

    if (rawLength > int.MaxValue)
      throw new FormatException($"Unsupported PNG: {width}x{height} is larger than the decoder accepts.");

    var raw = new byte[rawLength];
    try {
      using var inflater = new DeflateStream(new MemoryStream(compressed, 2, compressed.Length - 2, writable: false), CompressionMode.Decompress);
      inflater.ReadExactly(raw);
    } catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException) {
      throw new FormatException("Not a PNG: the image data does not inflate to the expected size.", exception);
    }

    var lookup = colorType == 3 ? PaletteLookup(palette, transparency) : null;
    var key = ColorKey(colorType, transparency);

    // --- Each pass is a small image of its own: unfilter it, then spread its pixels out. ---
    var argb = new int[width * height];
    var start = 0;
    for (var pass = interlace == 0 ? 6 : 0; pass < 7; ++pass) {
      var (left, top, columns, rows) = PassSize(pass, interlace, width, height);
      if (columns == 0 || rows == 0)
        continue;

      var stride = RowBytes(columns, bitsPerPixel);
      Unfilter(raw, start, rows, stride, bytesPerPixel);
      var (columnStep, rowStep) = interlace == 0 ? (1, 1) : (Adam7[(pass * 4) + 2], Adam7[(pass * 4) + 3]);
      for (var y = 0; y < rows; ++y) {
        var row = raw.AsSpan(start + (y * (stride + 1)) + 1, stride);
        var target = ((top + (y * rowStep)) * width) + left;
        for (var x = 0; x < columns; ++x)
          argb[target + (x * columnStep)] = PngPixel(row, x, colorType, bitDepth, channels, lookup, key);
      }

      start += (stride + 1) * rows;
    }

    return (width, height, argb);
  }

  /// <summary>The origin and size, in pixels, of one Adam7 pass, or of the whole image when it is not interlaced (pass 6 stands for it).</summary>
  private static (int Left, int Top, int Columns, int Rows) PassSize(int pass, byte interlace, int width, int height) {
    if (interlace == 0)
      return (0, 0, width, height);

    var left = Adam7[pass * 4];
    var top = Adam7[(pass * 4) + 1];
    var columnStep = Adam7[(pass * 4) + 2];
    var rowStep = Adam7[(pass * 4) + 3];
    return (left, top, width > left ? (width - left + columnStep - 1) / columnStep : 0, height > top ? (height - top + rowStep - 1) / rowStep : 0);
  }

  /// <summary>The bytes of one scanline (without its filter byte), packed sub-byte samples rounded up to a whole byte.</summary>
  private static int RowBytes(int columns, int bitsPerPixel) => (int)((((long)columns * bitsPerPixel) + 7) >> 3);

  /// <summary>The palette as ARGB, with the <c>tRNS</c> alpha of its first entries; entries the chunk does not reach stay opaque.</summary>
  private static int[] PaletteLookup(ReadOnlySpan<byte> palette, ReadOnlySpan<byte> transparency) {
    var lookup = new int[palette.Length / 3];
    for (var i = 0; i < lookup.Length; ++i)
      lookup[i] = Argb(i < transparency.Length ? transparency[i] : 0xFF, palette[i * 3], palette[(i * 3) + 1], palette[(i * 3) + 2]);

    return lookup;
  }

  /// <summary>
  /// The <c>tRNS</c> colour key of a grey (one 16-bit value) or RGB (three) image, as raw samples, or
  /// <c>null</c> when there is none. A chunk of the wrong size, or one on a type with its own alpha, is
  /// ignored, as libpng ignores it.
  /// </summary>
  private static int[]? ColorKey(byte colorType, ReadOnlySpan<byte> transparency) => colorType switch {
    0 when transparency.Length >= 2 => [BinaryPrimitives.ReadUInt16BigEndian(transparency)],
    2 when transparency.Length >= 6 => [
      BinaryPrimitives.ReadUInt16BigEndian(transparency),
      BinaryPrimitives.ReadUInt16BigEndian(transparency[2..]),
      BinaryPrimitives.ReadUInt16BigEndian(transparency[4..]),
    ],
    _ => null,
  };

  /// <summary>One pixel of an unfiltered scanline as ARGB.</summary>
  private static int PngPixel(ReadOnlySpan<byte> row, int x, byte colorType, byte bitDepth, int channels, int[]? lookup, int[]? key) {
    switch (colorType) {
      case 3: {
        var index = Sample(row, x, 0, 1, bitDepth);
        if (index >= lookup!.Length)
          throw new FormatException("Not a PNG: a pixel indexes past the palette.");

        return lookup[index];
      }
      case 0: {
        var grey = Sample(row, x, 0, 1, bitDepth);
        var level = ToByte(grey, bitDepth);
        return Argb(key != null && grey == key[0] ? 0 : 0xFF, level, level, level);
      }
      case 2: {
        var red = Sample(row, x, 0, 3, bitDepth);
        var green = Sample(row, x, 1, 3, bitDepth);
        var blue = Sample(row, x, 2, 3, bitDepth);
        var transparent = key != null && red == key[0] && green == key[1] && blue == key[2];
        return Argb(transparent ? 0 : 0xFF, ToByte(red, bitDepth), ToByte(green, bitDepth), ToByte(blue, bitDepth));
      }
      case 4: {
        var level = ToByte(Sample(row, x, 0, 2, bitDepth), bitDepth);
        return Argb(ToByte(Sample(row, x, 1, 2, bitDepth), bitDepth), level, level, level);
      }
      default:
        return Argb(
          ToByte(Sample(row, x, 3, channels, bitDepth), bitDepth),
          ToByte(Sample(row, x, 0, channels, bitDepth), bitDepth),
          ToByte(Sample(row, x, 1, channels, bitDepth), bitDepth),
          ToByte(Sample(row, x, 2, channels, bitDepth), bitDepth));
    }
  }

  /// <summary>The raw value of one sample: channel <paramref name="channel"/> of pixel <paramref name="x"/>, packed most significant bits first below 8 bits.</summary>
  private static int Sample(ReadOnlySpan<byte> row, int x, int channel, int channels, byte bitDepth) {
    switch (bitDepth) {
      case 8:
        return row[(x * channels) + channel];
      case 16: {
        var at = ((x * channels) + channel) * 2;
        return (row[at] << 8) | row[at + 1];
      }
      default: {
        var bit = x * bitDepth; // sub-byte depths only occur with a single channel
        return (row[bit >> 3] >> (8 - bitDepth - (bit & 7))) & ((1 << bitDepth) - 1);
      }
    }
  }

  /// <summary>A sample at <paramref name="bitDepth"/> as 0–255: 16 bits rounded, 1/2/4 bits scaled to the full range (0x55 for 2 bits, 0x11 for 4).</summary>
  private static int ToByte(int sample, byte bitDepth) => bitDepth switch {
    8 => sample,
    16 => ((sample * 255) + 32767) / 65535,
    _ => sample * 255 / ((1 << bitDepth) - 1),
  };

  /// <summary>Reads a chunk's big-endian length and four-byte type, advancing <paramref name="offset"/> past both.</summary>
  private static void ReadChunkHeader(ReadOnlySpan<byte> data, ref int offset, out int length, out uint type) {
    if (offset + 8 > data.Length)
      throw new FormatException("Not a PNG: a chunk header is truncated.");

    length = BinaryPrimitives.ReadInt32BigEndian(data[offset..]);
    type = BinaryPrimitives.ReadUInt32BigEndian(data[(offset + 4)..]);
    if (length < 0)
      throw new FormatException("Not a PNG: a chunk declares a negative length.");

    offset += 8;
  }

  /// <summary>
  /// Reverses the per-scanline filters in place for the <paramref name="height"/> rows that begin at
  /// <paramref name="start"/>: each row starts with its filter-type byte (None, Sub, Up, Average,
  /// Paeth) followed by the filtered bytes. The row above the first is taken as zeros, also for the
  /// first row of an Adam7 pass.
  /// </summary>
  private static void Unfilter(byte[] raw, int start, int height, int stride, int bytesPerPixel) {
    for (var y = 0; y < height; ++y) {
      var rowStart = start + (y * (stride + 1));
      var filter = raw[rowStart];
      var row = rowStart + 1;
      var previous = row - (stride + 1);
      switch (filter) {
        case 0: // None
          break;

        case 1: // Sub
          for (var i = bytesPerPixel; i < stride; ++i)
            raw[row + i] = (byte)(raw[row + i] + raw[row + i - bytesPerPixel]);
          break;

        case 2: // Up
          if (y > 0)
            for (var i = 0; i < stride; ++i)
              raw[row + i] = (byte)(raw[row + i] + raw[previous + i]);
          break;

        case 3: // Average
          for (var i = 0; i < stride; ++i) {
            var left = i >= bytesPerPixel ? raw[row + i - bytesPerPixel] : 0;
            var up = y > 0 ? raw[previous + i] : 0;
            raw[row + i] = (byte)(raw[row + i] + ((left + up) >> 1));
          }

          break;

        case 4: // Paeth
          for (var i = 0; i < stride; ++i) {
            var left = i >= bytesPerPixel ? raw[row + i - bytesPerPixel] : 0;
            var up = y > 0 ? raw[previous + i] : 0;
            var upLeft = y > 0 && i >= bytesPerPixel ? raw[previous + i - bytesPerPixel] : 0;
            raw[row + i] = (byte)(raw[row + i] + Paeth(left, up, upLeft));
          }

          break;

        default:
          throw new FormatException($"Not a PNG: unknown scanline filter {filter}.");
      }
    }
  }

  /// <summary>The Paeth predictor: whichever neighbor is closest to <c>left + up − upLeft</c>.</summary>
  private static int Paeth(int left, int up, int upLeft) {
    var estimate = left + up - upLeft;
    var distanceLeft = Math.Abs(estimate - left);
    var distanceUp = Math.Abs(estimate - up);
    var distanceUpLeft = Math.Abs(estimate - upLeft);
    return distanceLeft <= distanceUp && distanceLeft <= distanceUpLeft ? left
        : distanceUp <= distanceUpLeft ? up
        : upLeft;
  }
}
