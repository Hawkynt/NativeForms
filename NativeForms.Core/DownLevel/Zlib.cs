using System.IO.Compression;

namespace Hawkynt.NativeForms;

/// <summary>A zlib stream (RFC 1950) around deflated data, on every framework.</summary>
/// <remarks><c>ZLibStream</c> came with .NET 6; before it the two header bytes and the Adler-32 checksum are written here.</remarks>
internal static class Zlib {
  /// <summary>Compresses <paramref name="data"/> as tightly as the framework does.</summary>
  public static byte[] Compress(byte[] data) {
    using var compressed = new MemoryStream();
#if NET6_0_OR_GREATER
    using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
      z.Write(data, 0, data.Length);
#else
    if (data.Length == 0)
      return []; // as ZLibStream, which writes nothing before the first byte

    compressed.WriteByte(0x78); // deflate, 32K window
    compressed.WriteByte(0x9C); // default level, no dictionary; the pair is a multiple of 31
    using (var z = new DeflateStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
      z.Write(data, 0, data.Length);

    var sum = Adler32(data);
    for (var shift = 24; shift >= 0; shift -= 8)
      compressed.WriteByte((byte)(sum >> shift));
#endif
    return compressed.ToArray();
  }

  /// <summary>Reads the data a zlib stream holds.</summary>
  /// <exception cref="InvalidDataException">The data is damaged; before .NET 6 its checksum is not compared.</exception>
  public static Stream Open(Stream compressed) {
#if NET6_0_OR_GREATER
    return new ZLibStream(compressed, CompressionMode.Decompress);
#else
    var method = compressed.ReadByte();
    if (method < 0)
      return compressed; // nothing holds nothing, as ZLibStream has it

    var flags = compressed.ReadByte();
    if (flags < 0 || (method & 0x0F) != 8 || (method << 8 | flags) % 31 != 0 || (flags & 0x20) != 0)
      throw new InvalidDataException("This is no zlib stream.");

    return new DeflateStream(compressed, CompressionMode.Decompress);
#endif
  }

#if !NET6_0_OR_GREATER
  /// <summary>The checksum of RFC 1950, section 9.</summary>
  private static uint Adler32(byte[] data) {
    const uint Prime = 65521;
    const int Run = 5552; // the longest run whose sums fit 32 bits
    uint a = 1, b = 0;
    for (var i = 0; i < data.Length;) {
      for (var end = Math.Min(i + Run, data.Length); i < end; ++i) {
        a += data[i];
        b += a;
      }

      a %= Prime;
      b %= Prime;
    }

    return b << 16 | a;
  }
#endif
}
