using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>new Icon(…)</c>, <c>Icon.ToBitmap</c> and the size, tag and resolution of an image from the compatibility package.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsIconCompatTests {
  private static readonly int _Red = Color.Red.ToArgb();
  private static readonly int _Blue = Color.Blue.ToArgb();
  private string _folder = "";

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
    _folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "icon-compat-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void Reset() {
    BackendRegistry.Clear();
    Directory.Delete(_folder, recursive: true);
  }

  private static int[] Filled(int side, int argb) => Enumerable.Repeat(argb, side * side).ToArray();

  /// <summary>An icon file with a red 16-pixel and a blue 32-pixel entry whose top-left pixel is transparent.</summary>
  private static byte[] TwoSizes() {
    var large = Filled(32, _Blue);
    large[0] = 0;
    return TestImageEncoder.EncodeIco((16, 16, TestImageEncoder.EncodeIcoBmp32(16, 16, Filled(16, _Red))), (32, 32, TestImageEncoder.EncodeIcoBmp32(32, 32, large)));
  }

  private string File(byte[] data) {
    var path = Path.Combine(_folder, "app.ico");
    System.IO.File.WriteAllBytes(path, data);
    return path;
  }

  [Test]
  public void Given_AnIconFile_When_ItIsLoaded_Then_ItIsTheLargestEntryOrTheOneClosestToTheAskedSize() {
    var path = File(TwoSizes());

    using var standard = G.Icons.FromFile(path);
    using var small = G.Icons.FromFile(path, 16, 16);
    using var sized = G.Icons.FromFile(path, new Size(20, 20));
    using var stream = System.IO.File.OpenRead(path);
    using var streamed = G.Icons.FromStream(stream, 16, 16);

    Assert.Multiple(() => {
      Assert.That(standard.Size, Is.EqualTo(new Size(32, 32)));
      Assert.That(standard.GetPixel(5, 5).ToArgb(), Is.EqualTo(_Blue));
      Assert.That(small.Size, Is.EqualTo(new Size(16, 16)));
      Assert.That(small.GetPixel(5, 5).ToArgb(), Is.EqualTo(_Red));
      Assert.That(sized.Size, Is.EqualTo(new Size(16, 16)), "the entry closest to the asked width");
      Assert.That(streamed.Size, Is.EqualTo(new Size(16, 16)));
    });
  }

  [Test]
  public void Given_AMissingOrBrokenIconFile_When_ItIsLoaded_Then_GdiPlusExceptionsAreThrown() {
    var broken = Path.Combine(_folder, "broken.ico");
    System.IO.File.WriteAllBytes(broken, [1, 2, 3]);

    Assert.Multiple(() => {
      Assert.That(() => G.Icons.FromFile(Path.Combine(_folder, "none.ico")), Throws.InstanceOf<FileNotFoundException>());
      Assert.That(() => G.Icons.FromFile(broken), Throws.ArgumentException);
      Assert.That(() => G.Icons.FromStream(new MemoryStream([1, 2, 3])), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_AnIcon_When_ToBitmap_Then_ItIsACopyThatKeepsTheTransparency() {
    using var icon = G.Icons.FromFile(File(TwoSizes()));

    using var bitmap = icon.ToBitmap();

    Assert.Multiple(() => {
      Assert.That(bitmap, Is.Not.SameAs(icon));
      Assert.That(bitmap.Size, Is.EqualTo(new Size(32, 32)));
      Assert.That(bitmap.GetPixel(0, 0).A, Is.Zero, "the transparent pixel stays transparent");
      Assert.That(bitmap.GetPixel(1, 0).ToArgb(), Is.EqualTo(_Blue));
    });
  }

  [Test]
  public void Given_AnIcon_When_ItIsMadeInAnotherSize_Then_ItIsScaledWithItsColours() {
    using var icon = G.Icons.FromFile(File(TwoSizes()));

    using var half = G.Icons.Create(icon, 16, 16);
    using var same = G.Icons.Create(icon, new Size(32, 32));

    Assert.Multiple(() => {
      Assert.That(half.Size, Is.EqualTo(new Size(16, 16)));
      Assert.That(half.GetPixel(8, 8).ToArgb(), Is.EqualTo(_Blue));
      Assert.That(half.GetPixel(0, 0).A, Is.LessThan(255), "the transparent corner is averaged in");
      Assert.That(same.Size, Is.EqualTo(new Size(32, 32)));
      Assert.That(same.GetPixel(0, 0).A, Is.Zero);
    });
  }

  [Test]
  public void Given_AnImage_Then_ItsSizeTagAndResolutionReadAsInGdiPlus() {
    using var image = BackendRegistry.Resolve().CreateImage(3, 2, new int[6]);
    var tag = new object();

    image.Tag = tag;

    Assert.Multiple(() => {
      Assert.That(image.Size, Is.EqualTo(new Size(3, 2)));
      Assert.That(image.PhysicalDimension, Is.EqualTo(new SizeF(3, 2)), "a bitmap's physical dimension is in pixels");
      Assert.That(image.HorizontalResolution, Is.EqualTo(96f));
      Assert.That(image.VerticalResolution, Is.EqualTo(96f));
      Assert.That(image.Tag, Is.SameAs(tag));
    });

    image.Tag = null;
    Assert.That(image.Tag, Is.Null);
  }
}
