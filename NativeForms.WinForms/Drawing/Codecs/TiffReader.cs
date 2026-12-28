using System.Buffers.Binary;
using System.IO.Compression;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The pages of a TIFF, written anew from the TIFF 6.0 specification: both byte orders; strips and tiles; bilevel, grey,
/// palette, RGB and CMYK pixels of 1 to 16 bits, chunky or planar, with alpha; uncompressed or in LZW, PackBits, Deflate
/// and the fax codings. A page is decoded when it is asked for.
/// </summary>
internal sealed class TiffReader {
  private readonly byte[] _data;
  private readonly bool _big;

  /// <summary>Where each page's directory lies.</summary>
  private readonly List<int> _directories = [];

  /// <exception cref="FormatException">The data is no TIFF.</exception>
  public TiffReader(byte[] data) {
    _data = data;
    if (!IsTiff(data))
      throw new FormatException("No TIFF signature.");
    _big = data[0] == 'M';
    for (var at = (int)this.UInt32(4); at > 0 && at + 2 <= data.Length && !_directories.Contains(at); ) {
      _directories.Add(at);
      var next = at + 2 + (this.UInt16(at) * 12);
      at = next + 4 <= data.Length ? (int)this.UInt32(next) : 0;
    }

    if (_directories.Count == 0)
      throw new FormatException("The TIFF has no page.");
  }

  public static bool IsTiff(ReadOnlySpan<byte> data) => data.Length >= 8 && (data[..4].SequenceEqual("II*\0"u8) || data[..4].SequenceEqual("MM\0*"u8));

  public int Count => _directories.Count;

  private ushort UInt16(int at) => _big ? BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(at)) : BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(at));
  private uint UInt32(int at) => _big ? BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(at)) : BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(at));

  /// <summary>One page's fields.</summary>
  public Page this[int index] => new(this, _directories[index]);

  /// <summary>One page: its fields, and its pixels once <see cref="Decode"/> is called.</summary>
  public sealed class Page {
    private readonly TiffReader _file;

    /// <summary>The fields as GDI+'s property items hold them.</summary>
    public List<PropertyItem> Items { get; }

    /// <exception cref="FormatException">The page has no size, or a layout nothing here reads.</exception>
    public Page(TiffReader file, int directory) {
      _file = file;
      this.Items = Exif.Read(file._data, 0, directory, file._big);
      (this.Width, this.Height) = (this.One(256), this.One(257));
      if (this.Width <= 0 || this.Height <= 0 || (long)this.Width * this.Height > int.MaxValue / 4)
        throw new FormatException("The TIFF page has no usable size.");
    }

    public int Width { get; }
    public int Height { get; }

    private int[] Many(int tag) {
      foreach (var item in this.Items)
        if (item.Id == tag)
          return Exif.Integers(item);
      return [];
    }

    private int One(int tag, int otherwise = 0) => this.Many(tag) is [var first, ..] ? first : otherwise;

    /// <summary>The page's pixels as ARGB and what GDI+ keeps beside them.</summary>
    /// <exception cref="FormatException">The page is damaged or coded in a way nothing here reads.</exception>
    public (int[] Pixels, ImageStore Store) Decode() {
      var (width, height) = (this.Width, this.Height);
      var samples = this.One(277, 1);
      var bits = this.One(258, 1);
      var photometric = this.One(262, 1);
      var planar = this.One(284, 1) == 2 && samples > 1;
      var known = photometric is 0 or 1 or 3 && bits is 1 or 2 or 4 or 8 or 16 || photometric is 2 or 5 && bits is 8 or 16 && samples >= (photometric == 2 ? 3 : 4);
      if (!known || Array.Exists(this.Many(258), b => b != bits))
        throw new FormatException($"A TIFF of {bits} bits in colour space {photometric} is not read.");

      var raster = this.Raster(width, height, samples, bits, planar);
      var perRow = planar ? ((width * bits) + 7) / 8 : ((width * samples * bits) + 7) / 8;
      if (photometric is 0 or 1 or 3 && bits <= 8) {
        var indices = new byte[width * height];
        for (var y = 0; y < height; ++y)
          for (var x = 0; x < width; ++x)
            indices[(y * width) + x] = (byte)Sample(x, y, 0);
        var store = new ImageStore(bits == 1 ? PixelFormat.Format1bppIndexed : bits <= 4 ? PixelFormat.Format4bppIndexed : PixelFormat.Format8bppIndexed, this.Palette(photometric, bits), indices);
        return (store.Colors(indices), store);
      }

      // Extra sample 1 is alpha the colours are multiplied by, 2 alpha they are not.
      var colours = photometric switch { 2 => 3, 5 => 4, _ => 1 };
      var extra = samples > colours ? this.One(338) : 0;
      var pixels = new int[width * height];
      for (var y = 0; y < height; ++y)
        for (var x = 0; x < width; ++x) {
          int r, g, b, a = extra is 1 or 2 ? High(x, y, colours) : 255;
          if (photometric == 5) {
            var k = 255 - High(x, y, 3);
            (r, g, b) = (Left(High(x, y, 0)), Left(High(x, y, 1)), Left(High(x, y, 2)));

            int Left(int ink) => (((255 - ink) * k) + 127) / 255;
          } else if (photometric == 2)
            (r, g, b) = (High(x, y, 0), High(x, y, 1), High(x, y, 2));
          else
            r = g = b = photometric == 0 ? 255 - High(x, y, 0) : High(x, y, 0);
          if (extra == 1 && a is > 0 and < 255)
            (r, g, b) = (Math.Min(255, r * 255 / a), Math.Min(255, g * 255 / a), Math.Min(255, b * 255 / a));
          pixels[(y * width) + x] = (a << 24) | (r << 16) | (g << 8) | b;
        }

      return (pixels, new(extra is 1 or 2 ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb));

      int High(int x, int y, int sample) => bits == 16 ? Sample(x, y, sample) >> 8 : Sample(x, y, sample);

      int Sample(int x, int y, int sample) {
        var row = (((planar ? sample * height : 0) + y) * perRow) + ((planar ? x : (x * samples) + sample) * bits / 8);
        if (bits == 8)
          return raster[row];
        if (bits == 16)
          return _file._big ? (raster[row] << 8) | raster[row + 1] : (raster[row + 1] << 8) | raster[row];
        var shift = 8 - bits - ((planar ? x : x * samples) * bits % 8);
        return (raster[row] >> shift) & ((1 << bits) - 1);
      }
    }

    private ColorPalette Palette(int photometric, int bits) {
      var count = 1 << bits;
      var colours = new int[count];
      var map = photometric == 3 ? this.Many(320) : [];
      if (photometric == 3 && map.Length < 3 * count)
        throw new FormatException("The TIFF page lacks its palette.");
      for (var i = 0; i < count; ++i) {
        var grey = i * 255 / (count - 1);
        if (photometric == 0)
          grey = 255 - grey;
        colours[i] = photometric == 3
          ? unchecked((int)0xFF000000) | ((map[i] >> 8) << 16) | ((map[count + i] >> 8) << 8) | (map[(2 * count) + i] >> 8)
          : unchecked((int)0xFF000000) | (grey * 0x010101);
      }

      return new(photometric == 3 ? 0 : (int)PaletteFlags.GrayScale, colours);
    }

    /// <summary>The samples of the page, rows after rows, planes after planes.</summary>
    private byte[] Raster(int width, int height, int samples, int bits, bool planar) {
      var (planes, perPixel) = planar ? (samples, bits) : (1, samples * bits);
      var perRow = ((width * perPixel) + 7) / 8;
      var result = new byte[checked(perRow * height * planes)];
      var tiled = this.Many(324) is { Length: > 0 };
      var offsets = this.Many(tiled ? 324 : 273);
      var counts = this.Many(tiled ? 325 : 279);
      var (chunkWidth, chunkHeight) = tiled ? (this.One(322, width), this.One(323, height)) : (width, Math.Min(height, this.One(278, height) is > 0 and var rows ? rows : height));
      if (offsets.Length == 0 || chunkWidth <= 0 || chunkHeight <= 0)
        throw new FormatException("The TIFF page has no pixels.");

      var chunkRow = ((chunkWidth * perPixel) + 7) / 8;
      var across = (width + chunkWidth - 1) / chunkWidth;
      var down = (height + chunkHeight - 1) / chunkHeight;
      for (var i = 0; i < offsets.Length && i < across * down * planes; ++i) {
        var (plane, inPlane) = (i / (across * down), i % (across * down));
        var (left, top) = (inPlane % across * chunkWidth, inPlane / across * chunkHeight);
        var lines = tiled ? chunkHeight : Math.Min(chunkHeight, height - top);
        var length = i < counts.Length ? counts[i] : _file._data.Length - offsets[i];
        if (offsets[i] < 0 || offsets[i] >= _file._data.Length)
          continue;
        var chunk = this.Chunk(_file._data.AsSpan(offsets[i], Math.Clamp(length, 0, _file._data.Length - offsets[i])), chunkWidth, lines, chunkRow);
        this.Unpredict(chunk, chunkRow, planar ? 1 : samples, bits);
        for (var y = 0; y < lines && top + y < height; ++y) {
          var from = left * perPixel / 8;
          chunk.AsSpan(y * chunkRow, Math.Min(chunkRow, perRow - from)).CopyTo(result.AsSpan((((plane * height) + top + y) * perRow) + from));
        }
      }

      return result;
    }

    /// <summary>One strip or tile, uncompressed.</summary>
    private byte[] Chunk(ReadOnlySpan<byte> data, int width, int lines, int rowBytes) {
      var compression = this.One(259, 1);
      var result = new byte[rowBytes * lines];
      if (this.One(266, 1) == 2 && compression is 2 or 3 or 4) {
        var turned = data.ToArray();
        foreach (ref var value in turned.AsSpan())
          value = (byte)(((value * 0x0202020202UL) & 0x010884422010UL) % 1023);
        data = turned;
      }

      switch (compression) {
        case 1:
          data[..Math.Min(data.Length, result.Length)].CopyTo(result);
          break;
        case 2 or 3 or 4: {
          var pixels = new byte[width * lines];
          Fax.Decode(data, pixels, width, compression switch { 2 => Fax.Coding.Bytes, 4 => Fax.Coding.Group4, _ => (this.One(292) & 1) != 0 ? Fax.Coding.Group3Mixed : Fax.Coding.Group3 });
          for (var y = 0; y < lines; ++y)
            PixelCodec.Pack(pixels.AsSpan(y * width, width), result.AsSpan(y * rowBytes, rowBytes), PixelFormat.Format1bppIndexed);
          break;
        }

        case 5:
          Lzw.DecodeTiff(data, result);
          break;
        case 8 or 32946: {
          using var inflated = new ZLibStream(new MemoryStream(data.ToArray()), CompressionMode.Decompress);
          try {
            inflated.ReadAtLeast(result, result.Length, throwOnEndOfStream: false);
          } catch (InvalidDataException e) {
            throw new FormatException("The TIFF's Deflate data is damaged.", e);
          }

          break;
        }

        case 32773:
          PackBits(data, result);
          break;
        default:
          throw new FormatException($"TIFF compression {compression} is not read.");
      }

      return result;
    }

    private static void PackBits(ReadOnlySpan<byte> data, Span<byte> result) {
      for (var (at, done) = (0, 0); at < data.Length && done < result.Length;) {
        var count = (sbyte)data[at++];
        if (count == -128)
          continue;
        var length = Math.Min(count < 0 ? 1 - count : count + 1, result.Length - done);
        if (count < 0) {
          if (at < data.Length)
            result.Slice(done, length).Fill(data[at++]);
        } else {
          var given = Math.Min(length, data.Length - at);
          data.Slice(at, given).CopyTo(result[done..]);
          at += count + 1;
        }

        done += length;
      }
    }

    /// <summary>Predictor 2: each sample was stored as its difference from the one a pixel before.</summary>
    private void Unpredict(byte[] chunk, int rowBytes, int samples, int bits) {
      if (this.One(317, 1) != 2 || bits < 8)
        return;
      for (var row = 0; row + rowBytes <= chunk.Length; row += rowBytes)
        if (bits == 8)
          for (var i = row + samples; i < row + rowBytes; ++i)
            chunk[i] += chunk[i - samples];
        else
          for (var i = row + (samples * 2); i + 1 < row + rowBytes; i += 2) {
            var here = chunk.AsSpan(i, 2);
            var before = chunk.AsSpan(i - (samples * 2), 2);
            if (_file._big)
              BinaryPrimitives.WriteUInt16BigEndian(here, (ushort)(BinaryPrimitives.ReadUInt16BigEndian(here) + BinaryPrimitives.ReadUInt16BigEndian(before)));
            else
              BinaryPrimitives.WriteUInt16LittleEndian(here, (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(here) + BinaryPrimitives.ReadUInt16LittleEndian(before)));
          }
    }
  }
}
