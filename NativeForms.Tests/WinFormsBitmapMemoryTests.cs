using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
using SystemColors = Hawkynt.NativeForms.WinForms.Drawing.SystemColors;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GDI+'s bitmap over the caller's pixels, images from resources and the alternative system colours (#768). The pixels
/// GDI+ 10.0.26100 reads from the same bytes, 0x00, 0x10, 0x20 and so on, are the expectations.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WinFormsBitmapMemoryTests {
  private byte[] _bytes = null!;
  private GCHandle _pin;

  private nint Scan0 => _pin.AddrOfPinnedObject();

  [SetUp]
  public void SetUp() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend { SurfaceFactory = Surface, ImageFactory = Image });
    _bytes = [.. Enumerable.Range(0, 16).Select(static i => (byte)(i * 16))];
    _pin = GCHandle.Alloc(_bytes, GCHandleType.Pinned);
  }

  [TearDown]
  public void TearDown() {
    _pin.Free();
    BackendRegistry.Clear();
  }

  /// <summary>A surface on the renderer of the OS the tests run on, as only that keeps pixels.</summary>
  private static IBitmapSurface Surface(int width, int height, Color background) {
    if (OperatingSystem.IsWindows())
      return new Win32BitmapSurface(width, height, background);
    if (OperatingSystem.IsMacOS())
      return new CocoaBackend().CreateBitmapSurface(width, height, background);
    if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libcairo.so.2", out _))
      return new GtkBitmapSurface(width, height, background);

    Assert.Ignore("No native renderer on this machine.");
    return null!;
  }

  private static IImage Image(int width, int height, int[] pixels)
    => OperatingSystem.IsWindows() ? new Win32Image(width, height, pixels)
      : OperatingSystem.IsMacOS() ? new CocoaBackend().CreateImage(width, height, pixels)
      : new GtkImage(width, height, pixels);

  private static string Pixels(IImage image) {
    var text = new List<string>();
    for (var y = 0; y < image.Height; ++y)
      for (var x = 0; x < image.Width; ++x)
        text.Add(image.GetPixel(x, y).ToArgb().ToString("x8"));
    return string.Join(" ", text);
  }

  [TestCase(2, 2, 8, PixelFormat.Format24bppRgb, "ff201000 ff504030 ffa09080 ffd0c0b0")]
  [TestCase(2, 2, 8, PixelFormat.Format32bppRgb, "ff201000 ff605040 ffa09080 ffe0d0c0")]
  [TestCase(4, 2, 8, PixelFormat.Format16bppRgb565, "ff100000 ff310400 ff520800 ff730c00 ff941000 ffb51400 ffd61800 fff71c00")]
  public void Given_PixelsInMemory_When_ABitmapIsMadeOverThem_Then_ItShowsWhatGdiPlusShows(int width, int height, int stride, PixelFormat format, string expected) {
    using var bitmap = Bitmaps.Create(width, height, stride, format, this.Scan0);
    Assert.Multiple(() => {
      Assert.That(Pixels(bitmap), Is.EqualTo(expected));
      Assert.That(bitmap.PixelFormat, Is.EqualTo(format));
    });
  }

  [Test]
  public void Given_ANegativeStride_When_ABitmapIsMade_Then_ItsRowsRunUpwards() {
    using var bitmap = Bitmaps.Create(2, 2, -8, PixelFormat.Format24bppRgb, this.Scan0 + 8);
    Assert.That(Pixels(bitmap), Is.EqualTo("ffa09080 ffd0c0b0 ff201000 ff504030"));
  }

  [Test]
  public void Given_AnIndexedFormat_When_ABitmapIsMade_Then_TheBytesAreItsIndices() {
    using var bitmap = Bitmaps.Create(2, 2, 8, PixelFormat.Format8bppIndexed, this.Scan0);
    var before = bitmap.GetPixel(0, 1);
    _bytes[8] = _bytes[9];
    Assert.Multiple(() => {
      Assert.That(before.ToArgb().ToString("x8"), Is.EqualTo("ff6666cc"));
      Assert.That(Pixels(bitmap).Split(' ')[2..], Is.EqualTo(new[] { "ff66ff66", "ff66ff66" }));
    });
  }

  [Test]
  public void Given_AStrideThatIsNoMultipleOfFour_When_ABitmapIsMade_Then_ItIsRefused()
    => Assert.That(() => Bitmaps.Create(3, 1, 7, PixelFormat.Format32bppArgb, this.Scan0), Throws.ArgumentException.With.Message.StartsWith("Parameter is not valid."));

  [Test]
  public void Given_NoMemory_When_ABitmapIsMade_Then_ItHasPixelsOfItsOwn() {
    using var bitmap = Bitmaps.Create(2, 1, 8, PixelFormat.Format32bppRgb, 0);
    Assert.That(Pixels(bitmap), Is.EqualTo("ff000000 ff000000"));
  }

  [Test]
  public void Given_ABitmapOverMemory_When_BytesChange_Then_EveryUseSeesThem() {
    using var bitmap = Bitmaps.Create(2, 2, 8, PixelFormat.Format32bppRgb, this.Scan0);
    using var canvas = Bitmaps.Create(2, 2);
    _bytes[0] = 0xFF;
    using (var graphics = Graphics.FromImage(canvas))
      graphics.DrawImage(bitmap, 0, 0);
    var drawn = canvas.GetPixel(0, 0);
    _bytes[1] = 0xFF;
    var copied = bitmap.Clone().GetPixel(0, 0);
    _bytes[2] = 0xFF;
    Bitmaps.Refresh(bitmap);
    var pixels = new int[4];
    bitmap.CopyPixels(pixels);
    Assert.Multiple(() => {
      Assert.That(drawn.ToArgb().ToString("x8"), Is.EqualTo("ff2010ff"));
      Assert.That(copied.ToArgb().ToString("x8"), Is.EqualTo("ff20ffff"));
      Assert.That(pixels[0], Is.EqualTo(-1), "what a control paints");
    });
  }

  [Test]
  public void Given_ABitmapOverMemory_When_ItIsDrawnOn_Then_TheBytesFollowAndTheOthersStay() {
    using var bitmap = Bitmaps.Create(2, 2, 8, PixelFormat.Format32bppArgb, this.Scan0);
    var before = (byte[])_bytes.Clone();
    using (var graphics = Graphics.FromImage(bitmap)) {
      using var brush = new SolidBrush(Color.FromArgb(1, 2, 3));
      graphics.FillRectangle(brush, 1, 0, 1, 1);
      graphics.Flush();
      Assert.That(_bytes[4..8], Is.EqualTo(new byte[] { 3, 2, 1, 255 }));
      graphics.FillRectangle(brush, 0, 1, 1, 1);
    }

    bitmap.SetPixel(1, 1, Color.White);
    Assert.Multiple(() => {
      Assert.That(_bytes[..4], Is.EqualTo(before[..4]), "alpha included");
      Assert.That(_bytes[8..12], Is.EqualTo(new byte[] { 3, 2, 1, 255 }));
      Assert.That(_bytes[12..], Is.EqualTo(new byte[] { 255, 255, 255, 255 }));
    });
  }

  [Test]
  public void Given_ABitmapOverMemory_When_ItsLockedBitsAreWritten_Then_TheBytesFollow() {
    using var bitmap = Bitmaps.Create(2, 2, 8, PixelFormat.Format24bppRgb, this.Scan0);
    var data = bitmap.LockBits(new(1, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
    Marshal.WriteByte(data.Scan0, 0x77);
    bitmap.UnlockBits(data);
    Assert.Multiple(() => {
      Assert.That(_bytes[3], Is.EqualTo(0x77));
      Assert.That(_bytes[4], Is.EqualTo(0x40));
      Assert.That(_bytes[6], Is.EqualTo(0x60), "what fills the row up");
    });
  }

  [Test]
  public void Given_ABitmapOverMemory_When_ItsFormatChanges_Then_ItLetsTheMemoryGo() {
    using var bitmap = Bitmaps.Create(2, 2, 8, PixelFormat.Format24bppRgb, this.Scan0);
    bitmap.ConvertFormat(PixelFormat.Format32bppRgb);
    _bytes[0] = 0xFF;
    Assert.That(bitmap.GetPixel(0, 0).ToArgb().ToString("x8"), Is.EqualTo("ff201000"));
  }

  [Test]
  public void Given_AResource_When_AnImageIsMadeOfIt_Then_ItIsFoundByTypeOrRefusedAsByGdiPlus() {
    var type = typeof(WinFormsBitmapMemoryTests);
    using var bitmap = Bitmaps.FromResource(type, "Fixtures.dot.png");
    using var icon = Icons.FromResource(type, "Fixtures.dot.png");
    Assert.Multiple(() => {
      Assert.That(Pixels(bitmap), Is.EqualTo("ff102030"));
      Assert.That(Pixels(icon), Is.EqualTo("ff102030"));
      Assert.That(() => Bitmaps.FromResource(type, "nope.png"), Throws.ArgumentException.With.Message.EqualTo($"Resource 'nope.png' cannot be found in class '{type}'."));
      Assert.That(() => Icons.FromResource(type, "nope.ico"), Throws.ArgumentException.With.Message.EqualTo($"Resource 'nope.ico' cannot be found in class '{type}'."));
      Assert.That(() => Bitmaps.FromResource(null!, "x"), Throws.ArgumentNullException);
      Assert.That(() => Bitmaps.FromResource(type, null!), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void Given_TheAlternativeColours_When_Switched_Then_EveryColourIsDotnetsDarkOne() {
    var before = SystemColors.Window;
    try {
      SystemColors.UseAlternativeColorSet = true;
      Assert.Multiple(() => {
        Assert.That(SystemColors.UseAlternativeColorSet, Is.True);
        Assert.That(SystemColors.Window.ToArgb().ToString("x8"), Is.EqualTo("ff323232"));
        Assert.That(SystemColors.Control.ToArgb().ToString("x8"), Is.EqualTo("ff202020"));
        Assert.That(SystemColors.WindowText.ToArgb().ToString("x8"), Is.EqualTo("fff0f0f0"));
        Assert.That(SystemColors.Highlight.ToArgb().ToString("x8"), Is.EqualTo("ff2864b4"));
      });
    } finally {
      SystemColors.UseAlternativeColorSet = false;
    }

    Assert.That(SystemColors.Window, Is.EqualTo(before));
  }
}
