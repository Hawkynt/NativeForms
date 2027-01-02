using System.Buffers.Binary;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #139: the legacy BMP and ICO variants older applications ship — palettes below 8 bpp, 16-bit
/// 5-5-5 and bit-field pixels, RLE4/RLE8, the OS/2 core header and the V4/V5 headers, and 1/4/8 bpp
/// icon entries with their AND mask. Every image is built byte by byte from the format's layout and
/// compared with the ARGB it must produce.
/// </summary>
[TestFixture]
public sealed class ImageDecoderLegacyBmpTests {
  private const int Black = unchecked((int)0xFF000000);
  private const int White = unchecked((int)0xFFFFFFFF);
  private const int Red = unchecked((int)0xFFFF0000);
  private const int Green = unchecked((int)0xFF00FF00);
  private const int Blue = unchecked((int)0xFF0000FF);
  private const int Clear = 0;

  /// <summary>The colour table every indexed test uses: 0 black, 1 red, 2 green, 3 blue, 4 white.</summary>
  private static readonly int[] Colors = [Black, Red, Green, Blue, White];

  private const int BiRgb = 0, BiRle8 = 1, BiRle4 = 2, BiBitfields = 3, BiJpeg = 4, BiPng = 5;

  // ---------------------------------------------------------------- builders

  /// <summary>A <c>BITMAPINFOHEADER</c> (40 bytes) or, with <paramref name="size"/> 108/124, a V4/V5 header carrying the masks.</summary>
  private static byte[] InfoHeader(int width, int height, int bitCount, int compression = BiRgb, int clrUsed = 0, int size = 40,
      uint red = 0, uint green = 0, uint blue = 0, uint alpha = 0) {
    var header = new byte[size];
    BinaryPrimitives.WriteInt32LittleEndian(header, size);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), width);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(8), height);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(12), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(14), (ushort)bitCount);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(16), compression);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(32), clrUsed);
    if (size >= 56) {
      BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), red);
      BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(44), green);
      BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(48), blue);
      BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(52), alpha);
    }

    return header;
  }

  /// <summary>An OS/2 <c>BITMAPCOREHEADER</c>: 12 bytes, 16-bit dimensions.</summary>
  private static byte[] CoreHeader(int width, int height, int bitCount) {
    var header = new byte[12];
    BinaryPrimitives.WriteInt32LittleEndian(header, 12);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), (ushort)width);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(6), (ushort)height);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(8), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(10), (ushort)bitCount);
    return header;
  }

  /// <summary>A colour table of <paramref name="count"/> entries from <see cref="Colors"/>: <c>RGBQUAD</c>s, or <c>RGBTRIPLE</c>s for the core header.</summary>
  private static byte[] Palette(int count, int entrySize = 4) {
    var palette = new byte[count * entrySize];
    for (var i = 0; i < count; ++i) {
      var c = Colors[i % Colors.Length];
      palette[(i * entrySize) + 0] = (byte)c;
      palette[(i * entrySize) + 1] = (byte)(c >> 8);
      palette[(i * entrySize) + 2] = (byte)(c >> 16);
    }

    return palette;
  }

  private static byte[] Masks(params uint[] masks) {
    var bytes = new byte[masks.Length * 4];
    for (var i = 0; i < masks.Length; ++i)
      BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), masks[i]);
    return bytes;
  }

  private static byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

  /// <summary>A <c>BM</c> file: the 14-byte file header, then the DIB parts; the pixel offset points past <paramref name="beforePixels"/>.</summary>
  private static byte[] File(byte[] beforePixels, byte[] pixels) {
    var file = new byte[14];
    file[0] = 0x42;
    file[1] = 0x4D;
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), 14 + beforePixels.Length + pixels.Length);
    BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 14 + beforePixels.Length);
    return Concat(file, beforePixels, pixels);
  }

  private static int[] Decode(byte[] bmp) {
    var (_, _, argb) = ImageDecoder.DecodeBmp(bmp);
    return argb;
  }

  // ---------------------------------------------------------------- the issue's repros

  [Test]
  public void A_4_bpp_image_with_an_implied_16_entry_palette_decodes() {
    var bmp = File(Concat(InfoHeader(2, 2, 4), Palette(16)), [0x11, 0, 0, 0, 0x11, 0, 0, 0]);

    var (width, height, argb) = ImageDecoder.DecodeBmp(bmp);

    Assert.Multiple(() => {
      Assert.That((width, height), Is.EqualTo((2, 2)));
      Assert.That(argb, Is.EqualTo(new[] { Red, Red, Red, Red }));
    });
  }

  [Test]
  public void An_RLE8_image_decodes() {
    var bmp = File(Concat(InfoHeader(2, 2, 8, BiRle8, clrUsed: 2), Palette(2)), [0x02, 0x01, 0x00, 0x00, 0x02, 0x01, 0x00, 0x01]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red, Red, Red, Red }));
  }

  // ---------------------------------------------------------------- indexed, by bit depth

  [Test]
  public void A_1_bpp_image_three_pixels_wide_reads_each_padded_row_from_the_bottom() {
    // Rows are stored bottom-up and padded to 4 bytes. Bottom row 1 0 1 (red black red), top row 0 1 1.
    var bmp = File(Concat(InfoHeader(3, 2, 1), Palette(2)), [0b1010_0000, 0, 0, 0, 0b0110_0000, 0, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Black, Red, Red, Red, Black, Red }));
  }

  [Test]
  public void A_1_bpp_image_one_pixel_square_decodes() {
    var bmp = File(Concat(InfoHeader(1, 1, 1), Palette(2)), [0x80, 0, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red }));
  }

  [Test]
  public void A_4_bpp_image_five_pixels_wide_reads_high_nibble_first() {
    var bmp = File(Concat(InfoHeader(5, 1, 4, clrUsed: 5), Palette(5)), [0x01, 0x23, 0x40, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Black, Red, Green, Blue, White }));
  }

  [Test]
  public void A_top_down_4_bpp_image_reads_its_first_row_first() {
    var bmp = File(Concat(InfoHeader(1, -2, 4), Palette(16)), [0x10, 0, 0, 0, 0x20, 0, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red, Green }));
  }

  [Test]
  public void An_8_bpp_image_three_pixels_wide_decodes() {
    var bmp = File(Concat(InfoHeader(3, 1, 8, clrUsed: 4), Palette(4)), [3, 2, 1, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Blue, Green, Red }));
  }

  // ---------------------------------------------------------------- 16 and 32 bpp, masks

  [Test]
  public void A_16_bpp_BI_RGB_image_is_5_5_5() {
    // 0x7C00 red, 0x03E0 green, 0x001F blue; three pixels pad the row from 6 to 8 bytes.
    var bmp = File(InfoHeader(3, 1, 16), [0x00, 0x7C, 0xE0, 0x03, 0x1F, 0x00, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red, Green, Blue }));
  }

  [Test]
  public void A_16_bpp_5_6_5_bit_field_image_scales_every_channel_to_8_bits() {
    // 0x8410 is 16/31 red, 32/63 green, 16/31 blue: round(v * 255 / max) = 132, 130, 132.
    var bmp = File(Concat(InfoHeader(2, 1, 16, BiBitfields), Masks(0xF800, 0x07E0, 0x001F)), [0x00, 0xF8, 0x10, 0x84]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red, unchecked((int)0xFF848284) }));
  }

  [Test]
  public void A_32_bpp_bit_field_image_without_an_alpha_mask_is_opaque() {
    // Masks in R-G-B byte order (not BGR): the first byte is red. The unused fourth byte is 0x7F.
    var bmp = File(Concat(InfoHeader(1, 1, 32, BiBitfields), Masks(0x000000FF, 0x0000FF00, 0x00FF0000)), [0x10, 0x20, 0x30, 0x7F]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { unchecked((int)0xFF102030) }));
  }

  [Test]
  public void A_32_bpp_BI_RGB_image_stays_opaque_whatever_its_fourth_byte() {
    var bmp = File(InfoHeader(1, 1, 32), [0x30, 0x20, 0x10, 0x00]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { unchecked((int)0xFF102030) }));
  }

  [Test]
  public void A_V4_header_carries_its_masks_including_alpha() {
    var bmp = File(InfoHeader(1, 1, 32, BiBitfields, size: 108, red: 0x00FF0000, green: 0x0000FF00, blue: 0x000000FF, alpha: 0xFF000000),
        [0x30, 0x20, 0x10, 0x80]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { unchecked((int)0x80102030) }));
  }

  [Test]
  public void A_V5_header_with_a_24_bpp_image_decodes() {
    var bmp = File(InfoHeader(1, 1, 24, size: 124), [0xFF, 0x00, 0x00, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Blue }));
  }

  [Test]
  public void A_V5_header_with_an_8_bpp_image_finds_the_colour_table_after_the_header() {
    var bmp = File(Concat(InfoHeader(1, 1, 8, clrUsed: 3, size: 124), Palette(3)), [2, 0, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Green }));
  }

  // ---------------------------------------------------------------- OS/2 core header

  [Test]
  public void An_OS2_core_header_reads_a_triple_palette() {
    var bmp = File(Concat(CoreHeader(2, 1, 4), Palette(16, entrySize: 3)), [0x34, 0, 0, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Blue, White }));
  }

  [Test]
  public void An_OS2_core_header_reads_24_bpp_pixels() {
    var bmp = File(CoreHeader(1, 2, 24), [0x00, 0xFF, 0x00, 0, 0x00, 0x00, 0xFF, 0]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Red, Green }), "bottom-up: the first stored row is the bottom one");
  }

  // ---------------------------------------------------------------- RLE

  [Test]
  public void RLE8_absolute_runs_are_padded_and_end_of_line_leaves_the_rest_transparent() {
    // Bottom row: an absolute run of three (1 2 3, one padding byte), then end of line on a 4-wide row.
    // Top row: an encoded run of four index 4.
    byte[] stream = [0x00, 0x03, 0x01, 0x02, 0x03, 0x00, 0x00, 0x00, 0x04, 0x04, 0x00, 0x01];
    var bmp = File(Concat(InfoHeader(4, 2, 8, BiRle8, clrUsed: 5), Palette(5)), stream);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { White, White, White, White, Red, Green, Blue, Clear }));
  }

  [Test]
  public void RLE8_delta_skips_pixels_which_stay_transparent() {
    // Delta (1, 1) from (0, 0), then a run of one red at (1, 1), the top-right pixel.
    var bmp = File(Concat(InfoHeader(2, 2, 8, BiRle8, clrUsed: 2), Palette(2)), [0x00, 0x02, 0x01, 0x01, 0x01, 0x01, 0x00, 0x01]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Clear, Red, Clear, Clear }));
  }

  [Test]
  public void RLE8_delta_that_runs_to_the_end_leaves_everything_after_it_transparent() {
    var bmp = File(Concat(InfoHeader(2, 2, 8, BiRle8, clrUsed: 2), Palette(2)), [0x02, 0x01, 0x00, 0x02, 0x00, 0x01, 0x00, 0x01]);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Clear, Clear, Red, Red }));
  }

  [Test]
  public void RLE4_alternates_the_two_nibbles_of_a_run_and_reads_absolute_runs_nibble_by_nibble() {
    // Bottom row: encoded run of 3 over 0x12 → 1 2 1. Top row: absolute run of 3 (0x34 0x10, padded to even) → 3 4 1.
    byte[] stream = [0x03, 0x12, 0x00, 0x00, 0x00, 0x03, 0x34, 0x10, 0x00, 0x01];
    var bmp = File(Concat(InfoHeader(3, 2, 4, BiRle4), Palette(16)), stream);

    Assert.That(Decode(bmp), Is.EqualTo(new[] { Blue, White, Red, Red, Green, Red }));
  }

  // ---------------------------------------------------------------- exceptional input

  private static IEnumerable<TestCaseData> Malformed() {
    yield return new TestCaseData(File(Concat(InfoHeader(2, 2, 4), Palette(16)), [0x11, 0, 0, 0])).SetName("Truncated pixel data");
    yield return new TestCaseData(File(Concat(InfoHeader(1, 1, 8, clrUsed: 2), Palette(2)), [5, 0, 0, 0])).SetName("A palette index beyond the palette");
    yield return new TestCaseData(File(Concat(InfoHeader(1, 1, 4, clrUsed: 2), Palette(2)), [0xF0, 0, 0, 0])).SetName("A 4 bpp index beyond a short palette");
    yield return new TestCaseData(File(InfoHeader(1, 1, 8, clrUsed: 200), [0, 0, 0, 0])).SetName("A truncated colour table");
    yield return new TestCaseData(File(Concat(InfoHeader(2, 1, 8, BiRle8, clrUsed: 2), Palette(2)), [0x03, 0x01, 0x00, 0x01])).SetName("An RLE run past the end of its row");
    yield return new TestCaseData(File(Concat(InfoHeader(2, 1, 8, BiRle8, clrUsed: 2), Palette(2)), [0x00, 0x00, 0x01, 0x01, 0x00, 0x01])).SetName("An RLE run past the top of the image");
    yield return new TestCaseData(File(Concat(InfoHeader(2, 1, 8, BiRle8, clrUsed: 2), Palette(2)), [0x00, 0x02, 0x05, 0x00])).SetName("An RLE delta past the image");
    yield return new TestCaseData(File(Concat(InfoHeader(4, 1, 8, BiRle8, clrUsed: 2), Palette(2)), [0x00, 0x04, 0x01])).SetName("An RLE absolute run cut short");
    yield return new TestCaseData(File(Concat(InfoHeader(2, -2, 8, BiRle8, clrUsed: 2), Palette(2)), [0x00, 0x01])).SetName("A top-down RLE image");
    yield return new TestCaseData(File(InfoHeader(0, 1, 24), [0, 0, 0, 0])).SetName("Zero width");
    yield return new TestCaseData(File(InfoHeader(1, 0, 24), [0, 0, 0, 0])).SetName("Zero height");
    yield return new TestCaseData(File(InfoHeader(int.MaxValue, 2, 24), [0, 0, 0, 0])).SetName("Overflowing dimensions");
    yield return new TestCaseData(File(InfoHeader(65536, 65536, 8, BiRle8, clrUsed: 2), [0x00, 0x01])).SetName("Dimensions far beyond the data");
    yield return new TestCaseData(File(InfoHeader(1, int.MinValue, 24), [0, 0, 0, 0])).SetName("The most negative height");
    yield return new TestCaseData(File(InfoHeader(1, 1, 24, BiJpeg), [0xFF, 0xD8])).SetName("JPEG inside a BMP");
    yield return new TestCaseData(File(InfoHeader(1, 1, 24, BiPng), [0x89, 0x50])).SetName("PNG inside a BMP");
    yield return new TestCaseData(File(InfoHeader(1, 1, 24, BiBitfields), [0, 0, 0, 0])).SetName("Bit fields at 24 bpp");
    yield return new TestCaseData(File(InfoHeader(1, 1, 2), [0, 0, 0, 0])).SetName("A 2 bpp image");
    yield return new TestCaseData(File(InfoHeader(1, 1, 8, BiRle4, clrUsed: 2), [0x00, 0x01])).SetName("RLE4 on an 8 bpp image");
    yield return new TestCaseData(File(InfoHeader(1, 1, 24, compression: 9), [0, 0, 0, 0])).SetName("An unknown compression");
    yield return new TestCaseData(new byte[] { 0x42, 0x4D, 0, 0, 0, 0, 0, 0, 0, 0, 26, 0, 0, 0, 20, 0, 0, 0 }).SetName("A header shorter than its size");
  }

  [TestCaseSource(nameof(Malformed))]
  public void Malformed_input_throws_a_descriptive_FormatException(byte[] bmp)
      => Assert.Throws<FormatException>(() => ImageDecoder.DecodeBmp(bmp));

  [Test]
  public void Embedded_JPEG_is_rejected_by_name() {
    var bmp = File(InfoHeader(1, 1, 24, BiJpeg), [0xFF, 0xD8]);

    Assert.That(() => ImageDecoder.DecodeBmp(bmp), Throws.TypeOf<FormatException>().With.Message.Contains("JPEG"));
  }

  // ---------------------------------------------------------------- ICO entries

  /// <summary>An icon's DIB: header with the doubled height, colour table, XOR rows, then the 1 bpp AND rows.</summary>
  private static byte[] IconBitmap(int width, int height, int bitCount, byte[] palette, byte[] xor, byte[] and)
      => Concat(InfoHeader(width, height * 2, bitCount), palette, xor, and);

  private static int[] DecodeIcon(int width, int height, byte[] bitmap) {
    var (_, _, argb) = ImageDecoder.DecodeIco(TestImageEncoder.EncodeIco((width, height, bitmap)));
    return argb;
  }

  [Test]
  public void A_1_bpp_icon_entry_is_transparent_exactly_where_the_mask_is_set() {
    // 2×2. XOR bottom row 1 1, top row 0 1. AND bottom row 0 1, top row 1 0.
    var bitmap = IconBitmap(2, 2, 1, Palette(2), [0b1100_0000, 0, 0, 0, 0b0100_0000, 0, 0, 0], [0b0100_0000, 0, 0, 0, 0b1000_0000, 0, 0, 0]);

    Assert.That(DecodeIcon(2, 2, bitmap), Is.EqualTo(new[] { Clear, Red, Red, Clear }));
  }

  [Test]
  public void A_4_bpp_16_by_16_icon_entry_decodes_with_its_mask() {
    var xor = new byte[16 * 8];
    Array.Fill(xor, (byte)0x22); // every pixel green
    var and = new byte[16 * 4];
    and[0] = 0x80; // bottom row, leftmost pixel transparent
    var bitmap = IconBitmap(16, 16, 4, Palette(16), xor, and);

    var argb = DecodeIcon(16, 16, bitmap);

    Assert.Multiple(() => {
      Assert.That(argb, Has.Length.EqualTo(256));
      Assert.That(argb[15 * 16], Is.EqualTo(Clear), "bottom-left");
      Assert.That(argb.Count(p => p == Green), Is.EqualTo(255));
    });
  }

  [Test]
  public void An_8_bpp_icon_entry_decodes_with_its_mask() {
    var bitmap = IconBitmap(1, 2, 8, Palette(256), [3, 0, 0, 0, 4, 0, 0, 0], [0x80, 0, 0, 0, 0, 0, 0, 0]);

    Assert.That(DecodeIcon(1, 2, bitmap), Is.EqualTo(new[] { White, Clear }));
  }

  [Test]
  public void An_icon_entry_whose_mask_is_cut_short_throws() {
    var bitmap = IconBitmap(1, 1, 8, Palette(256), [3, 0, 0, 0], []);

    Assert.Throws<FormatException>(() => DecodeIcon(1, 1, bitmap));
  }
}
