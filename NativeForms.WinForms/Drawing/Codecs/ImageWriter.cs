using System.Buffers.Binary;
using System.IO.Compression;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// Writes an image in a format of GDI+'s encoders with their settings (#768): in the image's own depth where the format
/// has it, with its property items where the format has a place for them.
/// </summary>
internal static class ImageWriter {
  /// <summary>Writes the image to the file or the stream.</summary>
  /// <exception cref="ArgumentException">A setting is not one the encoder takes.</exception>
  /// <exception cref="InvalidOperationException">The image gives no pixels.</exception>
  public static void Save(IImage image, string? path, Stream? stream, ImageFormat format, EncoderParameters? parameters) {
    ArgumentNullException.ThrowIfNull(image);
    var file = ImageFile.Of(image);
    if (parameters is null && file?.Source is { } source && format.Equals(file.Format)
        && (format.Equals(ImageFormat.Gif) ? source : ImageEncoder.TurnJpeg(source, false, false, false, Metadata.ExifSegment(file.Items))) is { } same) {
      Write(same);
      return;
    }

    var (pixels, store) = (ImageStore.Source(image), ImageStore.Of(image));
    var items = file?.Items ?? [];
    var tiff = format.Equals(ImageFormat.Tiff);
    var settings = tiff ? TiffSettings(parameters, (TiffWriter.Default, 0)) : default;
    var indexed = format.Equals(ImageFormat.Gif) ? Indexed(pixels, image.Width, store) : null;
    var bytes = tiff ? TiffWriter.File(pixels, image.Width, store, settings.Compression, settings.Depth, items)
      : format.Equals(ImageFormat.Jpeg) ? Jpeg(pixels, image.Width, image.Height, file, parameters)
      : indexed is not null ? GifWriter.File(image.Width, indexed, items)
      : format.Equals(ImageFormat.Bmp) ? Bmp(pixels, image.Width, image.Height, store)
      : format.Equals(ImageFormat.Icon) ? ImageEncoder.EncodeIco(image.Width, image.Height, pixels)
      : Png(pixels, image.Width, image.Height, store, items);
    if (parameters?.Find(Encoder.SaveFlag)?.First == (int)EncoderValue.MultiFrame && (tiff || indexed is not null))
      ImageFile.For(image).Sink = new(path, stream, tiff, bytes) { Settings = settings, Palette = indexed is null ? null : GifWriter.Colours(indexed) };
    else {
      Write(bytes);
      if (file is not null)
        file.Sink = null;
    }

    void Write(byte[] data) {
      if (path is not null)
        File.WriteAllBytes(path, data);
      else
        stream!.Write(data);
    }
  }

  /// <summary>Adds <paramref name="added"/> to the file <paramref name="image"/> began, or ends that file.</summary>
  /// <exception cref="System.Runtime.InteropServices.ExternalException">No such file was begun.</exception>
  public static void Add(IImage image, IImage added, EncoderParameters? parameters) {
    if (ImageFile.Of(image) is not { Sink: { } sink } file)
      throw ImageFile.Generic();
    if (parameters?.Find(Encoder.SaveFlag)?.First == (int)EncoderValue.Flush) {
      file.Sink = null;
      return;
    }

    var (pixels, store) = (ImageStore.Source(added), ImageStore.Of(added));
    var items = ImageFile.Of(added)?.Items ?? [];
    if (sink.IsTiff) {
      var (compression, depth) = TiffSettings(parameters, sink.Settings);
      sink.Add(pixels, added.Width, store, compression, depth, items);
    } else {
      var picture = Indexed(pixels, added.Width, store);
      sink.Add(GifWriter.Frame(picture, added.Width, items, sink.Count, file.Items, sink.Palette));
    }
  }

  private static ArgumentException Invalid() => new("Parameter is not valid.");

  // ---- TIFF ---------------------------------------------------------------------------------------

  private static (int Compression, int Depth) TiffSettings(EncoderParameters? parameters, (int Compression, int Depth) settings) {
    if (parameters?.Find(Encoder.Compression) is { } compression)
      settings.Compression = compression.First is { } value && (EncoderValue)value is >= EncoderValue.CompressionLZW and <= EncoderValue.CompressionNone ? value : throw Invalid();
    if (parameters?.Find(Encoder.ColorDepth) is { } depth)
      settings.Depth = depth.First is 1 or 4 or 8 or 24 or 32 ? depth.First.Value : throw Invalid();
    if (parameters?.Find(Encoder.SaveAsCmyk)?.First is not (null or 0))
      settings.Depth = TiffWriter.Cmyk;
    return settings;
  }

  // ---- GIF ----------------------------------------------------------------------------------------

  /// <summary>
  /// The pixels as a GIF holds them: an 8-bit image as it is, one of 1 or 4 bits in the nearest colours of the web
  /// palette, any other dithered into 6 × 7 × 6 levels, behind which GDI+ puts a transparent entry that no pixel gets:
  /// transparent pixels come out in their colour.
  /// </summary>
  private static ImageStore Indexed(int[] pixels, int width, ImageStore? store) {
    if (store is { Format: PixelFormat.Format8bppIndexed, Indices: not null, Palette: not null })
      return store;

    var few = store is { Indices: not null };
    var type = few ? PaletteType.FixedHalftone216 : PaletteType.FixedHalftone252;
    var palette = Halftone.FixedPalette(type);
    if (!few) {
      Array.Resize(ref palette, 253);
      for (var i = 0; i < 252; ++i)
        palette[i] = unchecked((int)0xFF000000) | (i / 42 * 51 << 16) | (((i / 6 % 7 * 255) + 3) / 6 << 8) | (i % 6 * 51);
    }

    var indices = Halftone.Quantize(pixels, width, type, few ? DitherType.Solid : DitherType.ErrorDiffusion, palette, 0);
    return new(PixelFormat.Format8bppIndexed, new(0, palette), indices);
  }

  // ---- JPEG ---------------------------------------------------------------------------------------

  /// <summary>
  /// A baseline JPEG. One that was loaded as a JPEG and is only turned keeps its coefficients, as in GDI+; where its
  /// sides do not fill whole blocks (GDI+ then fails) its pixels are turned and coded with the tables it had.
  /// </summary>
  private static byte[] Jpeg(int[] pixels, int width, int height, ImageFile? file, EncoderParameters? parameters) {
    var quality = parameters?.Find(Encoder.Quality);
    // GDI+ hands the quality on as a fraction, whose rounding costs most values one.
    var level = quality is null ? ImageEncoder.DefaultJpegQuality
      : quality.First is { } value ? Math.Clamp((int)((FloorSingle)value / 100f * 100f).Value, 1, 100) : throw Invalid();
    var own = (Luminance: Table(parameters?.Find(Encoder.LuminanceTable)), Chrominance: Table(parameters?.Find(Encoder.ChrominanceTable)));
    var segment = Metadata.ExifSegment(file?.Items ?? []);
    if (parameters?.Find(Encoder.Transformation) is { } transformation) {
      // Only what came from a JPEG can be turned while it is written.
      if (file?.Source is not { } source || !file.Format.Equals(ImageFormat.Jpeg))
        throw Invalid();
      var (transpose, mirrorX, mirrorY, turn) = (EncoderValue)(transformation.First ?? 0) switch {
        EncoderValue.TransformRotate90 => (true, true, false, RotateFlipType.Rotate90FlipNone),
        EncoderValue.TransformRotate180 => (false, true, true, RotateFlipType.Rotate180FlipNone),
        EncoderValue.TransformRotate270 => (true, false, true, RotateFlipType.Rotate270FlipNone),
        EncoderValue.TransformFlipHorizontal => (false, true, false, RotateFlipType.RotateNoneFlipX),
        EncoderValue.TransformFlipVertical => (false, false, true, RotateFlipType.RotateNoneFlipY),
        _ => throw Invalid(),
      };
      var recode = quality is not null || own.Luminance is not null || own.Chrominance is not null;
      if (!recode && ImageEncoder.TurnJpeg(source, transpose, mirrorX, mirrorY, segment) is { } turned)
        return turned;

      pixels = ImageEditCompat.Turn(pixels, width, height, turn);
      if (transpose)
        (width, height) = (height, width);
      if (!recode && file.Items.Find(static i => i.Id == Metadata.LuminanceTable) is { } table)
        own = (Array.ConvertAll(Exif.Integers(table), static v => Math.Clamp(v, 1, 255)),
          file.Items.Find(static i => i.Id == Metadata.ChrominanceTable) is { } second ? Array.ConvertAll(Exif.Integers(second), static v => Math.Clamp(v, 1, 255)) : null);
    }

    return ImageEncoder.EncodeJpeg(width, height, pixels, own.Luminance ?? ImageEncoder.LuminanceTable(level), own.Chrominance ?? ImageEncoder.ChrominanceTable(level), segment);
  }

  private static int[]? Table(EncoderParameter? parameter) {
    if (parameter is null)
      return null;
    if (parameter.Type != EncoderParameterValueType.ValueTypeShort || parameter.NumberOfValues != 64)
      throw Invalid();
    var table = new int[64];
    for (var i = 0; i < table.Length; ++i)
      table[i] = Math.Clamp((int)BinaryPrimitives.ReadUInt16LittleEndian(parameter.Values[(i * 2)..]), 1, 255);
    return table;
  }

  // ---- BMP ----------------------------------------------------------------------------------------

  /// <summary>A bitmap of the image's own depth, bottom row first; one with alpha as <see cref="ImageEncoder.EncodeBmp"/> writes it, which keeps the alpha.</summary>
  private static byte[] Bmp(int[] pixels, int width, int height, ImageStore? store) {
    var format = store?.Format switch {
      null or PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb or PixelFormat.Format64bppArgb or PixelFormat.Format64bppPArgb => PixelFormat.Format32bppArgb,
      PixelFormat.Format16bppArgb1555 or PixelFormat.Format48bppRgb => PixelFormat.Format24bppRgb,
      { } own => own,
    };
    if (format == PixelFormat.Format32bppArgb)
      return ImageEncoder.EncodeBmp(width, height, pixels);

    var bits = PixelCodec.Bits(format);
    var palette = store is { Indices: not null } ? store.Palette!.ToArgb() : [];
    var masks = format == PixelFormat.Format16bppRgb565;
    var (start, stride) = (54 + (palette.Length * 4) + (masks ? 12 : 0), (((width * bits) + 31) / 32) * 4);
    var data = new byte[start + (stride * height)];
    "BM"u8.CopyTo(data);
    // BITMAPFILEHEADER and BITMAPINFOHEADER; 3780 pixels a metre are 96 DPI.
    foreach (var (at, value) in (ReadOnlySpan<(int, int)>)[(2, data.Length), (10, start), (14, 40), (18, width), (22, height), (26, 1 | (bits << 16)), (30, masks ? 3 : 0), (38, 3780), (42, 3780), (46, palette.Length), (50, palette.Length)])
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), value);
    if (masks)
      foreach (var (at, value) in (ReadOnlySpan<(int, int)>)[(54, 0xF800), (58, 0x07E0), (62, 0x001F)])
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), value);
    for (var i = 0; i < palette.Length; ++i)
      BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(54 + (i * 4)), palette[i]);

    for (var y = 0; y < height; ++y) {
      var row = data.AsSpan(start + ((height - 1 - y) * stride), PixelCodec.RowBytes(width, format));
      if (store is { Indices: { } indices })
        PixelCodec.Pack(indices.AsSpan(y * width, width), row, format);
      else
        PixelCodec.Encode(pixels.AsSpan(y * width, width), row, format);
    }

    return data;
  }

  // ---- PNG ----------------------------------------------------------------------------------------

  /// <summary>A PNG of the image's own depth: its palette in 1, 4 or 8 bits, RGB, or RGB with alpha; at 96 DPI, in sRGB.</summary>
  private static byte[] Png(int[] pixels, int width, int height, ImageStore? store, List<PropertyItem> items) {
    var indices = store?.Indices;
    var format = indices is not null ? store!.Format : store?.Format == PixelFormat.Format24bppRgb ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb;
    var stride = 1 + PixelCodec.RowBytes(width, format);
    var raw = new byte[checked(stride * height)];
    for (var y = 0; y < height; ++y) {
      var row = raw.AsSpan((y * stride) + 1, stride - 1);
      if (indices is not null) {
        PixelCodec.Pack(indices.AsSpan(y * width, width), row, format);
        continue;
      }

      PixelCodec.Encode(pixels.AsSpan(y * width, width), row, format);
      for (var x = 0; x < row.Length; x += PixelCodec.Bits(format) / 8)
        (row[x], row[x + 2]) = (row[x + 2], row[x]);
    }

    using var compressed = new MemoryStream();
    using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
      z.Write(raw);

    using var png = new MemoryStream();
    png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, width);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
    header[8] = (byte)(indices is null ? 8 : PixelCodec.Bits(format));
    header[9] = (byte)(indices is not null ? 3 : format == PixelFormat.Format24bppRgb ? 2 : 6);
    ImageEncoder.Chunk(png, "IHDR"u8, header);
    ImageEncoder.Chunk(png, "sRGB"u8, [0]);
    ImageEncoder.Chunk(png, "gAMA"u8, [0, 0, 0xB1, 0x8F]);
    if (indices is not null) {
      var entries = store!.Palette!.Entries;
      var colors = new byte[entries.Length * 3];
      var alphas = new byte[entries.Length];
      for (var i = 0; i < entries.Length; ++i)
        (colors[i * 3], colors[(i * 3) + 1], colors[(i * 3) + 2], alphas[i]) = (entries[i].R, entries[i].G, entries[i].B, entries[i].A);
      ImageEncoder.Chunk(png, "PLTE"u8, colors);
      if (Array.FindLastIndex(alphas, static a => a < 0xFF) is >= 0 and var last)
        ImageEncoder.Chunk(png, "tRNS"u8, alphas.AsSpan(0, last + 1));
    }

    ImageEncoder.Chunk(png, "pHYs"u8, [0, 0, 0x0E, 0xC3, 0, 0, 0x0E, 0xC3, 1]);
    foreach (var (type, body) in Metadata.PngChunks(items))
      ImageEncoder.Chunk(png, System.Text.Encoding.ASCII.GetBytes(type), body);
    ImageEncoder.Chunk(png, "IDAT"u8, compressed.ToArray());
    ImageEncoder.Chunk(png, "IEND"u8, []);
    return png.ToArray();
  }
}
