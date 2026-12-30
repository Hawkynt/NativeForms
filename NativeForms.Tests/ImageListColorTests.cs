using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#463: <see cref="ImageList.TransparentColor"/> and <see cref="ImageList.ColorDepth"/> shape what an
/// entry looks like when it is realized, while the stored pixels stay as added.</summary>
[TestFixture]
internal sealed class ImageListColorTests {
  private const int Magenta = unchecked((int)0xFFFF00FF);
  private const int Navy = unchecked((int)0xFF102030);

  private static int[] Realized(ImageList list, int index = 0)
      => ((HeadlessImage)list.GetImage(index, new HeadlessBackend())).Pixels!;

  [Test]
  public void Given_TransparentColorMagenta_Then_MagentaPixelsOfAddedBitmapsBecomeTransparent() {
    using var list = new ImageList(new Size(2, 1)) { TransparentColor = Color.Magenta };

    list.Add([Magenta, Navy]);

    Assert.Multiple(() => {
      Assert.That(Realized(list), Is.EqualTo(new[] { 0, Navy }));
      Assert.That(list.GetPixels(0), Is.EqualTo(new[] { Magenta, Navy }), "the stored pixels stay as added");
    });
  }

  [Test]
  public void Given_ImagesAddedBeforeTransparentColor_Then_TheyAreKeyedToo() {
    // InitializeComponent adds the images (in place of ImageStream) before it sets TransparentColor.
    using var list = new ImageList(new Size(2, 1));
    list.Add([Magenta, Navy]);
    var before = list.GetImage(0, new HeadlessBackend());

    list.TransparentColor = Color.Magenta;

    Assert.Multiple(() => {
      Assert.That(((HeadlessImage)before).IsDisposed, Is.True, "the realized image is made again");
      Assert.That(Realized(list), Is.EqualTo(new[] { 0, Navy }));
    });
  }

  [Test]
  public void Given_TheDefaults_Then_PixelsAreRealizedUnchanged() {
    using var list = new ImageList(new Size(2, 1));
    list.Add([Magenta, 0x40102030]);

    Assert.Multiple(() => {
      Assert.That(list.TransparentColor, Is.EqualTo(Color.Transparent));
      Assert.That(list.ColorDepth, Is.EqualTo(ColorDepth.Depth32Bit));
      Assert.That(Realized(list), Is.EqualTo(new[] { Magenta, 0x40102030 }));
    });
  }

  [Test]
  public void Given_ATransparentColorThatIsNotOpaque_Then_NoPixelIsKeyed() {
    using var list = new ImageList(new Size(1, 1)) { TransparentColor = Color.FromArgb(0, 255, 0, 255) };
    list.Add([Magenta]);

    Assert.That(Realized(list), Is.EqualTo(new[] { Magenta }));
  }

  [Test]
  public void Given_Depth24Bit_Then_AlphaBecomesAMask() {
    using var list = new ImageList(new Size(3, 1)) { ColorDepth = ColorDepth.Depth24Bit };
    list.Add([0x7F102030, unchecked((int)0x80102030), Navy]);

    Assert.That(Realized(list), Is.EqualTo(new[] { 0, Navy, Navy }), "below half alpha is masked out, the rest is opaque");
  }

  [Test]
  public void Given_Depth16Bit_Then_ChannelsKeepFiveBits() {
    using var list = new ImageList(new Size(1, 1)) { ColorDepth = ColorDepth.Depth16Bit };
    list.Add([unchecked((int)0xFF0F7FFF)]);

    // 0x0F → 0b00001 → 0x08, 0x7F → 0b01111 → 0x7B, 0xFF → 0b11111 → 0xFF.
    Assert.That(Realized(list), Is.EqualTo(new[] { unchecked((int)0xFF087BFF) }));
  }

  [Test]
  public void Given_Depth8Bit_Then_ColoursSnapToTheSixLevelCube() {
    using var list = new ImageList(new Size(1, 1)) { ColorDepth = ColorDepth.Depth8Bit };
    list.Add([unchecked((int)0xFF1080F0)]);

    // 0x10 → 0x00, 0x80 → 0x99, 0xF0 → 0xFF (levels 0, 51, 102, 153, 204, 255).
    Assert.That(Realized(list), Is.EqualTo(new[] { unchecked((int)0xFF0099FF) }));
  }

  [Test]
  public void Given_Depth4Bit_Then_ColoursSnapToTheSixteenColourPalette() {
    using var list = new ImageList(new Size(2, 1)) { ColorDepth = ColorDepth.Depth4Bit };
    list.Add([unchecked((int)0xFFF01010), unchecked((int)0xFF7A7A80)]);

    Assert.That(Realized(list), Is.EqualTo(new[] { unchecked((int)0xFFFF0000), unchecked((int)0xFF808080) }));
  }

  [Test]
  public void Given_ADepthChange_Then_ControlsAreToldToRepaint() {
    using var list = new ImageList(new Size(1, 1));
    list.Add([Navy]);
    var raised = 0;
    list.FrameChanged += (_, _) => ++raised;

    list.ColorDepth = ColorDepth.Depth16Bit;
    list.ColorDepth = ColorDepth.Depth16Bit;
    list.TransparentColor = Color.Magenta;

    Assert.That(raised, Is.EqualTo(2), "once per change");
  }
}
