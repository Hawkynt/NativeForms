using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Text and images drawn through a transform (#572): the defaults of
/// <see cref="IGraphics.DrawText(string, Font, Color, Rectangle, ContentAlignment, TextTrimming, Matrix3x2)"/> and
/// <see cref="IGraphics.DrawImage(IImage, Rectangle, ImageScaling, Matrix3x2)"/>, the recorder, the wrapping surfaces
/// and the WinForms package's <c>Graphics</c> under a rotation. <see cref="NativeTransformedDrawTests"/> pins the
/// backends.
/// </summary>
[TestFixture]
internal sealed class TransformedDrawTests {
  private static readonly Font _Font = new("Sans", 9);

  /// <summary>Implements only the abstract members (and records them), so the transformed calls run the defaults.</summary>
  private sealed class Plain : IGraphics {
    public List<string> Calls { get; } = [];
    public List<Rectangle> Fills { get; } = [];

    public void FillRectangle(Color color, Rectangle bounds) => this.Fills.Add(bounds);
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) { }
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) => this.Calls.Add($"text {text} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} {alignment}");
    public Size MeasureText(string text, Font font) => new(text.Length * 7, 16);
    public void DrawImage(IImage image, Rectangle bounds) => this.Calls.Add($"image {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");
    public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => this.Calls.Add($"mirrored {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }
  }

  private sealed class Picture(int width, int height, bool pixels) : IImage {
    public int Width => width;
    public int Height => height;
    public void Dispose() { }
    public bool TryCopyPixels(Span<int> argb) {
      if (!pixels)
        return false;
      argb[..(width * height)].Fill(unchecked((int)0xFF336699));
      return true;
    }
  }

  private static readonly Matrix3x2 _Quarter = Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(100, 0);

  [Test]
  public void By_default_a_translated_text_is_drawn_moved() {
    var plain = new Plain();

    ((IGraphics)plain).DrawText("Hi", _Font, Color.Black, new Rectangle(1, 2, 30, 20), ContentAlignment.MiddleCenter, TextTrimming.None, Matrix3x2.CreateTranslation(10, 20));

    Assert.That(plain.Calls, Is.EqualTo(new[] { "text Hi 11,22,30,20 MiddleCenter" }));
  }

  [Test]
  public void By_default_a_rotated_text_is_drawn_upright_in_the_box_around_it() {
    var plain = new Plain();

    ((IGraphics)plain).DrawText("Hi", _Font, Color.Black, new Rectangle(0, 0, 30, 20), ContentAlignment.TopLeft, TextTrimming.None, _Quarter);

    Assert.That(plain.Calls, Is.EqualTo(new[] { "text Hi 80,0,20,30 TopLeft" }));
  }

  [Test]
  public void By_default_a_scaled_or_flipped_image_is_drawn_in_its_mapped_box() {
    var plain = new Plain();
    IGraphics g = plain;
    var image = new Picture(4, 4, pixels: false);

    g.DrawImage(image, new Rectangle(1, 1, 4, 4), ImageScaling.Smooth, Matrix3x2.CreateScale(2));
    g.DrawImage(image, new Rectangle(0, 0, 4, 4), ImageScaling.Smooth, Matrix3x2.CreateScale(-1, 1) * Matrix3x2.CreateTranslation(10, 0));

    Assert.That(plain.Calls, Is.EqualTo(new[] { "image 2,2,8,8", "mirrored 6,0,4,4" }));
  }

  [Test]
  public void By_default_a_rotated_image_fills_its_rotated_box_with_its_pixels() {
    var plain = new Plain();

    ((IGraphics)plain).DrawImage(new Picture(2, 4, pixels: true), new Rectangle(0, 0, 4, 8), ImageScaling.Smooth, _Quarter);

    var covered = plain.Fills.Sum(f => f.Width * f.Height);
    Assert.Multiple(() => {
      Assert.That(plain.Calls, Is.Empty);
      Assert.That(covered, Is.EqualTo(32), "the 4 × 8 box, turned");
      Assert.That(plain.Fills.All(f => f.Left >= 92 && f.Right <= 100 && f.Top >= 0 && f.Bottom <= 4), Is.True, "x 92..100, y 0..4");
    });
  }

  [Test]
  public void By_default_a_rotated_image_without_pixels_is_drawn_upright_in_the_box_around_it() {
    var plain = new Plain();

    ((IGraphics)plain).DrawImage(new Picture(2, 4, pixels: false), new Rectangle(0, 0, 4, 8), ImageScaling.Smooth, _Quarter);

    Assert.That(plain.Calls, Is.EqualTo(new[] { "image 92,0,8,4" }));
  }

  [Test]
  public void The_recorder_logs_the_transform() {
    var recorder = new RecordingGraphics();
    IGraphics g = recorder;

    g.DrawText("Hi", _Font, Color.Black, new Rectangle(0, 0, 30, 20), ContentAlignment.TopLeft, TextTrimming.None, _Quarter);
    g.DrawImage(new Picture(2, 2, false), new Rectangle(0, 0, 2, 2), ImageScaling.Crisp, _Quarter);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      "text \"Hi\" #FF000000 TopLeft @0,0 0,1,-1,0,100,0",
      "image 2x2 @0,0,2,2 0,1,-1,0,100,0",
    }));
  }

  [Test]
  public void The_mirrored_surface_keeps_text_readable_and_swaps_its_alignment() {
    var recorder = new RecordingGraphics();
    var mirrored = new MirroredGraphics().Bind(recorder, 100);

    mirrored.DrawText("Hi", _Font, Color.Black, new Rectangle(10, 0, 30, 20), ContentAlignment.TopLeft, TextTrimming.None, Matrix3x2.Identity);
    mirrored.DrawImage(new Picture(2, 2, false), new Rectangle(10, 0, 30, 20), ImageScaling.Smooth, Matrix3x2.Identity);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      "text \"Hi\" #FF000000 TopRight @10,0 1,0,0,1,50,0",
      "image 2x2 @10,0,30,20 1,0,0,1,50,0",
    }), "reflected inside the box, then across the control: moved to 60..90 and the right way round");
  }

  [Test]
  public void The_lite_surface_forwards_transformed_draws() {
    var recorder = new RecordingGraphics();
    var lite = new LiteGraphics().Bind(recorder);

    lite.DrawText("Hi", _Font, Color.Black, new Rectangle(0, 0, 30, 20), ContentAlignment.TopLeft, TextTrimming.None, _Quarter);
    lite.DrawImage(new Picture(2, 2, false), new Rectangle(0, 0, 2, 2), ImageScaling.Crisp, _Quarter);

    Assert.That(recorder.Operations, Has.Count.EqualTo(2).And.All.Contain("0,1,-1,0,100,0"));
  }

  [Test]
  public void Given_RotatedGdiPlusText_Then_ItIsHandedToTheSurfaceWithTheWorldTransform() {
    var recorder = new RecordingGraphics();
    using var g = new G.Graphics(recorder);
    g.TranslateTransform(100, 0);
    g.RotateTransform(90);

    g.DrawString("Hi", _Font, G.Brushes.Black, new RectangleF(0, 0, 60, 20));
    g.DrawString("Ho", _Font, G.Brushes.Black, 5, 6);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      "text \"Hi\" #FF000000 TopLeft @0,0 0,1,-1,0,100,0",
      "text \"Ho\" #FF000000 TopLeft @5,6 0,1,-1,0,100,0",
    }));
  }

  [Test]
  public void Given_ARotatedGdiPlusImage_Then_ItIsHandedToTheSurfaceWithItsBoxAndTheWorldTransform() {
    var recorder = new RecordingGraphics();
    using var g = new G.Graphics(recorder);
    g.RotateTransform(90);

    g.DrawImage(new Picture(2, 2, false), new RectangleF(10, 20, 30, 40));

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "image 2x2 @0,0,30,40 0,1,-1,0,-20,10" }));
  }

  [Test]
  public void Given_AShearedWrappedGdiPlusString_Then_EachLineIsHandedOnWithTheTransform() {
    var recorder = new RecordingGraphics();
    using var g = new G.Graphics(recorder);
    using var shear = new G.Matrix();
    shear.Shear(0.5f, 0);
    g.Transform = shear;

    g.DrawString("one two three", _Font, G.Brushes.Black, new RectangleF(0, 0, 40, 100));

    Assert.That(recorder.Operations, Has.Count.GreaterThan(1).And.All.EndWith("1,0,0.5,1,0,0"));
  }

  [Test]
  public void The_default_transformed_image_allocates_nothing_once_warm() {
    IGraphics g = new NullGraphics();
    var image = new Picture(4, 4, pixels: true);

    void Paint() => g.DrawImage(image, new Rectangle(0, 0, 16, 16), ImageScaling.Smooth, _Quarter);

    Paint();
    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint();

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }
}
