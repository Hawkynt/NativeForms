using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Image.Save</c> and <c>ImageFormat</c> from the compatibility package, encoded in-house.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageSaveTests {
  private static readonly int[] _Pixels = [Color.Red.ToArgb(), Color.FromArgb(128, 0, 255, 0).ToArgb(), Color.Blue.ToArgb(), 0, Color.White.ToArgb(), Color.Black.ToArgb()];
  private string _folder = "";

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
    _folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "image-save-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void Reset() {
    BackendRegistry.Clear();
    Directory.Delete(_folder, recursive: true);
  }

  private static IImage Image() => BackendRegistry.Resolve().CreateImage(3, 2, _Pixels);

  [TestCase("Png")]
  [TestCase("Bmp")]
  [TestCase("Icon")]
  [TestCase("MemoryBmp")]
  public void Given_AnImage_When_ItIsSavedToAStream_Then_TheDecoderReadsBackItsPixels(string name) {
    var format = name switch { "Png" => G.ImageFormat.Png, "Bmp" => G.ImageFormat.Bmp, "Icon" => G.ImageFormat.Icon, _ => G.ImageFormat.MemoryBmp };
    using var image = Image();
    using var stream = new MemoryStream();

    image.Save(stream, format);
    var decoded = ImageDecoder.Decode(stream.ToArray());

    Assert.Multiple(() => {
      Assert.That((decoded.Width, decoded.Height), Is.EqualTo((3, 2)));
      Assert.That(decoded.Frames[0].Argb, Is.EqualTo(_Pixels), "alpha included");
    });
  }

  [Test]
  public void Given_AnImage_When_ItIsSavedToAFile_Then_ItIsAPngUnlessAFormatIsGiven() {
    using var image = Image();
    var png = Path.Combine(_folder, "picture.png");
    var bmp = Path.Combine(_folder, "picture.bmp");

    image.Save(png);
    image.Save(bmp, G.ImageFormat.Bmp);

    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(png)[..4], Is.EqualTo(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }));
      Assert.That(File.ReadAllBytes(bmp)[..2], Is.EqualTo("BM"u8.ToArray()));
      Assert.That(ImageDecoder.Decode(File.ReadAllBytes(bmp)).Frames[0].Argb, Is.EqualTo(_Pixels));
    });
  }

  [Test]
  public void Given_AnIcon_When_ItIsSavedToAStream_Then_ItIsAnIconFile() {
    using var icon = Image();
    using var stream = new MemoryStream();

    icon.Save(stream);

    Assert.That(ImageDecoder.DecodeIco(stream.ToArray()).Argb, Is.EqualTo(_Pixels));
  }

  [Test]
  public void Given_AnOffScreenBitmap_When_ItIsSaved_Then_ItsPictureIsWritten() {
    using var bitmap = G.Bitmaps.Create(2, 2, Color.Red);
    using var stream = new MemoryStream();

    bitmap.Save(stream, G.ImageFormat.Png);

    Assert.That(ImageDecoder.Decode(stream.ToArray()).Frames[0].Argb, Is.EqualTo(Enumerable.Repeat(Color.Red.ToArgb(), 4)));
  }

  [Test]
  public void Given_AFormatWithoutAnEncoder_When_ItIsSaved_Then_AStreamIsRefusedAndAFileBecomesAPng() {
    using var image = Image();
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "nativeforms-" + Guid.NewGuid().ToString("N") + ".emf");
    try {
      image.Save(path, G.ImageFormat.Emf);

      Assert.Multiple(() => {
        Assert.That(File.ReadAllBytes(path)[1..4], Is.EqualTo("PNG"u8.ToArray()), "as GDI+ writes it");
        Assert.That(() => image.Save(new MemoryStream(), G.ImageFormat.Emf), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("encoder"));
      });
    } finally {
      File.Delete(path);
    }
  }

  [Test]
  public void Given_AnImage_When_SavedAsJpeg_Then_TheStreamHoldsAJpegOfItsSize() {
    using var image = Image();
    using var stream = new MemoryStream();

    image.Save(stream, G.ImageFormat.Jpeg);
    var decoded = ImageDecoder.Decode(stream.ToArray());

    Assert.Multiple(() => {
      Assert.That(stream.ToArray()[..2], Is.EqualTo(new byte[] { 0xFF, 0xD8 }));
      Assert.That((decoded.Width, decoded.Height), Is.EqualTo((image.Width, image.Height)));
    });
  }

  [Test]
  public void Given_ImageFormats_Then_TheyCarryGdiPlusGuidsAndNames() {
    Assert.Multiple(() => {
      Assert.That(G.ImageFormat.Png.Guid, Is.EqualTo(new Guid("b96b3caf-0728-11d3-9d7b-0000f81ef32e")));
      Assert.That(G.ImageFormat.Bmp.Guid, Is.EqualTo(new Guid("b96b3cab-0728-11d3-9d7b-0000f81ef32e")));
      Assert.That(G.ImageFormat.Png.ToString(), Is.EqualTo("Png"));
      Assert.That(new G.ImageFormat(G.ImageFormat.Gif.Guid), Is.EqualTo(G.ImageFormat.Gif));
      Assert.That(new G.ImageFormat(G.ImageFormat.Gif.Guid).GetHashCode(), Is.EqualTo(G.ImageFormat.Gif.GetHashCode()));
      Assert.That(new G.ImageFormat(Guid.Empty).ToString(), Is.EqualTo("[ImageFormat: 00000000-0000-0000-0000-000000000000]"));
      Assert.That(Image().RawFormat, Is.EqualTo(G.ImageFormat.MemoryBmp));
    });
  }
}
