using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A large GTK image drawn at a fraction of its size paints from a halved copy near the drawn size
/// rather than having Cairo filter every source pixel on every paint: the copies must be exact 2×2
/// averages, the right one must be picked, small images must be left alone, and what reaches the
/// target must still be the picture.
/// </summary>
[TestFixture]
public sealed class GtkImageReducedDrawTests {

  private static void RequireCairo() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad("libcairo.so.2", out _))
      Assert.Ignore("Cairo is not on this machine.");
  }

  private static uint Average(uint p, uint q, uint r, uint t) {
    uint result = 0;
    for (var shift = 0; shift < 32; shift += 8) {
      var sum = ((p >> shift) & 0xFF) + ((q >> shift) & 0xFF) + ((r >> shift) & 0xFF) + ((t >> shift) & 0xFF);
      result |= ((sum + 2) / 4) << shift;
    }

    return result;
  }

  [Test]
  public unsafe void Average2x2_IsTheRoundedMeanOfEachChannel_AndDropsAnOddEdge() {
    const int width = 9; // odd on purpose: the last column is not part of any block
    const int height = 7;
    const int sourceStride = width * 4 + 8;
    var random = new Random(1234);
    var source = new uint[sourceStride / 4 * height];
    for (var i = 0; i < source.Length; ++i) {
      // Premultiplied: no channel above alpha.
      var a = (uint)random.Next(256);
      source[i] = (a << 24) | ((uint)random.Next((int)a + 1) << 16) | ((uint)random.Next((int)a + 1) << 8) | (uint)random.Next((int)a + 1);
    }

    const int halfWidth = width / 2;
    const int halfHeight = height / 2;
    const int stride = halfWidth * 4 + 4;
    var target = new uint[stride / 4 * halfHeight];
    Array.Fill(target, 0xDEADBEEFu);
    fixed (uint* from = source)
    fixed (uint* to = target)
      GtkImage.Average2x2((byte*)from, sourceStride, (byte*)to, stride, halfWidth, halfHeight);

    const int row = sourceStride / 4;
    for (var y = 0; y < halfHeight; ++y) {
      for (var x = 0; x < halfWidth; ++x) {
        var at = 2 * y * row + 2 * x;
        var expected = Average(source[at], source[at + 1], source[at + row], source[at + row + 1]);
        var actual = target[y * (stride / 4) + x];
        Assert.That(actual, Is.EqualTo(expected), $"pixel {x},{y}");
        Assert.That(actual & 0xFF, Is.LessThanOrEqualTo(actual >> 24), "still premultiplied");
      }

      Assert.That(target[y * (stride / 4) + halfWidth], Is.EqualTo(0xDEADBEEFu), "row padding");
    }
  }

  [Test]
  public void SurfaceFor_PicksTheSmallestCopyStillAtLeastTheDrawnSize() {
    RequireCairo();
    using var image = new GtkImage(2000, 1200, new int[2000 * 1200]);

    Assert.That(image.SurfaceFor(2000, 1200, out var w, out var h), Is.EqualTo(image.Surface));
    Assert.That((w, h), Is.EqualTo((2000, 1200)));

    image.SurfaceFor(1100, 700, out w, out h);
    Assert.That((w, h), Is.EqualTo((2000, 1200)), "less than half the size is not reached, so no copy");

    var quarter = image.SurfaceFor(400, 250, out w, out h);
    Assert.That((w, h), Is.EqualTo((500, 300)));
    Assert.That(quarter, Is.Not.EqualTo(image.Surface));

    image.SurfaceFor(999, 10, out w, out h);
    Assert.That((w, h), Is.EqualTo((1000, 600)), "both sides have to stay at least the drawn size");

    Assert.That(image.SurfaceFor(400, 250, out _, out _), Is.EqualTo(quarter), "copies are built once, with the image");
  }

  [Test]
  public void SurfaceFor_SmallImages_AlwaysPaintTheirOwnPixels() {
    RequireCairo();
    using var icon = new GtkImage(256, 256, new int[256 * 256]);

    Assert.That(icon.SurfaceFor(16, 16, out var w, out var h), Is.EqualTo(icon.Surface));
    Assert.That((w, h), Is.EqualTo((256, 256)));
  }

  [Test]
  public void DrawImage_ReducedFromACopy_StillShowsThePicture() {
    RequireCairo();

    // Four flat quadrants: whatever the filter, the middle of each quadrant must keep its colour.
    const int width = 2048;
    const int height = 1024;
    uint[] colours = [0xFFFF0000u, 0xFF00FF00u, 0xFF0000FFu, 0xFFFFFFFFu];
    var argb = new int[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x)
        argb[y * width + x] = unchecked((int)colours[(y < height / 2 ? 0 : 2) + (x < width / 2 ? 0 : 1)]);

    using var image = new GtkImage(width, height, argb);
    using var target = new GtkBitmapSurface(200, 100, Color.Black);
    target.Graphics.DrawImage(image, new Rectangle(0, 0, 200, 100));
    image.SurfaceFor(200, 100, out var copyWidth, out _);
    Assert.That(copyWidth, Is.EqualTo(256), "drawn from the 1/8 copy");

    var pixels = new int[200 * 100];
    target.CopyPixels(pixels);
    Assert.That((uint)pixels[25 * 200 + 50], Is.EqualTo(colours[0]));
    Assert.That((uint)pixels[25 * 200 + 150], Is.EqualTo(colours[1]));
    Assert.That((uint)pixels[75 * 200 + 50], Is.EqualTo(colours[2]));
    Assert.That((uint)pixels[75 * 200 + 150], Is.EqualTo(colours[3]));
  }
}
