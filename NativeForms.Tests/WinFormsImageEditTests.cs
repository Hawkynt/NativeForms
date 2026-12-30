using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s image edits (<c>RotateFlip</c>, <c>MakeTransparent</c>, <c>Clone(rectangle, format)</c>, <c>GetThumbnailImage</c>) as edited copies.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageEditTests {
  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  /// <summary>3 × 2 pixels numbered 1 to 6, top row first: 1 2 3 / 4 5 6.</summary>
  private static IImage Numbered() => BackendRegistry.Resolve().CreateImage(3, 2, [1, 2, 3, 4, 5, 6]);

  private static (int Width, int Height, int[] Pixels) Read(IImage image) => (image.Width, image.Height, ((HeadlessImage)image).Pixels!);

  [TestCase(G.RotateFlipType.RotateNoneFlipNone, 3, 2, new[] { 1, 2, 3, 4, 5, 6 })]
  [TestCase(G.RotateFlipType.Rotate90FlipNone, 2, 3, new[] { 4, 1, 5, 2, 6, 3 })]
  [TestCase(G.RotateFlipType.Rotate180FlipNone, 3, 2, new[] { 6, 5, 4, 3, 2, 1 })]
  [TestCase(G.RotateFlipType.Rotate270FlipNone, 2, 3, new[] { 3, 6, 2, 5, 1, 4 })]
  [TestCase(G.RotateFlipType.RotateNoneFlipX, 3, 2, new[] { 3, 2, 1, 6, 5, 4 })]
  [TestCase(G.RotateFlipType.RotateNoneFlipY, 3, 2, new[] { 4, 5, 6, 1, 2, 3 })]
  [TestCase(G.RotateFlipType.Rotate90FlipX, 2, 3, new[] { 1, 4, 2, 5, 3, 6 })]
  public void Given_AnImage_When_ItIsRotatedAndFlipped_Then_ThePixelsMoveAsInGdiPlus(G.RotateFlipType type, int width, int height, int[] expected) {
    using var image = Numbered();

    using var turned = image.RotateFlipped(type);

    Assert.That(Read(turned), Is.EqualTo((width, height, expected)));
  }

  [Test]
  public void Given_AnImage_When_AColourIsMadeTransparent_Then_ThosePixelsAreClearedAndTheOriginalIsKept() {
    using var image = BackendRegistry.Resolve().CreateImage(2, 2, [1, 7, 7, 9]);

    using var keyed = image.MadeTransparent(Color.FromArgb(7));
    using var corner = image.MadeTransparent();

    Assert.Multiple(() => {
      Assert.That(Read(keyed).Pixels, Is.EqualTo(new[] { 1, 0, 0, 9 }));
      Assert.That(Read(corner).Pixels, Is.EqualTo(new[] { 1, 0, 0, 9 }), "the bottom-left pixel's colour, as GDI+ picks it");
      Assert.That(Read(image).Pixels, Is.EqualTo(new[] { 1, 7, 7, 9 }));
    });
  }

  [Test]
  public void Given_AnImage_When_ARectangleIsClonedOrAThumbnailMade_Then_TheyAreCroppedAndScaledCopies() {
    using var image = Numbered();
    var unit = G.GraphicsUnit.Display;

    using var crop = image.Clone(new Rectangle(1, 0, 2, 2), G.PixelFormat.Format32bppArgb);
    using var thumb = BackendRegistry.Resolve().CreateImage(2, 2, Enumerable.Repeat(Color.Red.ToArgb(), 4).ToArray()).GetThumbnailImage(1, 1, null, 0);
    var bounds = image.GetBounds(ref unit);
    image.SetResolution(300, 300);

    Assert.Multiple(() => {
      Assert.That(Read(crop), Is.EqualTo((2, 2, new[] { 2, 3, 5, 6 })));
      Assert.That(Read(thumb).Pixels, Is.EqualTo(new[] { Color.Red.ToArgb() }));
      Assert.That(bounds, Is.EqualTo(new RectangleF(0, 0, 3, 2)));
      Assert.That(unit, Is.EqualTo(G.GraphicsUnit.Pixel));
      Assert.That(image.HorizontalResolution, Is.EqualTo(96f), "the resolution is kept at 96");
      Assert.That(() => image.Clone(new Rectangle(2, 0, 2, 1), G.PixelFormat.Format32bppArgb), Throws.InstanceOf<OutOfMemoryException>());
    });
  }
}
