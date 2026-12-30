using System.Buffers.Binary;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// TIFF pages as GDI+ writes them, written anew from the TIFF 6.0 specification: little-endian, one strip, its directory
/// behind it, 1, 4 and 8 bits with a palette, 24 bits RGB or 32 bits with alpha.
/// </summary>
internal static class TiffWriter {
  /// <summary>The compressions of <see cref="EncoderValue"/>, or -1 for GDI+'s own choice: LZW over the differences of neighbours.</summary>
  public const int Default = -1;

  /// <summary>The depth that stands for the four inks of <see cref="Encoder.SaveAsCmyk"/>.</summary>
  public const int Cmyk = 5;

  /// <summary>A file of the one page.</summary>
  public static byte[] File(int[] pixels, int width, ImageStore? store, int compression, int depth, IEnumerable<PropertyItem> items) {
    var page = Page(pixels, width, store, compression, depth, items, 8, out var directory);
    var file = new byte[8 + page.Length];
    "II*\0"u8.CopyTo(file);
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), directory);
    page.CopyTo(file, 8);
    return file;
  }

  /// <summary>A page to lie at <paramref name="at"/> in the file: its strip, then its directory, whose place is <paramref name="directory"/>.</summary>
  public static byte[] Page(int[] pixels, int width, ImageStore? store, int compression, int depth, IEnumerable<PropertyItem> items, int at, out int directory) {
    var height = pixels.Length / width;
    var fax = (EncoderValue)compression is EncoderValue.CompressionCCITT3 or EncoderValue.CompressionCCITT4;
    var format = fax ? PixelFormat.Format1bppIndexed : depth switch {
      1 => PixelFormat.Format1bppIndexed,
      4 => PixelFormat.Format4bppIndexed,
      8 => PixelFormat.Format8bppIndexed,
      24 => PixelFormat.Format24bppRgb,
      32 or Cmyk => PixelFormat.Format32bppArgb,
      _ => Kept(store?.Format ?? PixelFormat.Format32bppArgb),
    };
    var indexed = PixelCodec.IsIndexed(format);
    if (indexed && (store?.Indices is null || store.Format != format))
      store = ImageStore.Convert(pixels, width, format).Store;

    var bits = PixelCodec.Bits(format);
    var rowBytes = PixelCodec.RowBytes(width, format);
    var raster = new byte[rowBytes * height];
    for (var y = 0; y < height; ++y) {
      var row = raster.AsSpan(y * rowBytes, rowBytes);
      if (indexed) {
        PixelCodec.Pack(store!.Indices.AsSpan(y * width, width), row, format);
        continue;
      }

      if (depth == Cmyk && !fax) {
        Inks(pixels.AsSpan(y * width, width), row);
        continue;
      }

      PixelCodec.Encode(pixels.AsSpan(y * width, width), row, format);
      for (var x = 0; x < rowBytes; x += bits / 8)
        (row[x], row[x + 2]) = (row[x + 2], row[x]);
    }

    var predicted = compression == Default && bits >= 8;
    if (predicted)
      for (var y = 0; y < height; ++y)
        for (var x = rowBytes - 1; x >= bits / 8; --x)
          raster[(y * rowBytes) + x] -= raster[(y * rowBytes) + x - (bits / 8)];

    var (strip, code) = compression == Default ? (Lzw.EncodeTiff(raster), 5) : (EncoderValue)compression switch {
      EncoderValue.CompressionNone => (raster, 1),
      EncoderValue.CompressionRle => (PackBits(raster, rowBytes), 32773),
      EncoderValue.CompressionCCITT3 => (Fax.EncodeGroup3(Ink(store!), width), 3),
      EncoderValue.CompressionCCITT4 => (Fax.EncodeGroup4(Ink(store!), width), 4),
      _ => (Lzw.EncodeTiff(raster), 5),
    };

    directory = at + ((strip.Length + 1) & ~1);
    var samples = indexed ? 1 : bits / 8;
    var fields = new SortedDictionary<int, PropertyItem>();
    foreach (var item in items)
      if (!IsLayout(item.Id) && Exif.Size(item.Type) > 0 && item.Value is { Length: > 0 })
        fields[item.Id] = item;
    Add(Exif.Long(254, 0));
    Add(Exif.Long(256, width));
    Add(Exif.Long(257, height));
    Add(Exif.Short(258, indexed ? [bits] : samples == 3 ? [8, 8, 8] : [8, 8, 8, 8]));
    Add(Exif.Short(259, code));
    Add(Exif.Short(262, fax ? 0 : !indexed ? depth == Cmyk ? 5 : 2 : bits == 1 ? 1 : 3));
    Add(Exif.Long(273, at));
    Add(Exif.Short(277, samples));
    Add(Exif.Long(278, height));
    Add(Exif.Long(279, strip.Length));
    Add(Exif.Rational(282, 96000, 1000));
    Add(Exif.Rational(283, 96000, 1000));
    Add(Exif.Short(296, 2));
    if (samples > 1)
      Add(Exif.Short(284, 1));
    if (code == 5)
      Add(Exif.Short(317, predicted ? 2 : 1));
    if (indexed && bits > 1)
      Add(Map(store!.Palette!, bits));
    if (samples == 4 && depth != Cmyk)
      Add(Exif.Short(338, 2));

    var page = new byte[directory - at];
    strip.CopyTo(page, 0);
    return [.. page, .. Exif.Write([.. fields.Values], directory, 0, big: false)];

    void Add(PropertyItem item) => fields[item.Id] = item;
  }

  /// <summary>Whether the field says how the pixels lie, which the writer decides and no item of the image, or belongs into a directory of its own.</summary>
  private static bool IsLayout(int id) => id is 254 or >= 256 and <= 259 or 262 or 266 or 273 or 277 or 278 or 279 or 284 or 292 or 293 or 317 or >= 320 and <= 325 or 330 or 338 or 339 or 347 or >= 512 and <= 532
    or Exif.ExifPointer or Exif.GpsPointer or Exif.InteropPointer or >= 0 and < 0x20;

  /// <summary>The format a page keeps the image's in.</summary>
  private static PixelFormat Kept(PixelFormat format)
    => PixelCodec.IsIndexed(format) ? format : IsAlpha(format) || format == PixelFormat.Format32bppRgb ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;

  internal static bool IsAlpha(PixelFormat format) => (format & PixelFormat.Alpha) != 0;

  /// <summary>One byte per pixel, 1 for black, of a black and white image.</summary>
  private static byte[] Ink(ImageStore store) {
    var ink = new byte[store.Indices!.Length];
    var entries = store.Palette!.Entries;
    for (var i = 0; i < ink.Length; ++i)
      ink[i] = store.Indices[i] < entries.Length && entries[store.Indices[i]] is var c && c.R + c.G + c.B > 382 ? (byte)0 : (byte)1;
    return ink;
  }

  /// <summary>The palette as TIFF wants it: every red, then every green, then every blue, of 16 bits each.</summary>
  private static PropertyItem Map(ColorPalette palette, int bits) {
    var count = 1 << bits;
    var map = new int[count * 3];
    for (var i = 0; i < Math.Min(count, palette.Entries.Length); ++i)
      (map[i], map[count + i], map[(2 * count) + i]) = (palette.Entries[i].R * 257, palette.Entries[i].G * 257, palette.Entries[i].B * 257);
    return Exif.Short(320, map);
  }

  /// <summary>Cyan, magenta, yellow and black of each pixel, as much black as the three share: GDI+ asks a printer's colour profile instead.</summary>
  private static void Inks(ReadOnlySpan<int> pixels, Span<byte> row) {
    for (var x = 0; x < pixels.Length; ++x) {
      var (c, m, y) = (255 - ((pixels[x] >> 16) & 0xFF), 255 - ((pixels[x] >> 8) & 0xFF), 255 - (pixels[x] & 0xFF));
      var k = Math.Min(c, Math.Min(m, y));
      var rest = Math.Max(1, 255 - k);
      (row[x * 4], row[(x * 4) + 1], row[(x * 4) + 2], row[(x * 4) + 3]) = (Share(c), Share(m), Share(y), (byte)k);

      byte Share(int ink) => (byte)((((ink - k) * 255) + (rest / 2)) / rest);
    }
  }

  /// <summary>
  /// PackBits, row by row. Two equal bytes are a run already, but one of just two between single bytes goes into the
  /// literal around it, which costs a byte less.
  /// </summary>
  private static byte[] PackBits(byte[] raster, int rowBytes) {
    var output = new List<byte>(raster.Length);
    for (var start = 0; start < raster.Length; start += rowBytes) {
      var row = raster.AsSpan(start, rowBytes);
      var literal = -1;  // where the count of the literal being written is, or -1
      var pair = false;  // whether a run of two directly follows that literal
      for (var at = 0; at < rowBytes;) {
        var run = 1;
        while (at + run < rowBytes && run < 128 && row[at + run] == row[at])
          ++run;
        if (run > 1) {
          pair = run == 2 && literal >= 0 && !pair;
          if (!pair)
            literal = -1;
          output.Add((byte)(1 - run));
          output.Add(row[at]);
        } else {
          if (pair && output[literal] < 126) {
            output[^2] = output[^1];
            output[literal] += 2;
          } else if (pair)
            literal = -1;
          pair = false;
          if (literal < 0 || output[literal] == 127) {
            literal = output.Count;
            output.Add(255);
          }

          ++output[literal];
          output.Add(row[at]);
        }

        at += run;
      }
    }

    return [.. output];
  }
}
