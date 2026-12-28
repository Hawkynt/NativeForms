using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Bitmap.LockBits</c>/<c>UnlockBits</c>, <c>BitmapData</c> and <c>PixelFormat</c> from the compatibility package.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsLockBitsTests {
  private static readonly int _Red = Color.Red.ToArgb();
  private static readonly int _Lime = Color.Lime.ToArgb();
  private static readonly int _Half = Color.FromArgb(128, 255, 0, 0).ToArgb();

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static IImage Image() => BackendRegistry.Resolve().CreateImage(3, 2, [_Red, _Lime, _Half, _Lime, _Red, _Lime]);

  [Test]
  public void Given_ALoadedImage_When_ItIsLockedAs32BitArgb_Then_ScanZeroHoldsItsRowsInGdiPlusByteOrder() {
    using var image = Image();

    var data = image.LockBits(new Rectangle(1, 0, 2, 2), G.ImageLockMode.ReadOnly, G.PixelFormat.Format32bppArgb);
    var bytes = new byte[data.Stride * data.Height];
    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
    image.UnlockBits(data);

    Assert.Multiple(() => {
      Assert.That((data.Width, data.Height, data.Stride, data.PixelFormat), Is.EqualTo((2, 2, 8, G.PixelFormat.Format32bppArgb)));
      Assert.That(bytes[..8], Is.EqualTo(new byte[] { 0, 255, 0, 255, 0, 0, 255, 128 }), "blue, green, red, alpha per pixel");
      Assert.That(bytes[8..12], Is.EqualTo(new byte[] { 0, 0, 255, 255 }));
      Assert.That(data.Scan0, Is.EqualTo((nint)0), "unlocking frees the buffer");
    });
  }

  [Test]
  public void Given_ALoadedImage_When_ItIsLockedAs24BitOrPremultiplied_Then_TheRowsArePaddedAndPremultiplied() {
    using var image = Image();

    var rgb = image.LockBits(new Rectangle(0, 0, 3, 2), G.ImageLockMode.ReadOnly, G.PixelFormat.Format24bppRgb);
    var row = new byte[rgb.Stride];
    Marshal.Copy(rgb.Scan0, row, 0, row.Length);
    image.UnlockBits(rgb);
    var premultiplied = image.LockBits(new Rectangle(2, 0, 1, 1), G.ImageLockMode.ReadOnly, G.PixelFormat.Format32bppPArgb);
    var pixel = new byte[4];
    Marshal.Copy(premultiplied.Scan0, pixel, 0, 4);
    image.UnlockBits(premultiplied);

    Assert.Multiple(() => {
      Assert.That(rgb.Stride, Is.EqualTo(12), "nine bytes padded to a multiple of four");
      Assert.That(row[..9], Is.EqualTo(new byte[] { 0, 0, 255, 0, 255, 0, 0, 0, 255 }));
      Assert.That(pixel, Is.EqualTo(new byte[] { 0, 0, 128, 128 }));
    });
  }

  [Test]
  public void Given_AnOffScreenBitmap_When_ItsLockedBitsAreWrittenAndUnlocked_Then_ThePixelsChange() {
    using var bitmap = G.Bitmaps.Create(2, 1, G.PixelFormat.Format32bppArgb);

    var data = bitmap.LockBits(new Rectangle(0, 0, 2, 1), G.ImageLockMode.WriteOnly, G.PixelFormat.Format32bppArgb);
    Marshal.Copy(new[] { _Red, _Lime }, 0, data.Scan0, 2);
    bitmap.UnlockBits(data);

    var surface = (HeadlessBitmapSurface)bitmap;
    Assert.Multiple(() => {
      Assert.That(surface.Recording.DrawnImages, Has.Count.EqualTo(1), "the written pixels are drawn onto the bitmap");
      Assert.That(((HeadlessImage)surface.Recording.DrawnImages[0]).Pixels, Is.EqualTo(new[] { _Red, _Lime }));
      Assert.That(surface.Recording.Operations, Has.Some.StartsWith("image 2x1 @0,0,2,1"));
    });
  }

  [Test]
  public void Given_ALoadedImage_When_ItIsLockedForWriting_Then_ItRefusesAsItNeverChanges() {
    using var image = Image();

    Assert.Multiple(() => {
      Assert.That(() => image.LockBits(new Rectangle(0, 0, 1, 1), G.ImageLockMode.ReadWrite, G.PixelFormat.Format32bppArgb), Throws.InvalidOperationException);
      Assert.That(() => image.LockBits(new Rectangle(0, 0, 4, 1), G.ImageLockMode.ReadOnly, G.PixelFormat.Format32bppArgb), Throws.ArgumentException, "outside the image");
      Assert.That(() => image.LockBits(new Rectangle(0, 0, 1, 1), G.ImageLockMode.ReadOnly, G.PixelFormat.Format16bppGrayScale), Throws.ArgumentException, "no format GDI+ locks");
    });
  }

  [Test]
  public void Given_PixelFormats_Then_TheirSizeAndFlagsReadAsInGdiPlus() {
    using var image = Image();

    Assert.Multiple(() => {
      Assert.That(image.PixelFormat, Is.EqualTo(G.PixelFormat.Format32bppArgb));
      Assert.That(IImage.GetPixelFormatSize(G.PixelFormat.Format24bppRgb), Is.EqualTo(24));
      Assert.That(IImage.GetPixelFormatSize(G.PixelFormat.Format64bppPArgb), Is.EqualTo(64));
      Assert.That(IImage.IsAlphaPixelFormat(G.PixelFormat.Format32bppArgb), Is.True);
      Assert.That(IImage.IsAlphaPixelFormat(G.PixelFormat.Format32bppRgb), Is.False);
      Assert.That(IImage.IsCanonicalPixelFormat(G.PixelFormat.Format32bppArgb), Is.True);
      Assert.That(IImage.IsExtendedPixelFormat(G.PixelFormat.Format48bppRgb), Is.True);
    });
  }
}
