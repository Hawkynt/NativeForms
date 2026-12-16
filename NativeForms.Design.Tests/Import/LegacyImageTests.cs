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
}
