using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class LegacyImageTests {
  // imageList1.ImageStream from the MIT dotnet/winforms WinformsControlsTest/TreeViewTest.resx,
  // c8840f65ffd8f5d07f72baad37d0b470cf9ef31f. Its designer names SmallA.bmp and SmallABlue.bmp.
  internal const string Stream = """
    AAEAAAD/////AQAAAAAAAAAMAgAAAEZTeXN0ZW0uV2luZG93cy5Gb3JtcywgQ3VsdHVyZT1uZXV0cmFsLCBQdWJsaWNLZXlUb2tlbj
    1iNzdhNWM1NjE5MzRlMDg5BQEAAAAmU3lzdGVtLldpbmRvd3MuRm9ybXMuSW1hZ2VMaXN0U3RyZWFtZXIBAAAABERhdGEHAgIAAAAJ
    AwAAAA8DAAAAiggAAAJNU0Z0AUkBTAIBAQIBAAEwAQABMAEAARABAAEQAQAE/wEJAQAI/wFCAU0BNgEEBgABNgEEAgABKAMAAUADAA
    EQAwABAQEAAQgGAAEEGAABgAIAAYADAAKAAQABgAMAAYABAAGAAQACgAIAA8ABAAHAAdwBwAEAAfABygGmAQABMwUAATMBAAEzAQAB
    MwEAAjMCAAMWAQADHAEAAyIBAAMpAQADVQEAA00BAANCAQADOQEAAYABfAH/AQACUAH/AQABkwEAAdYBAAH/AewBzAEAAcYB1gHvAQ
    AB1gLnAQABkAGpAa0CAAH/ATMDAAFmAwABmQMAAcwCAAEzAwACMwIAATMBZgIAATMBmQIAATMBzAIAATMB/wIAAWYDAAFmATMCAAJm
    AgABZgGZAgABZgHMAgABZgH/AgABmQMAAZkBMwIAAZkBZgIAApkCAAGZAcwCAAGZAf8CAAHMAwABzAEzAgABzAFmAgABzAGZAgACzA
    IAAcwB/wIAAf8BZgIAAf8BmQIAAf8BzAEAATMB/wIAAf8BAAEzAQABMwEAAWYBAAEzAQABmQEAATMBAAHMAQABMwEAAf8BAAH/ATMC
    AAMzAQACMwFmAQACMwGZAQACMwHMAQACMwH/AQABMwFmAgABMwFmATMBAAEzAmYBAAEzAWYBmQEAATMBZgHMAQABMwFmAf8BAAEzAZ
    kCAAEzAZkBMwEAATMBmQFmAQABMwKZAQABMwGZAcwBAAEzAZkB/wEAATMBzAIAATMBzAEzAQABMwHMAWYBAAEzAcwBmQEAATMCzAEA
    ATMBzAH/AQABMwH/ATMBAAEzAf8BZgEAATMB/wGZAQABMwH/AcwBAAEzAv8BAAFmAwABZgEAATMBAAFmAQABZgEAAWYBAAGZAQABZg
    EAAcwBAAFmAQAB/wEAAWYBMwIAAWYCMwEAAWYBMwFmAQABZgEzAZkBAAFmATMBzAEAAWYBMwH/AQACZgIAAmYBMwEAA2YBAAJmAZkB
    AAJmAcwBAAFmAZkCAAFmAZkBMwEAAWYBmQFmAQABZgKZAQABZgGZAcwBAAFmAZkB/wEAAWYBzAIAAWYBzAEzAQABZgHMAZkBAAFmAs
    wBAAFmAcwB/wEAAWYB/wIAAWYB/wEzAQABZgH/AZkBAAFmAf8BzAEAAcwBAAH/AQAB/wEAAcwBAAKZAgABmQEzAZkBAAGZAQABmQEA
    AZkBAAHMAQABmQMAAZkCMwEAAZkBAAFmAQABmQEzAcwBAAGZAQAB/wEAAZkBZgIAAZkBZgEzAQABmQEzAWYBAAGZAWYBmQEAAZkBZg
    HMAQABmQEzAf8BAAKZATMBAAKZAWYBAAOZAQACmQHMAQACmQH/AQABmQHMAgABmQHMATMBAAFmAcwBZgEAAZkBzAGZAQABmQLMAQAB
    mQHMAf8BAAGZAf8CAAGZAf8BMwEAAZkBzAFmAQABmQH/AZkBAAGZAf8BzAEAAZkC/wEAAcwDAAGZAQABMwEAAcwBAAFmAQABzAEAAZ
    kBAAHMAQABzAEAAZkBMwIAAcwCMwEAAcwBMwFmAQABzAEzAZkBAAHMATMBzAEAAcwBMwH/AQABzAFmAgABzAFmATMBAAGZAmYBAAHM
    AWYBmQEAAcwBZgHMAQABmQFmAf8BAAHMAZkCAAHMAZkBMwEAAcwBmQFmAQABzAKZAQABzAGZAcwBAAHMAZkB/wEAAswCAALMATMBAA
    LMAWYBAALMAZkBAAPMAQACzAH/AQABzAH/AgABzAH/ATMBAAGZAf8BZgEAAcwB/wGZAQABzAH/AcwBAAHMAv8BAAHMAQABMwEAAf8B
    AAFmAQAB/wEAAZkBAAHMATMCAAH/AjMBAAH/ATMBZgEAAf8BMwGZAQAB/wEzAcwBAAH/ATMB/wEAAf8BZgIAAf8BZgEzAQABzAJmAQ
    AB/wFmAZkBAAH/AWYBzAEAAcwBZgH/AQAB/wGZAgAB/wGZATMBAAH/AZkBZgEAAf8CmQEAAf8BmQHMAQAB/wGZAf8BAAH/AcwCAAH/
    AcwBMwEAAf8BzAFmAQAB/wHMAZkBAAH/AswBAAH/AcwB/wEAAv8BMwEAAcwB/wFmAQAC/wGZAQAC/wHMAQACZgH/AQABZgH/AWYBAA
    FmAv8BAAH/AmYBAAH/AWYB/wEAAv8BZgEAASEBAAGlAQADXwEAA3cBAAOGAQADlgEAA8sBAAOyAQAD1wEAA90BAAPjAQAD6gEAA/EB
    AAP4AQAB8AH7Af8BAAGkAqABAAOAAwAB/wIAAf8DAAL/AQAB/wMAAf8BAAH/AQAC/wIAA/8BACD/IAAN/wH0AfMO/wL0Af8gAAH/A7
    0I/wHzAkcC/wLyAfMI/wHzAc8BpwH/IAAB/wJHARcI/wEXAUcBFwL/AqcBzwj/Ac8BpwHPAf8gAAH/AeMCRwS9Af8DvQEXAUcB8wL/
    Ac8BpwHPA90B8gH/AfIC3QHPAacB9AH/IAAC/wHjBEcB4wGUAeMDRwHjAfQD/wG0BKcBzwEJAc8DpwG0Av8gAAL/AfQB4wJHAeMGRw
    G9Bf8BtQGnAs8GpwHyAv8gAAP/Ab0BRwEXBJQBFwFHARYB9AX/AfIBpwHPBLUBzwGnAbUB9AL/IAAD/wH0ARYBRwEWAv8BvQEXAUcB
    vQb/AfQBtQGnAbUC/wHdAc8BpwHdA/8gAAT/Ab0CRwG3Ab0BFwFHARYB9Af/Ad0BpwHPAQkB3QHPAacBtQH0A/8gAAT/AfQBFgFHAR
    YBlAFHARYB9An/AbUBpwK1AacBtQH0BP8gAAX/Ab0ERwGUCv8B3QGnAs8BpwEJBf8gAAb/AZQCRwEWAfQL/wG1AqcBtQb/IAAH/wGU
    ARYO/wK1B/8gACD/IAAg/yAAAUIBTQE+BwABPgMAASgDAAFAAwABEAMAAQEBAAEBBQABgBcAA/+BAAs=
    """;

  [Test]
  public void Microsoft_tree_view_resource_decodes_in_order_with_the_transparency_mask() {
    var data = Convert.FromBase64String(Stream);
    var result = LegacyImages.Decode(data);
    Assert.That(result.Kind, Is.EqualTo("ImageList"));
    Assert.That(result.Images, Has.Count.EqualTo(2));
    var first = ImageDecoder.Decode(result.Images[0]);
    var second = ImageDecoder.Decode(result.Images[1]);
    Assert.Multiple(() => {
      Assert.That((first.Width, first.Height), Is.EqualTo((16, 16)));
      Assert.That(first.Frames[0].Argb.All(p => (p >>> 24) == 255), Is.True);
      Assert.That(second.Frames[0].Argb, Is.Not.EqualTo(first.Frames[0].Argb));
      Assert.That(second.Frames[0].Argb.Any(p => (p & 255) > ((p >> 16) & 255) && (p >>> 24) == 255), Is.True);
    });

    // The original AND mask consists of 128 zero bytes. Set the first bit of each byte in
    // the final run. Columns 0 and 8 must now be transparent in both 16-pixel tiles.
    Assert.That(data[^3..], Is.EqualTo(new byte[] { 129, 0, 11 }));
    data[^2] = 0x80;
    foreach (var image in LegacyImages.Decode(data).Images) {
      var pixels = ImageDecoder.Decode(image).Frames[0].Argb;
      for (var i = 0; i < pixels.Length; ++i)
        Assert.That(pixels[i] >>> 24, Is.EqualTo(i % 8 == 0 ? 0 : 255));
    }
  }

  [Test]
  public void Refuse_corrupt_compressed_data_and_unrecognized_serialized_types() {
    var data = Convert.FromBase64String(Stream);
    var offset = data.AsSpan().IndexOf("MSFt"u8);
    var compressed = data[offset..^1];
    Assert.That(LegacyImages.Decode(compressed).Images, Has.Count.EqualTo(2));
    Assert.Throws<FormatException>(() => LegacyImages.Decode(compressed[..^1]));
    Assert.Throws<FormatException>(() => LegacyImages.Decode(compressed[..^20]));
    compressed[5] = 0;
    Assert.Throws<FormatException>(() => LegacyImages.Decode(compressed));
    data[data.AsSpan().IndexOf("ImageListStreamer"u8)] = (byte)'X';
    Assert.Throws<FormatException>(() => LegacyImages.Decode(data));
    Assert.Throws<FormatException>(() => LegacyImages.Decode([1, 2, 3]));
  }

  [Test]
  public void PNG_bytes_keep_straight_alpha_and_RGB_screenshots_keep_their_format() {
    int[] argb = [0x00010203, 0x7f012389, unchecked((int)0xffaa3311)];
    var data = PngWriter.EncodeRgba(3, 1, argb);
    Assert.That(ImageDecoder.Decode(data).Frames[0].Argb, Is.EqualTo(argb));
    Assert.That(PngWriter.Encode(3, 1, argb)[25], Is.EqualTo(2));
    Assert.Throws<ArgumentException>(() => PngWriter.EncodeRgba(65536, 65536, argb));
  }
  /// <summary>
  /// An image-list stream as comctl32's ImageList_Write lays it out (Wine's ImageList_Write is the reference):
  /// the 28-byte ILHEAD, then the colour strip of four tiles per row and, with ILC_MASK, a 1-bit mask strip,
  /// both bottom-up BI_RGB bitmaps. <paramref name="tiles"/> holds each image's ARGB pixels; a mask pixel is set
  /// where a pixel's alpha is 0.
  /// </summary>
  internal static byte[] ImageListStream(int width, int height, int depth, bool mask, params int[][] tiles) {
    var columns = 4;
    var rows = (tiles.Length + columns - 1) / columns;
    int stripWidth = width * columns, stripHeight = height * rows;
    int Pixel(int x, int y) {
      var index = y / height * columns + x / width;
      return index < tiles.Length ? tiles[index][y % height * width + x % width] : 0;
    }

    using var output = new MemoryStream();
    using var w = new BinaryWriter(output);
    w.Write("IL"u8);
    w.Write((ushort)0x101);
    w.Write((ushort)tiles.Length);
    w.Write((ushort)(rows * columns));
    w.Write((ushort)4);
    w.Write((ushort)width);
    w.Write((ushort)height);
    w.Write(-1); // CLR_NONE
    w.Write((ushort)(depth | (mask ? 1 : 0)));
    w.Write(new byte[8]);
    int[] palette = [0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xC0C0C0, 0x808080, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF];
    if (depth == 8)
      palette = [.. palette, .. Enumerable.Range(16, 240).Select(i => i * 0x010101)];
    Bitmap(w, stripWidth, stripHeight, depth, depth is 4 or 8 ? palette : [], (x, y) => {
      var argb = Pixel(x, y);
      return depth is 4 or 8 ? Array.IndexOf(palette, argb & 0xFFFFFF) : depth == 16 ? (argb >> 9 & 0x7C00) | (argb >> 6 & 0x3E0) | (argb >> 3 & 0x1F) : argb;
    });
    if (mask)
      Bitmap(w, stripWidth, stripHeight, 1, [0x000000, 0xFFFFFF], (x, y) => (Pixel(x, y) >>> 24) == 0 ? 1 : 0);
    return output.ToArray();
  }

  private static void Bitmap(BinaryWriter w, int width, int height, int depth, int[] palette, Func<int, int, int> value) {
    var stride = (width * depth + 31) / 32 * 4;
    var offset = 14 + 40 + palette.Length * 4;
    w.Write("BM"u8);
    w.Write(offset + stride * height);
    w.Write(0);
    w.Write(offset);
    w.Write(40);
    w.Write(width);
    w.Write(height);
    w.Write((ushort)1);
    w.Write((ushort)depth);
    w.Write(0);
    w.Write(stride * height);
    w.Write(0);
    w.Write(0);
    w.Write(palette.Length);
    w.Write(0);
    foreach (var color in palette)
      w.Write(color);
    for (var y = height - 1; y >= 0; --y) {
      var row = new byte[stride];
      for (var x = 0; x < width; ++x) {
        var v = value(x, y);
        switch (depth) {
          case 1: row[x / 8] |= (byte)(v << (7 - x % 8)); break;
          case 4: row[x / 2] |= (byte)(v << (x % 2 == 0 ? 4 : 0)); break;
          case 8: row[x] = (byte)v; break;
          case 16: row[x * 2] = (byte)v; row[x * 2 + 1] = (byte)(v >> 8); break;
          case 24: row[x * 3] = (byte)v; row[x * 3 + 1] = (byte)(v >> 8); row[x * 3 + 2] = (byte)(v >> 16); break;
          case 32: BitConverter.TryWriteBytes(row.AsSpan(x * 4), v); break;
        }
      }
      w.Write(row);
    }
  }

  /// <summary>The MSFt run-length form ImageListStreamer writes (dotnet/winforms RunLengthEncoder): byte pairs of count and value.</summary>
  internal static byte[] Compress(byte[] data) {
    var output = new List<byte>("MSFt"u8.ToArray());
    for (var i = 0; i < data.Length;) {
      var run = 1;
      while (run < 255 && i + run < data.Length && data[i + run] == data[i])
        ++run;
      output.Add((byte)run);
      output.Add(data[i]);
      i += run;
    }
    return [.. output];
  }

  internal static byte[] Streamer(byte[] stream) => NrbfWriter.Write(new NrbfWriter.Obj("System.Windows.Forms.ImageListStreamer", NrbfWriter.Forms, false, ("Data", Compress(stream))));

  internal static readonly int[][] Three = [
    [unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFF0000FF), 0x00000000],
    [unchecked((int)0xFFFFFFFF), 0x00000000, unchecked((int)0xFF808080), unchecked((int)0xFF000000)],
    [unchecked((int)0xFFFFFF00), unchecked((int)0xFF00FFFF), unchecked((int)0xFFFF00FF), unchecked((int)0xFFC0C0C0)],
  ];

  [TestCase(4)]
  [TestCase(8)]
  [TestCase(24)]
  public void Image_lists_of_every_depth_decode_pixel_for_pixel_with_their_mask(int depth) {
    var result = LegacyImages.Decode(Streamer(ImageListStream(2, 2, depth, mask: true, Three)));
    Assert.Multiple(() => {
      Assert.That((result.Kind, result.Width, result.Height, result.ColorDepth), Is.EqualTo(("ImageList", 2, 2, depth)));
      Assert.That(result.Images.Select(i => ImageDecoder.Decode(i).Frames[0].Argb), Is.EqualTo(Three));
    });
  }

  [Test]
  public void Sixteen_bit_image_lists_widen_five_bit_channels() {
    int[][] primaries = [[unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFF0000FF), unchecked((int)0xFFFFFFFF)]];
    var result = LegacyImages.Decode(Streamer(ImageListStream(2, 2, 16, mask: false, primaries)));
    Assert.That(result.ColorDepth, Is.EqualTo(16));
    Assert.That(ImageDecoder.Decode(result.Images[0]).Frames[0].Argb, Is.EqualTo(primaries[0]));
  }

  [Test]
  public void Thirty_two_bit_image_lists_keep_their_alpha_and_an_uncompressed_stream_decodes_too() {
    int[][] soft = [[0x7F102030, unchecked((int)0xFF405060), 0x00000000, 0x01FFFFFF]];
    var result = LegacyImages.Decode(ImageListStream(2, 2, 32, mask: false, soft));
    Assert.That(result.ColorDepth, Is.EqualTo(32));
    Assert.That(ImageDecoder.Decode(result.Images[0]).Frames[0].Argb, Is.EqualTo(soft[0]));
  }

  [Test]
  public void Cursors_icons_and_metafiles_from_serialized_records_keep_their_kind_or_are_refused_by_name() {
    var png = PngWriter.EncodeRgba(1, 1, [unchecked((int)0xFF112233)]);
    byte[] cursor = [0, 0, 2, 0, 1, 0, 1, 1, 0, 0, 1, 0, 0, 0, 0x30, 0, 0, 0, 0x16, 0, 0, 0, .. png];
    BitConverter.TryWriteBytes(cursor.AsSpan(14), png.Length);
    var serializedCursor = NrbfWriter.Write(new NrbfWriter.Obj("System.Windows.Forms.Cursor", NrbfWriter.Forms, false, ("CursorData", cursor)));
    var decoded = LegacyImages.Decode(serializedCursor);
    Assert.That((decoded.Kind, decoded.Images[0]), Is.EqualTo(("Cursor", cursor)));

    var metafile = NrbfWriter.Write(new NrbfWriter.Obj("System.Drawing.Imaging.Metafile", NrbfWriter.DrawingLibrary, false, ("Data", png)));
    Assert.That(LegacyImages.Decode(metafile).Kind, Is.EqualTo("Bitmap"), "GDI+ saves a metafile it cannot encode as PNG");
    byte[] emf = [1, 0, 0, 0, 108, 0, 0, 0, .. new byte[32], .. " EMF"u8, .. new byte[64]];
    var vector = NrbfWriter.Write(new NrbfWriter.Obj("System.Drawing.Imaging.Metafile", NrbfWriter.DrawingLibrary, false, ("Data", emf)));
    Assert.That(Assert.Throws<FormatException>(() => LegacyImages.Decode(vector))!.Message, Does.Contain("metafile (108 bytes)"));

    var custom = NrbfWriter.Write(new NrbfWriter.Obj("Contoso.Picture", "Contoso", false, ("Data", png)));
    Assert.That(Assert.Throws<FormatException>(() => LegacyImages.Decode(custom))!.Message, Does.Contain("'Contoso.Picture'").And.Contain($"({custom.Length} bytes)"));
  }
}
