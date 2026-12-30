using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The designer's zoomed surface keeps icons on the crisp path: the zoom counts towards the device
/// pixels a box covers, so an image list hands over its copy at the zoomed size, and an icon's
/// scaling reaches the platform surface instead of falling back to the smooth filter.
/// </summary>
[TestFixture]
internal sealed class TransformedGraphicsIconTests {
  /// <summary>An inner surface that records what it is asked to draw, at a device scale of its own.</summary>
  private sealed class Recording(double deviceScale) : IGraphics {
    public readonly List<(Rectangle Bounds, ImageScaling? Scaling)> Images = [];
    public readonly List<(System.Numerics.Matrix3x2 Transform, Point[] Points)> Patterns = [];

    public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Patterns.Add((pattern.Transform, points.ToArray()));

    public double DeviceScale => deviceScale;
    public void DrawImage(IImage image, Rectangle bounds) => this.Images.Add((bounds, null));
    public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => this.Images.Add((bounds, scaling));
    public void FillRectangle(Color color, Rectangle bounds) { }
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) { }
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) { }
    public Size MeasureText(string text, Font font) => new(text.Length * 7, 15);
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }
  }

  private sealed class Picture(int width, int height) : IImage {
    public int Width => width;
    public int Height => height;
    public IImage? DisabledImage => null;
    public void Dispose() { }
  }

  [TestCase(1.0, 2.0, 2.0)]
  [TestCase(2.0, 1.5, 3.0)]
  [TestCase(1.0, 0.5, 0.5)]
  public void The_device_scale_is_the_surface_s_times_the_zoom(double surface, double zoom, double expected) {
    var graphics = new TransformedGraphics(new Recording(surface), Point.Empty, zoom);

    Assert.That(((IGraphics)graphics).DeviceScale, Is.EqualTo(expected));
  }

  [Test]
  public void A_pattern_fill_is_zoomed_with_its_path() {
    var inner = new Recording(1);
    IGraphics graphics = new TransformedGraphics(inner, new Point(10, 20), 2);

    graphics.FillPath(new PixelPattern([0, 0], 2, 1, System.Numerics.Matrix3x2.CreateTranslation(1, 0)), [new(0, 0), new(4, 0), new(4, 4)], [3]);

    Assert.Multiple(() => {
      Assert.That(inner.Patterns[0].Points, Is.EqualTo(new Point[] { new(10, 20), new(18, 20), new(18, 28) }));
      Assert.That(inner.Patterns[0].Transform, Is.EqualTo(new System.Numerics.Matrix3x2(2, 0, 0, 2, 12, 20)));
    });
  }

  [Test]
  public void An_icon_keeps_its_scaling_through_the_zoom() {
    var inner = new Recording(1);
    IGraphics graphics = new TransformedGraphics(inner, new Point(10, 20), 2);

    graphics.DrawImage(new Picture(16, 16), new Rectangle(1, 2, 16, 16), ImageScaling.Crisp);
    graphics.DrawImage(new Picture(16, 16), new Rectangle(1, 2, 16, 16));

    Assert.That(inner.Images, Is.EqualTo(new (Rectangle, ImageScaling?)[] {
      (new Rectangle(12, 24, 32, 32), ImageScaling.Crisp),
      (new Rectangle(12, 24, 32, 32), null),
    }));
  }

  [Test]
  public void At_200_percent_a_label_icon_is_enlarged_by_a_whole_factor_on_the_crisp_path() {
    var inner = new Recording(1);
    var label = new Label { Bounds = new(0, 0, 20, 20), Image = new Picture(16, 16) };
    var root = new Panel { Bounds = new(0, 0, 100, 100) };
    root.Controls.Add(label);

    DesignRenderer.Paint(inner, root, Point.Empty, 2, Size.Empty);

    var (bounds, scaling) = inner.Images.Single();
    Assert.Multiple(() => {
      Assert.That(scaling, Is.EqualTo(ImageScaling.Crisp));
      Assert.That(bounds.Size, Is.EqualTo(new Size(32, 32)), "16 pixels doubled: 32 device pixels");
    });
  }
}
