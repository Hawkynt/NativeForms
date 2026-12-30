using System.Buffers.Binary;
using System.IO.Compression;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// A small pure-managed image encoder, the counterpart of <see cref="ImageDecoder"/>: row-major 32-bit ARGB pixels
/// as PNG, BMP, ICO or baseline JPEG bytes, each laid out as its specification says and read back by <see cref="ImageDecoder"/>.
/// </summary>
public static partial class ImageEncoder {
  private static readonly uint[] _Crc = BuildCrcTable();

  /// <summary>
  /// PNG (ISO/IEC 15948, W3C PNG 2nd edition): 8-bit RGB, or RGBA with <paramref name="alpha"/>, no interlace,
  /// filter type None per row, zlib through <see cref="ZLibStream"/>; the CRC is the specification's CRC-32
  /// (polynomial 0xEDB88320).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException"><paramref name="argb"/> holds fewer than width × height pixels.</exception>
  public static byte[] EncodePng(int width, int height, ReadOnlySpan<int> argb, bool alpha = true) {
    Check(width, height, argb);
    var raw = new byte[checked(height * (1 + width * (alpha ? 4 : 3)))];
    var k = 0;
    for (var y = 0; y < height; ++y) {
      raw[k++] = 0;
      for (var x = 0; x < width; ++x) {
        var p = argb[y * width + x];
        raw[k++] = (byte)(p >> 16);
        raw[k++] = (byte)(p >> 8);
        raw[k++] = (byte)p;
        if (alpha)
          raw[k++] = (byte)(p >> 24);
      }
    }

    using var compressed = new MemoryStream();
    using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
      z.Write(raw);

    using var png = new MemoryStream();
    png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, width);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
    header[8] = 8;   // bit depth
    header[9] = alpha ? (byte)6 : (byte)2;
    Chunk(png, "IHDR"u8, header);
    Chunk(png, "IDAT"u8, compressed.ToArray());
    Chunk(png, "IEND"u8, []);
    return png.ToArray();
  }

  /// <summary>
  /// BMP: a 32-bit bottom-up bitmap with a <c>BITMAPV4HEADER</c> whose <c>BI_BITFIELDS</c> masks name the alpha
  /// byte, so the transparency survives (a plain <c>BI_RGB</c> 32-bit BMP leaves its fourth byte unused).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero or negative.</exception>
  /// <exception cref="ArgumentException"><paramref name="argb"/> holds fewer than width × height pixels.</exception>
  public static byte[] EncodeBmp(int width, int height, ReadOnlySpan<int> argb) {
    Check(width, height, argb);
    const int FileHeader = 14, InfoHeader = 108, BiBitfields = 3;
    var pixels = checked(width * height * 4);
    var data = new byte[FileHeader + InfoHeader + pixels];
    data[0] = (byte)'B';
    data[1] = (byte)'M';
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2), data.Length);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(10), FileHeader + InfoHeader);
    var info = data.AsSpan(FileHeader);
    BinaryPrimitives.WriteInt32LittleEndian(info, InfoHeader);
    BinaryPrimitives.WriteInt32LittleEndian(info[4..], width);
    BinaryPrimitives.WriteInt32LittleEndian(info[8..], height);
    BinaryPrimitives.WriteInt16LittleEndian(info[12..], 1);
    BinaryPrimitives.WriteInt16LittleEndian(info[14..], 32);
    BinaryPrimitives.WriteInt32LittleEndian(info[16..], BiBitfields);
    BinaryPrimitives.WriteInt32LittleEndian(info[20..], pixels);
    BinaryPrimitives.WriteInt32LittleEndian(info[24..], 3780); // 96 DPI in pixels per metre
    BinaryPrimitives.WriteInt32LittleEndian(info[28..], 3780);
    BinaryPrimitives.WriteUInt32LittleEndian(info[40..], 0x00FF0000);
    BinaryPrimitives.WriteUInt32LittleEndian(info[44..], 0x0000FF00);
    BinaryPrimitives.WriteUInt32LittleEndian(info[48..], 0x000000FF);
    BinaryPrimitives.WriteUInt32LittleEndian(info[52..], 0xFF000000);
    BinaryPrimitives.WriteUInt32LittleEndian(info[56..], 0x73524742); // LCS_sRGB ("sRGB")
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x)
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(FileHeader + InfoHeader + ((((height - 1 - y) * width) + x) * 4)), argb[(y * width) + x]);
    return data;
  }

  /// <summary>ICO: one entry holding the pixels as PNG, as Windows Vista and later write icons of any size.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero, negative or over 256.</exception>
  /// <exception cref="ArgumentException"><paramref name="argb"/> holds fewer than width × height pixels.</exception>
  public static byte[] EncodeIco(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 256);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 256);
    var png = EncodePng(width, height, argb);
    var data = new byte[6 + 16 + png.Length];
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), 1); // an icon
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), 1); // one entry
    data[6] = (byte)(width == 256 ? 0 : width);
    data[7] = (byte)(height == 256 ? 0 : height);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10), 1);  // planes
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12), 32); // bits per pixel
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14), png.Length);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(18), 22);
    png.CopyTo(data, 22);
    return data;
  }

  private static void Check(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
    ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    if (argb.Length < (long)width * height)
      throw new ArgumentException($"{width}×{height} needs {(long)width * height} pixels.", nameof(argb));
  }

  internal static void Chunk(Stream png, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) {
    Span<byte> word = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
    png.Write(word);
    png.Write(type);
    png.Write(data);
    var crc = Update(Update(0xFFFFFFFFu, type), data) ^ 0xFFFFFFFFu;
    BinaryPrimitives.WriteUInt32BigEndian(word, crc);
    png.Write(word);
  }

  private static uint Update(uint crc, ReadOnlySpan<byte> data) {
    foreach (var b in data)
      crc = _Crc[(crc ^ b) & 0xFF] ^ (crc >> 8);
    return crc;
  }

  private static uint[] BuildCrcTable() {
    var table = new uint[256];
    for (var n = 0u; n < 256; ++n) {
      var c = n;
      for (var k = 0; k < 8; ++k)
        c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
      table[n] = c;
    }

    return table;
  }
}
