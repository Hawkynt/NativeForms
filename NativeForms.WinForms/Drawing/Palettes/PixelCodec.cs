namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The pixels of an image in GDI+'s formats (#768): rows of 32-bit ARGB to and from the 16, 24, 32, 48 and 64 bits of
/// <see cref="PixelFormat"/>, and palette indices to and from the bits of the indexed formats. The conversions are GDI+'s:
/// 16-bit colours are cut, the 48-bit and 64-bit formats hold linear light with 8192 for full.
/// </summary>
internal static class PixelCodec {
  /// <summary>Full light and full alpha in the formats of 16 bits per channel.</summary>
  private const int One = 8192;

  /// <summary>The linear light of each sRGB value, and the most that still reads back as the value.</summary>
  private static readonly (short[] Linear, short[] Upper) _gamma = Gamma();

  /// <summary>Whether GDI+ keeps a bitmap in the format: every one but the 16-bit grey and CMYK ones.</summary>
  public static bool IsStored(PixelFormat format) => format
    is PixelFormat.Format1bppIndexed or PixelFormat.Format4bppIndexed or PixelFormat.Format8bppIndexed
    or PixelFormat.Format16bppRgb555 or PixelFormat.Format16bppRgb565 or PixelFormat.Format16bppArgb1555
    or PixelFormat.Format24bppRgb or PixelFormat.Format32bppRgb or PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb
    or PixelFormat.Format48bppRgb or PixelFormat.Format64bppArgb or PixelFormat.Format64bppPArgb;

  public static bool IsIndexed(PixelFormat format) => (format & PixelFormat.Indexed) != 0;

  public static int Bits(PixelFormat format) => ((int)format >> 8) & 0xFF;

  /// <summary>The bytes the pixels of a row take, without padding.</summary>
  public static int RowBytes(int width, PixelFormat format) => ((width * Bits(format)) + 7) / 8;

  /// <summary>ARGB pixels into a row of a format that is not indexed; <paramref name="dither"/> scatters what the 15 and 16-bit colours cut off in a 4 × 4 pattern, by the row <paramref name="y"/>.</summary>
  public static void Encode(ReadOnlySpan<int> pixels, Span<byte> row, PixelFormat format, bool dither = false, int y = 0) {
    var at = 0;
    for (var x = 0; x < pixels.Length; ++x) {
      var c = (uint)pixels[x];
      int a = (int)(c >> 24), r = (int)(c >> 16) & 0xFF, g = (int)(c >> 8) & 0xFF, b = (int)c & 0xFF;
      switch (format) {
        case PixelFormat.Format16bppRgb555 or PixelFormat.Format16bppRgb565 or PixelFormat.Format16bppArgb1555: {
          var green = format == PixelFormat.Format16bppRgb565 ? 6 : 5;
          var limit = dither && format != PixelFormat.Format16bppArgb1555 ? Scatter[(y & 3) * 4 + (x & 3)] : 0;
          var value = (Cut(r, limit, 5) << (5 + green)) | (Cut(g, green == 6 ? limit >> 1 : limit, green) << 5) | Cut(b, limit, 5);
          if (format == PixelFormat.Format16bppArgb1555 && a >= 128)
            value |= 0x8000;
          row[at++] = (byte)value;
          row[at++] = (byte)(value >> 8);
          break;
        }

        case PixelFormat.Format48bppRgb or PixelFormat.Format64bppArgb or PixelFormat.Format64bppPArgb: {
          var alpha = a * One / 255;
          var part = format == PixelFormat.Format64bppPArgb ? alpha : One;
          at = Put(row, at, _gamma.Linear[b] * part / One);
          at = Put(row, at, _gamma.Linear[g] * part / One);
          at = Put(row, at, _gamma.Linear[r] * part / One);
          if (format != PixelFormat.Format48bppRgb)
            at = Put(row, at, alpha);
          break;
        }

        default:
          if (format == PixelFormat.Format32bppPArgb)
            (r, g, b) = (((r * a) + 127) / 255, ((g * a) + 127) / 255, ((b * a) + 127) / 255);
          row[at++] = (byte)b;
          row[at++] = (byte)g;
          row[at++] = (byte)r;
          // The unused byte of 32-bit RGB keeps the alpha, as GDI+ leaves it.
          if (format != PixelFormat.Format24bppRgb)
            row[at++] = (byte)a;
          break;
      }
    }

    static int Cut(int value, int limit, int bits) => Math.Min((1 << bits) - 1, (value + limit) >> (8 - bits));

    static int Put(Span<byte> row, int at, int value) {
      row[at] = (byte)value;
      row[at + 1] = (byte)(value >> 8);
      return at + 2;
    }
  }

  /// <summary>What GDI+ adds to a channel before it cuts it to 5 bits, by row and column.</summary>
  private static ReadOnlySpan<byte> Scatter => [0, 4, 1, 5, 6, 2, 7, 3, 1, 5, 0, 4, 7, 3, 6, 2];

  /// <summary>A row of a format that is not indexed into ARGB pixels.</summary>
  public static void Decode(ReadOnlySpan<byte> row, Span<int> pixels, PixelFormat format) {
    var at = 0;
    for (var x = 0; x < pixels.Length; ++x) {
      int a = 255, r, g, b;
      switch (format) {
        case PixelFormat.Format16bppRgb555 or PixelFormat.Format16bppRgb565 or PixelFormat.Format16bppArgb1555: {
          var value = row[at] | (row[at + 1] << 8);
          at += 2;
          var green = format == PixelFormat.Format16bppRgb565 ? 6 : 5;
          r = Widen((value >> (5 + green)) & 31, 5);
          g = Widen((value >> 5) & ((1 << green) - 1), green);
          b = Widen(value & 31, 5);
          if (format == PixelFormat.Format16bppArgb1555 && (value & 0x8000) == 0)
            a = 0;
          break;
        }

        case PixelFormat.Format48bppRgb or PixelFormat.Format64bppArgb or PixelFormat.Format64bppPArgb: {
          int blue = Get(row, at), green = Get(row, at + 2), red = Get(row, at + 4);
          at += 6;
          if (format != PixelFormat.Format48bppRgb) {
            var alpha = Get(row, at);
            at += 2;
            if (format == PixelFormat.Format64bppPArgb && alpha is > 0 and <= One)
              (red, green, blue) = ((short)(red * One / alpha), (short)(green * One / alpha), (short)(blue * One / alpha));
            a = alpha < 1 ? 0 : alpha >= One ? 255 : (alpha * 255) >> 13;
          }

          (r, g, b) = (Unlinear(red), Unlinear(green), Unlinear(blue));
          break;
        }

        default:
          b = row[at++];
          g = row[at++];
          r = row[at++];
          if (format == PixelFormat.Format24bppRgb)
            break;
          var stored = row[at++];
          if (format != PixelFormat.Format32bppRgb)
            a = stored;
          if (format == PixelFormat.Format32bppPArgb && a is > 0 and < 255) {
            // GDI+ divides by a table of 255 / alpha in 16.16 fixed point.
            var factor = 0xFF0000 / a;
            (r, g, b) = (Math.Min(255, (r * factor) >> 16), Math.Min(255, (g * factor) >> 16), Math.Min(255, (b * factor) >> 16));
          }

          break;
      }

      pixels[x] = (a << 24) | (r << 16) | (g << 8) | b;
    }

    static int Widen(int value, int bits) => (value << (8 - bits)) | (value >> ((2 * bits) - 8));

    static short Get(ReadOnlySpan<byte> row, int at) => (short)(row[at] | (row[at + 1] << 8));
  }

  /// <summary>Palette indices into the bits of a row, the first pixel in the highest.</summary>
  public static void Pack(ReadOnlySpan<byte> indices, Span<byte> row, PixelFormat format) {
    var bits = Bits(format);
    if (bits == 8) {
      indices.CopyTo(row);
      return;
    }

    row[..RowBytes(indices.Length, format)].Clear();
    for (var x = 0; x < indices.Length; ++x) {
      // A 1-bit pixel is the second colour's or the first's, whatever the index.
      var index = bits == 1 ? indices[x] == 1 ? 1 : 0 : indices[x] & 15;
      row[x * bits / 8] |= (byte)(index << (8 - bits - (x * bits % 8)));
    }
  }

  /// <summary>The palette indices in the bits of a row.</summary>
  public static void Unpack(ReadOnlySpan<byte> row, Span<byte> indices, PixelFormat format) {
    var bits = Bits(format);
    for (var x = 0; x < indices.Length; ++x)
      indices[x] = (byte)((row[x * bits / 8] >> (8 - bits - (x * bits % 8))) & ((1 << bits) - 1));
  }

  private static int Unlinear(int value) {
    if (value < 1)
      return 0;
    if (value >= One)
      return 255;

    var index = Array.BinarySearch(_gamma.Upper, (short)value);
    return index < 0 ? ~index : index;
  }

  private static (short[], short[]) Gamma() {
    var (linear, upper) = (new short[256], new short[256]);
    for (var i = 0; i < 256; ++i) {
      linear[i] = (short)Math.Round(One * Light(i / 255.0));
      upper[i] = i == 255 ? short.MaxValue : (short)(One * Light((i + 0.5) / 255));
    }

    return (linear, upper);

    static double Light(double value) => value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
  }
}
