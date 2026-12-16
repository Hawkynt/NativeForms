using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Writes ARGB pixels as a PNG (8-bit RGB or RGBA, no interlace, filter type None per row, zlib through
/// <see cref="ZLibStream"/>), as the PNG specification (ISO/IEC 15948, W3C PNG 2nd edition) lays it out.
/// The CRC is the specification's CRC-32 (polynomial 0xEDB88320).
/// </summary>
public static class PngWriter {
  private static readonly uint[] _Crc = BuildCrcTable();

  /// <summary>Encodes pixels.</summary>
  /// <param name="width">Width in pixels.</param>
  /// <param name="height">Height in pixels.</param>
  /// <param name="argb">Row-major 0xAARRGGBB pixels; alpha is ignored.</param>
  /// <returns>The PNG file's bytes.</returns>
  public static byte[] Encode(int width, int height, ReadOnlySpan<int> argb) => Encode(width, height, argb, alpha: false);

  /// <summary>Encodes pixels with straight alpha, including transparent pixels from image list masks.</summary>
  public static byte[] EncodeRgba(int width, int height, ReadOnlySpan<int> argb) => Encode(width, height, argb, alpha: true);

  private static byte[] Encode(int width, int height, ReadOnlySpan<int> argb, bool alpha) {
    ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
    ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    if (argb.Length < (long)width * height)
      throw new ArgumentException($"{width}×{height} needs {(long)width * height} pixels.", nameof(argb));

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
    Chunk(png, "IHDR", header);
    Chunk(png, "IDAT", compressed.ToArray());
    Chunk(png, "IEND", []);
    return png.ToArray();
  }

  private static void Chunk(Stream png, string type, ReadOnlySpan<byte> data) {
    Span<byte> word = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
    png.Write(word);
    var name = Encoding.ASCII.GetBytes(type);
    png.Write(name);
    png.Write(data);
    var crc = Update(Update(0xFFFFFFFFu, name), data) ^ 0xFFFFFFFFu;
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
