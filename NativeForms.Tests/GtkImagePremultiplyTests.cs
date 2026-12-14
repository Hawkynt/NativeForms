using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Turning straight-alpha ARGB into the premultiplied Cairo surface a GTK image draws from: opaque
/// rows are copied, the rest premultiplied, and a large image is done row-parallel, all of which must
/// give exactly what premultiplying every pixel one by one gives.
/// </summary>
[TestFixture]
public sealed class GtkImagePremultiplyTests {

  private static uint Reference(uint pixel) {
    var a = pixel >> 24;
    var r = ((pixel >> 16) & 0xFF) * a / 255;
    var g = ((pixel >> 8) & 0xFF) * a / 255;
    var b = (pixel & 0xFF) * a / 255;
    return (a << 24) | (r << 16) | (g << 8) | b;
  }

  private static unsafe uint[] Run(int[] argb, int width, int height, int stride) {
    var buffer = new byte[stride * height];
    Array.Fill(buffer, (byte)0xCD);
    fixed (byte* destination = buffer)
      GtkImage.Premultiply(argb, width, height, destination, stride);

    var result = new uint[width * height];
    for (var y = 0; y < height; ++y) {
      for (var x = 0; x < width; ++x)
        result[y * width + x] = BitConverter.ToUInt32(buffer, y * stride + x * 4);

      // The padding at the end of each row is Cairo's, not ours to write.
      for (var i = width * 4; i < stride; ++i)
        Assert.That(buffer[y * stride + i], Is.EqualTo(0xCD), $"padding of row {y}");
    }

    return result;
  }

  [Test]
  public void EveryAlpha_IsPremultipliedLikeThePixelByPixelForm() {
    // One row per alpha value, every row with a spread of colours.
    const int width = 37;
    var argb = new int[width * 256];
    for (var a = 0; a < 256; ++a)
      for (var x = 0; x < width; ++x)
        argb[a * width + x] = unchecked((int)((uint)a << 24 | (uint)(x * 7) << 16 | (uint)(255 - x * 5) << 8 | (uint)(x * 3 + a) % 256));

    var result = Run(argb, width, 256, width * 4 + 12);

    for (var i = 0; i < argb.Length; ++i)
      Assert.That(result[i], Is.EqualTo(Reference((uint)argb[i])), $"pixel {i}");
  }

  [Test]
  public void OpaqueRows_AreCopiedUnchanged() {
    const int width = 1001;
    var argb = new int[width * 3];
    for (var i = 0; i < argb.Length; ++i)
      argb[i] = unchecked((int)(0xFF000000u | (uint)(i * 2654435761u) >> 8));

    var result = Run(argb, width, 3, width * 4);

    Assert.That(result, Is.EqualTo(argb.Select(p => (uint)p).ToArray()));
  }

  [Test]
  public void ATranslucentPixelAtTheEndOfAnOpaqueRow_IsStillPremultiplied() {
    // The vector check covers whole vectors; the last few pixels are looked at one by one.
    const int width = 67;
    var argb = Enumerable.Repeat(unchecked((int)0xFF336699u), width).ToArray();
    argb[^1] = unchecked((int)0x80FFFFFFu);

    var result = Run(argb, width, 1, width * 4);

    Assert.That(result[^1], Is.EqualTo(Reference(0x80FFFFFFu)));
    Assert.That(result[0], Is.EqualTo(0xFF336699u));
  }

  [Test]
  public void ALargeImage_GivesTheSameAsPixelByPixel() {
    // Past the size at which rows are spread over threads, with opaque and translucent rows mixed.
    const int width = 1500;
    const int height = 800;
    var argb = new int[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        var alpha = y % 3 == 0 ? (uint)(x % 256) : 0xFFu;
        argb[y * width + x] = unchecked((int)(alpha << 24 | (uint)(x ^ y) & 0xFFFFFF));
      }

    var result = Run(argb, width, height, width * 4);

    for (var i = 0; i < argb.Length; ++i)
      if (result[i] != Reference((uint)argb[i]))
        Assert.Fail($"pixel {i}: {result[i]:X8}, expected {Reference((uint)argb[i]):X8}");
  }
}
