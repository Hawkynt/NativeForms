using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s <c>ImageAttributes</c> recolouring an image on <c>DrawImage</c>: colour key, remap table, colour
/// matrices with the grey options, gamma and threshold, per kind of drawing. Expected pixels follow Wine's GDI+
/// (<c>apply_image_attributes</c>), the matrix in 1/256 steps.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageAttributesTests {
  private static readonly int Red = Color.Red.ToArgb();
  private static readonly int Blue = Color.Blue.ToArgb();
  private static readonly int Gray = Color.FromArgb(255, 128, 128, 128).ToArgb();
  private static readonly int Lime = Color.Lime.ToArgb();

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  /// <summary>Draws a one-row image of <paramref name="pixels"/> with the attributes and answers the pixels the surface was handed.</summary>
  private static int[] Drawn(G.ImageAttributes? attributes, params int[] pixels) {
    var recorder = new RecordingGraphics();
    var image = new HeadlessImage(pixels.Length, 1, pixels);
    using var g = new G.Graphics(recorder);

    g.DrawImage(image, new Rectangle(0, 0, pixels.Length, 1), 0, 0, pixels.Length, 1, G.GraphicsUnit.Pixel, attributes);

    var drawn = (HeadlessImage)recorder.DrawnImages.Single();
    return drawn.Pixels!;
  }

  [Test]
  public void Given_ARemapTable_When_DrawnThenTheMatchingPixelsTakeTheNewColour() {
    using var attributes = new G.ImageAttributes();
    attributes.SetRemapTable([new G.ColorMap { OldColor = Color.Red, NewColor = Color.Blue }, new G.ColorMap(Color.Red, Color.Lime)]);

    Assert.Multiple(() => {
      Assert.That(Drawn(attributes, Red, Gray, Red), Is.EqualTo(new[] { Blue, Gray, Blue }), "the first matching map wins");
      Assert.That(Drawn(attributes, Color.FromArgb(254, 255, 0, 0).ToArgb()), Is.EqualTo(new[] { Color.FromArgb(254, 255, 0, 0).ToArgb() }),
        "a pixel matches only on its exact ARGB value");
    });
  }

  [Test]
  public void Given_NoAttributesOrNothingSet_When_Drawn_Then_TheImageItselfIsDrawn() {
    var recorder = new RecordingGraphics();
    var image = new HeadlessImage(1, 1, [Red]);
    using var g = new G.Graphics(recorder);
    using var empty = new G.ImageAttributes();

    g.DrawImage(image, new Rectangle(0, 0, 1, 1), 0, 0, 1, 1, G.GraphicsUnit.Pixel, null);
    g.DrawImage(image, new Rectangle(0, 0, 1, 1), 0f, 0f, 1f, 1f, G.GraphicsUnit.Pixel, empty);

    Assert.That(recorder.DrawnImages, Is.EqualTo(new[] { image, image }));
  }

  [Test]
  public void Given_AColourKey_When_Drawn_Then_PixelsInsideTheRangeBecomeTransparent() {
    using var attributes = new G.ImageAttributes();
    attributes.SetColorKey(Color.FromArgb(200, 0, 0), Color.FromArgb(255, 10, 10));

    Assert.That(Drawn(attributes, Red, Color.FromArgb(128, 210, 5, 5).ToArgb(), Blue), Is.EqualTo(new[] { 0, 0, Blue }),
      "red, green and blue each in range, whatever the alpha");
  }

  [Test]
  public void Given_AColourMatrix_When_Drawn_Then_EachPixelIsMultipliedInStepsOf1Over256() {
    using var attributes = new G.ImageAttributes();
    // Half the alpha, red into green, plus 0.1 blue.
    var matrix = new G.ColorMatrix { Matrix00 = 0, Matrix01 = 1, Matrix33 = 0.5f, Matrix42 = 0.1f };
    attributes.SetColorMatrix(matrix);
    matrix.Matrix33 = 1; // the attributes keep a copy

    Assert.Multiple(() => {
      // red 255 → green 255; blue 255 × round(25.6) / 256 = 25 (truncated); alpha 255 × 128 / 256 = 127.
      Assert.That(Drawn(attributes, Red), Is.EqualTo(new[] { Color.FromArgb(127, 0, 255, 25).ToArgb() }));
      Assert.That(new G.ColorMatrix()[3, 3], Is.EqualTo(1f), "a new matrix is the identity");
      Assert.That(new G.ColorMatrix([[1, 2, 3, 4, 5], [0, 1, 0, 0, 0], [0, 0, 1, 0, 0], [0, 0, 0, 1, 0], [0, 0, 0, 0, 1]]).Matrix04, Is.EqualTo(5f));
    });
  }

  [Test]
  public void Given_GreyOptions_When_Drawn_Then_GreysAreSkippedOrTakeTheGreyMatrix() {
    var invert = new G.ColorMatrix { Matrix00 = -1, Matrix11 = -1, Matrix22 = -1, Matrix40 = 1, Matrix41 = 1, Matrix42 = 1 };
    var black = new G.ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0 };
    using var skip = new G.ImageAttributes();
    skip.SetColorMatrix(invert, G.ColorMatrixFlag.SkipGrays);
    using var alt = new G.ImageAttributes();
    alt.SetColorMatrices(invert, black, G.ColorMatrixFlag.AltGrays);

    Assert.Multiple(() => {
      Assert.That(Drawn(skip, Red, Gray), Is.EqualTo(new[] { Color.Cyan.ToArgb(), Gray }));
      Assert.That(Drawn(alt, Red, Gray), Is.EqualTo(new[] { Color.Cyan.ToArgb(), Color.Black.ToArgb() }));
      Assert.Throws<ArgumentException>(() => alt.SetColorMatrix(invert, G.ColorMatrixFlag.AltGrays), "AltGrays needs a grey matrix");
    });
  }

  [Test]
  public void Given_GammaAndThreshold_When_Drawn_Then_EachColourComponentFollowsItsCurve() {
    using var gamma = new G.ImageAttributes();
    gamma.SetGamma(2f);
    using var threshold = new G.ImageAttributes();
    threshold.SetThreshold(0.7f);

    Assert.Multiple(() => {
      // floor((128 / 255)² × 255) = 64; the alpha stays.
      Assert.That(Drawn(gamma, Color.FromArgb(200, 128, 255, 0).ToArgb()), Is.EqualTo(new[] { Color.FromArgb(200, 64, 255, 0).ToArgb() }));
      // The documentation's example: 230, 50, 220 against 0.7 × 255.
      Assert.That(Drawn(threshold, Color.FromArgb(230, 50, 220).ToArgb()), Is.EqualTo(new[] { Color.FromArgb(255, 0, 255).ToArgb() }));
    });
  }

  [Test]
  public void Given_SettingsPerKind_When_AnImageIsDrawn_Then_ItsOwnSettingsWinOverTheDefaultOnesOneByOne() {
    using var attributes = new G.ImageAttributes();
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Blue)]);
    attributes.SetGamma(2f);
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Lime)], G.ColorAdjustType.Bitmap);
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Black)], G.ColorAdjustType.Brush);

    Assert.That(Drawn(attributes, Red, Gray), Is.EqualTo(new[] { Lime, Color.FromArgb(64, 64, 64).ToArgb() }),
      "the image's own table, and the default gamma it has none of");
  }

  [Test]
  public void Given_NoOp_When_Drawn_Then_NothingIsAdjustedUntilItIsCleared() {
    using var attributes = new G.ImageAttributes();
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Blue)]);
    attributes.SetNoOp();

    var off = Drawn(attributes, Red);
    attributes.ClearNoOp(G.ColorAdjustType.Bitmap);

    Assert.Multiple(() => {
      Assert.That(off, Is.EqualTo(new[] { Red }));
      Assert.That(Drawn(attributes, Red), Is.EqualTo(new[] { Blue }), "cleared for images, it beats the default no-op");
    });
  }

  [Test]
  public void Given_AClone_When_TheOriginalChanges_Then_TheCloneKeepsItsSettings() {
    using var attributes = new G.ImageAttributes();
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Blue)]);
    using var clone = (G.ImageAttributes)attributes.Clone();

    attributes.ClearRemapTable();

    Assert.Multiple(() => {
      Assert.That(Drawn(clone, Red), Is.EqualTo(new[] { Blue }));
      Assert.That(Drawn(attributes, Red), Is.EqualTo(new[] { Red }));
      Assert.Throws<ArgumentException>(() => attributes.SetGamma(1f, G.ColorAdjustType.Count));
    });
  }

  [Test]
  public void Given_TheSameImageAndAttributes_When_RepaintedWarm_Then_TheRecolouredCopyIsReusedWithoutAllocating() {
    var image = new HeadlessImage(2, 1, [Red, Gray]);
    using var quiet = new G.Graphics(new NullGraphics());
    using var attributes = new G.ImageAttributes();
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Blue)]);
    var bounds = new Rectangle(0, 0, 2, 1);
    void Paint() => quiet.DrawImage(image, bounds, 0, 0, 2, 1, G.GraphicsUnit.Pixel, attributes);
    Paint();
    Paint();

    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint();
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    attributes.SetRemapTable([new G.ColorMap(Color.Red, Color.Lime)]);

    Assert.Multiple(() => {
      Assert.That(allocated, Is.Zero);
      Assert.That(Drawn(attributes, Red, Gray), Is.EqualTo(new[] { Lime, Gray }), "a changed setting recolours again");
    });
  }
}
