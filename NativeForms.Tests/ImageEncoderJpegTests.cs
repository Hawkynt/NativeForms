using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The baseline JPEG encoder (#768), read back by the in-house decoder (itself pinned to libjpeg-turbo): a JFIF
/// file whose picture is close to the original, closer at a higher quality.
/// </summary>
[TestFixture]
internal sealed class ImageEncoderJpegTests {
  /// <summary>A smooth gradient with a coloured square, 37 × 21 so neither side is a whole number of blocks.</summary>
  private static int[] Picture(int width, int height) {
    var argb = new int[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        var (r, g, b) = x is > 10 and < 20 && y is > 5 and < 15 ? (200, 40, 30) : (x * 255 / width, y * 255 / height, 128);
        argb[(y * width) + x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
      }

    return argb;
  }

  private static double MeanError(int[] a, int[] b) {
    var sum = 0L;
    for (var i = 0; i < a.Length; ++i)
      for (var shift = 0; shift < 24; shift += 8)
        sum += Math.Abs(((a[i] >> shift) & 0xFF) - ((b[i] >> shift) & 0xFF));
    return sum / (a.Length * 3.0);
  }

  [Test]
  public void Given_APicture_When_EncodedAsJpeg_Then_ItIsAJfifFileThatDecodesCloseToIt() {
    var argb = Picture(37, 21);

    var bytes = ImageEncoder.EncodeJpeg(37, 21, argb);
    var decoded = ImageDecoder.Decode(bytes);

    Assert.Multiple(() => {
      Assert.That(bytes[..4], Is.EqualTo(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
      Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 6, 4), Is.EqualTo("JFIF"));
      Assert.That(bytes[^2..], Is.EqualTo(new byte[] { 0xFF, 0xD9 }));
      Assert.That((decoded.Width, decoded.Height), Is.EqualTo((37, 21)));
      Assert.That(MeanError(argb, decoded.Frames[0].Argb), Is.LessThan(10), "libjpeg's own encoder at 75 comes to 6.9 against libjpeg's decode");
    });
  }

  [Test]
  public void Given_AHigherQuality_Then_TheFileIsLargerAndThePictureCloser() {
    var argb = Picture(37, 21);

    var low = ImageEncoder.EncodeJpeg(37, 21, argb, 10);
    var high = ImageEncoder.EncodeJpeg(37, 21, argb, 100);

    Assert.Multiple(() => {
      Assert.That(high, Has.Length.GreaterThan(low.Length));
      Assert.That(MeanError(argb, ImageDecoder.Decode(high).Frames[0].Argb), Is.LessThan(MeanError(argb, ImageDecoder.Decode(low).Frames[0].Argb)));
      Assert.That(MeanError(argb, ImageDecoder.Decode(high).Frames[0].Argb), Is.LessThan(6));
    });
  }

  [Test]
  public void Given_ATransparentPixel_Then_TheJpegIsOpaque() {
    var bytes = ImageEncoder.EncodeJpeg(1, 1, [0x00FF0000]);

    Assert.That(ImageDecoder.Decode(bytes).Frames[0].Argb[0] >>> 24, Is.EqualTo(0xFF));
  }

  [TestCase(0, 1)]
  [TestCase(1, 70000)]
  public void Given_ASideOutOfRange_Then_EncodingThrows(int width, int height)
    => Assert.That(() => ImageEncoder.EncodeJpeg(width, height, new int[Math.Max(1, width * height)]), Throws.TypeOf<ArgumentOutOfRangeException>());
}
