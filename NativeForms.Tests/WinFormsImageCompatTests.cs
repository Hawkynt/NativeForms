using System.Buffers.Binary;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Image.FromFile</c>/<c>FromStream</c>, <c>new Bitmap(…)</c>, <c>Clone</c> and <c>GetPixel</c>/<c>SetPixel</c> from the compatibility package.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageCompatTests {
  private string _folder = "";

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
    _folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "image-compat-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void Reset() {
    BackendRegistry.Clear();
    Directory.Delete(_folder, recursive: true);
  }

  /// <summary>A bottom-up 24-bit BMP of <paramref name="width"/> × <paramref name="rows"/>.Length/width pixels, given top row first.</summary>
  private static byte[] Bmp(int width, params Color[] rows) {
    var height = rows.Length / width;
    var stride = ((width * 3) + 3) & ~3;
    var data = new byte[54 + (stride * height)];
    data[0] = (byte)'B';
    data[1] = (byte)'M';
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2), data.Length);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(10), 54);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14), 40);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(18), width);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(22), height);
    BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(26), 1);
    BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(28), 24);
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        var c = rows[(y * width) + x];
        var at = 54 + ((height - 1 - y) * stride) + (x * 3);
        (data[at], data[at + 1], data[at + 2]) = (c.B, c.G, c.R);
      }
    return data;
  }

  private string File(string name, byte[] data) {
    var path = Path.Combine(_folder, name);
    System.IO.File.WriteAllBytes(path, data);
    return path;
  }

  [Test]
  public void Given_AnImageFile_When_LoadedFromFileOrStream_Then_ItIsTheBackendsBitmapOfItsPixels() {
    var path = File("two.bmp", Bmp(2, Color.Red, Color.Blue));

    var fromFile = IImage.FromFile(path);
    using var stream = new MemoryStream(Bmp(2, Color.Lime, Color.Red));
    var fromStream = IImage.FromStream(stream);

    Assert.Multiple(() => {
      Assert.That(fromFile, Is.TypeOf<HeadlessImage>());
      Assert.That(((HeadlessImage)fromFile).Pixels, Is.EqualTo(new[] { Color.Red.ToArgb(), Color.Blue.ToArgb() }));
      Assert.That(((HeadlessImage)G.Bitmaps.FromFile(path)).Pixels, Is.EqualTo(new[] { Color.Red.ToArgb(), Color.Blue.ToArgb() }), "new Bitmap(path)");
      Assert.That(((HeadlessImage)fromStream).Pixels, Is.EqualTo(new[] { Color.Lime.ToArgb(), Color.Red.ToArgb() }));
    });
  }

  [Test]
  public void Given_AMissingOrForeignFile_When_Loaded_Then_ItFailsAsGdiPlusDoes() {
    var text = File("note.bmp", "not an image"u8.ToArray());

    Assert.Multiple(() => {
      Assert.Throws<FileNotFoundException>(() => IImage.FromFile(Path.Combine(_folder, "none.png")));
      Assert.Throws<OutOfMemoryException>(() => IImage.FromFile(text), "GDI+ reports an unreadable file as out of memory");
      Assert.Throws<ArgumentException>(() => IImage.FromStream(new MemoryStream("nope"u8.ToArray())));
    });
  }

  [Test]
  public void Given_ALoadedImage_When_PixelsAreRead_Then_GetPixelAnswersEachColour() {
    var image = IImage.FromFile(File("grid.bmp", Bmp(2, Color.Red, Color.Blue, Color.Lime, Color.White)));

    Assert.Multiple(() => {
      Assert.That(image.GetPixel(1, 0).ToArgb(), Is.EqualTo(Color.Blue.ToArgb()));
      Assert.That(image.GetPixel(0, 1).ToArgb(), Is.EqualTo(Color.Lime.ToArgb()));
      Assert.Throws<ArgumentOutOfRangeException>(() => image.GetPixel(2, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => image.GetPixel(0, -1));
      Assert.Throws<InvalidOperationException>(() => image.SetPixel(0, 0, Color.Black), "a loaded image never changes");
    });
  }

  [Test]
  public void Given_AnOffScreenBitmap_When_APixelIsSet_Then_ItIsFilledThere() {
    using var bitmap = G.Bitmaps.Create(4, 3);

    bitmap.SetPixel(2, 1, Color.Red);

    var surface = (HeadlessBitmapSurface)bitmap;
    Assert.Multiple(() => {
      Assert.That(surface.Recording.Operations, Has.Some.StartsWith("fill ").And.Contains("2,1,1,1"));
      Assert.That(bitmap.GetPixel(0, 0).ToArgb(), Is.EqualTo(Color.White.ToArgb()), "read back from the surface");
    });
  }

  [Test]
  public void Given_ABitmapMadeForAGraphics_Then_ItIsAWhiteOffScreenBitmapOfThatSize() {
    var graphics = new G.Graphics(new RecordingGraphics());

    using var bitmap = G.Bitmaps.Create(4, 3, graphics);

    Assert.Multiple(() => {
      Assert.That((bitmap.Width, bitmap.Height), Is.EqualTo((4, 3)));
      Assert.That(bitmap.GetPixel(3, 2).ToArgb(), Is.EqualTo(Color.White.ToArgb()));
      Assert.Throws<ArgumentNullException>(() => G.Bitmaps.Create(4, 3, (G.Graphics)null!));
    });
  }

  [Test]
  public void Given_AnImage_When_Cloned_Then_TheCopyHasItsPixelsAndASurfaceStaysASurface() {
    var image = IImage.FromFile(File("one.bmp", Bmp(1, Color.Red)));
    using var bitmap = G.Bitmaps.Create(3, 2);

    var copy = image.Clone();
    var surfaceCopy = bitmap.Clone();

    Assert.Multiple(() => {
      Assert.That(copy, Is.Not.SameAs(image));
      Assert.That(((HeadlessImage)copy).Pixels, Is.EqualTo(new[] { Color.Red.ToArgb() }));
      Assert.That(surfaceCopy, Is.InstanceOf<IBitmapSurface>(), "a copy of a bitmap can be drawn on too");
      Assert.That(((HeadlessBitmapSurface)surfaceCopy).Recording.Operations, Has.Some.StartsWith("image 3x2"));
    });
  }

  [Test]
  public void Given_AnImage_When_MadeIntoABitmap_Then_ItIsDrawnOntoASurfaceOfTheAskedSize() {
    var image = IImage.FromFile(File("one.bmp", Bmp(1, Color.Red)));

    using var same = G.Bitmaps.Create(image);
    using var scaled = G.Bitmaps.Create(image, new Size(4, 2));

    Assert.Multiple(() => {
      Assert.That((same.Width, same.Height), Is.EqualTo((1, 1)));
      Assert.That(((HeadlessBitmapSurface)scaled).Recording.Operations, Has.Some.StartsWith("image 1x1 @0,0,4,2"));
    });
  }
}
