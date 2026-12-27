using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>Control.DrawToBitmap</c> from the compatibility package paints the owner-drawn tree off-screen.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlDrawToBitmapCompatTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private sealed class Swatch(Color colour) : OwnerDrawnControl {
    protected override void OnPaint(PaintEventArgs e) => e.Graphics.FillRectangle(colour, new Rectangle(0, 0, this.Width, this.Height));
  }

  private static HeadlessBitmapSurface Surface(int width, int height) {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);
    return (HeadlessBitmapSurface)backend.CreateBitmapSurface(width, height, Color.White);
  }

  [Test]
  public void Given_AnOwnerDrawnTree_When_DrawnToABitmap_Then_TheParentAndThenEachChildIsDrawnAtItsPlace() {
    var bitmap = Surface(200, 100);
    var parent = new Swatch(Color.Red) { Bounds = new(0, 0, 100, 50) };
    var child = new Swatch(Color.Blue) { Bounds = new(10, 5, 20, 10) };
    var hidden = new Swatch(Color.Green) { Bounds = new(40, 5, 20, 10), Visible = false };
    parent.Controls.Add(child);
    parent.Controls.Add(hidden);

    parent.DrawToBitmap(bitmap, new Rectangle(30, 20, 100, 50));

    var images = bitmap.Recording.DrawnImages;
    Assert.Multiple(() => {
      Assert.That(bitmap.Recording.Operations.Where(o => o.StartsWith("image ", StringComparison.Ordinal)),
        Is.EqualTo(new[] { "image 100x50 @30,20,100,50", "image 20x10 @40,25,20,10" }));
      Assert.That(((HeadlessBitmapSurface)images[0]).Recording.Operations, Has.Some.EqualTo($"fill #{Color.Red.ToArgb():X8} 0,0,100,50"));
      Assert.That(((HeadlessBitmapSurface)images[1]).Recording.Operations, Has.Some.EqualTo($"fill #{Color.Blue.ToArgb():X8} 0,0,20,10"));
    });
  }

  [Test]
  public void Given_ANativeChild_When_DrawnToABitmap_Then_ItIsLeftOut() {
    var bitmap = Surface(100, 100);
    var parent = new Swatch(Color.Red) { Bounds = new(0, 0, 50, 50) };
    parent.Controls.Add(new TextBox { Bounds = new(5, 5, 20, 10) });

    parent.DrawToBitmap(bitmap, new Rectangle(0, 0, 50, 50));

    Assert.That(bitmap.Recording.DrawnImages, Has.Count.EqualTo(1));
  }

  [Test]
  public void Given_ALoadedImageOrAnEmptyTarget_When_DrawnTo_Then_ItThrowsAsWinForms() {
    var bitmap = Surface(10, 10);
    var control = new Swatch(Color.Red) { Bounds = new(0, 0, 10, 10) };

    Assert.Multiple(() => {
      Assert.That(() => control.DrawToBitmap(bitmap, Rectangle.Empty), Throws.ArgumentException);
      Assert.That(() => control.DrawToBitmap(new HeadlessImage(4, 4), new Rectangle(0, 0, 4, 4)), Throws.InvalidOperationException);
    });
  }
}
