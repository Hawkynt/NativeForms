namespace Hawkynt.NativeForms.Drawing;

public static partial class ImageEncoder {
  /// <summary>The luminance quantization table of ITU-T T.81 Annex K.1, in natural (row-major) order.</summary>
  private static readonly byte[] _LuminanceQuantization = [
    16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56,
    14, 17, 22, 29, 51, 87, 80, 62, 18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
    49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
  ];

  /// <summary>The chrominance quantization table of ITU-T T.81 Annex K.2, in natural order.</summary>
  private static readonly byte[] _ChrominanceQuantization = [
    17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99, 24, 26, 56, 99, 99, 99, 99, 99,
    47, 66, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
  ];

  // The typical Huffman tables of ITU-T T.81 Annex K.3: the count of codes of each length 1-16, then the symbols.
  private static readonly byte[] _DcLuminanceBits = [0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0];
  private static readonly byte[] _DcChrominanceBits = [0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0];
  private static readonly byte[] _DcValues = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
  private static readonly byte[] _AcLuminanceBits = [0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7d];
  private static readonly byte[] _AcLuminanceValues = [
    0x01, 0x02, 0x03, 0x00, 0x04, 0x11, 0x05, 0x12, 0x21, 0x31, 0x41, 0x06, 0x13, 0x51, 0x61, 0x07,
    0x22, 0x71, 0x14, 0x32, 0x81, 0x91, 0xa1, 0x08, 0x23, 0x42, 0xb1, 0xc1, 0x15, 0x52, 0xd1, 0xf0,
    0x24, 0x33, 0x62, 0x72, 0x82, 0x09, 0x0a, 0x16, 0x17, 0x18, 0x19, 0x1a, 0x25, 0x26, 0x27, 0x28,
    0x29, 0x2a, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49,
    0x4a, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5a, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69,
    0x6a, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7a, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0x89,
    0x8a, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9a, 0xa2, 0xa3, 0xa4, 0xa5, 0xa6, 0xa7,
    0xa8, 0xa9, 0xaa, 0xb2, 0xb3, 0xb4, 0xb5, 0xb6, 0xb7, 0xb8, 0xb9, 0xba, 0xc2, 0xc3, 0xc4, 0xc5,
    0xc6, 0xc7, 0xc8, 0xc9, 0xca, 0xd2, 0xd3, 0xd4, 0xd5, 0xd6, 0xd7, 0xd8, 0xd9, 0xda, 0xe1, 0xe2,
    0xe3, 0xe4, 0xe5, 0xe6, 0xe7, 0xe8, 0xe9, 0xea, 0xf1, 0xf2, 0xf3, 0xf4, 0xf5, 0xf6, 0xf7, 0xf8,
    0xf9, 0xfa,
  ];
  private static readonly byte[] _AcChrominanceBits = [0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 0x77];
  private static readonly byte[] _AcChrominanceValues = [
    0x00, 0x01, 0x02, 0x03, 0x11, 0x04, 0x05, 0x21, 0x31, 0x06, 0x12, 0x41, 0x51, 0x07, 0x61, 0x71,
    0x13, 0x22, 0x32, 0x81, 0x08, 0x14, 0x42, 0x91, 0xa1, 0xb1, 0xc1, 0x09, 0x23, 0x33, 0x52, 0xf0,
    0x15, 0x62, 0x72, 0xd1, 0x0a, 0x16, 0x24, 0x34, 0xe1, 0x25, 0xf1, 0x17, 0x18, 0x19, 0x1a, 0x26,
    0x27, 0x28, 0x29, 0x2a, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48,
    0x49, 0x4a, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5a, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68,
    0x69, 0x6a, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7a, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,
    0x88, 0x89, 0x8a, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9a, 0xa2, 0xa3, 0xa4, 0xa5,
    0xa6, 0xa7, 0xa8, 0xa9, 0xaa, 0xb2, 0xb3, 0xb4, 0xb5, 0xb6, 0xb7, 0xb8, 0xb9, 0xba, 0xc2, 0xc3,
    0xc4, 0xc5, 0xc6, 0xc7, 0xc8, 0xc9, 0xca, 0xd2, 0xd3, 0xd4, 0xd5, 0xd6, 0xd7, 0xd8, 0xd9, 0xda,
    0xe2, 0xe3, 0xe4, 0xe5, 0xe6, 0xe7, 0xe8, 0xe9, 0xea, 0xf2, 0xf3, 0xf4, 0xf5, 0xf6, 0xf7, 0xf8,
    0xf9, 0xfa,
  ];

  /// <summary>The quality GDI+'s JPEG encoder uses when no quality is given.</summary>
  public const int DefaultJpegQuality = 75;

  /// <summary>
  /// Baseline sequential JPEG (ITU-T T.81) in a JFIF 1.01 file at 96 DPI: YCbCr (JFIF's conversion), the chroma
  /// halved both ways (4:2:0) as GDI+ writes it, the Annex K quantization tables scaled by <paramref name="quality"/>
  /// as the IJG library scales them, and the Annex K Huffman tables. The alpha is dropped: JPEG has none.
  /// </summary>
  /// <param name="width">The width in pixels.</param>
  /// <param name="height">The height in pixels.</param>
  /// <param name="argb">The pixels, row by row.</param>
  /// <param name="quality">1 (smallest) to 100 (best); values beyond are clamped.</param>
  /// <exception cref="ArgumentOutOfRangeException">A side is zero, negative or over 65535.</exception>
  /// <exception cref="ArgumentException"><paramref name="argb"/> holds fewer than width × height pixels.</exception>
  public static byte[] EncodeJpeg(int width, int height, ReadOnlySpan<int> argb, int quality = DefaultJpegQuality) {
    Check(width, height, argb);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 65535);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(height, 65535);
    quality = Math.Clamp(quality, 1, 100);
    var scale = quality < 50 ? 5000 / quality : 200 - (quality * 2);
    var luma = Scaled(_LuminanceQuantization, scale);
    var chroma = Scaled(_ChrominanceQuantization, scale);
    var zigzag = ZigZag();

    using var jpeg = new MemoryStream();
    jpeg.Write([0xFF, 0xD8]);
    // APP0 JFIF 1.01, density in dots per inch.
    jpeg.Write([0xFF, 0xE0, 0, 16, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 1, 0, 96, 0, 96, 0, 0]);
    jpeg.Write([0xFF, 0xDB, 0, 132, 0]);
    for (var k = 0; k < 64; ++k)
      jpeg.WriteByte((byte)luma[zigzag[k]]);
    jpeg.WriteByte(1);
    for (var k = 0; k < 64; ++k)
      jpeg.WriteByte((byte)chroma[zigzag[k]]);
    jpeg.Write([0xFF, 0xC0, 0, 17, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1]);
    HuffmanSegment(jpeg, 0x00, _DcLuminanceBits, _DcValues);
    HuffmanSegment(jpeg, 0x10, _AcLuminanceBits, _AcLuminanceValues);
    HuffmanSegment(jpeg, 0x01, _DcChrominanceBits, _DcValues);
    HuffmanSegment(jpeg, 0x11, _AcChrominanceBits, _AcChrominanceValues);
    jpeg.Write([0xFF, 0xDA, 0, 12, 3, 1, 0x00, 2, 0x11, 3, 0x11, 0, 63, 0]);

    var dcLuma = Codes(_DcLuminanceBits, _DcValues);
    var acLuma = Codes(_AcLuminanceBits, _AcLuminanceValues);
    var dcChroma = Codes(_DcChrominanceBits, _DcValues);
    var acChroma = Codes(_AcChrominanceBits, _AcChrominanceValues);
    var bits = new BitWriter(jpeg);
    var block = new float[64];
    var cb = new float[64];
    var cr = new float[64];
    int previousY = 0, previousCb = 0, previousCr = 0;
    for (var my = 0; my < height; my += 16)
      for (var mx = 0; mx < width; mx += 16) {
        Array.Clear(cb);
        Array.Clear(cr);
        for (var b = 0; b < 4; ++b) {
          var (bx, by) = (mx + ((b & 1) * 8), my + ((b >> 1) * 8));
          for (var y = 0; y < 8; ++y)
            for (var x = 0; x < 8; ++x) {
              var p = argb[(Math.Min(by + y, height - 1) * width) + Math.Min(bx + x, width - 1)];
              var (r, g, bl) = ((p >> 16) & 0xFF, (p >> 8) & 0xFF, p & 0xFF);
              block[(y * 8) + x] = (0.299f * r) + (0.587f * g) + (0.114f * bl) - 128;
              var c = ((((b >> 1) * 4) + (y >> 1)) * 8) + ((b & 1) * 4) + (x >> 1);
              cb[c] += ((-0.168736f * r) - (0.331264f * g) + (0.5f * bl)) / 4;
              cr[c] += ((0.5f * r) - (0.418688f * g) - (0.081312f * bl)) / 4;
            }

          previousY = Block(bits, block, luma, zigzag, previousY, dcLuma, acLuma);
        }

        previousCb = Block(bits, cb, chroma, zigzag, previousCb, dcChroma, acChroma);
        previousCr = Block(bits, cr, chroma, zigzag, previousCr, dcChroma, acChroma);
      }

    bits.Flush();
    jpeg.Write([0xFF, 0xD9]);
    return jpeg.ToArray();
  }

  private static int[] Scaled(byte[] table, int scale) {
    var scaled = new int[64];
    for (var i = 0; i < 64; ++i)
      scaled[i] = Math.Clamp(((table[i] * scale) + 50) / 100, 1, 255);
    return scaled;
  }

  /// <summary>The natural index of each coefficient in zig-zag order (T.81 figure A.6).</summary>
  private static int[] ZigZag() {
    var order = new int[64];
    var k = 0;
    for (var s = 0; s < 15; ++s)
      for (var i = 0; i <= s; ++i) {
        var (row, col) = (s & 1) == 0 ? (s - i, i) : (i, s - i);
        if (row < 8 && col < 8)
          order[k++] = (row * 8) + col;
      }

    return order;
  }

  private static void HuffmanSegment(Stream jpeg, byte classAndId, byte[] bits, byte[] values) {
    var length = 2 + 1 + 16 + values.Length;
    jpeg.Write([0xFF, 0xC4, (byte)(length >> 8), (byte)length, classAndId]);
    jpeg.Write(bits);
    jpeg.Write(values);
  }

  /// <summary>Each symbol's code and length, assigned as T.81 Annex C assigns them.</summary>
  private static (ushort Code, byte Length)[] Codes(byte[] bits, byte[] values) {
    var codes = new (ushort, byte)[256];
    var (code, k) = (0, 0);
    for (var length = 1; length <= 16; ++length) {
      for (var i = 0; i < bits[length - 1]; ++i)
        codes[values[k++]] = ((ushort)code++, (byte)length);
      code <<= 1;
    }

    return codes;
  }

  /// <summary>Transforms, quantizes and writes one 8×8 block; returns its DC value for the next block's difference.</summary>
  private static int Block(BitWriter bits, float[] samples, int[] quantization, int[] zigzag, int previousDc,
      (ushort Code, byte Length)[] dc, (ushort Code, byte Length)[] ac) {
    Span<float> coefficients = stackalloc float[64];
    Dct(samples, coefficients);
    Span<int> q = stackalloc int[64];
    for (var k = 0; k < 64; ++k) {
      var n = zigzag[k];
      q[k] = (int)MathF.Round(coefficients[n] / quantization[n], MidpointRounding.AwayFromZero);
    }

    var diff = q[0] - previousDc;
    var size = Magnitude(diff);
    bits.Write(dc[size]);
    bits.Write(Amplitude(diff, size), size);
    var run = 0;
    for (var k = 1; k < 64; ++k) {
      if (q[k] == 0) {
        ++run;
        continue;
      }

      for (; run >= 16; run -= 16)
        bits.Write(ac[0xF0]);
      size = Magnitude(q[k]);
      bits.Write(ac[(run << 4) | size]);
      bits.Write(Amplitude(q[k], size), size);
      run = 0;
    }

    if (run > 0)
      bits.Write(ac[0x00]);
    return q[0];
  }

  /// <summary>The two-dimensional forward DCT of T.81 A.3.3, separably, rows then columns.</summary>
  private static void Dct(float[] samples, Span<float> result) {
    Span<float> rows = stackalloc float[64];
    for (var y = 0; y < 8; ++y)
      for (var u = 0; u < 8; ++u) {
        var sum = 0f;
        for (var x = 0; x < 8; ++x)
          sum += samples[(y * 8) + x] * _Cosines[(x * 8) + u];
        rows[(y * 8) + u] = sum * (u == 0 ? 0.353553391f : 0.5f);
      }

    for (var u = 0; u < 8; ++u)
      for (var v = 0; v < 8; ++v) {
        var sum = 0f;
        for (var y = 0; y < 8; ++y)
          sum += rows[(y * 8) + u] * _Cosines[(y * 8) + v];
        result[(v * 8) + u] = sum * (v == 0 ? 0.353553391f : 0.5f);
      }
  }

  /// <summary>cos((2x + 1) u π / 16) at [x * 8 + u].</summary>
  private static readonly float[] _Cosines = BuildCosines();

  private static float[] BuildCosines() {
    var table = new float[64];
    for (var x = 0; x < 8; ++x)
      for (var u = 0; u < 8; ++u)
        table[(x * 8) + u] = (float)Math.Cos(((2 * x) + 1) * u * Math.PI / 16);
    return table;
  }

  /// <summary>The magnitude category of a value (T.81 F.1.2.1): the bits its absolute value needs.</summary>
  private static int Magnitude(int value) {
    var a = Math.Abs(value);
    var size = 0;
    for (; a > 0; a >>= 1)
      ++size;
    return size;
  }

  /// <summary>The bits that follow a category: the value, or its one's complement when negative.</summary>
  private static int Amplitude(int value, int size) => value >= 0 ? value : value + (1 << size) - 1;

  /// <summary>Entropy-coded bits, most significant first, a 0x00 stuffed after every 0xFF, padded with ones.</summary>
  private sealed class BitWriter(Stream stream) {
    private int _buffer;
    private int _count;

    public void Write((ushort Code, byte Length) code) {
      if (code.Length == 0)
        throw new InvalidOperationException("The Huffman table has no code for the symbol.");
      this.Write(code.Code, code.Length);
    }

    public void Write(int value, int length) {
      for (var i = length - 1; i >= 0; --i) {
        _buffer = (_buffer << 1) | ((value >> i) & 1);
        if (++_count == 8)
          this.Emit();
      }
    }

    public void Flush() {
      while (_count != 0)
        this.Write(1, 1);
    }

    private void Emit() {
      stream.WriteByte((byte)_buffer);
      if ((byte)_buffer == 0xFF)
        stream.WriteByte(0);
      (_buffer, _count) = (0, 0);
    }
  }
}
